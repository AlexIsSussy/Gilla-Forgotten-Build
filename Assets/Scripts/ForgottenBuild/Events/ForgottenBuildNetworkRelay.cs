using System.Collections.Generic;
using UnityEngine;

namespace ForgottenBuild
{
    /// <summary>
    /// Relays discovered evidence through the local Gilla NetworkApe. Add this component
    /// to a scene object and list all evidence IDs that should be replayed after joining.
    /// </summary>
    public sealed class ForgottenBuildNetworkRelay : MonoBehaviour
    {
        [SerializeField] private string[] evidenceIdsToSync;

        private readonly HashSet<string> pendingEvidence = new HashSet<string>();
        private readonly HashSet<string> sentThisSession = new HashSet<string>();
        private global::NetworkApe currentLocalApe;

        private static bool applyingNetworkEvidence;

        private void OnEnable()
        {
            EvidenceCollectible.EvidenceCollected += HandleEvidenceCollected;
        }

        private void OnDisable()
        {
            EvidenceCollectible.EvidenceCollected -= HandleEvidenceCollected;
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
            }

            // Re-send saved discoveries when a player joins or reconnects.
            if (evidenceIdsToSync != null)
            {
                foreach (string id in evidenceIdsToSync)
                {
                    if (EvidenceCollectible.IsCollected(id))
                        pendingEvidence.Add(id.Trim());
                }
            }

            foreach (string id in pendingEvidence)
            {
                if (sentThisSession.Add(id))
                    localApe.RPC_ForgottenBuildEvidence(id);
            }
        }

        /// <summary>Called by the Fusion RPC. Suppresses re-broadcast on the receiving peer.</summary>
        public static void ApplyNetworkEvidence(string id)
        {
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
