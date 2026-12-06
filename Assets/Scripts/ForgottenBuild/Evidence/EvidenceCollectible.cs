using System;
using UnityEngine;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>Collectible story evidence. Add a trigger collider and assign a unique evidence ID.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class EvidenceCollectible : MonoBehaviour
    {
        [SerializeField] private string evidenceId = "tape_001";
        [SerializeField] private UnityEvent onCollected;

        private bool collected;
        private const string KeyPrefix = "ForgottenBuild.Evidence.";
        public static event Action<string> EvidenceCollected;

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            collected = PlayerPrefs.GetInt(KeyPrefix + evidenceId, 0) == 1;
            if (collected) gameObject.SetActive(false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (collected || !other.CompareTag("Player")) return;
            collected = true;
            PlayerPrefs.SetInt(KeyPrefix + evidenceId, 1);
            PlayerPrefs.Save();
            EvidenceCollected?.Invoke(evidenceId);
            onCollected?.Invoke();
            gameObject.SetActive(false);
        }

        public static bool IsCollected(string id)
        {
            return PlayerPrefs.GetInt(KeyPrefix + id, 0) == 1;
        }
    }
}
