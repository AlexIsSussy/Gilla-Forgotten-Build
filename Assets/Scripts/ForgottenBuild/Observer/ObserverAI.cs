using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace ForgottenBuild
{
    /// <summary>
    /// Optional local stalking behaviour for THE OBSERVER.
    /// Assign a player target and (optionally) a NavMeshAgent. This component does not attack,
    /// alter player controls, or communicate over the network.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObserverAI : MonoBehaviour
    {
        private enum ObserverState { Waiting, Stalking, Watching, Hidden }

        [Header("Activation")]
        [SerializeField] private Transform target;
        [SerializeField, Range(0, 5)] private int minimumChapter = 2;
        [SerializeField] private bool requireARGDirector = false;
        [SerializeField] private bool beginOnStart = true;

        [Header("Movement")]
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private float moveSpeed = 2.2f;
        [SerializeField] private float keepDistance = 7f;
        [SerializeField] private float vanishDistance = 3.5f;
        [SerializeField] private float watchDistance = 11f;
        [SerializeField] private float repathInterval = 0.5f;

        [Header("Encounter timing")]
        [SerializeField] private float minimumWait = 12f;
        [SerializeField] private float maximumWait = 28f;
        [SerializeField] private float minimumVisibleTime = 5f;
        [SerializeField] private float maximumVisibleTime = 13f;
        [SerializeField] private float hiddenTime = 8f;

        [Header("Optional scene hooks")]
        [SerializeField] private UnityEvent onObserverAppears;
        [SerializeField] private UnityEvent onObserverDisappears;

        private ObserverState state = ObserverState.Waiting;
        private float stateTimer;
        private float repathTimer;
        private Vector3 homePosition;
        private Quaternion homeRotation;

        private void Awake()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            homePosition = transform.position;
            homeRotation = transform.rotation;
            if (agent != null) agent.speed = moveSpeed;
            SetVisible(false);
            stateTimer = Random.Range(Mathf.Max(1f, minimumWait), Mathf.Max(minimumWait + 1f, maximumWait));
        }

        private void Start()
        {
            if (!beginOnStart)
            {
                state = ObserverState.Hidden;
                stateTimer = float.MaxValue;
            }
        }

        private void Update()
        {
            if (!IsChapterUnlocked() || target == null)
            {
                StopMovement();
                return;
            }

            stateTimer -= Time.deltaTime;
            switch (state)
            {
                case ObserverState.Waiting:
                    if (stateTimer <= 0f) Appear();
                    break;
                case ObserverState.Stalking:
                    UpdateStalking();
                    break;
                case ObserverState.Watching:
                    if (stateTimer <= 0f) Disappear();
                    else FaceTarget();
                    break;
                case ObserverState.Hidden:
                    if (stateTimer <= 0f) state = ObserverState.Waiting;
                    break;
            }
        }

        public void SetTarget(Transform newTarget) { target = newTarget; }

        // Lets a runtime-created visual join the same visibility lifecycle.
        public void RefreshAppearanceVisibility(bool visible) { SetVisible(visible); }

        public void BeginEncounter()
        {
            if (target == null || !IsChapterUnlocked()) return;
            enabled = true;
            Appear();
        }

        public void EndEncounter() { Disappear(); }

        private bool IsChapterUnlocked()
        {
            if (!requireARGDirector) return true;
            return ARGDirector.Instance != null && ARGDirector.Instance.CurrentChapter >= minimumChapter;
        }

        private void Appear()
        {
            if (target == null) return;
            Vector3 away = (transform.position - target.position);
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -target.forward;
            away.Normalize();
            // Start outside the watch radius so the stalking phase is actually observable.
            // Once moving, the Observer closes in toward keepDistance before watching.
            float spawnDistance = Mathf.Max(keepDistance, watchDistance + 5f);
            Vector3 desired = target.position + away * spawnDistance;
            desired.y = transform.position.y;

            if (agent != null && NavMesh.SamplePosition(desired, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                transform.position = hit.position;
            else
                transform.position = desired;

            SetVisible(true);
            if (agent != null && agent.enabled && !agent.isOnNavMesh) agent.enabled = false;
            state = ObserverState.Stalking;
            stateTimer = Random.Range(Mathf.Max(1f, minimumVisibleTime), Mathf.Max(minimumVisibleTime + 1f, maximumVisibleTime));
            repathTimer = 0f;
            onObserverAppears?.Invoke();
        }

        private void UpdateStalking()
        {
            float distance = Vector3.Distance(transform.position, target.position);
            if (distance <= vanishDistance) { Disappear(); return; }
            if (distance <= watchDistance)
            {
                StopMovement();
                FaceTarget();
                state = ObserverState.Watching;
                return;
            }

            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = Mathf.Max(0.1f, repathInterval);
                Vector3 away = (transform.position - target.position);
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -target.forward;
                Vector3 destination = target.position + away.normalized * keepDistance;
                destination.y = transform.position.y;

                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                        agent.SetDestination(hit.position);
                }
                else
                {
                    transform.position = Vector3.MoveTowards(transform.position, destination, moveSpeed * Time.deltaTime);
                }
            }

            if (stateTimer <= 0f) Disappear();
        }

        private void FaceTarget()
        {
            if (target == null) return;
            Vector3 direction = target.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 3f);
        }

        private void Disappear()
        {
            StopMovement();
            SetVisible(false);
            transform.position = homePosition;
            transform.rotation = homeRotation;
            state = ObserverState.Hidden;
            stateTimer = Mathf.Max(1f, hiddenTime);
            onObserverDisappears?.Invoke();
        }

        private void StopMovement()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer item in GetComponentsInChildren<Renderer>(true))
                item.enabled = visible;
            foreach (Collider item in GetComponentsInChildren<Collider>(true))
                item.enabled = visible;
            if (agent != null) agent.enabled = visible;
        }
    }
}