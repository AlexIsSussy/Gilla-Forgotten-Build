using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>Plays optional local audio anomalies as the ARG chapter advances.</summary>
    public sealed class AudioAnomalyManager : MonoBehaviour
    {
        [System.Serializable]
        private class ChapterAudio
        {
            [Range(0, 5)] public int minimumChapter;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 0.65f;
        }

        [Header("Playback")]
        [SerializeField] private AudioSource source;
        [SerializeField] private ChapterAudio[] chapterAudio;
        [SerializeField] private float minimumInterval = 45f;
        [SerializeField] private float maximumInterval = 100f;
        [SerializeField] private bool startOnEnable = true;
        [SerializeField] private bool requireChapterProgression = true;

        [Header("Optional hooks")]
        [SerializeField] private UnityEvent onAnomalyPlayed;

        private Coroutine loop;

        private void Awake()
        {
            if (source == null) source = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            if (startOnEnable) loop = StartCoroutine(PlaybackLoop());
        }

        private void OnDisable()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null;
        }

        public void PlayRandomAnomaly()
        {
            if (source == null || chapterAudio == null || chapterAudio.Length == 0) return;

            int chapter = ARGDirector.Instance != null ? ARGDirector.Instance.CurrentChapter : 0;
            if (requireChapterProgression && ARGDirector.Instance == null) return;

            System.Collections.Generic.List<ChapterAudio> available = new System.Collections.Generic.List<ChapterAudio>();
            foreach (ChapterAudio entry in chapterAudio)
            {
                if (entry != null && entry.minimumChapter <= chapter && entry.clips != null && entry.clips.Length > 0)
                    available.Add(entry);
            }
            if (available.Count == 0) return;

            ChapterAudio selected = available[Random.Range(0, available.Count)];
            AudioClip clip = selected.clips[Random.Range(0, selected.clips.Length)];
            if (clip == null) return;

            source.PlayOneShot(clip, Mathf.Clamp01(selected.volume));
            onAnomalyPlayed?.Invoke();
        }

        private IEnumerator PlaybackLoop()
        {
            while (enabled)
            {
                float low = Mathf.Max(5f, minimumInterval);
                float high = Mathf.Max(low + 1f, maximumInterval);
                yield return new WaitForSeconds(Random.Range(low, high));
                PlayRandomAnomaly();
            }
        }
    }
}