using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace ForgottenBuild
{
    /// <summary>
    /// Networked horror NPC. The Shared Mode master client owns movement and audio cues;
    /// Fusion NetworkTransform on the prefab replicates its position and rotation.
    /// The player's existing NetworkApe object is only read as a target and is never modified.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkedLurker : NetworkBehaviour
    {
        [Header("Appearance")]
        [SerializeField] private NetworkApe playerModelSource;
        [SerializeField, Min(1f)] private float armLengthMultiplier = 1.8f;
        [SerializeField] private Transform visualMount;

        [Header("Stalking")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 1.7f;
        [SerializeField, Min(1f)] private float preferredDistance = 7f;
        [SerializeField, Min(0.5f)] private float repathSeconds = 0.35f;
        [SerializeField, Min(0.1f)] private float turnSpeed = 220f;

        [Header("Audio (assign clips in the prefab Inspector)")]
        [SerializeField] private AudioSource ambienceSource;
        [SerializeField] private AudioSource stingerSource;
        [SerializeField] private AudioClip[] eerieStingers;
        [SerializeField, Min(3f)] private float shortestStingerDelay = 18f;
        [SerializeField, Min(4f)] private float longestStingerDelay = 38f;

        [Networked] private int StingerSequence { get; set; }
        [Networked] private int StingerIndex { get; set; }

        private float nextRepath;
        private float nextStingerAt;
        private int renderedStingerSequence;
        private GameObject visualInstance;
        private Transform currentTarget;
        private readonly NavMeshPath lobbyPath = new NavMeshPath();

        public override void Spawned()
        {
            BuildVisual();
            ConfigureAudio();

            renderedStingerSequence = StingerSequence;
            if (Object != null && Object.HasStateAuthority)
                nextStingerAt = Time.time + Random.Range(shortestStingerDelay, Mathf.Max(shortestStingerDelay + 1f, longestStingerDelay));
        }

        public override void FixedUpdateNetwork()
        {
            if (Object == null || !Object.HasStateAuthority || Runner == null)
                return;

            if (Time.time >= nextRepath)
            {
                nextRepath = Time.time + Mathf.Max(0.1f, repathSeconds);
                currentTarget = FindNearestPlayerHead();
            }

            if (currentTarget != null)
                StalkTarget();

            if (eerieStingers != null && eerieStingers.Length > 0 && Time.time >= nextStingerAt)
            {
                StingerIndex = Random.Range(0, eerieStingers.Length);
                StingerSequence++;
                nextStingerAt = Time.time + Random.Range(shortestStingerDelay, Mathf.Max(shortestStingerDelay + 1f, longestStingerDelay));
            }
        }

        public override void Render()
        {
            if (renderedStingerSequence == StingerSequence)
                return;

            renderedStingerSequence = StingerSequence;
            if (stingerSource != null && eerieStingers != null &&
                StingerIndex >= 0 && StingerIndex < eerieStingers.Length &&
                eerieStingers[StingerIndex] != null)
            {
                stingerSource.PlayOneShot(eerieStingers[StingerIndex]);
            }
        }

        private Transform FindNearestPlayerHead()
        {
            NetworkApe[] players = FindObjectsByType<NetworkApe>(FindObjectsSortMode.None);
            Transform nearest = null;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < players.Length; i++)
            {
                NetworkApe player = players[i];
                if (player == null || player.head == null || player.Object == null || !player.Object.IsValid)
                    continue;

                float distance = (player.head.position - transform.position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = player.head;
                }
            }

            return nearest;
        }

        private void StalkTarget()
        {
            Vector3 away = transform.position - currentTarget.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = -currentTarget.forward;
            away.Normalize();

            Vector3 destination = currentTarget.position - Vector3.up * 1.45f + away * preferredDistance;

            // The Lurker belongs to the same playable base/lobby as Gilla's existing
            // monsters. Do not chase players into water or outside that area.
            if (!GillaPlaces.AreaNamed("the base", out Bounds lobbyBounds) ||
                !lobbyBounds.Contains(destination) ||
                !NavMesh.CalculatePath(transform.position, destination, NavMesh.AllAreas, lobbyPath) ||
                lobbyPath.status != NavMeshPathStatus.PathComplete ||
                lobbyPath.corners == null || lobbyPath.corners.Length < 2)
                return;

            Vector3 nextCorner = lobbyPath.corners[1];
            if (!lobbyBounds.Contains(nextCorner))
                return;

            // Move only along the walkable lobby NavMesh. NetworkTransform replicates it.
            transform.position = Vector3.MoveTowards(
                transform.position, nextCorner, moveSpeed * Runner.DeltaTime);

            Vector3 look = currentTarget.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
            {
                Quaternion desired = Quaternion.LookRotation(look);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * Runner.DeltaTime);
            }
        }

        private void BuildVisual()
        {
            if (visualInstance != null || playerModelSource == null || playerModelSource.ape == null)
                return;

            Transform parent = visualMount != null ? visualMount : transform;
            visualInstance = Instantiate(playerModelSource.ape, parent, false);
            visualInstance.name = "Lurker_PlayerModel";
            visualInstance.transform.localPosition = Vector3.zero;
            visualInstance.transform.localRotation = Quaternion.identity;
            visualInstance.transform.localScale = Vector3.one;
            ApplyBlackAppearance(visualInstance);

            // Keep the copied game's mesh/Animator, but disable avatar/network behaviours on
            // this visual-only clone so it cannot become a second player or take player input.
            MonoBehaviour[] behaviours = visualInstance.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
                if (behaviours[i] != null)
                    behaviours[i].enabled = false;

            StretchArm(visualInstance.transform, "upperarm_L", "lowerarm_L", "Gilla_ArmL");
            StretchArm(visualInstance.transform, "upperarm_R", "lowerarm_R", "Gilla_ArmR");
        }

        private static void ApplyBlackAppearance(GameObject visual)
        {
            // Use per-renderer property blocks so the live Gilla materials/assets are never edited.
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;

                renderer.GetPropertyBlock(block);
                block.SetColor("_Color", Color.black);
                block.SetColor("_BaseColor", Color.black);
                block.SetColor("_EmissionColor", Color.black);
                renderer.SetPropertyBlock(block);
            }
        }

        private void StretchArm(Transform root, string upperName, string lowerName, string meshName)
        {
            Transform upper = FindChild(root, upperName);
            Transform lower = FindChild(root, lowerName);
            if (upper != null)
                StretchAlongChild(upper, armLengthMultiplier);
            if (lower != null)
                StretchAlongChild(lower, armLengthMultiplier);

            // Some Gilla player-model variants use separate skinned arm mesh objects.
            // Stretch only this NPC's cloned visual, never the live player prefab.
            if (upper == null && lower == null)
            {
                Transform mesh = FindChild(root, meshName);
                if (mesh != null)
                {
                    Vector3 scale = mesh.localScale;
                    scale.y *= armLengthMultiplier;
                    mesh.localScale = scale;
                }
            }
        }

        private static void StretchAlongChild(Transform bone, float multiplier)
        {
            if (bone.childCount == 0)
                return;

            Vector3 direction = bone.GetChild(0).localPosition;
            Vector3 scale = bone.localScale;
            if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y) && Mathf.Abs(direction.x) >= Mathf.Abs(direction.z))
                scale.x *= multiplier;
            else if (Mathf.Abs(direction.y) >= Mathf.Abs(direction.z))
                scale.y *= multiplier;
            else
                scale.z *= multiplier;
            bone.localScale = scale;
        }

        private static Transform FindChild(Transform root, string exactName)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i].name == exactName)
                    return all[i];
            return null;
        }

        private void ConfigureAudio()
        {
            if (ambienceSource != null)
            {
                ambienceSource.spatialBlend = 1f;
                ambienceSource.loop = true;
                ambienceSource.playOnAwake = false;
                if (ambienceSource.clip != null && !ambienceSource.isPlaying)
                    ambienceSource.Play();
            }

            if (stingerSource != null)
            {
                stingerSource.spatialBlend = 1f;
                stingerSource.loop = false;
                stingerSource.playOnAwake = false;
            }
        }

        private void OnDestroy()
        {
            if (visualInstance != null)
                Destroy(visualInstance);
        }
    }
}
