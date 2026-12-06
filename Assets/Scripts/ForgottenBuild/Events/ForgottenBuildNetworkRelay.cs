using System.Collections.Generic;
using UnityEngine;

namespace ForgottenBuild
{
    /// <summary>
    /// Relays discovered evidence through the local Gilla NetworkApe. Add this component
    /// to a scene object and list all evidence IDs that should be shared.
    /// </summary>
    public sealed class ForgottenBuildNetworkRelay : MonoBehaviour
    {
        [SerializeField] private string[] evidenceIdsToSync;
        [SerializeField, Min(5f)] private float resyncIntervalSeconds = 15f;

        private readonly HashSet<string> pendingEvidence = new HashSet<string>();
        private readonly HashSet<string> sentThisSession = new HashSet<string>();
        private global::NetworkApe currentLocalApe;
        private float nextResyncAt;

        private static bool applyingNetworkEvidence;
        private static readonly HashSet<string> allowedEvidenceIds = new HashSet<string>();

        private void OnEnable()
        {
            allowedEvidenceIds.Clear();
            if (evidenceIdsToSync != null)
            {
                foreach (string id in evidenceIdsToSync)
                {
                    if (!string.IsNullOrWhiteSpace(id))
                        allowedEvidenceIds.Add(id.Trim());
                }
            }
            EvidenceCollectible.EvidenceCollected += HandleEvidenceCollected;
        }

        private void OnDisable()
        {
            EvidenceCollectible.EvidenceCollected -= HandleEvidenceCollected;
            allowedEvidenceIds.Clear();
        }

        private void HandleEvidenceCollected(string id)
        {
            if (!applyingNetworkEvidence && !string.IsNullOrWhiteSpace(id))
                pendingEvidence.Add(id.Trim());
        }

        private void Update()
        {
            global::NetworkApe localApe = global::NetworkApe.Local;
            if (localApe == null || localApe.Object == null ||
                !localApe.Object.IsValid || localApe.Object.Runner == null ||
                !localApe.Object.Runner.IsRunning)
            {
                currentLocalApe = null;
                sentThisSession.Clear();
                return;
            }

            if (currentLocalApe != localApe)
            {
                currentLocalApe = localApe;
                sentThisSession.Clear();
                nextResyncAt = 0f;
            }

            // Send newly collected evidence as soon as the local player is online.
            foreach (string id in pendingEvidence)
            {
                if (sentThisSession.Add(id))
                    localApe.RPC_ForgottenBuildEvidence(id);
            }

            // RPCs are events, not stored Fusion state. Periodically replay locally saved
            // discoveries so peers who join later can catch up.
            if (Time.unscaledTime >= nextResyncAt)
            {
                if (evidenceIdsToSync != null)
                {
                    foreach (string id in evidenceIdsToSync)
                    {
                        if (EvidenceCollectible.IsCollected(id))
                            localApe.RPC_ForgottenBuildEvidence(id.Trim());
                    }
                }
                nextResyncAt = Time.unscaledTime + Mathf.Max(5f, resyncIntervalSeconds);
            }
        }

        /// <summary>Called by the Fusion RPC. Suppresses re-broadcast on the receiving peer.</summary>
        public static void ApplyNetworkEvidence(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || !allowedEvidenceIds.Contains(id.Trim()))
                return;

            applyingNetworkEvidence = true;
            try
            {
                EvidenceCollectible.RegisterNetworkCollected(id);
            }
            finally
            {
                applyingNetworkEvidence = false;
            }
        }
    }
}
