using UnityEngine;
using UnityEngine.Events;
using Fusion;

namespace ForgottenBuild
{
    /// <summary>
    /// Optional Fusion relay for ARG state/events. Attach this component to a
    /// NetworkObject prefab that is spawned by the Shared Mode master client.
    /// It does not create or spawn network objects by itself.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkedARGEventRelay : NetworkBehaviour
    {
        [Header("Local presentation hooks")]
        [SerializeField] private UnityEvent<int> onChapterReceived;
        [SerializeField] private UnityEvent<int> onParanormalEventReceived;

        [Networked] public int Chapter { get; set; }
        [Networked] public int ParanormalEventId { get; set; }
        [Networked] public int EventSequence { get; set; }

        private int lastRenderedChapter = -1;
        private int lastRenderedSequence;

        public override void Spawned()
        {
            // Seed local presentation from the replicated state without replaying
            // an old paranormal event for clients who join late.
            lastRenderedChapter = Chapter;
            lastRenderedSequence = EventSequence;
            onChapterReceived?.Invoke(Chapter);
        }

        /// <summary>Call on the Shared Mode master client to publish chapter state.</summary>
        public bool PublishChapter(int chapter)
        {
            if (!CanPublish() || chapter < 0 || chapter > 5)
                return false;

            Chapter = chapter;
            return true;
        }

        /// <summary>
        /// Call on the Shared Mode master client to broadcast a configured event ID.
        /// Each client maps the ID to its own local visual/audio presentation.
        /// </summary>
        public bool PublishParanormalEvent(int eventId)
        {
            if (!CanPublish() || eventId < 0)
                return false;

            ParanormalEventId = eventId;
            EventSequence++;
            return true;
        }

        public override void Render()
        {
            if (lastRenderedChapter != Chapter)
            {
                lastRenderedChapter = Chapter;
                onChapterReceived?.Invoke(Chapter);
            }

            if (lastRenderedSequence != EventSequence)
            {
                lastRenderedSequence = EventSequence;
                onParanormalEventReceived?.Invoke(ParanormalEventId);
            }
        }

        private bool CanPublish()
        {
            return Runner != null &&
                   Runner.IsRunning &&
                   Runner.IsSharedModeMasterClient &&
                   Object != null &&
                   Object.HasStateAuthority;
        }
    }
}
