using Fusion;
using UnityEngine;

namespace ForgottenBuild
{
    /// <summary>
    /// Optional scene-side spawner. Only the current Fusion Shared Mode master client
    /// creates the Lurker, so clients cannot independently create duplicate NPCs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NetworkedLurkerDirector : MonoBehaviour
    {
        [Header("Network prefab")]
        [SerializeField] private NetworkObject lurkerPrefab;
        [SerializeField] private bool enabledInRooms = true;

        [Header("Spawn behaviour")]
        [SerializeField, Min(1f)] private float minimumSpawnDelay = 55f;
        [SerializeField, Min(2f)] private float maximumSpawnDelay = 95f;
        [SerializeField, Min(5f)] private float minimumDistance = 14f;
        [SerializeField, Min(6f)] private float maximumDistance = 23f;
        [SerializeField, Min(1)] private int maximumAlive = 1;
        [SerializeField] private Transform[] fixedSpawnPoints;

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
                return;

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

            if (fixedSpawnPoints != null && fixedSpawnPoints.Length > 0)
            {
                Transform point = fixedSpawnPoints[Random.Range(0, fixedSpawnPoints.Length)];
                if (point != null)
                {
                    position = point.position;
                    rotation = point.rotation;
                    return true;
                }
            }

            NetworkApe[] players = FindObjectsByType<NetworkApe>(FindObjectsSortMode.None);
            if (players.Length == 0)
                return false;

            NetworkApe player = players[Random.Range(0, players.Length)];
            if (player == null || player.head == null)
                return false;

            Vector2 direction = Random.insideUnitCircle.normalized;
            if (direction.sqrMagnitude < 0.01f)
                direction = Vector2.right;

            float distance = Random.Range(minimumDistance, Mathf.Max(minimumDistance + 1f, maximumDistance));
            Vector3 head = player.head.position;
            position = new Vector3(head.x + direction.x * distance, head.y - 1.45f, head.z + direction.y * distance);
            Vector3 face = head - position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.001f)
                rotation = Quaternion.LookRotation(face);

            return true;
        }

        private void ScheduleNextSpawn()
        {
            nextSpawnAt = Time.time + Random.Range(minimumSpawnDelay, Mathf.Max(minimumSpawnDelay + 1f, maximumSpawnDelay));
        }
    }
}
