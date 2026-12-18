using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Revoker
{
    /// <summary>
    /// Modular hitscan FPS weapon with procedural viewmodel sway, recoil, reload, and pooled tracers.
    /// Designed so the geometric shape visualRoot can be swapped for a full 3D model later.
    /// </summary>
    public class FPSWeapon : MonoBehaviour
    {
        [Header("References")]
        public FPSController player;
        public Transform viewModelRoot;
        public Transform muzzlePoint;
        public Transform muzzleFlashMesh;

        [Header("Ballistics")]
        public float damage = 25f;
        public float critMultiplier = 2f;
        public float fireInterval = 0.16f;
        public float range = 120f;
        public int maxMagazine = 12;
        public int reserveAmmo = 72;
        public float reloadDuration = 1.05f;

        [Header("Viewmodel Feel")]
        public float swayAmount = 0.018f;
        public float recoilKickBack = 0.075f;
        public float recoilKickPitch = 5.5f;

        public int CurrentAmmo { get; private set; }
        public int ReserveAmmo => reserveAmmo;
        public bool IsReloading { get; private set; }
        public float ReloadProgress { get; private set; }
        public float SpreadKick { get; private set; }

        public event Action<int, int, bool> AmmoChanged;
        public event Action<bool> HitConfirmed;

        Vector3 _basePos;
        Quaternion _baseRot;
        Vector3 _recoilOffset;
        float _recoilPitch;
        float _nextFireTime;
        float _bobPhase;
        float _flashTimer;
        Coroutine _reloadRoutine;

        void Awake()
        {
            CurrentAmmo = maxMagazine;
            if (viewModelRoot == null) viewModelRoot = transform;
            _basePos = viewModelRoot.localPosition;
            _baseRot = viewModelRoot.localRotation;
            if (player == null) player = GetComponentInParent<FPSController>();
            if (muzzleFlashMesh != null) muzzleFlashMesh.gameObject.SetActive(false);
        }

        void Start()
        {
            AmmoChanged?.Invoke(CurrentAmmo, reserveAmmo, IsReloading);
        }

        void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            var mouse = Mouse.current;
            var kb = Keyboard.current;

            if (kb != null && kb.rKey.wasPressedThisFrame)
                TryStartReload();

            if (mouse != null && mouse.leftButton.isPressed && Time.time >= _nextFireTime && !IsReloading)
                TryFire();

            UpdateViewModel();
        }

        public bool TryFire()
        {
            if (IsReloading || Time.time < _nextFireTime)
                return false;

            if (CurrentAmmo <= 0)
            {
                TryStartReload();
                return false;
            }

            _nextFireTime = Time.time + fireInterval;
            CurrentAmmo--;
            AmmoChanged?.Invoke(CurrentAmmo, reserveAmmo, IsReloading);

            GameAudio.Instance?.PlayShoot();
            _recoilOffset += new Vector3(0f, 0.008f, -recoilKickBack);
            _recoilPitch += recoilKickPitch;
            SpreadKick = Mathf.Min(1f, SpreadKick + 0.45f);
            TriggerMuzzleFlash();

            Camera cam = Camera.main;
            Vector3 origin = cam != null ? cam.transform.position : transform.position;
            Vector3 dir = cam != null ? cam.transform.forward : transform.forward;
            Vector3 tracerStart = muzzlePoint != null ? muzzlePoint.position : origin + dir * 0.5f;
            Vector3 tracerEnd = origin + dir * range;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, range, ~0, QueryTriggerInteraction.Ignore))
            {
                // Ignore player's own collider if somehow hit
                if (hit.collider.GetComponentInParent<FPSController>() == null)
                {
                    tracerEnd = hit.point;
                    var weakpoint = hit.collider.GetComponent<EnemyWeakpoint>();
                    var damageable = hit.collider.GetComponentInParent<IDamageable>();

                    if (damageable != null)
                    {
                        bool crit = weakpoint != null;
                        float finalDmg = crit ? damage * critMultiplier : damage;
                        damageable.TakeDamage(finalDmg, hit.point, hit.normal, crit);
                        GameAudio.Instance?.PlayHit(crit);
                        HitConfirmed?.Invoke(crit);
                        VfxPool.Instance?.SpawnBurst(
                            hit.point + hit.normal * 0.04f,
                            crit ? Palette.HitConfirm : Palette.EnemyCore,
                            crit ? 14 : 9,
                            crit ? 1.25f : 0.9f,
                            crit ? 1.15f : 0.9f);
                    }
                    else
                    {
                        VfxPool.Instance?.SpawnBurst(
                            hit.point + hit.normal * 0.04f,
                            Palette.WeaponAccent,
                            6,
                            0.7f,
                            0.7f);
                    }
                }
            }

            VfxPool.Instance?.SpawnTracer(tracerStart, tracerEnd, Palette.WeaponAccent);

            if (CurrentAmmo == 0 && reserveAmmo > 0)
                TryStartReload();

            return true;
        }

        public void TryStartReload()
        {
            if (IsReloading || CurrentAmmo >= maxMagazine || reserveAmmo <= 0)
                return;
            _reloadRoutine = StartCoroutine(ReloadCoroutine());
        }

        public void AddAmmo(int amount)
        {
            reserveAmmo += amount;
            AmmoChanged?.Invoke(CurrentAmmo, reserveAmmo, IsReloading);
        }

        void TriggerMuzzleFlash()
        {
            if (muzzleFlashMesh == null) return;
            muzzleFlashMesh.gameObject.SetActive(true);
            muzzleFlashMesh.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            muzzleFlashMesh.localScale = Vector3.one * UnityEngine.Random.Range(0.85f, 1.2f);
            _flashTimer = 0.045f;
        }

        IEnumerator ReloadCoroutine()
        {
            IsReloading = true;
            ReloadProgress = 0f;
            AmmoChanged?.Invoke(CurrentAmmo, reserveAmmo, true);
            GameAudio.Instance?.PlayReload();

            for (float elapsed = 0f; elapsed < reloadDuration; elapsed += Time.deltaTime)
            {
                ReloadProgress = Mathf.Clamp01(elapsed / reloadDuration);
                yield return null;
            }

            int needed = maxMagazine - CurrentAmmo;
            int loaded = Mathf.Min(needed, reserveAmmo);
            CurrentAmmo += loaded;
            reserveAmmo -= loaded;
            IsReloading = false;
            ReloadProgress = 0f;
            AmmoChanged?.Invoke(CurrentAmmo, reserveAmmo, false);
            _reloadRoutine = null;
        }

        void UpdateViewModel()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f && muzzleFlashMesh != null)
                    muzzleFlashMesh.gameObject.SetActive(false);
            }

            SpreadKick = Mathf.MoveTowards(SpreadKick, 0f, Time.deltaTime * 3.5f);
            _recoilOffset = Vector3.Lerp(_recoilOffset, Vector3.zero, Time.deltaTime * 16f);
            _recoilPitch = Mathf.Lerp(_recoilPitch, 0f, Time.deltaTime * 16f);

            Vector2 lookDelta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            Vector3 sway = new Vector3(
                Mathf.Clamp(-lookDelta.x * 0.0008f, -swayAmount, swayAmount),
                Mathf.Clamp(-lookDelta.y * 0.0008f, -swayAmount, swayAmount),
                0f);

            float speedN = player != null ? player.NormalizedSpeed : 0f;
            Vector3 bob = Vector3.zero;
            if (speedN > 0.05f && (player == null || player.IsGrounded))
            {
                _bobPhase += Time.deltaTime * (7f + speedN * 5f);
                bob.x = Mathf.Cos(_bobPhase * 0.5f) * 0.012f * speedN;
                bob.y = Mathf.Sin(_bobPhase) * 0.010f * speedN;
            }

            float reloadDip = 0f;
            float reloadTilt = 0f;
            if (IsReloading)
            {
                float arc = Mathf.Sin(ReloadProgress * Mathf.PI);
                reloadDip = -0.14f * arc;
                reloadTilt = 28f * arc;
            }

            Vector3 targetPos = _basePos + sway + bob + _recoilOffset + new Vector3(0f, reloadDip, 0f);
            Quaternion targetRot = _baseRot * Quaternion.Euler(-_recoilPitch + reloadTilt, 0f, -sway.x * 260f);

            viewModelRoot.localPosition = Vector3.Lerp(viewModelRoot.localPosition, targetPos, Time.deltaTime * 18f);
            viewModelRoot.localRotation = Quaternion.Slerp(viewModelRoot.localRotation, targetRot, Time.deltaTime * 18f);
        }
    }
}
