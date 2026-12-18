using System.Collections.Generic;
using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Shared tactical squad blackboard: propagates player sightings and gunshot alerts,
    /// tracks last known player position, and assigns distinct flanking angles across squadmates.
    /// </summary>
    public class SquadCoordinator : MonoBehaviour
    {
        public static SquadCoordinator Instance { get; private set; }

        public Vector3 LastKnownPlayerPos { get; private set; }
        public float LastSeenTime { get; private set; } = -999f;
        public bool HasIntel => (Time.time - LastSeenTime) < 18f;

        readonly List<EnemyTarget> _members = new List<EnemyTarget>();
        readonly Dictionary<EnemyTarget, int> _flankSlots = new Dictionary<EnemyTarget, int>();

        public static SquadCoordinator EnsureExists()
        {
            if (Instance != null) return Instance;
            var existing = FindAnyObjectByType<SquadCoordinator>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }
            var go = new GameObject("SquadCoordinator");
            return go.AddComponent<SquadCoordinator>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Destroy ONLY the duplicate component, NEVER the host GameManager GameObject!
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Register(EnemyTarget member)
        {
            if (member == null || _members.Contains(member)) return;
            _members.Add(member);
            // Distribute flank slots: -1 (left), +1 (right), 0 (center suppress)
            int idx = _members.Count - 1;
            int slot = (idx % 3 == 0) ? -1 : (idx % 3 == 1 ? 1 : 0);
            _flankSlots[member] = slot;
        }

        public void Unregister(EnemyTarget member)
        {
            _members.Remove(member);
            _flankSlots.Remove(member);
        }

        public int GetAssignedFlankSide(EnemyTarget member)
        {
            if (member != null && _flankSlots.TryGetValue(member, out int slot))
                return slot;
            return 0;
        }

        public void ReportPlayerSpotted(Vector3 playerPos, EnemyTarget spotter, float alertRadius = 30f)
        {
            LastKnownPlayerPos = playerPos;
            LastSeenTime = Time.time;

            bool globalHunt = _members.Count <= 4;
            for (int i = 0; i < _members.Count; i++)
            {
                var m = _members[i];
                if (m == null || !m.IsAlive || m == spotter) continue;
                float d = Vector3.Distance(m.transform.position, spotter != null ? spotter.transform.position : playerPos);
                if (globalHunt || d <= alertRadius)
                    m.ReceiveSquadAlert(playerPos, isDirectSight: true);
            }
        }

        public void NotifyGunshot(Vector3 shotPos, float hearRadius = 48f)
        {
            if (!HasIntel)
            {
                LastKnownPlayerPos = shotPos;
                LastSeenTime = Time.time - 2f;
            }

            for (int i = 0; i < _members.Count; i++)
            {
                var m = _members[i];
                if (m == null || !m.IsAlive) continue;
                if (Vector3.Distance(m.transform.position, shotPos) <= hearRadius)
                    m.ReceiveSquadAlert(shotPos, isDirectSight: false);
            }
        }
    }
}
