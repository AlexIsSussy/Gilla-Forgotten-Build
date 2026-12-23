using System.Collections;
using UnityEngine;
using Fusion;

/// <summary>
/// Creates a local-only copy of the local player's avatar. The copy mirrors
/// the avatar's animated hierarchy while staying a few metres behind them.
/// </summary>
public sealed class GillaMimicRuntime : MonoBehaviour
{
    private const float SpawnBehindDistance = 3.0f;
    private const float SpawnDelayMin = 18f;
    private const float SpawnDelayMax = 42f;
    private const float RespawnDelay = 35f;

    private NetworkApe target;
    private Transform sourceVisual;
    private Transform mimicVisual;
    private float nextSpawnTime;
    private bool hasSpawned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartMimicSystem()
    {
        if (GameObject.Find("Gilla_Mimic_Runtime") != null) return;
        var host = new GameObject("Gilla_Mimic_Runtime");
        DontDestroyOnLoad(host);
        host.AddComponent<GillaMimicRuntime>();
    }

    private void Update()
    {
        if (target == null || target.Object == null || !target.Object.IsValid)
        {
            FindLocalPlayer();
            return;
        }

        if (sourceVisual == null || !sourceVisual.gameObject.activeInHierarchy)
        {
            DestroyMimic();
            FindLocalPlayer();
            return;
        }

        if (mimicVisual == null)
        {
            if (Time.time >= nextSpawnTime) SpawnMimic();
            return;
        }

        // Keep the copy directly behind the player, but copy every child
        // transform so head, hands, arms and other animated parts mirror them.
        Vector3 behind = -sourceVisual.forward;
        behind.y = 0f;
        if (behind.sqrMagnitude < 0.001f) behind = Vector3.back;
        behind.Normalize();

        mimicVisual.position = sourceVisual.position + behind * SpawnBehindDistance;
        mimicVisual.rotation = sourceVisual.rotation;
        CopyChildren(sourceVisual, mimicVisual);
    }

    private void FindLocalPlayer()
    {
        if (NetworkApe.All == null) return;
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe candidate = NetworkApe.All[i];
            if (candidate == null || candidate.Object == null || !candidate.Object.IsValid) continue;
            if (!candidate.Object.HasInputAuthority || candidate.ape == null) continue;

            target = candidate;
            sourceVisual = candidate.ape.transform;
            nextSpawnTime = Time.time + Random.Range(SpawnDelayMin, SpawnDelayMax);
            return;
        }
    }

    private void SpawnMimic()
    {
        if (sourceVisual == null) return;

        GameObject copy = Instantiate(sourceVisual.gameObject);
        copy.name = "MIMIC - Player Copy";
        mimicVisual = copy.transform;

        // The mimic is a visual-only local apparition. It must not run copied
        // networking, player input, audio, collision or gameplay behaviours.
        foreach (MonoBehaviour behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (Rigidbody body in copy.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        mimicVisual.localScale = sourceVisual.lossyScale;
        mimicVisual.position = sourceVisual.position - sourceVisual.forward * SpawnBehindDistance;
        mimicVisual.rotation = sourceVisual.rotation;
        CopyChildren(sourceVisual, mimicVisual);
        hasSpawned = true;
        Debug.Log("[Gilla Mimic] A copy of the local player's avatar has appeared behind them.");
    }

    private static void CopyChildren(Transform source, Transform destination)
    {
        int count = Mathf.Min(source.childCount, destination.childCount);
        for (int i = 0; i < count; i++)
        {
            Transform sourceChild = source.GetChild(i);
            Transform destinationChild = destination.GetChild(i);
            destinationChild.localPosition = sourceChild.localPosition;
            destinationChild.localRotation = sourceChild.localRotation;
            destinationChild.localScale = sourceChild.localScale;
            CopyChildren(sourceChild, destinationChild);
        }
    }

    private void DestroyMimic()
    {
        if (mimicVisual != null) Destroy(mimicVisual.gameObject);
        mimicVisual = null;
        hasSpawned = false;
        nextSpawnTime = Time.time + RespawnDelay;
    }
}
