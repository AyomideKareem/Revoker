using System.Collections.Generic;
using UnityEngine;

namespace Revoker
{
    public enum MedalType
    {
        FirstBlood,
        Headshot,
        OneShotOneKill,
        Backstabber,
        SlideKill,
        LongShot,
        PointBlank,
        DoubleKill,
        TripleKill,
        FuryKill,
        Bloodthirsty,
        Kingslayer,
        Survivor,
        Revoked,
        Disintegrated,
        Executioner,
        Unstoppable
    }

    public struct KillContext
    {
        public bool isHeadshot;
        public bool isMelee;
        public bool isStealthBackstab;
        public bool isOneShot;
        public float distance;
        public bool whileSliding;
        public float playerHealth;
        public EnemyRole targetRole;
        public bool isRevokedKill;
    }

    public struct MedalAward
    {
        public MedalType type;
        public string title;
        public string subtitle;
        public int bonusPoints;
        public bool highTier;
        public Sprite icon;
    }

    /// <summary>
    /// Call of Duty medal evaluator and tracker: awards military combat medals on eliminations,
    /// grants bonus score, queues top-center HUD medal banners, and records counts for the AAR.
    /// </summary>
    public class MedalSystem : MonoBehaviour
    {
        public static MedalSystem Instance { get; private set; }

        public int TotalMedalsEarned { get; private set; }
        public IReadOnlyDictionary<MedalType, int> EarnedCounts => _earnedCounts;

        readonly Dictionary<MedalType, int> _earnedCounts = new Dictionary<MedalType, int>();
        readonly Dictionary<MedalType, Sprite> _spriteCache = new Dictionary<MedalType, Sprite>();

        bool _firstBloodAwarded;
        int _killStreak;
        int _multiKillCount;
        float _lastKillTime = -99f;
        int _revokedKillsThisActivation;

        public static MedalSystem EnsureExists()
        {
            if (Instance != null) return Instance;
            var existing = FindAnyObjectByType<MedalSystem>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }
            var go = new GameObject("MedalSystem");
            return go.AddComponent<MedalSystem>();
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

        public Sprite GetIcon(MedalType type)
        {
            if (!_spriteCache.TryGetValue(type, out var sp) || sp == null)
            {
                sp = Resources.Load<Sprite>($"Medals/Medal_{type}");
                _spriteCache[type] = sp;
            }
            return sp;
        }

        public void NotifyRevokerActivated()
        {
            _revokedKillsThisActivation = 0;
            Grant(MedalType.Revoked);
        }

        public void EvaluateKill(KillContext ctx)
        {
            float now = Time.time;
            _killStreak++;

            if (now - _lastKillTime <= 4.5f) _multiKillCount++;
            else _multiKillCount = 1;
            _lastKillTime = now;

            if (!_firstBloodAwarded)
            {
                _firstBloodAwarded = true;
                Grant(MedalType.FirstBlood);
            }

            if (ctx.targetRole == EnemyRole.Heavy || ctx.targetRole == EnemyRole.Marksman)
                Grant(MedalType.Kingslayer);

            if (ctx.isStealthBackstab)
                Grant(MedalType.Backstabber);
            else if (ctx.isHeadshot)
                Grant(MedalType.Headshot);

            if (ctx.isOneShot && !ctx.isMelee)
                Grant(MedalType.OneShotOneKill);

            if (ctx.whileSliding)
                Grant(MedalType.SlideKill);

            if (!ctx.isMelee && ctx.distance >= 26f)
                Grant(MedalType.LongShot);
            else if (!ctx.isMelee && ctx.distance <= 4.5f)
                Grant(MedalType.PointBlank);

            if (_multiKillCount == 2) Grant(MedalType.DoubleKill);
            else if (_multiKillCount == 3) Grant(MedalType.TripleKill);
            else if (_multiKillCount >= 4) Grant(MedalType.FuryKill);

            if (_killStreak > 0 && _killStreak % 5 == 0)
                Grant(MedalType.Bloodthirsty);

            if (ctx.playerHealth > 0f && ctx.playerHealth <= 35f)
                Grant(MedalType.Survivor);

            if (ctx.isRevokedKill)
            {
                _revokedKillsThisActivation++;
                if (ctx.isHeadshot || ctx.isMelee)
                    Grant(MedalType.Executioner);
                else
                    Grant(MedalType.Disintegrated);

                if (_revokedKillsThisActivation == 3)
                    Grant(MedalType.Unstoppable);
            }
        }

