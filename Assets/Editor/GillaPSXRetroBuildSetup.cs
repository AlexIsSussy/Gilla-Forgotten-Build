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
    /// Installs the PSX renderer effect only into the Android/Quest renderer.
    /// The shader is checked at runtime; unsupported devices skip the effect.
    /// </summary>
    public sealed class GillaPSXRetroBuildSetup : IPreprocessBuildWithReport
    {
        private const string FeaturePath = "Assets/MonoBehaviour/Gilla_PSXRetroFeature.asset";
        private const string MobileRendererPath = "Assets/MonoBehaviour/Mobile_Renderer.asset";

        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android)
                InstallQuestFeature();
        }

        [MenuItem("Gilla/Visuals/Install PSX Retro Effect (Quest)")]
        public static void InstallFromMenu()
        {
            InstallQuestFeature();
            Debug.Log("Gilla PSX Retro feature added to the Android/Mobile renderer. Build and test on Quest.");
        }

        private static void InstallQuestFeature()
        {
            var feature = AssetDatabase.LoadAssetAtPath<GillaPSXRetroRendererFeature>(FeaturePath);
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<GillaPSXRetroRendererFeature>();
                feature.name = "Gilla PSX Retro Feature";
                AssetDatabase.CreateAsset(feature, FeaturePath);
            }

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MobileRendererPath);
            if (renderer == null)
            {
                Debug.LogError("Gilla PSX Retro: Android renderer asset not found. Existing rendering was left unchanged.");
                return;
            }

            if (!renderer.rendererFeatures.Contains(feature))
            {
                renderer.rendererFeatures.Add(feature);
                EditorUtility.SetDirty(renderer);
            }

            EditorUtility.SetDirty(feature);
            AssetDatabase.SaveAssets();
        }
    }
}
#endif