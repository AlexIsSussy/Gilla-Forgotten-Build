using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Installs four local-only Lurker encounters in the lobby area of Main.
/// Each client gets its own visuals and trigger; no Fusion objects are spawned,
/// despawned, or modified by this installer.
/// </summary>
public sealed class LurkerEncounterInstaller : MonoBehaviour
{
    private const string RootPrefix = "FB_LocalLurker_";
    private const string EyeSpriteResource = "ForgottenBuild/THE_EYE";
    private const string EyeSoundResource = "ForgottenBuild/E200_FakeDespawn";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        InstallForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        InstallForScene(scene);
    }

    private static void InstallForScene(Scene scene)
    {
        if (!scene.IsValid() || scene.name != "Main") return;
        if (GameObject.Find(RootPrefix + "Installer") != null) return;

        // Create the bootstrapper immediately. The lobby hierarchy can finish loading
        // after sceneLoaded, so the component retries instead of permanently giving up.
        GameObject host = new GameObject(RootPrefix + "Installer");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<LurkerEncounterInstaller>();
        host.AddComponent<ARGEventControlMenu>();
    }

    private static Transform FindLobbyAnchor()
    {
        Transform fallback = null;
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            Transform item = all[i];
            if (item == null || !item.gameObject.scene.IsValid()) continue;
            if (item.name.StartsWith("Mode lobby 13")) return item;
            if (item.name == "ModeLobby") fallback = item;
        }
        return fallback;
    }

    private IEnumerator Start()
    {
        // Wait for both the local Fusion avatar and the lobby anchor. Some Gilla
        // scene roots become available a few frames after the Main scene is loaded.
        float deadline = Time.realtimeSinceStartup + 90f;
        NetworkApe local = null;
        Transform lobby = null;
        Bounds baseBounds = default(Bounds);
        bool hasBaseBounds = false;
        while (Time.realtimeSinceStartup < deadline)
        {
            if (local == null || local.ape == null) local = NetworkApe.Local;
            if (lobby == null) lobby = FindLobbyAnchor();
            hasBaseBounds = GillaPlaces.AreaNamed("the base", out baseBounds);
            // Some Gilla builds do not expose a named lobby GameObject. The game's
            // own GillaPlaces base bounds are the authoritative fallback in that case.
            if (local != null && local.ape != null && (lobby != null || hasBaseBounds)) break;
            yield return null;
        }

        if (local == null || local.ape == null)
        {
            Debug.LogWarning("[ForgottenBuild] Lurker installer: local player avatar was not ready after 90 seconds.");
            yield break;
        }
        if (lobby == null && !hasBaseBounds)
        {
            Debug.LogWarning("[ForgottenBuild] Lurker installer: neither a lobby anchor nor GillaPlaces 'the base' bounds were found.");
            yield break;
        }

        if (lobby != null)
            transform.SetParent(lobby, true);

        Bounds bounds = baseBounds;
        if (lobby != null && TryGetLobbyBounds(lobby, out Bounds sceneLobbyBounds))
            bounds = sceneLobbyBounds;
        else if (!hasBaseBounds && lobby != null)
            bounds = new Bounds(lobby.position, new Vector3(12f, 3f, 12f));

        Debug.Log("[ForgottenBuild] Installing local Lurker encounters inside " +
            (lobby != null ? lobby.name : "GillaPlaces: the base") + " bounds.");

        // The Lurker root is at floor height; its trigger is already raised to
        // chest height. Keeping the root at min.y avoids floating the avatar and
        // lifting the trigger out of reach.
        float marginX = Mathf.Min(1.25f, Mathf.Max(0.15f, bounds.size.x * 0.2f));
        float marginZ = Mathf.Min(1.25f, Mathf.Max(0.15f, bounds.size.z * 0.2f));
        float floorY = bounds.min.y + 0.05f;
        Vector3[] corners =
        {
            new Vector3(bounds.min.x + marginX, floorY, bounds.min.z + marginZ),
            new Vector3(bounds.min.x + marginX, floorY, bounds.max.z - marginZ),
            new Vector3(bounds.max.x - marginX, floorY, bounds.min.z + marginZ),
            new Vector3(bounds.max.x - marginX, floorY, bounds.max.z - marginZ)
        };

        Sprite eye = Resources.Load<Sprite>(EyeSpriteResource);
        AudioClip reveal = Resources.Load<AudioClip>(EyeSoundResource);

        for (int i = 0; i < corners.Length; i++)
            CreateLurker(local, corners[i], i, eye, reveal);
    }

    private static bool TryGetLobbyBounds(Transform lobby, out Bounds bounds)
    {
        Renderer[] renderers = lobby.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        bounds = new Bounds(lobby.position, Vector3.one);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }

        // Some lobby variants use collider-only geometry or disabled decorative
        // renderers. Use their solid colliders as a bounds source in that case.
        if (!found)
        {
            Collider[] colliders = lobby.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider item = colliders[i];
                if (item == null || !item.enabled || !item.gameObject.activeInHierarchy || item.isTrigger) continue;
                if (!found) { bounds = item.bounds; found = true; }
                else bounds.Encapsulate(item.bounds);
            }
        }
        return found;
    }

    private static void CreateLurker(NetworkApe local, Vector3 position, int index,
        Sprite eye, AudioClip reveal)
    {
        GameObject root = new GameObject(RootPrefix + index);
        root.transform.position = position;
        root.transform.rotation = Quaternion.Euler(0f, 45f + index * 90f, 0f);

        // Oversized body-height trigger: the volume surrounds the Lurker's
        // torso and arms rather than sitting near the floor. This is intentionally
        // generous for Quest hand/head tracking and inconsistent player colliders.
        CapsuleCollider trigger = root.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.direction = 1; // Y axis
        trigger.radius = 3.0f;
        trigger.height = 7.0f;
        trigger.center = Vector3.up * 3.5f;

        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        GameObject visual = Instantiate(local.ape, root.transform);
        visual.name = "Lurker_GillaAvatar";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        // Remove copied gameplay/network behaviours but retain the avatar renderers.
        MonoBehaviour[] behaviours = visual.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] == null) continue;
            // The source local-player avatar is intentionally inactive. Disable
            // scripts before destroying them so activating this visual-only clone
            // cannot briefly run copied player/network behaviours.
            behaviours[i].enabled = false;
            Destroy(behaviours[i]);
        }

        Collider[] colliders = visual.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) Destroy(colliders[i]);

        AudioSource[] audio = visual.GetComponentsInChildren<AudioSource>(true);
        for (int i = 0; i < audio.Length; i++)
            if (audio[i] != null) Destroy(audio[i]);

        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null) continue;
            // Never tint a material asset or a material shared with the real
            // player's avatar. Make private material instances for this Lurker
            // clone first, then darken only those instances.
            Material[] sourceMaterials = renderer.sharedMaterials;
            Material[] lurkerMaterials = new Material[sourceMaterials.Length];
            for (int m = 0; m < sourceMaterials.Length; m++)
            {
                Material sourceMaterial = sourceMaterials[m];
                if (sourceMaterial == null) continue;

                Material material = new Material(sourceMaterial);
                material.name = sourceMaterial.name + "_LurkerOnly";
                lurkerMaterials[m] = material;

                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.black);
                if (material.HasProperty("_Color")) material.SetColor("_Color", Color.black);
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
            }
            renderer.sharedMaterials = lurkerMaterials;
        }

        Transform[] bones = visual.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i].name == "Gilla_ArmL" || bones[i].name == "Gilla_ArmR")
                bones[i].localScale = Vector3.Scale(bones[i].localScale, new Vector3(1f, 1.65f, 1f));
        }

        // NetworkApe disables its own avatar object for the local player.
        // Instantiate therefore starts inactive; activate only after copied
        // gameplay behaviours have been disabled and scheduled for removal.
        visual.SetActive(true);

        LurkerEyeSequence sequence = root.AddComponent<LurkerEyeSequence>();
        sequence.Configure(eye, reveal);
    }
}
