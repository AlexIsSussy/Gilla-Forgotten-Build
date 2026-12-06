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
            collected = IsCollected(evidenceId);
            if (collected) gameObject.SetActive(false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (collected || !other.CompareTag("Player")) return;
            collected = true;
            RegisterNetworkCollected(evidenceId);
            onCollected?.Invoke();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Records evidence received from another peer. Existing IDs are ignored, so duplicate
        /// network messages do not fire collection events more than once on this client.
        /// </summary>
        public static void RegisterNetworkCollected(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            id = id.Trim();

            string key = KeyPrefix + id;
            if (PlayerPrefs.GetInt(key, 0) == 1) return;

            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
            EvidenceCollected?.Invoke(id);
        }

        public static bool IsCollected(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            return PlayerPrefs.GetInt(KeyPrefix + id.Trim(), 0) == 1;
        }
    }
}
