using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Builds a separate, local-only horror copy of a live Gilla avatar.
/// It never changes the source player's avatar or adds anything to Fusion.
/// Attach beside ForgottenBuild.ObserverAI on the Observer root.
/// </summary>
[DisallowMultipleComponent]
public sealed class ObserverAvatarAppearance : MonoBehaviour
{
    [Header("Appearance")]
    [SerializeField] private float armLengthMultiplier = 2.25f;
    [SerializeField] private Color bodyColor = Color.black;
    [SerializeField] private Transform targetOverride;

    private GameObject visual;
    private bool built;
    private readonly List<Material> ownedMaterials = new List<Material>();

    private void Start()
    {
        TryBuild();
    }

    private void Update()
    {
        if (!built) TryBuild();

        ForgottenBuild.ObserverAI ai = GetComponent<ForgottenBuild.ObserverAI>();
        if (ai != null && targetOverride != null)
            ai.SetTarget(targetOverride);
        else if (ai != null)
        {
            NetworkApe player = FindNearestPlayer();
            if (player != null && player.head != null)
                ai.SetTarget(player.head);
        }
    }

    private void TryBuild()
    {
        if (built) return;

        NetworkApe source = FindNearestPlayer();
        if (source == null || source.ape == null) return;

        visual = Instantiate(source.ape, transform);
        visual.name = "Observer_Black_Gilla_Avatar";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        // This is a visual-only copy. Strip scripts and physics so it cannot
        // control a player, run networking, collide with players, or use voice.
        foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true))
            body.isKinematic = true;

        ApplyBlackMaterial();
        StretchArms();
        built = true;

        // ObserverAI ran Awake before this runtime clone existed, so explicitly
        // apply its initial hidden state. Later appear/disappear calls manage it.
        ForgottenBuild.NetworkedObserverMotion networkMotion = GetComponent<ForgottenBuild.NetworkedObserverMotion>();
        if (networkMotion != null) networkMotion.RefreshRendererCache();

        ForgottenBuild.ObserverAI ai = GetComponent<ForgottenBuild.ObserverAI>();
        if (ai != null) ai.RefreshAppearanceVisibility(false);
    }

    private NetworkApe FindNearestPlayer()
    {
        List<NetworkApe> players = NetworkApe.All;
        NetworkApe best = null;
        float bestDistance = float.PositiveInfinity;

        for (int i = 0; i < players.Count; i++)
        {
            NetworkApe candidate = players[i];
            if (candidate == null || candidate.ape == null || candidate.head == null) continue;
            float distance = (candidate.head.position - transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }
        return best;
    }

    private void ApplyBlackMaterial()
    {
        Shader fallback = Shader.Find("Universal Render Pipeline/Lit");
        if (fallback == null) fallback = Shader.Find("Standard");

        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.materials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null && fallback != null)
                    material = new Material(fallback);
                if (material == null) continue;

                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", bodyColor);
                if (material.HasProperty("_Color")) material.SetColor("_Color", bodyColor);
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.02f);
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.02f);
                material.name = "Observer_Matte_Black";
                materials[i] = material;
                ownedMaterials.Add(material);
            }
            renderer.materials = materials;
        }
    }

    private void StretchArms()
    {
        ApeAvatarDriver rig = visual.GetComponentInChildren<ApeAvatarDriver>(true);
        if (rig == null) return;

        // Parent scaling also scales child segments, so split the total stretch evenly.
        float segmentMultiplier = Mathf.Sqrt(armLengthMultiplier);
        StretchBone(rig.upperArmL, rig.forearmL, segmentMultiplier);
        StretchBone(rig.forearmL, rig.handL, segmentMultiplier);
        StretchBone(rig.upperArmR, rig.forearmR, segmentMultiplier);
        StretchBone(rig.forearmR, rig.handR, segmentMultiplier);
    }

    private static void StretchBone(Transform bone, Transform child, float multiplier)
    {
        if (bone == null || child == null || multiplier <= 1f) return;
        Vector3 direction = child.localPosition;
        if (direction.sqrMagnitude < 0.0001f) return;

        Vector3 scale = bone.localScale;
        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y) &&
            Mathf.Abs(direction.x) >= Mathf.Abs(direction.z)) scale.x *= multiplier;
        else if (Mathf.Abs(direction.y) >= Mathf.Abs(direction.z)) scale.y *= multiplier;
        else scale.z *= multiplier;
        bone.localScale = scale;
    }

    private void OnDestroy()
    {
        if (visual != null) Destroy(visual);
        for (int i = 0; i < ownedMaterials.Count; i++)
            if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
        ownedMaterials.Clear();
    }
}
