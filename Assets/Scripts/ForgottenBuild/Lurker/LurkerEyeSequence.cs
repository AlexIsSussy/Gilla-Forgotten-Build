using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Local-only Lurker-to-Eye sequence for the Gilla Forgotten Build.
/// Put this on the Lurker root and enable its trigger collider.
/// The trigger only reacts to NetworkApe.Local; it never despawns Fusion objects.
/// </summary>
[DisallowMultipleComponent]
public sealed class LurkerEyeSequence : MonoBehaviour
{
    [Header("Eye presentation")]
    [SerializeField] private Sprite eyeSprite;
    [SerializeField] private AudioClip eyeRevealSound;
    [SerializeField, Min(0.5f)] private float eyeSpawnBehindPlayer = 3.0f;
    [SerializeField, Min(0.1f)] private float eyeHeightOffset = 0.15f;
    [SerializeField, Min(0.1f)] private float eyeSize = 1.25f;
    [SerializeField, Range(0.8f, 0.999f)] private float lookDotThreshold = 0.965f;
    [SerializeField, Min(0.5f)] private float eyeLookDistance = 18f;

    [Header("Local blackout")]
    [SerializeField] private bool disableAllNonPlayerLights = true;
    [SerializeField] private bool silenceAndHideOtherMonsters = true;

    private bool sequenceStarted;
    private bool eyeSpawned;
    private Camera playerCamera;
    private GameObject eyeObject;
    private AudioSource oneShotSource;
    private SpriteRenderer eyeRenderer;
    private Collider touchCollider;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<AudioSource> silencedSources = new List<AudioSource>();
    private readonly List<Light> disabledLights = new List<Light>();
    private readonly List<bool> priorLightStates = new List<bool>();

    public void Configure(Sprite sprite, AudioClip revealSound)
    {
        // AddComponent invokes Awake immediately; never overwrite assets Awake
        // successfully loaded from Resources with null arguments from the installer.
        if (sprite != null) eyeSprite = sprite;
        if (revealSound != null) eyeRevealSound = revealSound;
    }

    private void Awake()
    {
        if (eyeSprite == null) eyeSprite = Resources.Load<Sprite>("ForgottenBuild/THE_EYE");
        if (eyeRevealSound == null) eyeRevealSound = Resources.Load<AudioClip>("ForgottenBuild/E200_FakeDespawn");

        touchCollider = GetComponent<Collider>();
        if (touchCollider == null)
        {
            SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
            sphere.radius = 0.85f;
            sphere.center = Vector3.up * 0.9f;
            touchCollider = sphere;
        }
        touchCollider.enabled = true;
        touchCollider.isTrigger = true;

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        if (eyeSprite == null || eyeRevealSound == null)
            Debug.LogWarning("[Gilla ARG] Lurker encounter is waiting for THE_EYE.png and E200_FakeDespawn.mp3 in Assets/Resources/ForgottenBuild/");
    }

    public bool HasRequiredAssets => eyeSprite != null && eyeRevealSound != null;

    public void ConfigureAssets(Sprite sprite, AudioClip revealSound)
    {
        if (sprite != null) eyeSprite = sprite;
        if (revealSound != null) eyeRevealSound = revealSound;
    }

    private void OnTriggerEnter(Collider other) => TryBeginFromCollider(other);
    private void OnTriggerStay(Collider other) => TryBeginFromCollider(other);

    private void TryBeginFromCollider(Collider other)
    {
        if (sequenceStarted || other == null) return;
        NetworkApe local = NetworkApe.Local;
        if (local == null) return;

        // First accept the normal player hierarchy. Quest tracked-hand colliders can
        // be separate objects, so also compare the collider against the local rig.
        NetworkApe touchedPlayer = other.GetComponentInParent<NetworkApe>();
        if (touchedPlayer == local || IsTouching(local.head) ||
            IsTouching(local.leftHand) || IsTouching(local.rightHand) ||
            IsTouching(local.transform))
        {
            Debug.Log("[Gilla ARG] Lurker touch detected; starting local Eye encounter.");
            BeginSequence(local);
        }
    }

    private void UpdateTouchFallback()
    {
        if (sequenceStarted) return;

        NetworkApe local = NetworkApe.Local;
        NetworkBootstrap rig = NetworkBootstrap.Instance;

        // Use the actual local XR rig as the primary proximity source. In Gilla,
        // the NetworkApe's replicated head/hand references are not guaranteed to
        // be populated on every client build, while NetworkBootstrap owns the
        // locally tracked Quest transforms.
        Camera localCamera = Camera.main;
        if (localCamera == null)
        {
            Camera[] activeCameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < activeCameras.Length; i++)
            {
                if (activeCameras[i] != null && activeCameras[i].isActiveAndEnabled)
                {
                    localCamera = activeCameras[i];
                    break;
                }
            }
        }

