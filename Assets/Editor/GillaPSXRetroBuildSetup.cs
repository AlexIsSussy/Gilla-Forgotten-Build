#if UNITY_EDITOR
using Gilla.Rendering;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Gilla.Editor
{
    /// <summary>
    /// Installs the PSX retro renderer feature into both game renderer assets
    /// before a build, without changing individual scene or player materials.
    /// </summary>
    public sealed class GillaPSXRetroBuildSetup : IPreprocessBuildWithReport
    {
        private const string FeaturePath = "Assets/MonoBehaviour/Gilla_PSXRetroFeature.asset";
        private const string MobileRendererPath = "Assets/MonoBehaviour/Mobile_Renderer.asset";
        private const string PcRendererPath = "Assets/MonoBehaviour/PC_Renderer.asset";

        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            Install();
        }

        [MenuItem("Gilla/Visuals/Install PSX Retro Effect")]
        public static void InstallFromMenu()
        {
            Install();
            Debug.Log("Gilla PSX Retro effect installed. Save assets and build to preview it.");
        }

        private static void Install()
        {
            var feature = AssetDatabase.LoadAssetAtPath<GillaPSXRetroRendererFeature>(FeaturePath);
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<GillaPSXRetroRendererFeature>();
                feature.name = "Gilla PSX Retro Feature";
                AssetDatabase.CreateAsset(feature, FeaturePath);
            }

            InstallOnRenderer(MobileRendererPath, feature);
            InstallOnRenderer(PcRendererPath, feature);
            EditorUtility.SetDirty(feature);
            AssetDatabase.SaveAssets();
        }

        private static void InstallOnRenderer(string path, GillaPSXRetroRendererFeature feature)
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (renderer == null)
            {
                Debug.LogWarning("Gilla PSX Retro: renderer asset not found at " + path);
                return;
            }

            if (!renderer.rendererFeatures.Contains(feature))
            {
                renderer.rendererFeatures.Add(feature);
                EditorUtility.SetDirty(renderer);
            }
        }
    }
}
#endif
