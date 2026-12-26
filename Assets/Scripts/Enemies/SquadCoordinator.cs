using System.Collections.Generic;
using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Zone-scoped tactical squad coordinator: isolates intel per sector squad,
    /// propagates localized shouts and gunfire investigations, assigns flanking slots,
    /// and throttles simultaneous active shooters for readable combat pacing.
    /// </summary>
    public class SquadCoordinator : MonoBehaviour
    {
        public static SquadCoordinator Instance { get; private set; }

        public int maxSimultaneousAttackers = 3;

        struct SquadIntel
        {
            public Vector3 lastKnownPos;
            public float lastSeenTime;
        }

        readonly List<EnemyTarget> _members = new List<EnemyTarget>();
        readonly Dictionary<EnemyTarget, int> _flankSlots = new Dictionary<EnemyTarget, int>();
        readonly Dictionary<string, SquadIntel> _squadIntel = new Dictionary<string, SquadIntel>();
        readonly Dictionary<EnemyTarget, float> _attackSlots = new Dictionary<EnemyTarget, float>();

        public bool HasAnyActiveCombat
        {
            get
            {
                for (int i = 0; i < _members.Count; i++)
                    if (_members[i] != null && _members[i].IsAlive && _members[i].CurrentAlertLevel == AlertLevel.Combat)
                        return true;
                return false;
            }
        }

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
            int idx = _members.Count - 1;
            int slot = (idx % 3 == 0) ? -1 : (idx % 3 == 1 ? 1 : 0);
            _flankSlots[member] = slot;
        }

        public void Unregister(EnemyTarget member)
        {
            _members.Remove(member);
            _flankSlots.Remove(member);
            _attackSlots.Remove(member);
        }

        public int GetAssignedFlankSide(EnemyTarget member)
        {
            if (member != null && _flankSlots.TryGetValue(member, out int slot))
                return slot;
            return 0;
        }

        public bool TryGetSquadIntel(string squadId, out Vector3 lastPos)
        {
            lastPos = Vector3.zero;
            if (string.IsNullOrEmpty(squadId)) return false;
            if (_squadIntel.TryGetValue(squadId, out var intel) && (Time.time - intel.lastSeenTime) < 12f)
            {
                lastPos = intel.lastKnownPos;
                return true;
            }
            return false;
        }

        public void ReportPlayerSpotted(Vector3 playerPos, EnemyTarget spotter)
        {
            string squad = spotter != null ? spotter.squadId : "Default";
            _squadIntel[squad] = new SquadIntel { lastKnownPos = playerPos, lastSeenTime = Time.time };

            Vector3 origin = spotter != null ? spotter.transform.position : playerPos;
            float squadRadius = (spotter != null && spotter.isSniperDuelist) ? 68f : 24f;
            for (int i = 0; i < _members.Count; i++)
            {
                var m = _members[i];
                if (m == null || !m.IsAlive || m == spotter) continue;
                float d = Vector3.Distance(m.transform.position, origin);
                bool sameSquadNear = m.squadId == squad && d <= squadRadius;
                bool vocalShoutNear = d <= 14f;
                if (sameSquadNear || vocalShoutNear)
                    m.ReceiveSquadAlert(playerPos, isDirectCombatShout: true);
            }
        }

        public void NotifyGunshot(Vector3 shotPos, float hearRadius = 26f)
        {
            for (int i = 0; i < _members.Count; i++)
            {
                var m = _members[i];
                if (m == null || !m.IsAlive) continue;
                float effectiveRadius = m.isSniperDuelist ? Mathf.Max(hearRadius, 90f) : hearRadius;
                float dist = Vector3.Distance(m.transform.position, shotPos);
                if (dist > effectiveRadius) continue;

                // Walls muffle gunfire hearing radius
                Vector3 ear = m.transform.position + Vector3.up * 1.5f;
                Vector3 delta = shotPos - ear;
                bool occluded = dist > 2f && Physics.Raycast(ear, delta.normalized, dist - 0.5f, ~0, QueryTriggerInteraction.Ignore);
                if (occluded && dist > effectiveRadius * 0.62f) continue;

                m.ReceiveSquadAlert(shotPos, isDirectCombatShout: false);
            }
        }

        public bool TryClaimAttackSlot(EnemyTarget enemy)
        {
            if (enemy == null) return false;
            float now = Time.time;

            // Prune expired or dead slots
            var expired = new List<EnemyTarget>();
            foreach (var kv in _attackSlots)
            {
                if (kv.Key == null || !kv.Key.IsAlive || kv.Value < now)
                    expired.Add(kv.Key);
            }
            foreach (var k in expired) _attackSlots.Remove(k);

            if (_attackSlots.ContainsKey(enemy))
            {
                _attackSlots[enemy] = now + 2.6f;
                return true;
            }
            if (_attackSlots.Count < maxSimultaneousAttackers)
            {
                _attackSlots[enemy] = now + 2.6f;
                return true;
            }
            return false;
        }

        public void ReleaseAttackSlot(EnemyTarget enemy)
        {
            if (enemy != null) _attackSlots.Remove(enemy);
        }
    }
}
