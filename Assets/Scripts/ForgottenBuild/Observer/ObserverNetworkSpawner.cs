using Fusion;
using UnityEngine;

namespace ForgottenBuild
{
    /// <summary>
    /// Spawns one networked Observer per Shared Mode room.
    /// Add this component to the existing NetworkBootstrap scene object and
    /// assign a Fusion-registered Observer NetworkObject prefab.
    /// It reuses the existing runner and never replaces the player prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObserverNetworkSpawner : MonoBehaviour
    {
        [SerializeField] private NetworkObject observerPrefab;
        [SerializeField] private bool spawnAutomatically = true;
        [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0f, -16f);

        private NetworkRunner spawnedInRunner;
        private bool attemptedThisRoom;

        private void Update()
        {
            if (!spawnAutomatically || observerPrefab == null)
                return;

            NetworkBootstrap bootstrap = NetworkBootstrap.Instance;
            NetworkRunner runner = bootstrap != null ? bootstrap.Runner : null;

            if (runner == null || !runner.IsRunning)
            {
                spawnedInRunner = null;
                attemptedThisRoom = false;
                return;
            }

            if (runner != spawnedInRunner)
            {
                spawnedInRunner = runner;
                attemptedThisRoom = false;
            }

            if (attemptedThisRoom || !runner.IsSharedModeMasterClient)
                return;

            // Wait until Shared Mode has a valid local player/avatar session.
            if (runner.LocalPlayer == PlayerRef.None)
                return;

            attemptedThisRoom = true;
            Vector3 position = transform.position + spawnOffset;
            NetworkObject spawned = runner.Spawn(observerPrefab, position, Quaternion.identity);

            if (spawned == null)
            {
                Debug.LogWarning("[Observer] Fusion did not spawn the Observer prefab.");
                attemptedThisRoom = false;
                return;
            }

            Debug.Log("[Observer] Networked Observer spawned for this room.");
        }

        public void ResetSpawnAttempt()
        {
            // Useful for an intentional room re-entry or a manually managed encounter.
            attemptedThisRoom = false;
        }
    }
}
