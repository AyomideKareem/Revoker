using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Revoker
{
    /// <summary>
    /// Modular multi-weapon FPS controller supporting loadout switching, ADS,
    /// full-auto/semi-auto fire modes, simulated ballistic bullets, reworked muzzle flash, and shell ejection.
    /// </summary>
    public class WeaponSystem : MonoBehaviour
    {
        [Header("References")]
        public FPSController player;
        public GameObject armsPrefab;
        public Material muzzleFlashMaterial;

        [Header("Loadout")]
        public List<WeaponDefinition> loadout = new List<WeaponDefinition>();
        public int startingSlotIndex = 2; // MK-4 Carbine

        [Header("Viewmodel Feel")]
        public float baseFov = 70f;
        public float swayAmount = 0.008f;

        class RuntimeWeapon
        {
            public WeaponDefinition def;
            public GameObject root;
            public Animator armsAnimator;
            public Animator gunAnimator;
            public Transform muzzlePoint;
            public Transform ejectPoint;
            public Transform muzzleFlash;
            public Light muzzleLight;
            public Transform meleePivot;
            public int currentAmmo;
            public int reserveAmmo;
        }

        readonly List<RuntimeWeapon> _rigs = new List<RuntimeWeapon>();
        RuntimeWeapon _active;
        int _activeIndex = -1;
        int _previousIndex;

        float _nextFireTime;
        float _flashTimer;
        float _bobPhase;
        bool _isReloading;
        float _reloadProgress;
        bool _isAiming;
        float _spreadKick;
        Vector3 _recoilOffset;
        Coroutine _reloadRoutine;
        Coroutine _meleeRoutine;
        bool _isMeleeSwinging;
        int _slashCombo;
        Transform _quickKnifePivot;
        WeaponDefinition _knifeDef;
        bool _firstPersonVisible = true;

        public WeaponDefinition ActiveDefinition => _active?.def;
        public int ActiveIndex => _activeIndex;
        public int LoadoutCount => _rigs.Count;
        public WeaponDefinition GetSlotDefinition(int index) => (index >= 0 && index < _rigs.Count) ? _rigs[index].def : null;
        public int CurrentAmmo => _active != null ? _active.currentAmmo : 0;
        public int ReserveAmmo => _active != null ? _active.reserveAmmo : 0;
        public bool IsReloading => _isReloading;
        public float ReloadProgress => _reloadProgress;
        public bool IsAiming => _isAiming;
        public float SpreadKick => _spreadKick;
        public bool IsMeleeActive => _active?.def != null && _active.def.isMelee;
        public float ActiveMoveSpeedMultiplier => _active?.def != null ? _active.def.moveSpeedMultiplier : 1f;

        public event Action<int, WeaponDefinition> WeaponSwitched;
        public event Action<int, int, bool> AmmoChanged;
        public event Action<bool> HitConfirmed;

        void Awake()
        {
            if (player == null) player = GetComponentInParent<FPSController>();

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            foreach (var def in loadout)
            {
                if (def == null) continue;
                _rigs.Add(BuildRuntimeRig(def));
                if (def.isMelee && _knifeDef == null)
                    _knifeDef = def;
            }

            if (_knifeDef != null && _knifeDef.gunPrefab != null)
            {
                var qRoot = new GameObject("QuickKnifePivot");
                qRoot.transform.SetParent(transform, false);
                qRoot.transform.localPosition = new Vector3(0.32f, -0.26f, 0.45f);
                var kInst = Instantiate(_knifeDef.gunPrefab, qRoot.transform, false);
                kInst.transform.localPosition = Vector3.zero;
                kInst.transform.localRotation = Quaternion.Euler(-18f, -15f, 18f);
                foreach (var r in kInst.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;
                qRoot.SetActive(false);
                _quickKnifePivot = qRoot.transform;
            }
        }

        void Start()
        {
            if (_rigs.Count > 0)
            {
                int idx = Mathf.Clamp(startingSlotIndex, 0, _rigs.Count - 1);
                EquipImmediate(idx);
            }
        }

        void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;
            if (_active == null) return;

            HandleSwitchInput();
            HandleAimAndFireInput();
            UpdateCameraFov();
            UpdateViewModel();
        }

        public void NotifyHit(bool critical) => HitConfirmed?.Invoke(critical);

        RuntimeWeapon BuildRuntimeRig(WeaponDefinition def)
        {
            var rigRoot = new GameObject($"Rig_{def.weaponId}");
            rigRoot.transform.SetParent(transform, false);

            if (def.isMelee)
            {
                var pivot = new GameObject("KnifePivot");
                pivot.transform.SetParent(rigRoot.transform, false);
                pivot.transform.localPosition = new Vector3(0.28f, -0.22f, 0.48f);
                pivot.transform.localRotation = Quaternion.Euler(-14f, -20f, 12f);

                if (def.gunPrefab != null)
                {
                    var kInst = Instantiate(def.gunPrefab, pivot.transform, false);
                    kInst.name = def.gunPrefab.name;
                    kInst.transform.localPosition = Vector3.zero;
                    kInst.transform.localRotation = Quaternion.identity;
                    foreach (var r in kInst.GetComponentsInChildren<Renderer>(true))
                        r.shadowCastingMode = ShadowCastingMode.Off;
                }

                rigRoot.SetActive(false);
                return new RuntimeWeapon
                {
                    def = def,
                    root = rigRoot,
                    meleePivot = pivot.transform,
                    currentAmmo = 0,
                    reserveAmmo = 0
                };
            }

            var armsInst = Instantiate(armsPrefab, rigRoot.transform, false);
            armsInst.name = "FP_Arms";
            armsInst.transform.localPosition = def.armsLocalOffset;
            armsInst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var armsArmature = armsInst.transform.Find("Arms_Armature").gameObject;
            if (!armsArmature.TryGetComponent<Animator>(out var armsAnim))
                armsAnim = armsArmature.AddComponent<Animator>();
            armsAnim.runtimeAnimatorController = def.armsController;
            armsAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var r in armsInst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }

            Animator gunAnim = null;
            Transform muzzleParent = armsInst.transform;

            if (def.gunPrefab != null)
            {
                var handR = armsArmature.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_item_r");
                var gunInst = Instantiate(def.gunPrefab, handR, false);
                gunInst.name = def.gunPrefab.name;
                gunInst.transform.localPosition = Vector3.zero;
                gunInst.transform.localRotation = Quaternion.identity;
                muzzleParent = gunInst.transform;

                var gunArmature = gunInst.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name.EndsWith("_Armature"));
                if (gunArmature != null)
                {
                    if (!gunArmature.TryGetComponent<Animator>(out gunAnim))
                        gunAnim = gunArmature.gameObject.AddComponent<Animator>();
                    gunAnim.runtimeAnimatorController = def.gunController;
                    gunAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                    if (def.additionalMeshesPrefab != null && !string.IsNullOrEmpty(def.magazineChildName))
                    {
                        var magBone = gunArmature.GetComponentsInChildren<Transform>(true)
                            .FirstOrDefault(t => t.name == "Magazine");
                        var magSrc = def.additionalMeshesPrefab.transform.Find(def.magazineChildName);
                        if (magBone != null && magSrc != null)
                        {
                            var magObj = Instantiate(magSrc.gameObject, magBone, false);
                            magObj.name = "Magazine_Mesh";
                            magObj.transform.localPosition = Vector3.zero;
                            magObj.transform.localRotation = Quaternion.identity;
                        }
                    }
                }

                foreach (var r in gunInst.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }
            }

            var muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(muzzleParent, false);
            muzzle.transform.localPosition = def.muzzleLocalOffset;
            muzzle.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            var eject = new GameObject("EjectPoint");
            eject.transform.SetParent(muzzleParent, false);
            eject.transform.localPosition = new Vector3(def.muzzleLocalOffset.x * 0.25f, def.muzzleLocalOffset.y + 0.02f, 0.03f);

            // Multi-plane CoD-style muzzle flash + dynamic light
            var flashRoot = new GameObject("MuzzleFlash");
            flashRoot.transform.SetParent(muzzle.transform, false);
            if (muzzleFlashMaterial != null)
            {
                float s = def.muzzleFlashScale * 1.1f;
                // Front star quad
                CreateFlashQuad(flashRoot.transform, "FlashStar", new Vector3(0f, 0f, 0.04f), Vector3.zero, new Vector3(s, s, s), muzzleFlashMaterial);
                // Crossed side-jet compensator planes
                CreateFlashQuad(flashRoot.transform, "FlashJetH", new Vector3(0f, 0f, 0.11f), new Vector3(0f, 90f, 0f), new Vector3(s * 1.35f, s * 0.6f, s), muzzleFlashMaterial);
                CreateFlashQuad(flashRoot.transform, "FlashJetV", new Vector3(0f, 0f, 0.11f), new Vector3(90f, 0f, 90f), new Vector3(s * 1.35f, s * 0.6f, s), muzzleFlashMaterial);
            }
            var mLight = flashRoot.AddComponent<Light>();
            mLight.type = LightType.Point;
            mLight.color = new Color(1f, 0.68f, 0.26f);
            mLight.range = 5.5f;
            mLight.intensity = 3.8f;
            flashRoot.SetActive(false);

            rigRoot.SetActive(false);

            return new RuntimeWeapon
            {
                def = def,
                root = rigRoot,
                armsAnimator = armsAnim,
                gunAnimator = gunAnim,
                muzzlePoint = muzzle.transform,
                ejectPoint = eject.transform,
                muzzleFlash = flashRoot.transform,
                muzzleLight = mLight,
                currentAmmo = def.magazineSize,
                reserveAmmo = def.startingReserve
            };
        }

        static void CreateFlashQuad(Transform parent, string name, Vector3 pos, Vector3 rotEuler, Vector3 scale, Material mat)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = pos;
            quad.transform.localRotation = Quaternion.Euler(rotEuler);
            quad.transform.localScale = scale;
            Destroy(quad.GetComponent<Collider>());
            var qr = quad.GetComponent<Renderer>();
            qr.sharedMaterial = mat;
            qr.shadowCastingMode = ShadowCastingMode.Off;
        }

        void HandleSwitchInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) SwitchTo(0);
                else if (kb.digit2Key.wasPressedThisFrame) SwitchTo(1);
                else if (kb.digit3Key.wasPressedThisFrame) SwitchTo(2);
                else if (kb.digit4Key.wasPressedThisFrame) SwitchTo(3);
                else if (kb.digit5Key.wasPressedThisFrame) SwitchTo(4);
                else if (kb.fKey.wasPressedThisFrame) TryQuickMelee();
                else if (kb.qKey.wasPressedThisFrame && _rigs.Count > 1)
                    SwitchTo(_previousIndex != _activeIndex ? _previousIndex : (_activeIndex + 1) % _rigs.Count);
            }

            var mouse = Mouse.current;
            if (mouse != null && _rigs.Count > 1)
            {
                float scroll = mouse.scroll.y.ReadValue();
                if (scroll > 0.1f)
                    SwitchTo((_activeIndex + 1) % _rigs.Count);
                else if (scroll < -0.1f)
                    SwitchTo((_activeIndex - 1 + _rigs.Count) % _rigs.Count);
            }
        }

        public bool SwitchTo(int index)
        {
            if (index < 0 || index >= _rigs.Count || index == _activeIndex)
                return false;

            if (_reloadRoutine != null)
            {
                StopCoroutine(_reloadRoutine);
                _reloadRoutine = null;
            }
            _isReloading = false;
            _reloadProgress = 0f;
            _isAiming = false;
            _spreadKick = 0f;
            _recoilOffset = Vector3.zero;
            if (_active?.muzzleFlash != null) _active.muzzleFlash.gameObject.SetActive(false);

            _previousIndex = _activeIndex >= 0 ? _activeIndex : 0;
            EquipImmediate(index);
            GameAudio.Instance?.PlayUiClick();
            return true;
        }

        void EquipImmediate(int index)
        {
            if (_active != null) _active.root.SetActive(false);
            _activeIndex = index;
            _active = _rigs[index];
            _active.root.SetActive(true);
            ApplyViewVisibility(_active);
            _nextFireTime = Time.time + 0.18f;

            _active.armsAnimator?.Rebind();
            _active.armsAnimator?.SetBool("Aiming", false);
            _active.gunAnimator?.Rebind();

            WeaponSwitched?.Invoke(_activeIndex, _active.def);
            AmmoChanged?.Invoke(_active.currentAmmo, _active.reserveAmmo, false);
        }

        public void SetFirstPersonVisible(bool visible)
        {
            _firstPersonVisible = visible;
            if (_active != null) ApplyViewVisibility(_active);
        }

        void ApplyViewVisibility(RuntimeWeapon rig)
        {
            if (rig?.root == null) return;
            foreach (var r in rig.root.GetComponentsInChildren<Renderer>(true))
                r.enabled = _firstPersonVisible;
        }

        void HandleAimAndFireInput()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (IsMeleeActive)
            {
                _isAiming = false;
                if (mouse != null && !_isMeleeSwinging && Time.time >= _nextFireTime)
                {
                    if (mouse.leftButton.wasPressedThisFrame)
                        TryMeleeAttack(_active.def, heavyThrust: false, isQuickMelee: false);
                    else if (mouse.rightButton.wasPressedThisFrame)
                        TryMeleeAttack(_active.def, heavyThrust: true, isQuickMelee: false);
                }
                return;
            }

            _isAiming = mouse != null && mouse.rightButton.isPressed && !_isReloading;
            _active.armsAnimator?.SetBool("Aiming", _isAiming);

            if (kb != null && kb.rKey.wasPressedThisFrame)
                TryStartReload();

            if (mouse != null && !_isReloading && Time.time >= _nextFireTime)
            {
                bool trigger = _active.def.fireMode == FireMode.FullAuto
                    ? mouse.leftButton.isPressed
                    : mouse.leftButton.wasPressedThisFrame;
                if (trigger)
                    TryFire();
            }
        }

        public bool TryFire()
        {
            if (_active == null || _isReloading || Time.time < _nextFireTime)
                return false;

            if (_active.def.isMelee)
                return TryMeleeAttack(_active.def, heavyThrust: false, isQuickMelee: false);

            var def = _active.def;
            if (_active.currentAmmo <= 0)
            {
                TryStartReload();
                return false;
            }

            _nextFireTime = Time.time + def.fireInterval;
            _active.currentAmmo--;
            AmmoChanged?.Invoke(_active.currentAmmo, _active.reserveAmmo, _isReloading);

            GameAudio.Instance?.PlayWeaponShot(def.audioPitch, def.audioGain);
            _recoilOffset += new Vector3(0f, 0.004f, -def.viewmodelRecoilKick);
            _spreadKick = Mathf.Min(1f, _spreadKick + (def.fireMode == FireMode.FullAuto ? 0.25f : 0.55f));

            if (player != null)
            {
                float adsFactor = _isAiming ? 0.65f : 1f;
                float yawKick = UnityEngine.Random.Range(-def.cameraRecoilYaw, def.cameraRecoilYaw) * adsFactor;
                player.AddRecoilKick(yawKick, def.cameraRecoilPitch * adsFactor);
                player.bodyController?.TriggerFire();
            }

            TriggerMuzzleFlash();
            _active.armsAnimator?.SetTrigger("Fire");
            _active.gunAnimator?.SetTrigger("Fire");

            Camera cam = Camera.main;
            Vector3 origin = cam != null ? cam.transform.position : transform.position;
            SquadCoordinator.Instance?.NotifyGunshot(origin, 26f);
            Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
            Vector3 muzzleOrigin = (_firstPersonVisible && _active.muzzlePoint != null)
                ? _active.muzzlePoint.position
                : (player?.bodyController?.GetWorldMuzzlePosition() ?? (origin + forward * 0.6f));

            // Muzzle smoke + shell ejection
            VfxPool.Instance?.SpawnBurst(muzzleOrigin, Palette.WithAlpha(Palette.TextMuted, 0.45f), 3, 0.35f, 0.65f);
            if (_firstPersonVisible && _active.ejectPoint != null && def.shellMesh != null && cam != null)
                VfxPool.Instance?.SpawnShell(_active.ejectPoint.position, cam.transform.right, cam.transform.up, cam.transform.forward, def.shellMesh);

            float spreadDeg = (_isAiming ? def.adsSpreadDegrees : def.hipSpreadDegrees) + _spreadKick * 1.1f;

            for (int p = 0; p < Mathf.Max(1, def.pelletsPerShot); p++)
            {
                Vector3 dir = ApplySpread(forward, spreadDeg);
                VfxPool.Instance?.SpawnBullet(
                    origin,
                    muzzleOrigin,
                    dir,
                    def.muzzleVelocity,
                    def.bulletGravityScale,
                    def.damage,
                    def.critMultiplier,
                    true,
                    def.projectileMesh,
                    Palette.PickupAmmo);
            }

            if (_active.currentAmmo == 0 && _active.reserveAmmo > 0)
                TryStartReload();

            return true;
        }

        public bool TryQuickMelee()
        {
            if (_knifeDef == null || _isMeleeSwinging || Time.time < _nextFireTime)
                return false;
            if (IsMeleeActive)
                return TryMeleeAttack(_active.def, heavyThrust: false, isQuickMelee: false);
            return TryMeleeAttack(_knifeDef, heavyThrust: false, isQuickMelee: true);
        }

        bool TryMeleeAttack(WeaponDefinition def, bool heavyThrust, bool isQuickMelee)
        {
            if (def == null || _isMeleeSwinging) return false;
            _nextFireTime = Time.time + (heavyThrust ? def.fireInterval * 1.45f : def.fireInterval);
            if (_meleeRoutine != null) StopCoroutine(_meleeRoutine);
            _meleeRoutine = StartCoroutine(MeleeSlashCoroutine(def, heavyThrust, isQuickMelee));
            return true;
        }

        IEnumerator MeleeSlashCoroutine(WeaponDefinition def, bool heavyThrust, bool isQuickMelee)
        {
            _isMeleeSwinging = true;
            _slashCombo = (_slashCombo + 1) % 2;
            GameAudio.Instance?.PlayKnifeSlash();
            player?.bodyController?.TriggerFire();

            Transform pivot = isQuickMelee ? _quickKnifePivot : _active?.meleePivot;
            if (isQuickMelee && _quickKnifePivot != null)
            {
                _quickKnifePivot.gameObject.SetActive(_firstPersonVisible);
                _recoilOffset += new Vector3(0f, -0.18f, -0.06f);
            }

            Vector3 basePos = isQuickMelee ? new Vector3(0.32f, -0.26f, 0.45f) : new Vector3(0.28f, -0.22f, 0.48f);
            Quaternion baseRot = isQuickMelee ? Quaternion.Euler(-18f, -15f, 18f) : Quaternion.Euler(-14f, -20f, 12f);

            Vector3 strikePos = heavyThrust
                ? new Vector3(0.08f, -0.14f, 0.72f)
                : (_slashCombo == 0 ? new Vector3(-0.22f, -0.16f, 0.62f) : new Vector3(0.18f, -0.10f, 0.64f));
            Quaternion strikeRot = heavyThrust
                ? Quaternion.Euler(4f, 0f, -12f)
                : (_slashCombo == 0 ? Quaternion.Euler(28f, -85f, 65f) : Quaternion.Euler(-18f, 60f, -55f));

            float windup = 0.08f;
            float recovery = heavyThrust ? 0.30f : 0.22f;

            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / windup);
                if (pivot != null)
                {
                    pivot.localPosition = Vector3.Lerp(basePos, strikePos, k * k);
                    pivot.localRotation = Quaternion.Slerp(baseRot, strikeRot, k * k);
                }
                yield return null;
            }

            PerformMeleeStrike(def, heavyThrust);

            for (float t = 0f; t < recovery; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / recovery);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                if (pivot != null)
                {
                    pivot.localPosition = Vector3.Lerp(strikePos, basePos, ease);
                    pivot.localRotation = Quaternion.Slerp(strikeRot, baseRot, ease);
                }
                yield return null;
            }

            if (pivot != null)
            {
                pivot.localPosition = basePos;
                pivot.localRotation = baseRot;
            }
            if (isQuickMelee && _quickKnifePivot != null)
                _quickKnifePivot.gameObject.SetActive(false);

            _isMeleeSwinging = false;
            _meleeRoutine = null;
        }

        void PerformMeleeStrike(WeaponDefinition def, bool heavyThrust)
        {
            Camera cam = Camera.main;
            Vector3 origin = cam != null ? cam.transform.position : transform.position;
            Vector3 fwd = cam != null ? cam.transform.forward : transform.forward;
            float reach = heavyThrust ? def.meleeRange * 1.15f : def.meleeRange;

            // Check direct wall occlusion first so melee never hits through solid walls
            float wallDist = reach;
            bool hitWall = false;
            RaycastHit wallHit = default;
            if (Physics.Raycast(origin, fwd, out var rh, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (rh.collider.GetComponentInParent<FPSController>() == null && rh.collider.GetComponentInParent<EnemyTarget>() == null)
                {
                    wallDist = rh.distance;
                    hitWall = true;
                    wallHit = rh;
                }
            }

            var hits = Physics.SphereCastAll(origin, def.meleeRadius, fwd, wallDist, ~0, QueryTriggerInteraction.Ignore);
            EnemyTarget bestEnemy = null;
            RaycastHit bestHit = default;
            float bestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.GetComponentInParent<FPSController>() != null) continue;
                var enemy = h.collider.GetComponentInParent<EnemyTarget>();
                if (enemy != null && enemy.IsAlive && h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestEnemy = enemy;
                    bestHit = h;
                }
            }

            if (bestEnemy != null)
            {
                bool stealthBackstab = bestEnemy.IsVulnerableToBackstab(fwd);
                float dmg = stealthBackstab ? def.backstabDamage : (heavyThrust ? def.damage * 1.45f : def.damage);
                bestEnemy.TakeDamage(dmg, bestHit.point, bestHit.normal, stealthBackstab);
                GameAudio.Instance?.PlayKnifeHit(stealthBackstab);
                NotifyHit(stealthBackstab);
                VfxPool.Instance?.SpawnBurst(
                    bestHit.point + bestHit.normal * 0.05f,
                    stealthBackstab ? Palette.HitConfirm : Palette.EnemyCore,
                    stealthBackstab ? 14 : 9,
                    1.15f,
                    1.0f);
                if (stealthBackstab && !bestEnemy.IsAlive && GameShell.Instance != null)
                    GameShell.Instance.ShowBannerToast("STEALTH TAKEDOWN", Palette.WeaponAccent);
                player?.AddRecoilKick(UnityEngine.Random.Range(-0.4f, 0.4f), -0.8f);
                return;
            }

            if (hitWall)
            {
                GameAudio.Instance?.PlayKnifeWallClink();
                VfxPool.Instance?.SpawnBurst(wallHit.point + wallHit.normal * 0.04f, Palette.HitConfirm, 6, 0.7f, 0.55f);
            }
        }

        public void TryStartReload()
        {
            if (_active == null || _active.def.isMelee || _isReloading || _active.currentAmmo >= _active.def.magazineSize || _active.reserveAmmo <= 0)
                return;
            _reloadRoutine = StartCoroutine(ReloadCoroutine());
        }

        public void AddAmmoToActiveOrAll(int amount)
        {
            if (_active == null) return;
            _active.reserveAmmo += amount;
            for (int i = 0; i < _rigs.Count; i++)
            {
                if (i != _activeIndex)
                    _rigs[i].reserveAmmo += Mathf.Max(4, _rigs[i].def.pickupAmmoAmount / 2);
            }
            AmmoChanged?.Invoke(_active.currentAmmo, _active.reserveAmmo, _isReloading);
        }

        IEnumerator ReloadCoroutine()
        {
            _isReloading = true;
            _isAiming = false;
            _reloadProgress = 0f;
            _active.armsAnimator?.SetBool("Aiming", false);
            AmmoChanged?.Invoke(_active.currentAmmo, _active.reserveAmmo, true);
            GameAudio.Instance?.PlayReload();
            _active.armsAnimator?.SetTrigger("Reload");
            _active.gunAnimator?.SetTrigger("Reload");

            float dur = _active.def.reloadDuration;
            for (float elapsed = 0f; elapsed < dur; elapsed += Time.deltaTime)
            {
                _reloadProgress = Mathf.Clamp01(elapsed / dur);
                yield return null;
            }

            int needed = _active.def.magazineSize - _active.currentAmmo;
            int loaded = Mathf.Min(needed, _active.reserveAmmo);
            _active.currentAmmo += loaded;
            _active.reserveAmmo -= loaded;
            _isReloading = false;
            _reloadProgress = 0f;
            AmmoChanged?.Invoke(_active.currentAmmo, _active.reserveAmmo, false);
            _reloadRoutine = null;
        }

        void TriggerMuzzleFlash()
        {
            if (_active?.muzzleFlash == null || !_firstPersonVisible) return;
            _active.muzzleFlash.gameObject.SetActive(true);
            _active.muzzleFlash.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            _active.muzzleFlash.localScale = Vector3.one * UnityEngine.Random.Range(0.95f, 1.35f);
            if (_active.muzzleLight != null) _active.muzzleLight.intensity = UnityEngine.Random.Range(3.6f, 4.8f);
            _flashTimer = 0.065f;
        }

        void UpdateCameraFov()
        {
            var cam = Camera.main;
            if (cam == null || _active == null) return;
            float baseTarget = _isAiming ? _active.def.adsFov : baseFov;
            float stuntBonus = player != null ? player.FovBonus * (_isAiming ? 0.25f : 1f) : 0f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseTarget + stuntBonus, Time.deltaTime * _active.def.adsSpeed);
        }

        void UpdateViewModel()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f && _active.muzzleFlash != null)
                    _active.muzzleFlash.gameObject.SetActive(false);
            }

            _spreadKick = Mathf.MoveTowards(_spreadKick, 0f, Time.deltaTime * 3.8f);
            _recoilOffset = Vector3.Lerp(_recoilOffset, Vector3.zero, Time.deltaTime * 18f);

            float speedN = player != null && player.IsGrounded ? player.NormalizedSpeed : 0f;
            _active.armsAnimator?.SetFloat("Speed", speedN);

            Vector2 lookDelta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            float aimSwayMul = _isAiming ? 0.35f : 1f;
            Vector3 sway = new Vector3(
                Mathf.Clamp(-lookDelta.x * 0.0005f, -swayAmount, swayAmount),
                Mathf.Clamp(-lookDelta.y * 0.0005f, -swayAmount, swayAmount),
                0f) * aimSwayMul;

            Vector3 bob = Vector3.zero;
            if (speedN > 0.05f && !_isAiming)
            {
                _bobPhase += Time.deltaTime * (7f + speedN * 5f);
                bob.x = Mathf.Cos(_bobPhase * 0.5f) * 0.006f * speedN;
                bob.y = Mathf.Sin(_bobPhase) * 0.005f * speedN;
            }

            Transform rigT = _active.root.transform;
            rigT.localPosition = Vector3.Lerp(rigT.localPosition, sway + bob + _recoilOffset, Time.deltaTime * 18f);
        }

        static Vector3 ApplySpread(Vector3 dir, float spreadDegrees)
        {
            if (spreadDegrees <= 0.001f) return dir;
            float rad = spreadDegrees * Mathf.Deg2Rad;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * Mathf.Tan(rad);
            Quaternion rot = Quaternion.LookRotation(dir);
            return (rot * new Vector3(offset.x, offset.y, 1f)).normalized;
        }
    }
}
