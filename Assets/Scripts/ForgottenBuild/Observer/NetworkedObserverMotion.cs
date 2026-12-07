using UnityEngine;
using Fusion;

namespace ForgottenBuild
{
    /// <summary>
    /// Replicates the Observer's root motion and visibility in Fusion Shared Mode.
    /// Attach to the same prefab root as NetworkObject and ObserverAI.
    /// The Shared Mode state-authority client runs the AI; other clients only render
    /// the replicated pose. This component does not create or spawn the NetworkObject.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [DisallowMultipleComponent]
    public sealed class NetworkedObserverMotion : NetworkBehaviour
    {
        [Networked] private Vector3 ReplicatedPosition { get; set; }
        [Networked] private Quaternion ReplicatedRotation { get; set; }
        [Networked] private NetworkBool ReplicatedVisible { get; set; }

        private ObserverAI observerAI;
        private Renderer[] cachedRenderers;

        public override void Spawned()
        {
            observerAI = GetComponent<ObserverAI>();
            RefreshRendererCache();

            // Only the state-authority client may run the stalking simulation.
            // Every other client follows the replicated transform and visibility.
            if (observerAI != null)
                observerAI.enabled = Object.HasStateAuthority;

            if (Object.HasStateAuthority)
            {
                ReplicatedPosition = transform.position;
                ReplicatedRotation = transform.rotation;
                ReplicatedVisible = HasVisibleRenderer();
            }
            else
            {
                ApplyReplicatedState();
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority)
                return;

            ReplicatedPosition = transform.position;
            ReplicatedRotation = transform.rotation;
            ReplicatedVisible = HasVisibleRenderer();
        }

        public override void Render()
        {
            // Leave the authority's local presentation under ObserverAI control.
            if (!Object.HasStateAuthority)
                ApplyReplicatedState();
        }

        /// <summary>Call after a runtime avatar visual is added beneath this object.</summary>
        public void RefreshRendererCache()
        {
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
        }

        private bool HasVisibleRenderer()
        {
            if (cachedRenderers == null)
                RefreshRendererCache();

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null && cachedRenderers[i].enabled)
                    return true;
            }

            return false;
        }

        private void ApplyReplicatedState()
        {
            transform.SetPositionAndRotation(ReplicatedPosition, ReplicatedRotation);
            ApplyVisibility(ReplicatedVisible);
        }

        private void ApplyVisibility(bool visible)
        {
            if (cachedRenderers == null)
                RefreshRendererCache();

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null)
                    cachedRenderers[i].enabled = visible;
            }
        }
    }
}