        public void AwardMedalDirect(MedalType type) => Grant(type);

        void Grant(MedalType type)
        {
            TotalMedalsEarned++;
            _earnedCounts[type] = _earnedCounts.TryGetValue(type, out int c) ? c + 1 : 1;

            var award = BuildAward(type);
            if (GameLoop.Instance != null)
                GameLoop.Instance.AddBonusScore(award.bonusPoints);
            if (GameShell.Instance != null)
                GameShell.Instance.EnqueueMedal(award);
        }

        MedalAward BuildAward(MedalType type)
        {
            string title, sub;
            int bonus;
            bool high = false;

            switch (type)
            {
                case MedalType.FirstBlood: title = "FIRST BLOOD"; sub = "FIRST ELIMINATION"; bonus = 100; break;
                case MedalType.Headshot: title = "HEADSHOT"; sub = "PRECISION ELIMINATION"; bonus = 100; break;
                case MedalType.OneShotOneKill: title = "ONE SHOT, ONE KILL"; sub = "SINGLE-ROUND TAKEDOWN"; bonus = 100; break;
                case MedalType.Backstabber: title = "BACKSTABBER"; sub = "SILENT MELEE TAKEDOWN"; bonus = 150; high = true; break;
                case MedalType.SlideKill: title = "SLIDE KILL"; sub = "TACTICAL SLIDE ELIMINATION"; bonus = 100; break;
                case MedalType.LongShot: title = "LONG SHOT"; sub = "LONG-RANGE ELIMINATION"; bonus = 100; break;
                case MedalType.PointBlank: title = "POINT BLANK"; sub = "CLOSE-QUARTERS ELIMINATION"; bonus = 75; break;
                case MedalType.DoubleKill: title = "DOUBLE KILL"; sub = "2 RAPID ELIMINATIONS"; bonus = 100; break;
                case MedalType.TripleKill: title = "TRIPLE KILL"; sub = "3 RAPID ELIMINATIONS"; bonus = 200; high = true; break;
                case MedalType.FuryKill: title = "FURY KILL"; sub = "4+ RAPID ELIMINATIONS"; bonus = 300; high = true; break;
                case MedalType.Bloodthirsty: title = "BLOODTHIRSTY"; sub = "5-KILL STREAK"; bonus = 250; high = true; break;
                case MedalType.Kingslayer: title = "KINGSLAYER"; sub = "HIGH-VALUE TARGET DOWN"; bonus = 200; high = true; break;
                case MedalType.Revoked: title = "REVOKED"; sub = "MYTHIC OVERDRIVE ACTIVATED"; bonus = 100; break;
                case MedalType.Disintegrated: title = "DISINTEGRATED"; sub = "REVOKED ELIMINATION"; bonus = 125; break;
                case MedalType.Executioner: title = "EXECUTIONER"; sub = "REVOKED HEADSHOT / MELEE"; bonus = 200; high = true; break;
                case MedalType.Unstoppable: title = "UNSTOPPABLE"; sub = "3+ KILLS IN ONE REVOKED"; bonus = 300; high = true; break;
                default: title = "SURVIVOR"; sub = "LOW-HEALTH ELIMINATION"; bonus = 150; break;
            }

            return new MedalAward
            {
                type = type,
                title = title,
                subtitle = sub,
                bonusPoints = bonus,
                highTier = high,
                icon = GetIcon(type)
            };
        }
    }
}
