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
        public float knifeIdleTriggerSeconds = 7f;

        [Header("Tactical Heal Syringe")]
        public GameObject healSyringePrefab;
        public float syringeHealAmount = 55f;
        public float syringeHealDuration = 1.15f;
        public float syringeCooldown = 16f;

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
            public Transform meleeArmPivot;
            public Transform meleeKnifePivot;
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
        Coroutine _knifeIdleRoutine;
        bool _isMeleeSwinging;
        bool _isKnifeIdleTricking;
        float _knifeIdleTimer;
        int _slashCombo;
        GameObject _quickKnifeRoot;
        Transform _quickKnifeArmPivot;
        Transform _quickKnifeBladePivot;
        WeaponDefinition _knifeDef;
        GameObject _syringeRigRoot;
        Transform _syringeArmPivot;
        Transform _syringeItemPivot;
        Animator _syringeAnimator;
        GameObject _climbRigRoot;
        Transform _climbArmPivot;
        Animator _climbAnimator;
        Coroutine _climbRoutine;
        Vector3 _jumpWepPos;
        Vector3 _jumpWepRot;
        bool _isUsingSyringe;
        float _syringeCooldownTimer;
        Coroutine _syringeRoutine;
        Coroutine _healOverTimeRoutine;
        bool _firstPersonVisible = true;
        float _scopeBlend;
        bool _isHighZoom;
        bool _isHoldingBreath;
        float _breathRemaining = 4f;
        const float MaxBreathSeconds = 4f;
        bool _forcedScope;
        bool _wasClassicHidden;
        float _defaultNearClip = 0.05f;
        bool _capturedNearClip;

        static readonly Vector3 KnifeGripLocalPos = new Vector3(0.00f, -0.04f, -0.02f);
        static readonly Quaternion KnifeGripLocalRot = Quaternion.Euler(0f, -35f, 18f);
        static readonly Vector3 SyringeGripLocalPos = new Vector3(0.01f, -0.02f, 0.01f);
        static readonly Quaternion SyringeGripLocalRot = Quaternion.Euler(0f, -15f, -42f);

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
        public bool IsKnifeIdleTricking => _isKnifeIdleTricking;
        public float ActiveMoveSpeedMultiplier => _active?.def != null ? _active.def.moveSpeedMultiplier : 1f;
        public bool IsSniperActive => _active?.def != null && _active.def.useScopeOverlay;
        public SniperScopeStyle ActiveScopeStyle => _active?.def != null ? _active.def.scopeStyle : SniperScopeStyle.WarzoneOpenHousing;
        public float ScopeBlend => _scopeBlend;
        public bool IsScopedIn => IsSniperActive && _scopeBlend > 0.72f;
        public bool IsHighZoom => _isHighZoom;
        public bool IsHoldingBreath => _isHoldingBreath;
        public float BreathRemaining01 => Mathf.Clamp01(_breathRemaining / MaxBreathSeconds);
        public float CurrentZoomFactor => IsSniperActive ? (baseFov / Mathf.Max(6f, _isHighZoom ? _active.def.scopeAltZoomFov : _active.def.scopeZoomFov)) : 1f;
        public float CurrentLookSensitivityMultiplier => IsScopedIn ? (_isHighZoom ? _active.def.scopeSensitivityMultiplier * 0.62f : _active.def.scopeSensitivityMultiplier) : (_isAiming ? 0.65f : 1f);
        public bool IsUsingSyringe => _isUsingSyringe;
        public float SyringeCooldownRemaining => Mathf.Max(0f, _syringeCooldownTimer);
        public float SyringeCooldownDuration => syringeCooldown;
        public float SyringeCooldownNormalized => syringeCooldown > 0.01f ? Mathf.Clamp01(1f - _syringeCooldownTimer / syringeCooldown) : 1f;
        public bool IsSyringeReady => _syringeCooldownTimer <= 0.01f;
        public bool CanUseSyringe => !_isUsingSyringe && !_isMeleeSwinging && IsSyringeReady && player != null && player.CurrentHealth < player.maxHealth - 0.5f;

        public void ForceScopeForVerification(bool scoped, bool highZoom = false)
        {
            _forcedScope = scoped;
            _isHighZoom = highZoom;
            if (!scoped)
            {
                _scopeBlend = 0f;
                player?.SetScopeSway(0f, 0f);
                if (_active != null) ApplyViewVisibility(_active);
            }
        }

        public event Action<int, WeaponDefinition> WeaponSwitched;
        public event Action<int, int, bool> AmmoChanged;
        public event Action<bool> HitConfirmed;
        public event Action SyringeInjected;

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

            if (_knifeDef != null && _knifeDef.gunPrefab != null && armsPrefab != null)
            {
                var qRoot = new GameObject("QuickKnifeRig");
                qRoot.transform.SetParent(transform, false);
                var qArms = Instantiate(armsPrefab, qRoot.transform, false);
                qArms.name = "FP_Arms_QuickKnife";
                qArms.transform.localPosition = _knifeDef.armsLocalOffset;
                qArms.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                var qArmature = qArms.transform.Find("Arms_Armature").gameObject;
                if (!qArmature.TryGetComponent<Animator>(out var qAnim))
                    qAnim = qArmature.AddComponent<Animator>();
                qAnim.runtimeAnimatorController = _knifeDef.armsController;
                qAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                foreach (var r in qArms.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }
                AttachTacticalWristGear(qArmature.transform);

                var qHandR = qArmature.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_item_r");
                var qBladePivot = new GameObject("KnifeGripPivot");
                qBladePivot.transform.SetParent(qHandR, false);
                qBladePivot.transform.localPosition = KnifeGripLocalPos;
                qBladePivot.transform.localRotation = KnifeGripLocalRot;

                var kInst = Instantiate(_knifeDef.gunPrefab, qBladePivot.transform, false);
                kInst.transform.localPosition = Vector3.zero;
                kInst.transform.localRotation = Quaternion.identity;
                foreach (var r in kInst.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;

                qRoot.SetActive(false);
                _quickKnifeRoot = qRoot;
                _quickKnifeArmPivot = qArms.transform;
                _quickKnifeBladePivot = qBladePivot.transform;
            }

            BuildHealSyringeRig();
            BuildClimbArmsRig();
        }

        void BuildClimbArmsRig()
        {
            if (armsPrefab == null) return;
            var cRoot = new GameObject("ClimbArmsRig");
            cRoot.transform.SetParent(transform, false);
            var cArms = Instantiate(armsPrefab, cRoot.transform, false);
            cArms.name = "FP_Arms_Climb";
            cArms.transform.localPosition = _knifeDef != null ? _knifeDef.armsLocalOffset : new Vector3(0.06f, -0.02f, -0.04f);
            cArms.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var cArmature = cArms.transform.Find("Arms_Armature").gameObject;
            if (!cArmature.TryGetComponent<Animator>(out var cAnim))
                cAnim = cArmature.AddComponent<Animator>();
            if (_knifeDef != null && _knifeDef.armsController != null)
                cAnim.runtimeAnimatorController = _knifeDef.armsController;
            else if (loadout.Count > 0 && loadout[0] != null)
                cAnim.runtimeAnimatorController = loadout[0].armsController;
            cAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var r in cArms.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            AttachTacticalWristGear(cArmature.transform);

            cRoot.SetActive(false);
            _climbRigRoot = cRoot;
            _climbArmPivot = cArms.transform;
            _climbAnimator = cAnim;
        }

        void BuildHealSyringeRig()
        {
            if (armsPrefab == null) return;
            var prefab = healSyringePrefab != null ? healSyringePrefab : Resources.Load<GameObject>("Items/HealSyringe");
            if (prefab == null) return;

            var sRoot = new GameObject("HealSyringeRig");
            sRoot.transform.SetParent(transform, false);
            var sArms = Instantiate(armsPrefab, sRoot.transform, false);
            sArms.name = "FP_Arms_Syringe";
            Vector3 basePos = _knifeDef != null
                ? _knifeDef.armsLocalOffset
                : (loadout.Count > 0 && loadout[0] != null ? loadout[0].armsLocalOffset : new Vector3(0f, -1.48f, 0f));
            sArms.transform.localPosition = basePos;
            sArms.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var sArmature = sArms.transform.Find("Arms_Armature").gameObject;
            if (!sArmature.TryGetComponent<Animator>(out var sAnim))
                sAnim = sArmature.AddComponent<Animator>();
            if (_knifeDef != null && _knifeDef.armsController != null)
                sAnim.runtimeAnimatorController = _knifeDef.armsController;
            else if (loadout.Count > 0 && loadout[0] != null)
                sAnim.runtimeAnimatorController = loadout[0].armsController;
            sAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var r in sArms.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            AttachTacticalWristGear(sArmature.transform);

            var sHandR = sArmature.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_item_r");
            var sPivot = new GameObject("SyringeGripPivot");
            sPivot.transform.SetParent(sHandR, false);
            sPivot.transform.localPosition = SyringeGripLocalPos;
            sPivot.transform.localRotation = SyringeGripLocalRot;

            var sInst = Instantiate(prefab, sPivot.transform, false);
            sInst.name = "HealSyringeModel";
            sInst.transform.localPosition = Vector3.zero;
            sInst.transform.localRotation = Quaternion.identity;
            sInst.transform.localScale = Vector3.one * 1.35f;
            foreach (var r in sInst.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = ShadowCastingMode.Off;

            var sLight = sInst.AddComponent<Light>();
            sLight.type = LightType.Point;
            sLight.color = new Color(0.20f, 0.92f, 0.65f);
            sLight.range = 0.85f;
            sLight.intensity = 1.2f;

            sRoot.SetActive(false);
            _syringeRigRoot = sRoot;
            _syringeArmPivot = sArms.transform;
            _syringeItemPivot = sPivot.transform;
            _syringeAnimator = sAnim;
        }

        void Start()
        {
            if (player != null)
            {
                player.Jumped += OnPlayerJumped;
                player.Landed += OnPlayerLanded;
                player.VaultStarted += OnPlayerVaultStarted;
            }

            if (_rigs.Count > 0)
            {
                int idx = Mathf.Clamp(startingSlotIndex, 0, _rigs.Count - 1);
                EquipImmediate(idx);
            }
        }

        void OnDestroy()
        {
            if (player != null)
            {
                player.Jumped -= OnPlayerJumped;
                player.Landed -= OnPlayerLanded;
                player.VaultStarted -= OnPlayerVaultStarted;
            }
        }

        void OnPlayerJumped()
        {
            _jumpWepPos += new Vector3(0f, -0.052f, -0.018f);
            _jumpWepRot += new Vector3(0f, 0f, -6.5f);
        }

        void OnPlayerLanded(float impact)
        {
            _jumpWepPos += new Vector3(0f, -Mathf.Lerp(0.045f, 0.105f, impact), -0.025f * impact);
            _jumpWepRot += new Vector3(Mathf.Lerp(2f, 5f, impact), 0f, Mathf.Lerp(5f, 11f, impact));
        }

        void OnPlayerVaultStarted(bool isHighMantle)
        {
            if (_isUsingSyringe) return;
            CancelKnifeIdleTrick();
            _isAiming = false;
            _scopeBlend = 0f;
            _forcedScope = false;
            player?.SetScopeSway(0f, 0f);
            if (_climbRoutine != null) StopCoroutine(_climbRoutine);
            _climbRoutine = StartCoroutine(ClimbAnimationCoroutine(isHighMantle));
        }

        IEnumerator ClimbAnimationCoroutine(bool isHighMantle)
        {
            if (_active?.root != null)
            {
                Transform wt = _active.root.transform;
                Vector3 wStart = wt.localPosition;
                Vector3 wDip = wStart + new Vector3(0f, -0.24f, -0.05f);
                for (float t = 0f; t < 0.07f; t += Time.deltaTime)
                {
                    wt.localPosition = Vector3.Lerp(wStart, wDip, t / 0.07f);
                    yield return null;
                }
                _active.root.SetActive(false);
                wt.localPosition = Vector3.zero;
            }

            bool hasRig = _climbRigRoot != null && _climbArmPivot != null;
            if (hasRig)
            {
                _climbRigRoot.SetActive(_firstPersonVisible);
                _climbAnimator?.Rebind();
                _climbAnimator?.Update(0f);
            }

            Vector3 basePos = _knifeDef != null ? _knifeDef.armsLocalOffset : new Vector3(0.06f, -0.02f, -0.04f);
            Vector3 enterPos = basePos + new Vector3(0.02f, -0.18f, -0.04f);
            Vector3 grabPos = basePos + new Vector3(-0.02f, isHighMantle ? 0.17f : 0.12f, 0.10f);
            Vector3 pullPos = basePos + new Vector3(-0.02f, -0.11f, 0.02f);
            Vector3 exitPos = basePos + new Vector3(0.02f, -0.24f, -0.06f);

            Quaternion enterRot = Quaternion.Euler(0f, 90f, 14f);
            Quaternion grabRot = Quaternion.Euler(0f, 90f, isHighMantle ? -22f : -16f);
            Quaternion pullRot = Quaternion.Euler(0f, 90f, 14f);
            Quaternion exitRot = Quaternion.Euler(0f, 90f, 26f);

            while (player != null && player.IsVaulting)
            {
                float p = player.VaultProgress;
                if (hasRig)
                {
                    if (p < 0.28f)
                    {
                        float k = EaseSmooth(p / 0.28f);
                        _climbArmPivot.localPosition = Vector3.Lerp(enterPos, grabPos, k);
                        _climbArmPivot.localRotation = Quaternion.Slerp(enterRot, grabRot, k);
                    }
                    else if (p < 0.72f)
                    {
                        float k = EaseSmooth((p - 0.28f) / 0.44f);
                        _climbArmPivot.localPosition = Vector3.Lerp(grabPos, pullPos, k);
                        _climbArmPivot.localRotation = Quaternion.Slerp(grabRot, pullRot, k);
                    }
                    else
                    {
                        float k = EaseSmooth((p - 0.72f) / 0.28f);
                        _climbArmPivot.localPosition = Vector3.Lerp(pullPos, exitPos, k);
                        _climbArmPivot.localRotation = Quaternion.Slerp(pullRot, exitRot, k);
                    }
                }
                yield return null;
            }

            if (_climbRigRoot != null)
                _climbRigRoot.SetActive(false);

            if (!_isUsingSyringe && _active?.root != null)
            {
                _active.root.SetActive(true);
                ApplyViewVisibility(_active);
                Transform wt = _active.root.transform;
                Vector3 wLow = new Vector3(0f, -0.20f, -0.05f);
                for (float t = 0f; t < 0.16f; t += Time.deltaTime)
                {
                    float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.16f), 3f);
                    wt.localPosition = Vector3.Lerp(wLow, Vector3.zero, k);
                    yield return null;
                }
                wt.localPosition = Vector3.zero;
            }
            _climbRoutine = null;
        }

        void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;
            if (_active == null) return;

            if (_syringeCooldownTimer > 0f)
                _syringeCooldownTimer = Mathf.Max(0f, _syringeCooldownTimer - Time.deltaTime);

            HandleSwitchInput();
            HandleAimAndFireInput();
            UpdateSniperScope();
            UpdateKnifeIdleTrick();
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
                var kArms = Instantiate(armsPrefab, rigRoot.transform, false);
                kArms.name = "FP_Arms";
                kArms.transform.localPosition = def.armsLocalOffset;
                kArms.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                var kArmature = kArms.transform.Find("Arms_Armature").gameObject;
                if (!kArmature.TryGetComponent<Animator>(out var kAnim))
                    kAnim = kArmature.AddComponent<Animator>();
                kAnim.runtimeAnimatorController = def.armsController;
                kAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                foreach (var r in kArms.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }
                AttachTacticalWristGear(kArmature.transform);

                var kHandR = kArmature.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_item_r");
                var gripPivot = new GameObject("KnifeGripPivot");
                gripPivot.transform.SetParent(kHandR, false);
                gripPivot.transform.localPosition = KnifeGripLocalPos;
                gripPivot.transform.localRotation = KnifeGripLocalRot;

                if (def.gunPrefab != null)
                {
                    var kInst = Instantiate(def.gunPrefab, gripPivot.transform, false);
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
                    armsAnimator = kAnim,
                    meleeArmPivot = kArms.transform,
                    meleeKnifePivot = gripPivot.transform,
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

            AttachTacticalWristGear(armsArmature.transform);

            Animator gunAnim = null;
            Transform muzzleParent = armsInst.transform;

            if (def.gunPrefab != null)
            {
                var handR = armsArmature.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_item_r");
                var gunInst = Instantiate(def.gunPrefab, handR, false);
                gunInst.name = def.gunPrefab.name;
                gunInst.transform.localPosition = def.gunLocalOffset;
                gunInst.transform.localRotation = Quaternion.Euler(def.gunLocalEuler);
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

        static void AttachTacticalWristGear(Transform armsArmature)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null || armsArmature == null) return;

            var strapMat = new Material(lit);
            strapMat.SetColor("_BaseColor", new Color(0.11f, 0.12f, 0.11f, 1f));
            strapMat.SetFloat("_Metallic", 0.25f);
            strapMat.SetFloat("_Smoothness", 0.35f);

            var dialMat = new Material(lit);
            dialMat.SetColor("_BaseColor", new Color(0.08f, 0.14f, 0.08f, 1f));
            dialMat.EnableKeyword("_EMISSION");
            dialMat.SetColor("_EmissionColor", Palette.MilOliveBright * 1.4f);

            var wristL = armsArmature.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "twist_3_arm_l");
            if (wristL != null)
            {
                var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                band.name = "TacWatchBand";
                band.transform.SetParent(wristL, false);
                band.transform.localPosition = Vector3.zero;
                band.transform.localRotation = Quaternion.identity;
                band.transform.localScale = new Vector3(0.082f, 0.024f, 0.082f);
                Destroy(band.GetComponent<Collider>());
                var br = band.GetComponent<Renderer>();
                br.sharedMaterial = strapMat;
                br.shadowCastingMode = ShadowCastingMode.Off;

                var bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bezel.name = "TacWatchBezel";
                bezel.transform.SetParent(wristL, false);
                bezel.transform.localPosition = new Vector3(0f, 0f, 0.042f);
                bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                bezel.transform.localScale = new Vector3(0.044f, 0.009f, 0.044f);
                Destroy(bezel.GetComponent<Collider>());
                var zr = bezel.GetComponent<Renderer>();
                zr.sharedMaterial = strapMat;
                zr.shadowCastingMode = ShadowCastingMode.Off;

                var face = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                face.name = "TacWatchDial";
                face.transform.SetParent(bezel.transform, false);
                face.transform.localPosition = new Vector3(0f, 0.62f, 0f);
                face.transform.localScale = new Vector3(0.76f, 0.45f, 0.76f);
                Destroy(face.GetComponent<Collider>());
                var fr = face.GetComponent<Renderer>();
                fr.sharedMaterial = dialMat;
                fr.shadowCastingMode = ShadowCastingMode.Off;
            }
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
            if (_isUsingSyringe || (player != null && player.IsVaulting)) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.hKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame)
                {
                    TryUseHealSyringe();
                    return;
                }
                if (kb.digit1Key.wasPressedThisFrame) SwitchTo(0);
                else if (kb.digit2Key.wasPressedThisFrame) SwitchTo(1);
                else if (kb.digit3Key.wasPressedThisFrame) SwitchTo(2);
                else if (kb.digit4Key.wasPressedThisFrame) SwitchTo(3);
                else if (kb.digit5Key.wasPressedThisFrame) SwitchTo(4);
                else if (kb.digit6Key.wasPressedThisFrame) SwitchTo(5);
                else if (kb.fKey.wasPressedThisFrame) TryQuickMelee();
                else if (kb.tabKey.wasPressedThisFrame && _rigs.Count > 1)
                    SwitchTo(_previousIndex != _activeIndex ? _previousIndex : (_activeIndex + 1) % _rigs.Count);
            }

            var mouse = Mouse.current;
            if (mouse != null && _rigs.Count > 1)
            {
                float scroll = mouse.scroll.y.ReadValue();
                if (IsSniperActive && _isAiming)
                {
                    if (scroll > 0.1f && !_isHighZoom) { _isHighZoom = true; GameAudio.Instance?.PlayUiClick(); }
                    else if (scroll < -0.1f && _isHighZoom) { _isHighZoom = false; GameAudio.Instance?.PlayUiClick(); }
                }
                else
                {
                    if (scroll > 0.1f)
                        SwitchTo((_activeIndex + 1) % _rigs.Count);
                    else if (scroll < -0.1f)
                        SwitchTo((_activeIndex - 1 + _rigs.Count) % _rigs.Count);
                }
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
            CancelKnifeIdleTrick();
            _knifeIdleTimer = 0f;
            _isReloading = false;
            _reloadProgress = 0f;
            _isAiming = false;
            _scopeBlend = 0f;
            _isHighZoom = false;
            _isHoldingBreath = false;
            _forcedScope = false;
            _wasClassicHidden = false;
            player?.SetScopeSway(0f, 0f);
            if (_active?.root != null) _active.root.transform.localScale = Vector3.one;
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

            if (_active.def.isMelee)
            {
                _knifeIdleTimer = 0f;
                if (_knifeIdleRoutine != null) StopCoroutine(_knifeIdleRoutine);
                _knifeIdleRoutine = StartCoroutine(KnifeDrawFlourishCoroutine());
            }
        }

        public void SetFirstPersonVisible(bool visible)
        {
            _firstPersonVisible = visible;
            if (_active != null) ApplyViewVisibility(_active);
        }

        void ApplyViewVisibility(RuntimeWeapon rig)
        {
            if (rig?.root == null) return;
            bool hideForClassic = IsScopedIn && ActiveScopeStyle == SniperScopeStyle.ClassicFullMask;
            bool show = _firstPersonVisible && !hideForClassic;
            foreach (var r in rig.root.GetComponentsInChildren<Renderer>(true))
                r.enabled = show;
        }

        void HandleAimAndFireInput()
        {
            if (_isUsingSyringe || (player != null && player.IsVaulting))
            {
                _isAiming = false;
                return;
            }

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

            _isAiming = (_forcedScope || (mouse != null && mouse.rightButton.isPressed)) && !_isReloading;
            _active.armsAnimator?.SetBool("Aiming", _isAiming);

            if (IsSniperActive && _isAiming && kb != null && kb.zKey.wasPressedThisFrame)
            {
                _isHighZoom = !_isHighZoom;
                GameAudio.Instance?.PlayUiClick();
            }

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

            // Sample true aim direction & spread BEFORE applying camera recoil or spread kick!
            Camera cam = Camera.main;
            Vector3 origin = cam != null ? cam.transform.position : transform.position;
            Vector3 forward = cam != null ? cam.transform.forward : transform.forward;
            Vector3 muzzleOrigin = IsScopedIn
                ? (origin + forward * 0.20f)
                : ((_firstPersonVisible && _active.muzzlePoint != null)
                    ? _active.muzzlePoint.position
                    : (player?.bodyController?.GetWorldMuzzlePosition() ?? (origin + forward * 0.6f)));

            float moveSpread = player != null ? player.MovementSpreadFactor : 0f;
            float spreadDeg = IsScopedIn
                ? 0f
                : (_isAiming
                    ? (def.adsSpreadDegrees + _spreadKick * 0.25f + moveSpread * 0.35f)
                    : (def.hipSpreadDegrees + _spreadKick * 1.1f + moveSpread * 1.1f));

            SquadCoordinator.Instance?.NotifyGunshot(origin, 26f);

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

            // Now apply audio, recoil kick, spread bloom, muzzle flash, and animations AFTER shot leaves barrel
            GameAudio.Instance?.PlayWeaponShot(def.fireClip, def.audioPitch, def.audioGain);
            if (def.useScopeOverlay)
                StartCoroutine(DelayedBoltCycleCoroutine());
            float stanceRec = player != null ? player.StanceRecoilMultiplier : 1f;
            _recoilOffset += new Vector3(0f, 0.004f, -def.viewmodelRecoilKick * stanceRec);
            _spreadKick = Mathf.Min(1f, _spreadKick + (def.fireMode == FireMode.FullAuto ? 0.25f : 0.55f));

            if (player != null)
            {
                float adsFactor = (_isAiming ? 0.65f : 1f) * stanceRec;
                float yawKick = UnityEngine.Random.Range(-def.cameraRecoilYaw, def.cameraRecoilYaw) * adsFactor;
                player.AddRecoilKick(yawKick, def.cameraRecoilPitch * adsFactor);
                player.bodyController?.TriggerFire();
            }

            TriggerMuzzleFlash();
            _active.armsAnimator?.SetTrigger("Fire");
            _active.gunAnimator?.SetTrigger("Fire");

            // Muzzle smoke + shell ejection
            VfxPool.Instance?.SpawnBurst(muzzleOrigin, Palette.WithAlpha(Palette.TextMuted, 0.45f), 3, 0.35f, 0.65f);
            if (_firstPersonVisible && !IsScopedIn && _active.ejectPoint != null && def.shellMesh != null && cam != null)
                VfxPool.Instance?.SpawnShell(_active.ejectPoint.position, cam.transform.right, cam.transform.up, cam.transform.forward, def.shellMesh);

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
            CancelKnifeIdleTrick();
            _knifeIdleTimer = 0f;
            _nextFireTime = Time.time + (heavyThrust ? def.fireInterval * 1.45f : def.fireInterval);
            if (_meleeRoutine != null) StopCoroutine(_meleeRoutine);
            _meleeRoutine = StartCoroutine(MeleeSlashCoroutine(def, heavyThrust, isQuickMelee));
            return true;
        }

        public void TriggerKnifeIdleTrick()
        {
            if (!IsMeleeActive || _isMeleeSwinging || _isKnifeIdleTricking) return;
            _knifeIdleTimer = 0f;
            if (_knifeIdleRoutine != null) StopCoroutine(_knifeIdleRoutine);
            _knifeIdleRoutine = StartCoroutine(KnifeIdleTrickCoroutine());
        }

        void UpdateKnifeIdleTrick()
        {
            if (!IsMeleeActive)
            {
                _knifeIdleTimer = 0f;
                return;
            }

            var kb = Keyboard.current;
            if (kb != null && kb.iKey.wasPressedThisFrame && !_isMeleeSwinging && !_isKnifeIdleTricking)
            {
                TriggerKnifeIdleTrick();
                return;
            }

            bool moving = player != null && (player.CurrentHorizontalSpeed > 0.45f || !player.IsGrounded || player.IsSliding || player.IsCrouching);
            Vector2 look = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

            if (moving || _isMeleeSwinging)
            {
                _knifeIdleTimer = 0f;
                if (_isKnifeIdleTricking) CancelKnifeIdleTrick();
                return;
            }

            if (look.magnitude > 8f)
                _knifeIdleTimer = 0f;

            if (!_isKnifeIdleTricking)
            {
                _knifeIdleTimer += Time.deltaTime;
                if (_knifeIdleTimer >= knifeIdleTriggerSeconds)
                    TriggerKnifeIdleTrick();
            }
        }

        void CancelKnifeIdleTrick()
        {
            if (_knifeIdleRoutine != null)
            {
                StopCoroutine(_knifeIdleRoutine);
                _knifeIdleRoutine = null;
            }
            _isKnifeIdleTricking = false;
            if (_active != null && _active.def.isMelee)
            {
                if (_active.meleeArmPivot != null)
                {
                    _active.meleeArmPivot.localPosition = _active.def.armsLocalOffset;
                    _active.meleeArmPivot.localRotation = Quaternion.Euler(0f, 90f, 0f);
                }
                if (_active.meleeKnifePivot != null)
                {
                    _active.meleeKnifePivot.localPosition = KnifeGripLocalPos;
                    _active.meleeKnifePivot.localRotation = KnifeGripLocalRot;
                }
            }
        }

        IEnumerator KnifeDrawFlourishCoroutine()
        {
            if (_active == null || !_active.def.isMelee) yield break;
            Transform arm = _active.meleeArmPivot;
            Transform blade = _active.meleeKnifePivot;
            Vector3 endPos = _active.def.armsLocalOffset;
            Vector3 startPos = endPos + new Vector3(0.06f, -0.22f, -0.05f);
            Quaternion baseArmRot = Quaternion.Euler(0f, 90f, 0f);

            GameAudio.Instance?.PlayKnifeSpin();
            float dur = 0.34f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                if (arm != null)
                {
                    arm.localPosition = Vector3.Lerp(startPos, endPos, ease);
                    arm.localRotation = baseArmRot;
                }
                if (blade != null)
                    blade.localRotation = KnifeGripLocalRot * Quaternion.Euler(0f, 0f, 360f * (1f - ease));
                yield return null;
            }

            if (arm != null) { arm.localPosition = endPos; arm.localRotation = baseArmRot; }
            if (blade != null) { blade.localPosition = KnifeGripLocalPos; blade.localRotation = KnifeGripLocalRot; }
            _knifeIdleRoutine = null;
        }

        IEnumerator KnifeIdleTrickCoroutine()
        {
            if (_active == null || !_active.def.isMelee) yield break;
            _isKnifeIdleTricking = true;
            Transform arm = _active.meleeArmPivot;
            Transform blade = _active.meleeKnifePivot;
            Vector3 baseArmPos = _active.def.armsLocalOffset;
            Quaternion baseArmRot = Quaternion.Euler(0f, 90f, 0f);

            Vector3 inspectArmPos = baseArmPos + new Vector3(-0.04f, 0.045f, 0.05f);
            Quaternion inspectArmRot = Quaternion.Euler(-8f, 82f, 10f);

            // Beat 1: Raise & angle blade to catch sunlight (0.42s)
            for (float t = 0f; t < 0.42f; t += Time.deltaTime)
            {
                float k = EaseSmooth(t / 0.42f);
                if (arm != null)
                {
                    arm.localPosition = Vector3.Lerp(baseArmPos, inspectArmPos, k);
                    arm.localRotation = Quaternion.Slerp(baseArmRot, inspectArmRot, k);
                }
                if (blade != null)
                    blade.localRotation = Quaternion.Slerp(KnifeGripLocalRot, KnifeGripLocalRot * Quaternion.Euler(18f, 0f, -24f), k);
                yield return null;
            }

            // Beat 2: Double finger-spin twirl (720 deg) with subtle toss pop (0.70s)
            GameAudio.Instance?.PlayKnifeSpin();
            for (float t = 0f; t < 0.70f; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / 0.70f);
                float lift = Mathf.Sin(k * Mathf.PI) * 0.042f;
                if (arm != null)
                    arm.localPosition = inspectArmPos + new Vector3(0f, lift, 0f);
                if (blade != null)
                    blade.localRotation = KnifeGripLocalRot * Quaternion.Euler(0f, 0f, -720f * k);
                yield return null;
            }

            // Beat 3: Snappy catch dip & bevel glance (0.56s)
            GameAudio.Instance?.PlayKnifeCatch();
            for (float t = 0f; t < 0.56f; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / 0.56f);
                float dip = -Mathf.Sin(Mathf.Min(1f, k * 2.5f) * Mathf.PI) * 0.022f;
                float glance = Mathf.Sin(k * Mathf.PI * 2f) * 22f;
                if (arm != null)
                {
                    arm.localPosition = inspectArmPos + new Vector3(0f, dip, 0f);
                    arm.localRotation = inspectArmRot * Quaternion.Euler(0f, 0f, glance * 0.35f);
                }
                if (blade != null)
                    blade.localRotation = KnifeGripLocalRot * Quaternion.Euler(glance, 0f, 0f);
                yield return null;
            }

            // Beat 4: Reverse 360 spin back to tactical ready grip (0.72s)
            GameAudio.Instance?.PlayKnifeSpin();
            for (float t = 0f; t < 0.72f; t += Time.deltaTime)
            {
                float k = EaseSmooth(t / 0.72f);
                if (arm != null)
                {
                    arm.localPosition = Vector3.Lerp(inspectArmPos, baseArmPos, k);
                    arm.localRotation = Quaternion.Slerp(inspectArmRot, baseArmRot, k);
                }
                if (blade != null)
                    blade.localRotation = KnifeGripLocalRot * Quaternion.Euler(0f, 0f, 360f * k);
                yield return null;
            }

            if (arm != null) { arm.localPosition = baseArmPos; arm.localRotation = baseArmRot; }
            if (blade != null) { blade.localPosition = KnifeGripLocalPos; blade.localRotation = KnifeGripLocalRot; }
            _isKnifeIdleTricking = false;
            _knifeIdleRoutine = null;
        }

        static float EaseSmooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        IEnumerator MeleeSlashCoroutine(WeaponDefinition def, bool heavyThrust, bool isQuickMelee)
        {
            _isMeleeSwinging = true;
            _slashCombo = (_slashCombo + 1) % 2;
            GameAudio.Instance?.PlayKnifeSlash();
            player?.bodyController?.TriggerFire();

            Transform arm = isQuickMelee ? _quickKnifeArmPivot : _active?.meleeArmPivot;
            Transform blade = isQuickMelee ? _quickKnifeBladePivot : _active?.meleeKnifePivot;

            if (isQuickMelee && _quickKnifeRoot != null)
            {
                _quickKnifeRoot.SetActive(_firstPersonVisible);
                _recoilOffset += new Vector3(0f, -0.22f, -0.08f);
            }

            Vector3 baseArmPos = def.armsLocalOffset;
            Quaternion baseArmRot = Quaternion.Euler(0f, 90f, 0f);

            Vector3 windupPos = heavyThrust
                ? baseArmPos + new Vector3(0.05f, -0.08f, -0.10f)
                : (_slashCombo == 0 ? baseArmPos + new Vector3(0.12f, 0.08f, -0.04f) : baseArmPos + new Vector3(-0.14f, 0.02f, -0.02f));
            Quaternion windupRot = heavyThrust
                ? Quaternion.Euler(8f, 92f, -10f)
                : (_slashCombo == 0 ? Quaternion.Euler(-16f, 76f, -24f) : Quaternion.Euler(10f, 112f, 22f));

            Vector3 strikePos = heavyThrust
                ? baseArmPos + new Vector3(-0.04f, 0.02f, 0.20f)
                : (_slashCombo == 0 ? baseArmPos + new Vector3(-0.22f, -0.08f, 0.14f) : baseArmPos + new Vector3(0.16f, 0.04f, 0.14f));
            Quaternion strikeRot = heavyThrust
                ? Quaternion.Euler(-6f, 88f, 12f)
                : (_slashCombo == 0 ? Quaternion.Euler(22f, 128f, 38f) : Quaternion.Euler(-14f, 64f, -32f));

            Quaternion strikeBladeRot = heavyThrust
                ? KnifeGripLocalRot * Quaternion.Euler(0f, 0f, -55f)
                : KnifeGripLocalRot * Quaternion.Euler(0f, 0f, _slashCombo == 0 ? -38f : 38f);

            float windup = 0.07f;
            float swing = 0.08f;
            float recovery = heavyThrust ? 0.28f : 0.21f;

            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / windup);
                if (arm != null) { arm.localPosition = Vector3.Lerp(baseArmPos, windupPos, k); arm.localRotation = Quaternion.Slerp(baseArmRot, windupRot, k); }
                yield return null;
            }

            for (float t = 0f; t < swing; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / swing);
                if (arm != null) { arm.localPosition = Vector3.Lerp(windupPos, strikePos, k * k); arm.localRotation = Quaternion.Slerp(windupRot, strikeRot, k * k); }
                if (blade != null) blade.localRotation = Quaternion.Slerp(KnifeGripLocalRot, strikeBladeRot, k);
                yield return null;
            }

            PerformMeleeStrike(def, heavyThrust);

            for (float t = 0f; t < recovery; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / recovery);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                if (arm != null) { arm.localPosition = Vector3.Lerp(strikePos, baseArmPos, ease); arm.localRotation = Quaternion.Slerp(strikeRot, baseArmRot, ease); }
                if (blade != null) blade.localRotation = Quaternion.Slerp(strikeBladeRot, KnifeGripLocalRot, ease);
                yield return null;
            }

            if (arm != null) { arm.localPosition = baseArmPos; arm.localRotation = baseArmRot; }
            if (blade != null) { blade.localPosition = KnifeGripLocalPos; blade.localRotation = KnifeGripLocalRot; }
            if (isQuickMelee && _quickKnifeRoot != null)
                _quickKnifeRoot.SetActive(false);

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
                bestEnemy.MarkNextHitAsMelee(stealthBackstab);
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
            if (_active == null || _active.def.isMelee || _isReloading || _isUsingSyringe || _active.currentAmmo >= _active.def.magazineSize || _active.reserveAmmo <= 0)
                return;
            _reloadRoutine = StartCoroutine(ReloadCoroutine());
        }

        public bool TryUseHealSyringe()
        {
            if (!CanUseSyringe) return false;

            if (_reloadRoutine != null)
            {
                StopCoroutine(_reloadRoutine);
                _reloadRoutine = null;
                _isReloading = false;
                _reloadProgress = 0f;
                if (_active != null) AmmoChanged?.Invoke(_active.currentAmmo, _active.reserveAmmo, false);
            }
            CancelKnifeIdleTrick();
            _isAiming = false;
            _scopeBlend = 0f;
            _forcedScope = false;
            player?.SetScopeSway(0f, 0f);

            _syringeCooldownTimer = syringeCooldown;
            if (_syringeRoutine != null) StopCoroutine(_syringeRoutine);
            _syringeRoutine = StartCoroutine(HealSyringeCoroutine());
            return true;
        }

        IEnumerator HealSyringeCoroutine()
        {
            _isUsingSyringe = true;

            // Smoothly stow active weapon downward out of frame (0.11s)
            if (_active?.root != null)
            {
                Transform wt = _active.root.transform;
                Vector3 wStart = wt.localPosition;
                Vector3 wStow = wStart + new Vector3(0f, -0.26f, -0.06f);
                for (float t = 0f; t < 0.11f; t += Time.deltaTime)
                {
                    float k = Mathf.Clamp01(t / 0.11f);
                    wt.localPosition = Vector3.Lerp(wStart, wStow, k * k);
                    yield return null;
                }
                _active.root.SetActive(false);
                wt.localPosition = Vector3.zero;
            }

            bool hasRig = _syringeRigRoot != null && _syringeArmPivot != null;
            if (hasRig)
            {
                _syringeRigRoot.SetActive(_firstPersonVisible);
                _syringeAnimator?.Rebind();
                _syringeAnimator?.Update(0f);
            }

            Vector3 basePos = _knifeDef != null
                ? _knifeDef.armsLocalOffset
                : new Vector3(0.06f, -0.02f, -0.04f);

            // Clean reverse-grip torso-stab poses (FP_Arms faces local -X, so +X points back at chest)
            Vector3 startPos = basePos + new Vector3(0.05f, -0.18f, -0.04f);
            Vector3 cockPos = basePos + new Vector3(-0.02f, 0.14f, 0.05f);
            Vector3 stabPos = basePos + new Vector3(-0.08f, -0.02f, -0.11f);
            Vector3 pressPos = stabPos + new Vector3(-0.01f, -0.018f, -0.018f);

            Quaternion startRot = Quaternion.Euler(0f, 92f, 12f);
            Quaternion cockRot = Quaternion.Euler(-4f, 86f, -12f);
            Quaternion stabRot = Quaternion.Euler(-6f, 80f, 8f);
            Quaternion stabItemRot = SyringeGripLocalRot * Quaternion.Euler(0f, -8f, -12f);

            // Beat 1: Draw & Cock Back — needle aimed down-and-back at torso (0.22s)
            GameAudio.Instance?.PlaySyringeDraw();
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                float k = EaseSmooth(t / 0.22f);
                if (hasRig)
                {
                    _syringeArmPivot.localPosition = Vector3.Lerp(startPos, cockPos, k);
                    _syringeArmPivot.localRotation = Quaternion.Slerp(startRot, cockRot, k);
                    if (_syringeItemPivot != null)
                    {
                        _syringeItemPivot.localPosition = SyringeGripLocalPos;
                        _syringeItemPivot.localRotation = SyringeGripLocalRot;
                    }
                }
                yield return null;
            }

            // Beat 2: Fast, Decisive Torso Stab (0.11s)
            for (float t = 0f; t < 0.11f; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / 0.11f);
                float punch = k * k * k;
                if (hasRig)
                {
                    _syringeArmPivot.localPosition = Vector3.Lerp(cockPos, stabPos, punch);
                    _syringeArmPivot.localRotation = Quaternion.Slerp(cockRot, stabRot, punch);
                    if (_syringeItemPivot != null)
                        _syringeItemPivot.localRotation = Quaternion.Slerp(SyringeGripLocalRot, stabItemRot, punch);
                }
                yield return null;
            }

            // Impact Frame: chest thump + pneumatic hiss, downward camera punch, bio-heal pulse, smooth heal ramp
            GameAudio.Instance?.PlaySyringeInject();
            SyringeInjected?.Invoke();
            player?.AddRecoilKick(-0.45f, -3.0f);
            if (_healOverTimeRoutine != null) StopCoroutine(_healOverTimeRoutine);
            _healOverTimeRoutine = StartCoroutine(HealOverTimeCoroutine(syringeHealAmount, syringeHealDuration));

            // Beat 3: Steady Planted Hold & Smooth Thumb Plunger Press (0.42s — ZERO jitter)
            for (float t = 0f; t < 0.42f; t += Time.deltaTime)
            {
                float k = EaseSmooth(t / 0.42f);
                if (hasRig)
                {
                    _syringeArmPivot.localPosition = Vector3.Lerp(stabPos, pressPos, k);
                    _syringeArmPivot.localRotation = stabRot;
                }
                yield return null;
            }

            // Beat 4: Clean Pull-Out & Smooth Weapon Re-Ready (0.16s withdraw + 0.18s weapon raise)
            for (float t = 0f; t < 0.16f; t += Time.deltaTime)
            {
                float k = EaseSmooth(t / 0.16f);
                if (hasRig)
                {
                    _syringeArmPivot.localPosition = Vector3.Lerp(pressPos, startPos, k);
                    _syringeArmPivot.localRotation = Quaternion.Slerp(stabRot, startRot, k);
                }
                yield return null;
            }

            if (_syringeItemPivot != null)
            {
                _syringeItemPivot.localPosition = SyringeGripLocalPos;
                _syringeItemPivot.localRotation = SyringeGripLocalRot;
            }
            if (_syringeRigRoot != null)
                _syringeRigRoot.SetActive(false);

            if (_active?.root != null)
            {
                _active.root.SetActive(true);
                ApplyViewVisibility(_active);
                Transform wt = _active.root.transform;
                Vector3 wLow = new Vector3(0f, -0.22f, -0.05f);
                for (float t = 0f; t < 0.18f; t += Time.deltaTime)
                {
                    float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.18f), 3f);
                    wt.localPosition = Vector3.Lerp(wLow, Vector3.zero, k);
                    yield return null;
                }
                wt.localPosition = Vector3.zero;
            }

            _isUsingSyringe = false;
            _syringeRoutine = null;
        }

        IEnumerator HealOverTimeCoroutine(float totalHeal, float duration)
        {
            float dur = Mathf.Max(0.1f, duration);
            float healed = 0f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                    yield break;
                if (player == null || player.CurrentHealth <= 0f)
                    yield break;

                float dt = Time.deltaTime;
                elapsed += dt;
                float targetHealed = totalHeal * Mathf.Clamp01(elapsed / dur);
                float step = targetHealed - healed;
                if (step > 0f)
                {
                    player.Heal(step);
                    healed += step;
                }
                yield return null;
            }
            _healOverTimeRoutine = null;
        }

        IEnumerator ReloadCoroutine()
        {
            _isReloading = true;
            _isAiming = false;
            _reloadProgress = 0f;
            _active.armsAnimator?.SetBool("Aiming", false);
            AmmoChanged?.Invoke(_active.currentAmmo, _active.reserveAmmo, true);
            GameAudio.Instance?.PlayReload(_active.def.reloadClip);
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
            if (_active?.muzzleFlash == null || !_firstPersonVisible || IsScopedIn) return;
            _active.muzzleFlash.gameObject.SetActive(true);
            _active.muzzleFlash.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            _active.muzzleFlash.localScale = Vector3.one * UnityEngine.Random.Range(0.95f, 1.35f);
            if (_active.muzzleLight != null) _active.muzzleLight.intensity = UnityEngine.Random.Range(3.6f, 4.8f);
            _flashTimer = 0.065f;
        }

        IEnumerator DelayedBoltCycleCoroutine()
        {
            yield return new WaitForSeconds(0.26f);
            GameAudio.Instance?.PlayBoltCycle();
        }

        void UpdateSniperScope()
        {
            float dt = Time.deltaTime;
            float targetBlend = (IsSniperActive && _isAiming) ? 1f : 0f;
            _scopeBlend = Mathf.MoveTowards(_scopeBlend, targetBlend, dt * 6.5f);

            bool shouldHideClassic = IsScopedIn && ActiveScopeStyle == SniperScopeStyle.ClassicFullMask;
            if (shouldHideClassic != _wasClassicHidden)
            {
                _wasClassicHidden = shouldHideClassic;
                if (_active != null) ApplyViewVisibility(_active);
            }

            if (IsScopedIn)
            {
                var kb = Keyboard.current;
                bool wantHold = kb != null && kb.leftShiftKey.isPressed;
                if (wantHold && _breathRemaining > 0.05f)
                {
                    _isHoldingBreath = true;
                    _breathRemaining = Mathf.Max(0f, _breathRemaining - dt);
                }
                else
                {
                    _isHoldingBreath = false;
                    _breathRemaining = Mathf.Min(MaxBreathSeconds, _breathRemaining + dt * 0.75f);
                }

                float swayMul = player != null ? player.StanceSwayMultiplier : 1f;
                float amp = _isHoldingBreath ? 0f : _active.def.scopeSwayAmplitude * swayMul;
                float t = Time.time;
                float swayYaw = Mathf.Sin(t * 1.45f) * amp;
                float swayPitch = Mathf.Sin(t * 2.90f + 0.6f) * amp * 0.75f;
                player?.SetScopeSway(swayYaw, swayPitch);
            }
            else
            {
                _isHoldingBreath = false;
                _breathRemaining = Mathf.Min(MaxBreathSeconds, _breathRemaining + dt * 0.9f);
                player?.SetScopeSway(0f, 0f);
            }
        }

        void UpdateCameraFov()
        {
            var cam = Camera.main;
            if (cam == null || _active == null) return;
            float baseTarget = _isAiming
                ? (IsSniperActive ? (_isHighZoom ? _active.def.scopeAltZoomFov : _active.def.scopeZoomFov) : _active.def.adsFov)
                : baseFov;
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
            _jumpWepPos = Vector3.Lerp(_jumpWepPos, Vector3.zero, Time.deltaTime * 11f);
            _jumpWepRot = Vector3.Lerp(_jumpWepRot, Vector3.zero, Time.deltaTime * 11f);

            float airLagY = (player != null && !player.IsGrounded && !player.IsVaulting)
                ? Mathf.Clamp(-player.VerticalVelocity * 0.0042f, -0.045f, 0.050f)
                : 0f;
            float jumpAtten = _isAiming ? 0.25f : 1f;
            Vector3 jumpOffset = (_jumpWepPos + new Vector3(0f, airLagY, 0f)) * jumpAtten;
            Quaternion jumpRot = Quaternion.Euler(_jumpWepRot * jumpAtten);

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
            var cam = Camera.main;
            if (cam != null && !_capturedNearClip)
            {
                _defaultNearClip = cam.nearClipPlane;
                _capturedNearClip = true;
            }

            if (IsSniperActive && ActiveScopeStyle == SniperScopeStyle.WarzoneOpenHousing && _scopeBlend > 0.01f && cam != null)
            {
                cam.nearClipPlane = 0.02f;
                float tanRatio = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad);
                float fovScale = Mathf.Lerp(1f, tanRatio, _scopeBlend);
                Vector3 scopedHoldOffset = new Vector3(-0.08f, -0.045f, 0.03f) * _scopeBlend;
                rigT.localScale = Vector3.one * fovScale;
                rigT.localPosition = Vector3.Lerp(rigT.localPosition, (sway + bob + _recoilOffset + scopedHoldOffset) * fovScale, Time.deltaTime * 22f);
            }
            else
            {
                if (cam != null && _capturedNearClip && Mathf.Abs(cam.nearClipPlane - _defaultNearClip) > 0.001f)
                    cam.nearClipPlane = _defaultNearClip;
                rigT.localScale = Vector3.one;
                rigT.localPosition = Vector3.Lerp(rigT.localPosition, sway + bob + _recoilOffset + jumpOffset, Time.deltaTime * 18f);
                rigT.localRotation = Quaternion.Slerp(rigT.localRotation, jumpRot, Time.deltaTime * 16f);
            }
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
