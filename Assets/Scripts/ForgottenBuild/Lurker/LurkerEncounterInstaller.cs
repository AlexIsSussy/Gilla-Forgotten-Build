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

        Transform lobby = FindLobbyAnchor();
        if (lobby == null)
        {
            Debug.LogWarning("[ForgottenBuild] Lurker installer: lobby anchor not found; encounters were not spawned.");
            return;
        }

        GameObject host = new GameObject(RootPrefix + "Installer");
        host.transform.SetParent(lobby, false);
        host.AddComponent<LurkerEncounterInstaller>();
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
        // Wait for Fusion's local player rig; this is client-side presentation only.
        float deadline = Time.realtimeSinceStartup + 45f;
        while (NetworkApe.Local == null && Time.realtimeSinceStartup < deadline)
            yield return null;

        NetworkApe local = NetworkApe.Local;
        if (local == null || local.ape == null)
        {
            Debug.LogWarning("[ForgottenBuild] Lurker installer: local player avatar was not ready.");
            yield break;
        }

        Transform lobby = transform.parent;
        if (lobby == null) yield break;

        Bounds bounds;
        if (!TryGetLobbyBounds(lobby, out bounds))
        {
            Vector3 center = lobby.position;
            bounds = new Bounds(center, new Vector3(12f, 3f, 12f));
        }

        Vector3[] corners =
        {
            new Vector3(bounds.min.x + 1.25f, bounds.min.y + 0.9f, bounds.min.z + 1.25f),
            new Vector3(bounds.min.x + 1.25f, bounds.min.y + 0.9f, bounds.max.z - 1.25f),
            new Vector3(bounds.max.x - 1.25f, bounds.min.y + 0.9f, bounds.min.z + 1.25f),
            new Vector3(bounds.max.x - 1.25f, bounds.min.y + 0.9f, bounds.max.z - 1.25f)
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
            if (renderer == null || !renderer.enabled) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return found;
    }

    private static void CreateLurker(NetworkApe local, Vector3 position, int index,
        Sprite eye, AudioClip reveal)
    {
        GameObject root = new GameObject(RootPrefix + index);
        root.transform.position = position;
        root.transform.rotation = Quaternion.Euler(0f, 45f + index * 90f, 0f);

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.85f;
        trigger.center = Vector3.up * 0.9f;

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
            Material[] materials = renderer.materials;
            for (int m = 0; m < materials.Length; m++)
            {
                Material material = materials[m];
                if (material == null) continue;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.black);
                if (material.HasProperty("_Color")) material.SetColor("_Color", Color.black);
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
            }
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
