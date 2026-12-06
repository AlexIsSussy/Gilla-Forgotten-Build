using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>Runs lightweight, local ambience events. No network or original-game hooks required.</summary>
    public sealed class ParanormalEventManager : MonoBehaviour
    {
        [Header("Timing")]
        [SerializeField] private float minimumDelay = 35f;
        [SerializeField] private float maximumDelay = 85f;
        [SerializeField] private bool startOnEnable = true;

        [Header("Optional scene references")]
        [SerializeField] private Light[] lightsToFlicker;
        [SerializeField] private AudioSource oneShotAudio;
        [SerializeField] private AudioClip[] anomalyClips;
        [SerializeField] private UnityEvent onAnomaly;

        private Coroutine loop;

        private void OnEnable()
        {
            if (startOnEnable) loop = StartCoroutine(EventLoop());
        }

        private void OnDisable()
        {
            if (loop != null) StopCoroutine(loop);
            loop = null;
        }

        private IEnumerator EventLoop()
        {
            while (enabled)
            {
                float delay = Random.Range(Mathf.Max(5f, minimumDelay), Mathf.Max(minimumDelay + 1f, maximumDelay));
                yield return new WaitForSeconds(delay);
                TriggerRandomEvent();
            }
        }

        public void TriggerRandomEvent()
        {
            int choice = Random.Range(0, 3);
            if (choice == 0) StartCoroutine(FlickerLights());
            else if (choice == 1) PlayAnomalyAudio();
            else onAnomaly?.Invoke();
        }

        private IEnumerator FlickerLights()
        {
            if (lightsToFlicker == null || lightsToFlicker.Length == 0) { onAnomaly?.Invoke(); yield break; }
            bool[] previous = new bool[lightsToFlicker.Length];
            for (int i = 0; i < lightsToFlicker.Length; i++)
            {
                if (lightsToFlicker[i] == null) continue;
                previous[i] = lightsToFlicker[i].enabled;
                lightsToFlicker[i].enabled = false;
            }
            yield return new WaitForSeconds(Random.Range(0.15f, 0.8f));
            for (int i = 0; i < lightsToFlicker.Length; i++)
                if (lightsToFlicker[i] != null) lightsToFlicker[i].enabled = previous[i];
            onAnomaly?.Invoke();
        }

        private void PlayAnomalyAudio()
        {
            if (oneShotAudio != null && anomalyClips != null && anomalyClips.Length > 0)
                oneShotAudio.PlayOneShot(anomalyClips[Random.Range(0, anomalyClips.Length)]);
            onAnomaly?.Invoke();
        }
    }
}
