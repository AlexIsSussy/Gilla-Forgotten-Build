using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace ForgottenBuild
{
    /// <summary>
    /// Spawns the optional Lurker only inside Gilla's existing base/lobby bounds.
    /// Spawn candidates must be on the walkable NavMesh and hidden from every player.
    /// The existing MonsterDirector and its monster spawns are left untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NetworkedLurkerDirector : MonoBehaviour
    {
        [Header("Network prefab")]
        [SerializeField] private NetworkObject lurkerPrefab;
        [SerializeField] private bool enabledInRooms = true;

        [Header("Lobby-only spawn behaviour")]
        [SerializeField, Min(1f)] private float minimumSpawnDelay = 55f;
        [SerializeField, Min(2f)] private float maximumSpawnDelay = 95f;
        [SerializeField, Min(2f)] private float minimumDistance = 6f;
        [SerializeField, Min(3f)] private float maximumDistance = 14f;
        [SerializeField, Min(1)] private int maximumAlive = 1;
        [SerializeField, Min(1)] private int candidateAttempts = 48;
        [SerializeField, Min(0.1f)] private float navMeshSampleRadius = 2f;
        [SerializeField] private LayerMask obstructionMask = ~0;

        private float nextSpawnAt;

        private void OnEnable()
        {
            ScheduleNextSpawn();
        }

        private void Update()
        {
            if (!enabledInRooms || lurkerPrefab == null || NetworkBootstrap.Instance == null)
                return;

            NetworkRunner runner = NetworkBootstrap.Instance.Runner;
            if (runner == null || !runner.IsRunning || !runner.IsSharedModeMasterClient)
                return;

            if (Time.time < nextSpawnAt || CountLiveLurkers() >= maximumAlive)
                return;

            if (!TryChooseSpawn(out Vector3 position, out Quaternion rotation))
            {
                // Retry later; never fall back to an unbounded/outdoor/water spawn.
                nextSpawnAt = Time.time + 10f;
                return;
            }

            NetworkObject spawned = runner.Spawn(lurkerPrefab, position, rotation);
            if (spawned != null)
                ScheduleNextSpawn();
            else
                nextSpawnAt = Time.time + 8f;
        }

        private int CountLiveLurkers()
        {
            NetworkedLurker[] all = FindObjectsByType<NetworkedLurker>(FindObjectsSortMode.None);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].Object != null && all[i].Object.IsValid)
                    count++;
            return count;
        }

        private bool TryChooseSpawn(out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;

            // This is the same named base bounds used by Gilla's MonsterDirector
            // to keep its existing monsters inside the playable base area.
            if (!GillaPlaces.AreaNamed("the base", out Bounds lobbyBounds))
                return false;

            NetworkApe[] players = FindObjectsByType<NetworkApe>(FindObjectsSortMode.None);
            if (players == null || players.Length == 0)
                return false;

            for (int attempt = 0; attempt < candidateAttempts; attempt++)
            {
                NetworkApe player = players[Random.Range(0, players.Length)];
                if (player == null || player.head == null)
                    continue;

                Vector3 head = player.head.position;
                Vector2 direction = Random.insideUnitCircle;
                if (direction.sqrMagnitude < 0.001f)
                    continue;
                direction.Normalize();

                float distance = Random.Range(minimumDistance, maximumDistance);
                Vector3 wanted = new Vector3(
                    head.x + direction.x * distance,
                    head.y,
                    head.z + direction.y * distance);

                // Reject anything outside the base before and after NavMesh projection.
                if (!lobbyBounds.Contains(wanted))
                    continue;

                if (!NavMesh.SamplePosition(wanted, out NavMeshHit navHit, navMeshSampleRadius, NavMesh.AllAreas))
                    continue;

                Vector3 candidate = navHit.position;
                if (!lobbyBounds.Contains(candidate))
                    continue;

                if (Vector3.Distance(head, candidate) < minimumDistance * 0.8f)
                    continue;

                // The Lurker must be genuinely around a corner/behind cover,
                // not simply placed in open sight or in the water.
                if (!HiddenFromEveryPlayer(candidate, players))
                    continue;

                position = candidate;
                Vector3 face = head - candidate;
                face.y = 0f;
                if (face.sqrMagnitude > 0.001f)
                    rotation = Quaternion.LookRotation(face);
                return true;
            }

            return false;
        }

        private bool HiddenFromEveryPlayer(Vector3 candidate, NetworkApe[] players)
        {
            Vector3 lurkerChest = candidate + Vector3.up * 1.1f;
            for (int i = 0; i < players.Length; i++)
            {
                NetworkApe player = players[i];
                if (player == null || player.head == null)
                    continue;

                Vector3 origin = player.head.position;
                Vector3 delta = lurkerChest - origin;
                float distance = delta.magnitude;
                if (distance <= 0.1f)
                    return false;

                RaycastHit[] hits = Physics.RaycastAll(
                    origin, delta / distance, distance, obstructionMask,
                    QueryTriggerInteraction.Ignore);

                bool covered = false;
                for (int h = 0; h < hits.Length; h++)
                {
                    Collider hitCollider = hits[h].collider;
                    if (hitCollider == null)
                        continue;

                    // Ignore the observing player's own colliders.
                    if (hitCollider.transform == player.transform ||
                        hitCollider.transform.IsChildOf(player.transform))
                        continue;

                    if (hits[h].distance < distance - 0.25f)
                    {
                        covered = true;
                        break;
                    }
                }

                if (!covered)
                    return false;
            }

            return true;
        }

        private void ScheduleNextSpawn()
        {
            nextSpawnAt = Time.time + Random.Range(
                minimumSpawnDelay,
                Mathf.Max(minimumSpawnDelay + 1f, maximumSpawnDelay));
        }
    }
}
