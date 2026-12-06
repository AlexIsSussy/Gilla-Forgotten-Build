using System;
using UnityEngine;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>Tracks the local ARG chapter and exposes safe UnityEvent hooks for scene wiring.</summary>
    public sealed class ARGDirector : MonoBehaviour
    {
        public static ARGDirector Instance { get; private set; }

        [SerializeField, Range(0, 5)] private int startingChapter = 0;
        [SerializeField] private UnityEvent<int> onChapterChanged = new UnityEvent<int>();
        [SerializeField] private UnityEvent<string> onMessage = new UnityEvent<string>();

        private const string ChapterKey = "ForgottenBuild.Chapter";
        public int CurrentChapter { get; private set; }
        public event Action<int> ChapterChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            CurrentChapter = Mathf.Clamp(PlayerPrefs.GetInt(ChapterKey, startingChapter), 0, 5);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void AdvanceChapter()
        {
            SetChapter(CurrentChapter + 1);
        }

        public void SetChapter(int chapter)
        {
            int next = Mathf.Clamp(chapter, 0, 5);
            if (next == CurrentChapter) return;
            CurrentChapter = next;
            PlayerPrefs.SetInt(ChapterKey, CurrentChapter);
            PlayerPrefs.Save();
            onChapterChanged.Invoke(CurrentChapter);
            ChapterChanged?.Invoke(CurrentChapter);
            onMessage.Invoke(GetChapterMessage(CurrentChapter));
        }

        public void ResetProgress()
        {
            PlayerPrefs.DeleteKey(ChapterKey);
            SetChapter(0);
        }

        private static string GetChapterMessage(int chapter)
        {
            switch (chapter)
            {
                case 1: return "INTERFERENCE DETECTED";
                case 2: return "SOMETHING IS WATCHING";
                case 3: return "RECORDS FOUND DELETED";
                case 4: return "THE EXPERIMENT IS ACTIVE";
                case 5: return "TERMINATION PROTOCOL";
                default: return "SIGNAL RESTORED";
            }
        }
    }
}