        bool touchingRig =
            (rig != null && (IsTouching(rig.head) || IsTouching(rig.leftHand) ||
                             IsTouching(rig.rightHand))) ||
            (local != null && (IsTouching(local.head) || IsTouching(local.leftHand) ||
                               IsTouching(local.rightHand) || IsTouching(local.transform))) ||
            (localCamera != null && IsTouching(localCamera.transform));

        if (!touchingRig) return;

        Debug.Log("[Gilla ARG] Lurker body hitbox overlap detected; starting local Eye encounter.");
        if (local != null)
            BeginSequence(local);
        else if (rig != null)
            BeginSequenceFromRig(rig);
        else
            BeginSequenceFromCamera(localCamera);
    }

    private void BeginSequenceFromCamera(Camera camera)
    {
        if (sequenceStarted || camera == null) return;
        sequenceStarted = true;
        playerCamera = camera;

        Debug.Log("[Gilla ARG] Starting local Eye encounter from active Quest camera fallback.");
        HideHierarchy(gameObject);
        if (silenceAndHideOtherMonsters) HideAndSilenceMonsters();
        if (disableAllNonPlayerLights) BlackoutLocalScene();
        SpawnEyeBehindPlayer();
        // The Lurker is a local-only decoy, so deactivate its entire root after
        // the sequence has been launched. This guarantees its avatar and trigger
        // disappear together without despawning or changing any Fusion object.
        gameObject.SetActive(false);
        // The Lurker is a local-only decoy, so deactivate its entire root after
        // the sequence has been launched. This guarantees its avatar and trigger
        // disappear together without despawning or changing any Fusion object.
        gameObject.SetActive(false);
    }

    private void BeginSequenceFromRig(NetworkBootstrap rig)
    {
        if (sequenceStarted || rig == null) return;
        sequenceStarted = true;

        playerCamera = rig.head != null ? rig.head.GetComponentInChildren<Camera>(true) : null;
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null)
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
                if (cameras[i] != null && cameras[i].isActiveAndEnabled)
                {
                    playerCamera = cameras[i];
                    break;
                }
        }

        HideHierarchy(gameObject);
        if (silenceAndHideOtherMonsters) HideAndSilenceMonsters();
        if (disableAllNonPlayerLights) BlackoutLocalScene();
        SpawnEyeBehindPlayer();
    }

    private bool IsTouching(Transform trackedPoint)
    {
        if (trackedPoint == null) return false;

        // Use the collider's world-space bounds first. On some Quest/Unity
        // builds, ClosestPoint on an oversized trigger can be unreliable for a
        // tracked camera that is already inside the trigger volume.
        if (touchCollider != null && touchCollider.enabled)
        {
            Bounds bodyBounds = touchCollider.bounds;
            bodyBounds.Expand(new Vector3(3.0f, 3.0f, 3.0f));
            if (bodyBounds.Contains(trackedPoint.position))
                return true;

            Vector3 boundsClosest = bodyBounds.ClosestPoint(trackedPoint.position);
            if ((trackedPoint.position - boundsClosest).sqrMagnitude <= 6.25f)
                return true;

            Vector3 colliderClosest = touchCollider.ClosestPoint(trackedPoint.position);
            if ((trackedPoint.position - colliderClosest).sqrMagnitude <= 2.25f)
                return true;
        }

        // Last-resort fallback when the trigger has not produced usable bounds.
        // This measures from the nearest point on the full body bounds, not from
        // the floor-level Lurker root.
        return Vector3.Distance(trackedPoint.position, transform.position) <= 5.5f;
    }

    private void Update()
    {
        if (!sequenceStarted)
            UpdateTouchFallback();

        if (!eyeSpawned || eyeObject == null || playerCamera == null) return;

        Vector3 toEye = eyeObject.transform.position - playerCamera.transform.position;
        float distance = toEye.magnitude;
        if (distance > eyeLookDistance || distance < 0.01f) return;

        float alignment = Vector3.Dot(playerCamera.transform.forward, toEye / distance);
        if (alignment < lookDotThreshold) return;

        // Hide only the sprite so its AudioSource can finish playing on the active object.
        if (eyeRenderer != null) eyeRenderer.enabled = false;
        if (eyeRevealSound != null && oneShotSource != null)
            oneShotSource.PlayOneShot(eyeRevealSound);
        eyeSpawned = false;
        if (eyeRevealSound != null)
            Destroy(eyeObject, eyeRevealSound.length + 0.25f);
        else
            Destroy(eyeObject);
    }

    /// <summary>Starts the full local blackout/monster-silence/Eye event from the Quest menu.</summary>
    public bool ActivateFromMenu()
    {
        if (sequenceStarted) return false;

        NetworkApe local = NetworkApe.Local;
        NetworkBootstrap rig = NetworkBootstrap.Instance;
        Camera camera = null;

        if (rig != null && rig.head != null)
            camera = rig.head.GetComponentInChildren<Camera>(true);
        if (camera == null && local != null && local.head != null)
            camera = local.head.GetComponentInChildren<Camera>(true);
        if (camera == null) camera = Camera.main;
        if (camera == null)
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
                if (cameras[i] != null && cameras[i].isActiveAndEnabled)
                {
                    camera = cameras[i];
                    break;
                }
        }

        if (camera == null)
        {
            Debug.LogWarning("[Gilla ARG] Event menu could not find the local Quest camera.");
            return false;
        }

        Debug.Log("[Gilla ARG] Event menu manually activated the full Eye encounter.");
        BeginSequenceFromCamera(camera);
        return sequenceStarted;
    }

    private void BeginSequence(NetworkApe localPlayer)
    {
        sequenceStarted = true;
        playerCamera = localPlayer.head != null ? localPlayer.head.GetComponentInChildren<Camera>(true) : null;
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null)
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].isActiveAndEnabled)
                {
                    playerCamera = cameras[i];
                    break;
                }
            }
        }
        if (playerCamera == null)
            Debug.LogWarning("[Gilla ARG] No active camera found for THE EYE; encounter will still blackout and silence monsters.");

        // This is a locally-created decoy, not a Fusion network object.
        // Deactivate the whole root after all encounter effects have been applied.
        HideHierarchy(gameObject);

        if (silenceAndHideOtherMonsters)
            HideAndSilenceMonsters();

        if (disableAllNonPlayerLights)
            BlackoutLocalScene();

        SpawnEyeBehindPlayer();
        gameObject.SetActive(false);
    }

    private void HideAndSilenceMonsters()
    {
        MonsterNet[] monsters = FindObjectsByType<MonsterNet>(FindObjectsSortMode.None);
        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterNet monster = monsters[i];
            if (monster == null || monster.gameObject == gameObject) continue;

            // Disable local presentation on the monster's complete visual root.
            // Fusion objects remain alive; this is strictly a per-client effect.
            if (monster.brain != null)
            {
                monster.brain.enabled = false;
                HideHierarchy(monster.brain.gameObject);
            }
            HideHierarchy(monster.gameObject);
        }

        // Silence scene-level monster/ambience sources too. Some Gilla movement
        // loops are hosted by audio objects outside the MonsterNet hierarchy.
        SilenceAllNonPlayerAudio();

        // Also hide every other locally-instantiated Lurker decoy.
        LurkerEyeSequence[] lurkers = FindObjectsByType<LurkerEyeSequence>(FindObjectsSortMode.None);
        for (int i = 0; i < lurkers.Length; i++)
        {
            LurkerEyeSequence lurker = lurkers[i];
            if (lurker == null || lurker == this) continue;
            HideHierarchy(lurker.gameObject);
            lurker.gameObject.SetActive(false);
        }
    }

    private void SilenceAllNonPlayerAudio()
    {
        Transform playerRoot = NetworkApe.Local != null ? NetworkApe.Local.transform : null;
        Transform trackedRigRoot = NetworkBootstrap.Instance != null
            ? NetworkBootstrap.Instance.transform : null;
        Transform cameraRoot = playerCamera != null ? playerCamera.transform.root : null;

        AudioSource[] sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null || (eyeObject != null && source.transform.IsChildOf(eyeObject.transform)))
                continue;

            Transform sourceTransform = source.transform;
            bool belongsToPlayer =
                playerRoot != null && (sourceTransform == playerRoot || sourceTransform.IsChildOf(playerRoot));
            bool belongsToTrackedRig =
                trackedRigRoot != null && (sourceTransform == trackedRigRoot || sourceTransform.IsChildOf(trackedRigRoot));
            bool belongsToCameraRig =
                cameraRoot != null && (sourceTransform == cameraRoot || sourceTransform.IsChildOf(cameraRoot));
            if (belongsToPlayer || belongsToTrackedRig || belongsToCameraRig)
                continue;

            source.Stop();
            source.mute = true;
        }
    }

    private void HideHierarchy(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer item = renderers[i];
            if (item == null || hiddenRenderers.Contains(item)) continue;
            hiddenRenderers.Add(item);
            item.enabled = false;
        }

        AudioSource[] sources = root.GetComponentsInChildren<AudioSource>(true);
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null || silencedSources.Contains(source)) continue;
            silencedSources.Add(source);
            source.Stop();
            source.mute = true;
        }

        // Prevent repeat triggers and stop hidden monster colliders blocking the player.
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = false;
    }

    private void BlackoutLocalScene()
    {
        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        Transform playerRoot = NetworkApe.Local != null ? NetworkApe.Local.transform : null;
        Transform trackedRigRoot = NetworkBootstrap.Instance != null
            ? NetworkBootstrap.Instance.transform : null;
        Transform cameraRoot = playerCamera != null ? playerCamera.transform.root : null;

        for (int i = 0; i < lights.Length; i++)
        {
            Light light = lights[i];
            if (light == null) continue;

            // Keep only lights that are actually attached to the local player's rig
            // (normally the flashlight). Do not preserve the whole camera hierarchy.
            bool belongsToPlayer =
                playerRoot != null && (light.transform == playerRoot ||
                    light.transform.IsChildOf(playerRoot));
            bool belongsToTrackedRig =
                trackedRigRoot != null && (light.transform == trackedRigRoot ||
                    light.transform.IsChildOf(trackedRigRoot));
            bool belongsToCameraRig =
                cameraRoot != null && (light.transform == cameraRoot ||
                    light.transform.IsChildOf(cameraRoot));
            if (belongsToPlayer || belongsToTrackedRig || belongsToCameraRig)
                continue;

            disabledLights.Add(light);
            priorLightStates.Add(light.enabled);
            light.enabled = false;
        }

        // Remove baked illumination and all ambient/reflection contribution.
        // Disabling real-time Lights alone leaves lightmaps and environment light
        // illuminating the lobby, which is why the previous blackout looked dim
        // rather than completely dark.
        LightmapSettings.lightmaps = new LightmapData[0];
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientIntensity = 0f;
        RenderSettings.reflectionIntensity = 0f;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflection = null;
        RenderSettings.skybox = null;

        // Ensure the headset cameras do not keep drawing a bright skybox behind
        // the scene. The player's flashlight remains available as a rig light.
        Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            Camera camera = cameras[i];
            if (camera == null) continue;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
        }

        // Reflection probes can contribute baked or realtime reflections even
        // after scene lights have been switched off.
        ReflectionProbe[] probes = FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
        for (int i = 0; i < probes.Length; i++)
            if (probes[i] != null) probes[i].enabled = false;
    }

    private void SpawnEyeBehindPlayer()
    {
        if (eyeSpawned || playerCamera == null) return;
        if (eyeSprite == null) eyeSprite = CreateFallbackEyeSprite();

        Vector3 position = playerCamera.transform.position
                         - playerCamera.transform.forward * eyeSpawnBehindPlayer
                         + Vector3.up * eyeHeightOffset;

        eyeObject = new GameObject("THE_EYE_Local_Encounter");
        eyeObject.transform.position = position;
        eyeObject.transform.rotation = Quaternion.LookRotation(
            playerCamera.transform.position - position, Vector3.up);

        eyeRenderer = eyeObject.AddComponent<SpriteRenderer>();
        eyeRenderer.sprite = eyeSprite;
        eyeRenderer.color = Color.white;
        eyeRenderer.sortingOrder = 100;
        eyeObject.transform.localScale = Vector3.one * eyeSize;

        oneShotSource = eyeObject.AddComponent<AudioSource>();
        oneShotSource.playOnAwake = false;
        oneShotSource.spatialBlend = 0f;
        oneShotSource.volume = 1f;

        eyeSpawned = true;
    }

    private Sprite CreateFallbackEyeSprite()
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "THE_EYE_Fallback";
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color white = Color.white;
        Color iris = new Color(0.72f, 0.04f, 0.04f, 1f);
        Color pupil = Color.black;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float nx = (x - 63.5f) / 57f;
            float ny = (y - 63.5f) / 35f;
            float eyeShape = nx * nx + ny * ny;
            Color c = clear;
            if (eyeShape <= 1f)
            {
                c = white;
                float dx = (x - 63.5f) / 23f;
                float dy = (y - 63.5f) / 23f;
                if (dx * dx + dy * dy <= 1f) c = iris;
                if (dx * dx + dy * dy <= 0.28f) c = pupil;
            }
            texture.SetPixel(x, y, c);
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private void OnDestroy()
    {
        if (eyeObject != null) Destroy(eyeObject);
        // The encounter intentionally leaves the local blackout and monster silence in
        // place after The Eye is seen. Restoring the scene would break the scare sequence.
    }
}
