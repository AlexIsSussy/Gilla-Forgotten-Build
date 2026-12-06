using UnityEngine;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>
    /// Applies optional, reversible-looking visual atmosphere changes by ARG chapter.
    /// Assign only decorative objects/lights; this does not alter player controls or game files.
    /// </summary>
    public sealed class CorruptionController : MonoBehaviour
    {
        [System.Serializable]
        private class ChapterStage
        {
            [Range(0, 5)] public int chapter;
            [Tooltip("Objects enabled at this chapter. Objects not listed are left unchanged.")]
            public GameObject[] objectsToEnable;
            [Tooltip("Objects disabled at this chapter. Objects not listed are left unchanged.")]
            public GameObject[] objectsToDisable;
            [Range(0.1f, 2f)] public float lightIntensityMultiplier = 1f;
            [Range(0f, 1f)] public float ambientAudioVolume = 1f;
            public UnityEvent onStageEntered;
        }

        [Header("Progression")]
        [SerializeField] private ChapterStage[] stages;
        [SerializeField] private bool applyCurrentChapterOnStart = true;

        [Header("Optional atmosphere references")]
        [SerializeField] private Light[] affectedLights;
        [SerializeField] private AudioSource ambientAudio;

        private int lastAppliedChapter = -1;
        private float[] originalLightIntensities;
        private float originalAudioVolume = 1f;

        private void Awake()
        {
            if (affectedLights != null)
            {
                originalLightIntensities = new float[affectedLights.Length];
                for (int i = 0; i < affectedLights.Length; i++)
                    originalLightIntensities[i] = affectedLights[i] != null ? affectedLights[i].intensity : 0f;
            }
            if (ambientAudio != null) originalAudioVolume = ambientAudio.volume;
        }

        private void Start()
        {
            if (ARGDirector.Instance != null)
                ARGDirector.Instance.ChapterChanged += HandleChapterChanged;

            if (applyCurrentChapterOnStart && ARGDirector.Instance != null)
                ApplyChapter(ARGDirector.Instance.CurrentChapter);
        }

        private void OnDestroy()
        {
            if (ARGDirector.Instance != null)
                ARGDirector.Instance.ChapterChanged -= HandleChapterChanged;
        }

        private void HandleChapterChanged(int chapter) { ApplyChapter(chapter); }

        public void ApplyChapter(int chapter)
        {
            if (lastAppliedChapter == chapter || stages == null) return;
            ChapterStage selected = null;
            foreach (ChapterStage stage in stages)
                if (stage != null && stage.chapter <= chapter && (selected == null || stage.chapter > selected.chapter))
                    selected = stage;

            if (selected == null) return;

            if (selected.objectsToEnable != null)
                foreach (GameObject item in selected.objectsToEnable) if (item != null) item.SetActive(true);
            if (selected.objectsToDisable != null)
                foreach (GameObject item in selected.objectsToDisable) if (item != null) item.SetActive(false);

            float multiplier = selected.lightIntensityMultiplier;
            if (affectedLights != null && originalLightIntensities != null)
                for (int i = 0; i < affectedLights.Length; i++)
                    if (affectedLights[i] != null) affectedLights[i].intensity = originalLightIntensities[i] * multiplier;

            if (ambientAudio != null)
                ambientAudio.volume = originalAudioVolume * Mathf.Clamp01(selected.ambientAudioVolume);

            lastAppliedChapter = chapter;
            selected.onStageEntered?.Invoke();
        }
    }
}