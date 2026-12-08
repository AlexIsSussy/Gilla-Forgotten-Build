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
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<AudioSource> silencedSources = new List<AudioSource>();
    private readonly List<Light> disabledLights = new List<Light>();
    private readonly List<bool> priorLightStates = new List<bool>();

    private void OnTriggerEnter(Collider other)
    {
        if (sequenceStarted || NetworkApe.Local == null) return;

        NetworkApe touchedPlayer = other.GetComponentInParent<NetworkApe>();
        if (touchedPlayer == null || touchedPlayer != NetworkApe.Local) return;

        BeginSequence(touchedPlayer);
    }

    private void BeginSequence(NetworkApe localPlayer)
    {
        sequenceStarted = true;
        playerCamera = localPlayer.head != null ? localPlayer.head.GetComponent<Camera>() : Camera.main;
        if (playerCamera == null) playerCamera = Camera.main;

        // Hide the Lurker locally; do not destroy or despawn its network object.
        HideHierarchy(gameObject);

        if (silenceAndHideOtherMonsters)
            HideAndSilenceMonsters();

        if (disableAllNonPlayerLights)
            BlackoutLocalScene();

        SpawnEyeBehindPlayer();
    }

    private void HideAndSilenceMonsters()
    {
        MonsterNet[] monsters = FindObjectsByType<MonsterNet>(FindObjectsSortMode.None);
        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterNet monster = monsters[i];
            if (monster == null || monster.gameObject == gameObject) continue;
            HideHierarchy(monster.gameObject);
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
    }

    private void BlackoutLocalScene()
    {
        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        Transform head = NetworkApe.Local != null ? NetworkApe.Local.head : null;

        for (int i = 0; i < lights.Length; i++)
        {
            Light light = lights[i];
            if (light == null) continue;

            // Preserve any flashlight or other light parented to the local player's rig.
            if (head != null && (light.transform == head || light.transform.IsChildOf(head) ||
                                 head.IsChildOf(light.transform)))
                continue;

            disabledLights.Add(light);
            priorLightStates.Add(light.enabled);
            light.enabled = false;
        }

        RenderSettings.ambientIntensity = 0f;
        RenderSettings.reflectionIntensity = 0f;
    }

    private void SpawnEyeBehindPlayer()
    {
        if (eyeSpawned || playerCamera == null || eyeSprite == null) return;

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

    private void Update()
    {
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

    private void OnDestroy()
    {
        if (eyeObject != null) Destroy(eyeObject);
        // The encounter intentionally leaves the local blackout and monster silence in
        // place after The Eye is seen. Restoring the scene would break the scare sequence.
    }
}
