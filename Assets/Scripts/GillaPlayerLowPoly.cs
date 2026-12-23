using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gives existing player avatars a faceted low-poly lighting style without replacing
/// their meshes, rig, skinning, or network movement.
/// </summary>
public sealed class GillaPlayerLowPoly : MonoBehaviour
{
    private static Shader flatShader;
    private readonly List<Material> generatedMaterials = new List<Material>();
    private readonly Dictionary<Material, Material> materialCache = new Dictionary<Material, Material>();
    private Transform avatarRoot;
    private bool applied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartRuntime()
    {
        if (FindObjectOfType<GillaPlayerLowPolyManager>() != null) return;
        GameObject host = new GameObject("Gilla_Player_LowPoly_Manager");
        DontDestroyOnLoad(host);
        host.AddComponent<GillaPlayerLowPolyManager>();
    }

    public void Apply(GameObject avatar)
    {
        if (avatar == null || applied) return;
        avatarRoot = avatar.transform;
        flatShader = flatShader != null ? flatShader : Resources.Load<Shader>("Gilla_PlayerFlatShaded");
        if (flatShader == null)
        {
            Debug.LogWarning("[Gilla PSX] Flat-shading shader not found; player materials were left unchanged.");
            return;
        }

        Renderer[] renderers = avatar.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null) continue;
            Material[] originals = renderer.sharedMaterials;
            Material[] replacements = new Material[originals.Length];
            bool changed = false;

            for (int i = 0; i < originals.Length; i++)
            {
                Material original = originals[i];
                if (original == null) continue;
                if (!materialCache.TryGetValue(original, out Material replacement))
                {
                    replacement = MakeFlatMaterial(original);
                    materialCache.Add(original, replacement);
                    generatedMaterials.Add(replacement);
                }
                replacements[i] = replacement;
                changed = true;
            }

            if (changed) renderer.sharedMaterials = replacements;
        }
        applied = true;
    }

    private Material MakeFlatMaterial(Material source)
    {
        Material result = new Material(flatShader);
        result.name = source.name + " (PS1 Faceted)";
        Texture texture = GetTexture(source, "_BaseMap", "_MainTex", "_BaseColorMap");
        if (texture != null)
        {
            result.SetTexture("_BaseMap", texture);
            result.SetTexture("_MainTex", null);
        }

        Color tint = GetColor(source, "_BaseColor", "_Color", "_BaseColour");
        result.SetColor("_BaseColor", tint);
        if (source.HasProperty("_BaseMap"))
        {
            result.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
            result.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
        }
        else if (source.HasProperty("_MainTex"))
        {
            result.SetTextureScale("_BaseMap", source.GetTextureScale("_MainTex"));
            result.SetTextureOffset("_BaseMap", source.GetTextureOffset("_MainTex"));
        }
        result.SetColor("_Color", Color.white);

        if (source.HasProperty("_Cutoff"))
            result.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
        return result;
    }

    private static Texture GetTexture(Material source, params string[] properties)
    {
        foreach (string property in properties)
            if (source.HasProperty(property))
            {
                Texture value = source.GetTexture(property);
                if (value != null) return value;
            }
        return null;
    }

    private static Color GetColor(Material source, params string[] properties)
    {
        foreach (string property in properties)
            if (source.HasProperty(property)) return source.GetColor(property);
        return Color.white;
    }

    private void OnDestroy()
    {
        foreach (Material material in generatedMaterials)
            if (material != null) Destroy(material);
    }
}

public sealed class GillaPlayerLowPolyManager : MonoBehaviour
{
    private readonly Dictionary<NetworkApe, GillaPlayerLowPoly> applied =
        new Dictionary<NetworkApe, GillaPlayerLowPoly>();

    private void Update()
    {
        if (NetworkApe.All == null) return;

        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe player = NetworkApe.All[i];
            if (player == null || player.ape == null) continue;

            if (!applied.TryGetValue(player, out GillaPlayerLowPoly style) || style == null)
            {
                style = player.gameObject.GetComponent<GillaPlayerLowPoly>();
                if (style == null) style = player.gameObject.AddComponent<GillaPlayerLowPoly>();
                applied[player] = style;
                style.Apply(player.ape);
            }
        }

        List<NetworkApe> removed = null;
        foreach (KeyValuePair<NetworkApe, GillaPlayerLowPoly> pair in applied)
        {
            if (pair.Key == null || !NetworkApe.All.Contains(pair.Key))
            {
                if (removed == null) removed = new List<NetworkApe>();
                removed.Add(pair.Key);
            }
        }
        if (removed != null)
            foreach (NetworkApe player in removed) applied.Remove(player);
    }
}
