using System.Collections;
using UnityEngine;

/// <summary>
/// Adds a client-local Lurker encounter only while the Gilla lobby scene is loaded.
/// It clones the local player's actual avatar, so it does not create or mutate a
/// Fusion NetworkObject and cannot affect other players.
/// </summary>
public sealed class LurkerLobbyInstaller : MonoBehaviour
{
    private const string LobbyRootName = "LobbyRooms";
    private const string LurkerName = "Gilla_ARG_Lurker_Local";
    private bool installed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindFirstObjectByType<LurkerLobbyInstaller>() != null) return;
        new GameObject("Gilla_ARG_LurkerInstaller").AddComponent<LurkerLobbyInstaller>();
    }

    private IEnumerator Start()
    {
        // Wait for the local Fusion player and lobby scene objects to initialize.
        while (!installed)
        {
            GameObject lobby = GameObject.Find(LobbyRootName);
            NetworkApe local = NetworkApe.Local;
            if (lobby != null && local != null && local.ape != null)
            {
                Sprite eye = Resources.Load<Sprite>("ForgottenBuild/THE_EYE");
                AudioClip reveal = Resources.Load<AudioClip>("ForgottenBuild/E200_FakeDespawn");
                if (eye != null && reveal != null)
                {
                    Install(lobby.transform, local, eye, reveal);
                    installed = true;
                    yield break;
                }
            }
            yield return new WaitForSeconds(1f);
        }
    }

    private static void Install(Transform lobby, NetworkApe local, Sprite eye, AudioClip reveal)
    {
        if (GameObject.Find(LurkerName) != null) return;

        // Prefer the existing lobby monster display/anchor when it is actually
        // inside LobbyRooms. Otherwise place the encounter a short distance from
        // the local player, still inside the lobby scene.
        Transform anchor = FindChildNamed(lobby, "Monster_Grinner_Rig");
        Vector3 basePosition = anchor != null
            ? anchor.position
            : local.transform.position + local.transform.forward * 4f;

        Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(2.2f, 3.8f);
        Vector3 spawnPosition = basePosition + new Vector3(offset.x, 0f, offset.y);

        GameObject lurker = Instantiate(local.ape, spawnPosition, Quaternion.identity);
        lurker.name = LurkerName;
        lurker.transform.localScale = local.ape.transform.lossyScale;

        // This is a visual-only local copy. Remove behaviours/audio/network logic
        // from the clone; keep renderers and its animator for the recognizable pose.
        foreach (MonoBehaviour behaviour in lurker.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (AudioSource audioSource in lurker.GetComponentsInChildren<AudioSource>(true))
        {
            audioSource.Stop();
            audioSource.enabled = false;
        }

        MakeBlackAndStretchArms(lurker);

        foreach (Collider oldCollider in lurker.GetComponentsInChildren<Collider>(true))
            oldCollider.enabled = false;

        CapsuleCollider trigger = lurker.GetComponent<CapsuleCollider>();
        if (trigger == null) trigger = lurker.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.direction = 1;
        trigger.center = new Vector3(0f, 0.85f, 0f);
        trigger.height = 2.2f;
        trigger.radius = 0.48f;
        trigger.enabled = true;

        Rigidbody body = lurker.GetComponent<Rigidbody>();
        if (body == null) body = lurker.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        LurkerEyeSequence sequence = lurker.AddComponent<LurkerEyeSequence>();
        sequence.ConfigureAssets(eye, reveal);
    }

    private static Transform FindChildNamed(Transform root, string wanted)
    {
        if (root.name == wanted) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildNamed(root.GetChild(i), wanted);
            if (found != null) return found;
        }
        return null;
    }

    private static void MakeBlackAndStretchArms(GameObject root)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_Color", Color.black);
            block.SetColor("_BaseColor", Color.black);
            block.SetColor("_EmissionColor", Color.black);
            renderer.SetPropertyBlock(block);
        }

        foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
        {
            string boneName = bone.name.ToLowerInvariant();
            if (boneName.Contains("upperarm") || boneName.Contains("lowerarm") ||
                boneName.Contains("gilla_arml") || boneName.Contains("gilla_armr"))
            {
                Vector3 scale = bone.localScale;
                scale.y *= 1.65f;
                bone.localScale = scale;
            }
        }
    }
}
