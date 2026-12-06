using System;
using UnityEngine;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>
    /// Connects collected evidence to chapter progression. Configure one non-empty evidence
    /// requirement list for each chapter that should unlock automatically.
    /// </summary>
    public sealed class InvestigationProgression : MonoBehaviour
    {
        [Serializable]
        private class ChapterRequirement
        {
            [Range(1, 5)] public int chapterToUnlock = 1;
            public string[] requiredEvidenceIds;
        }

        [Header("Progression rules")]
        [SerializeField] private ARGDirector director;
        [SerializeField] private ChapterRequirement[] requirements;
        [SerializeField] private bool unlockSequentially = true;

        [Header("Optional feedback")]
        [SerializeField] private UnityEvent<int> onChapterRequirementCompleted;

        private ARGDirector boundDirector;
        private bool evaluating;

        private void OnEnable()
        {
            EvidenceCollectible.EvidenceCollected += HandleEvidenceCollected;
            BindDirector();
        }

        private void Start()
        {
            // Retry after Awake on all scene objects has run. This avoids missing the
            // director when this component's OnEnable executes first.
            BindDirector();
            EvaluateProgress();
        }

        private void OnDisable()
        {
            EvidenceCollectible.EvidenceCollected -= HandleEvidenceCollected;
            BindDirector(null);
        }

        private void BindDirector(ARGDirector preferred = null)
        {
            ARGDirector resolved = preferred != null
                ? preferred
                : (director != null ? director : ARGDirector.Instance);

            if (boundDirector == resolved) return;

            if (boundDirector != null)
                boundDirector.ChapterChanged -= HandleChapterChanged;

            boundDirector = resolved;
            director = resolved;

            if (boundDirector != null)
                boundDirector.ChapterChanged += HandleChapterChanged;
        }

        private void HandleEvidenceCollected(string evidenceId) { EvaluateProgress(); }
        private void HandleChapterChanged(int chapter) { EvaluateProgress(); }

        public void RefreshProgress() { BindDirector(); EvaluateProgress(); }

        private void EvaluateProgress()
        {
            if (evaluating || director == null || requirements == null) return;
            evaluating = true;

            try
            {
                bool changed;
                do
                {
                    changed = false;
                    int current = director.CurrentChapter;

                    foreach (ChapterRequirement requirement in requirements)
                    {
                        if (requirement == null || requirement.chapterToUnlock < 1 || requirement.chapterToUnlock > 5)
                            continue;
                        if (unlockSequentially && requirement.chapterToUnlock != current + 1)
                            continue;
                        if (!unlockSequentially && requirement.chapterToUnlock <= current)
                            continue;
                        if (!HasAllEvidence(requirement.requiredEvidenceIds))
                            continue;

                        int unlockedChapter = requirement.chapterToUnlock;
                        director.SetChapter(unlockedChapter);
                        onChapterRequirementCompleted?.Invoke(unlockedChapter);
                        changed = true;
                        break;
                    }
                }
                while (changed && director.CurrentChapter < 5);
            }
            finally
            {
                evaluating = false;
            }
        }

        private static bool HasAllEvidence(string[] ids)
        {
            if (ids == null || ids.Length == 0) return false;
            foreach (string id in ids)
            {
                if (string.IsNullOrWhiteSpace(id) || !EvidenceCollectible.IsCollected(id.Trim()))
                    return false;
            }
            return true;
        }
    }
}
