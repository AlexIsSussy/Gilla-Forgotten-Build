#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Gilla.Editor
{
    /// <summary>
    /// Safety switch: the experimental PSX renderer pass is temporarily disabled
    /// because it produced a black camera output on the Quest build.
    /// </summary>
    public sealed class GillaPSXRetroBuildSetup : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            Debug.LogWarning("Gilla PSX Retro is temporarily disabled for Quest safety. The normal renderer will be used.");
        }

        [MenuItem("Gilla/Visuals/PSX Retro Status")]
        public static void ShowStatus()
        {
            Debug.LogWarning("Gilla PSX Retro is disabled pending a Quest camera-output fix.");
        }
    }
}
#endif
