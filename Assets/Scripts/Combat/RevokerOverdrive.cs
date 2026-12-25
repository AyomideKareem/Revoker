using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Revoker
{
    /// <summary>
    /// REVOKER OVERDRIVE meter: charges from damage and eliminations; when full, press [X] to enter
    /// REVOKED // MYTHIC OVERDRIVE — upgrading weapons with Eric VFX holographic energy, boosted combat
    /// stats, mythic tracers, and CoD Mobile-style Mythic kill disintegration effects.
    /// </summary>
    public class RevokerOverdrive : MonoBehaviour
    {
        public static RevokerOverdrive Instance { get; private set; }

        public const float MaxDuration = 14f;

        public float Charge01 { get; private set; }
        public bool IsReady => !IsActive && Charge01 >= 0.999f;
        public bool IsActive { get; private set; }
        public float ActiveRemainingSeconds { get; private set; }
        public float ActiveNormalized => MaxDuration > 0f ? Mathf.Clamp01(ActiveRemainingSeconds / MaxDuration) : 0f;

        public float DamageMultiplier => IsActive ? 1.40f : 1f;
        public float FireIntervalMultiplier => IsActive ? 0.78f : 1f;
        public float RecoilMultiplier => IsActive ? 0.65f : 1f;

        public event Action<bool> OverdriveStateChanged;

        bool _notifiedReady;

        public static RevokerOverdrive EnsureExists()
        {
            if (Instance != null) return Instance;
            var existing = FindAnyObjectByType<RevokerOverdrive>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }
            var go = new GameObject("RevokerOverdrive");
            return go.AddComponent<RevokerOverdrive>();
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

        void Update()
        {
            if (GameLoop.Instance == null || GameLoop.Instance.State != RunState.Running)
                return;

            if (IsReady && Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame)
            {
                TryActivate();
                return;
            }

            if (IsActive)
            {
                ActiveRemainingSeconds -= Time.deltaTime;
                if (ActiveRemainingSeconds <= 0f)
                {
                    ActiveRemainingSeconds = 0f;
                    IsActive = false;
                    _notifiedReady = false;
                    OverdriveStateChanged?.Invoke(false);
                }
            }
        }

        public void AddDamageCharge(float damage)
        {
            if (IsActive || damage <= 0f) return;
            AddCharge(damage * 0.0035f);
        }

        public void AddKillCharge(bool highValue)
        {
            if (IsActive)
            {
                ActiveRemainingSeconds = Mathf.Min(MaxDuration, ActiveRemainingSeconds + 2.5f);
                return;
            }
            AddCharge(highValue ? 0.40f : 0.28f);
        }

        void AddCharge(float delta)
        {
            Charge01 = Mathf.Clamp01(Charge01 + delta);
            if (IsReady && !_notifiedReady)
            {
                _notifiedReady = true;
                GameAudio.Instance?.PlayRevokerReady();
                GameShell.Instance?.ShowBannerToast("[X]  REVOKER OVERDRIVE READY", Palette.MilBrass);
            }
        }

        public bool TryActivate()
        {
            if (!IsReady) return false;
            Charge01 = 0f;
            _notifiedReady = false;
            IsActive = true;
            ActiveRemainingSeconds = MaxDuration;

            GameAudio.Instance?.PlayRevokerActivate();
            GameLoop.Instance?.Weapon?.RefillActiveMagInstant();
            GameShell.Instance?.ShowRevokerActivationBanner();
            MedalSystem.Instance?.NotifyRevokerActivated();
            OverdriveStateChanged?.Invoke(true);
            return true;
        }

        public void ForceActivateForVerification()
        {
            Charge01 = 1f;
            _notifiedReady = true;
            TryActivate();
        }
    }
}
