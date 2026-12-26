using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Revoker
{
    /// <summary>
    /// Call of Duty: Modern Warfare / Warzone inspired military-tactical UI shell:
    /// Main Menu (3-Column Operator Lobby, Interactive Armory, Settings),
    /// Gameplay HUD (Scrolling Degree Compass, Floating Scrim Telemetry, Stance & Segmented Vitals,
    /// Warzone Ammo & Dynamic Loadout Strip, 4-Spoke X-Hitmarker, Enemy Overhead Bars, Medal Banner),
    /// Tactical Pause Overlay, After-Action Report (AAR) End Screen, and Dual Sniper Scopes.
    /// </summary>
    public class GameShell : MonoBehaviour
    {
        public static GameShell Instance { get; private set; }

        static Sprite _vignetteSprite;
        static Sprite _scopeMaskSprite;
        static Sprite _classicScopeMaskSprite;
        static TMP_FontAsset _dinFont;

        Canvas _canvas;
        GameObject _hudRoot;
        GameObject _titleRoot;
        GameObject _pauseRoot;
        GameObject _endRoot;

        // Main Menu drawers, tabs & mission selector
        GameObject _armoryDrawer;
        GameObject _settingsDrawer;
        GameObject _lobbyOperatorTag;
        TextMeshProUGUI _sectorTitleText;
        TextMeshProUGUI _sectorIntelText;
        TextMeshProUGUI _lobbyMissionDescText;
        TacticalButtonFX[] _navTabFx;
        TacticalButtonFX[] _modeRowFx;
        string _selectedScene = "Level1";

        // Armory interactive detail panel
        TacticalButtonFX[] _armoryRowFx;
        TextMeshProUGUI _armoryDetailName;
        TextMeshProUGUI _armoryDetailRole;
        TextMeshProUGUI _armoryDetailDesc;
        UnityEngine.UI.Image _armoryDetailIcon;
        UnityEngine.UI.Image[] _armoryStatFills;
        TextMeshProUGUI[] _armoryStatVals;

        // Gameplay HUD
        TextMeshProUGUI _objectiveSectorText;
        TextMeshProUGUI _targetsText;
        TextMeshProUGUI _scoreText;
        TextMeshProUGUI _healthText;
        UnityEngine.UI.Image _healthFill;
        UnityEngine.UI.Image _healthTrailFill;
        UnityEngine.UI.Image _stanceIconImg;
        TextMeshProUGUI _stanceText;
        TextMeshProUGUI _weaponNameText;
        TextMeshProUGUI _fireModeText;
        UnityEngine.UI.Image _activeWeaponIcon;
        TextMeshProUGUI _magText;
        TextMeshProUGUI _reserveText;
        GameObject _reloadWarnObj;
        TextMeshProUGUI _reloadWarnText;
        UnityEngine.UI.Image _reloadFill;
        GameObject _reloadBarObj;
        UnityEngine.UI.Image[] _slotBgs;
        UnityEngine.UI.Image[] _slotTopBars;
        UnityEngine.UI.Image[] _slotIcons;
        TextMeshProUGUI[] _slotLabels;
        TextMeshProUGUI _toastText;
        UnityEngine.UI.Image _flashOverlay;
        UnityEngine.UI.Image _damageVignette;
        UnityEngine.UI.Image _lowHealthVignette;
        UnityEngine.UI.Image _healVignette;
        TextMeshProUGUI _lowHealthWarnText;
        UnityEngine.UI.Image _stimBorder;
        UnityEngine.UI.Image _stimFill;
        UnityEngine.UI.Image _stimIcon;
        TextMeshProUGUI _stimStatusText;
        Coroutine _healVignetteRoutine;
        float _lowHealthAlpha;
        float _heartbeatPhase;
        float _healthTrailVal = 1f;

        // Overhead Enemy Health Bars
        RectTransform _enemyBarsRoot;
        Camera _hudCam;
        readonly RaycastHit[] _barLosHits = new RaycastHit[16];
        readonly List<EnemyBarWidget> _barPool = new List<EnemyBarWidget>();
        readonly Dictionary<EnemyTarget, EnemyBarWidget> _activeBars = new Dictionary<EnemyTarget, EnemyBarWidget>();
        readonly HashSet<EnemyTarget> _visibleEnemiesThisFrame = new HashSet<EnemyTarget>();
        readonly List<EnemyTarget> _staleEnemiesBuffer = new List<EnemyTarget>();

        public float LowHealthVignetteAlpha => _lowHealthVignette != null ? _lowHealthVignette.color.a : 0f;
        public int VisibleEnemyBarCount { get; private set; }

        class EnemyBarWidget
        {
            public RectTransform root;
            public CanvasGroup group;
            public UnityEngine.UI.Image frameBorder;
            public UnityEngine.UI.Image bg;
            public UnityEngine.UI.Image trailFill;
            public UnityEngine.UI.Image hpFill;
            public UnityEngine.UI.Image alertPip;
            public TextMeshProUGUI roleText;
            public float displayedTrailFill = 1f;
            public EnemyTarget boundEnemy;
        }

        // Reticle & 4-spoke X-Hitmarker
        RectTransform[] _crosshairTicks;
        UnityEngine.UI.Image _crosshairDot;
        UnityEngine.UI.Image[] _hitmarkerSpokes;
        RectTransform _hitmarkerRoot;

        // Scrolling Degree Compass, Kill Feed & Stunt Telemetry
        RectTransform _compassBar;
        TextMeshProUGUI _compassBearingText;
        readonly List<CompassTick> _compassTicks = new List<CompassTick>();
        readonly List<UnityEngine.UI.Image> _compassPips = new List<UnityEngine.UI.Image>();
        Transform _killFeedRoot;
        readonly List<RectTransform> _killFeedRows = new List<RectTransform>();
        GameObject _stuntPill;
        TextMeshProUGUI _stuntPillText;

        struct CompassTick
        {
            public float degrees;
            public RectTransform rt;
        }

        // End Screen (AAR)
        TextMeshProUGUI _endTitleText;
        TextMeshProUGUI _endSubtitleText;
        UnityEngine.UI.Image _endTopBar;
        TextMeshProUGUI _aarScoreVal;
        TextMeshProUGUI _aarKillsVal;
        TextMeshProUGUI _aarTimeVal;
        TextMeshProUGUI _aarRatingVal;
        Transform _aarMedalsStrip;
        UnityEngine.UI.Button _nextButton;

        // Top-Center CoD Medal Pop-In Banner
        RectTransform _medalBannerRoot;
        CanvasGroup _medalBannerGroup;
        UnityEngine.UI.Image _medalIconImg;
        TextMeshProUGUI _medalTitleText;
        TextMeshProUGUI _medalSubText;
        readonly Queue<MedalAward> _medalQueue = new Queue<MedalAward>();
        Coroutine _medalRoutine;
        public bool IsMedalBannerActive => _medalRoutine != null;

        // Tactical Sniper Scope Overlays (Warzone Open-Housing + Classic M200 Full-Mask)
        GameObject _sniperScopeRoot;
        CanvasGroup _sniperScopeGroup;
        RectTransform _scopeHousingRt;
        TextMeshProUGUI _scopeRangeText;
        TextMeshProUGUI _scopeZoomText;
        TextMeshProUGUI _scopeBreathText;
        TextMeshProUGUI _scopeLockText;
        UnityEngine.UI.Image _scopeBreathFill;
        GameObject _classicScopeRoot;
        CanvasGroup _classicScopeGroup;
        TextMeshProUGUI _classicRangeText;
        TextMeshProUGUI _classicZoomText;
        TextMeshProUGUI _classicBreathText;
        TextMeshProUGUI _classicLockText;
        UnityEngine.UI.Image _classicBreathFill;

        float _targetHealthFill = 1f;
        Coroutine _healthTween;
        Coroutine _toastRoutine;
        Coroutine _hitmarkerRoutine;
        Coroutine _flashRoutine;

        static TMP_FontAsset DinFont
        {
            get
            {
                if (_dinFont == null)
                    _dinFont = Resources.Load<TMP_FontAsset>("UI/RevokerDIN SDF");
                return _dinFont;
            }
        }

        static Sprite VignetteSprite => _vignetteSprite != null ? _vignetteSprite : (_vignetteSprite = CreateRadialVignetteSprite(256));
        static Sprite ScopeMaskSprite => _scopeMaskSprite != null ? _scopeMaskSprite : (_scopeMaskSprite = CreateSniperScopeMaskSprite(768));
        static Sprite ClassicScopeMaskSprite => _classicScopeMaskSprite != null ? _classicScopeMaskSprite : (_classicScopeMaskSprite = CreateClassicScopeMaskSprite(512));

        static float SdCapsule2D(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }

        static Sprite CreateClassicScopeMaskSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            Color matteBlack = new Color(0.016f, 0.020f, 0.022f, 1f);
            Color bezelDark = new Color(0.11f, 0.13f, 0.14f, 1f);
            Color bezelRim = new Color(0.28f, 0.30f, 0.28f, 1f);

            float invHalf = 2f / (size - 1);
            for (int y = 0; y < size; y++)
            {
                float ny = y * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    Color c;
                    if (r >= 0.915f) c = matteBlack;
                    else if (r >= 0.870f)
                    {
                        float t = (r - 0.870f) / 0.045f;
                        float rim = Mathf.Exp(-Mathf.Pow((t - 0.35f) / 0.22f, 2f));
                        c = Color.Lerp(bezelDark, bezelRim, rim * 0.7f);
                        c.a = 1f;
                    }
                    else
                    {
                        float vig = Mathf.SmoothStep(0.68f, 0.870f, r);
                        c = new Color(0.02f, 0.03f, 0.03f, vig * vig * 0.82f);
                    }
                    pixels[y * size + x] = (Color32)c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        static Sprite CreateSniperScopeMaskSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            Color housingMatte = new Color(0.055f, 0.060f, 0.062f, 1f);
            Color housingRim = new Color(0.24f, 0.26f, 0.27f, 1f);
            Color housingInner = new Color(0.020f, 0.023f, 0.025f, 1f);

            float invHalf = 2f / (size - 1);
            Vector2 capA = new Vector2(0.46f, 0.86f);
            Vector2 capB = new Vector2(0.86f, 0.36f);
            Vector2 hingeCenter = new Vector2(0.66f, 0.56f);

            for (int y = 0; y < size; y++)
            {
                float ny = y * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * invHalf - 1f;
                    Vector2 p = new Vector2(nx, ny);
                    float r = p.magnitude;
                    Color c = new Color(0f, 0f, 0f, 0f);

                    float dCap = SdCapsule2D(p, capA, capB, 0.044f);
                    float dHinge = (p - hingeCenter).magnitude - 0.062f;
                    float dCover = Mathf.Min(dCap, dHinge);
                    if (dCover < 0.012f && r >= 0.65f)
                    {
                        float aa = Mathf.Clamp01((0.012f - dCover) / 0.012f);
                        float shade = Mathf.Clamp01((-dCover) / 0.048f);
                        c = Color.Lerp(housingInner, housingRim, shade * 0.45f);
                        c.a = aa;
                    }

                    if (ny < -0.75f && Mathf.Abs(nx) < 0.16f)
                    {
                        float clampEdge = 0.16f - Mathf.Abs(nx);
                        float slot = Mathf.Abs(nx) < 0.045f ? 0.30f : 1f;
                        float aa = Mathf.Clamp01(clampEdge / 0.014f);
                        c = Color.Lerp(housingInner, housingRim, 0.28f * slot);
                        c.a = aa;
                    }

                    if (r >= 0.655f && r <= 0.785f)
                    {
                        float t = (r - 0.655f) / 0.130f;
                        float ridge = Mathf.Sin(t * Mathf.PI * 4f) * 0.12f;
                        float lightDir = Mathf.Clamp01((-nx * 0.55f + ny * 0.85f) * 0.5f + 0.5f);
                        float edgeFade = r > 0.760f ? Mathf.Clamp01((0.785f - r) / 0.025f) : 1f;
                        Color baseRing = Color.Lerp(housingInner, housingMatte, Mathf.SmoothStep(0f, 0.22f, t));
                        c = Color.Lerp(baseRing, housingRim, Mathf.Clamp01(lightDir * 0.50f + ridge));
                        c.a = edgeFade;
                    }
                    else if (r < 0.655f)
                    {
                        float vig = Mathf.SmoothStep(0.53f, 0.655f, r);
                        c = new Color(0.03f, 0.045f, 0.055f, Mathf.Clamp01(0.035f + vig * vig * 0.72f));
                    }

                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        static Sprite CreateRadialVignetteSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            Color innerRed = new Color(0.82f, 0.11f, 0.11f, 1f);
            Color outerCrimson = new Color(0.36f, 0.02f, 0.03f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx * 0.92f + ny * ny * 1.08f);
                    float edge = Mathf.SmoothStep(0.45f, 1.18f, r);
                    float ang = Mathf.Atan2(ny, nx);
                    float grit = 0.88f + 0.12f * Mathf.Sin(ang * 7f + r * 5f) * Mathf.Cos(ang * 13f - r * 3f);
                    float alpha = Mathf.Clamp01(edge * grit);
                    Color c = Color.Lerp(innerRed, outerCrimson, Mathf.SmoothStep(0.55f, 1.25f, r));
                    c.a = alpha;
                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        void Awake()
        {
            Instance = this;
            EnsureEventSystem();
            BuildCanvas();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            var loop = GameLoop.Instance;
            if (loop != null)
            {
                loop.StateChanged += OnStateChanged;
                loop.ProgressChanged += OnProgressChanged;

                if (loop.Player != null)
                {
                    loop.Player.HealthChanged += OnHealthChanged;
                    loop.Player.Damaged += OnPlayerDamaged;
                    OnHealthChanged(loop.Player.CurrentHealth, loop.Player.maxHealth);
                }
                if (loop.Weapon != null)
                {
                    loop.Weapon.WeaponSwitched += OnWeaponSwitched;
                    loop.Weapon.AmmoChanged += OnAmmoChanged;
                    loop.Weapon.HitConfirmed += OnHitConfirmed;
                    loop.Weapon.SyringeInjected += OnSyringeInjected;
                    RefreshWeaponSlots(loop.Weapon);
                    if (loop.Weapon.ActiveDefinition != null)
                        OnWeaponSwitched(loop.Weapon.ActiveIndex, loop.Weapon.ActiveDefinition);
                    OnAmmoChanged(loop.Weapon.CurrentAmmo, loop.Weapon.ReserveAmmo, loop.Weapon.IsReloading);
                }

                OnProgressChanged(loop.EnemiesRemaining, loop.EnemiesTotal, loop.Score);
                OnStateChanged(loop.State);
            }
        }

        void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.isTitleScene || loop.State != RunState.Running)
                return;

            // Dynamic crosshair with subtle dark drop-shadow for sunlit readability
            if (_crosshairTicks != null && loop.Weapon != null)
            {
                var w = loop.Weapon;
                var p = loop.Player;
                bool hideForScope = w.ScopeBlend > 0.45f;
                float moveExpand = (p != null && !p.IsInAccuracyDeadZone) ? p.MovementSpreadFactor * 7.5f : 0f;
                float spread = (w.IsAiming ? 5f : (w.IsMeleeActive ? 7f : 10f)) + w.SpreadKick * 18f + moveExpand;
                float alpha = hideForScope ? 0f : (w.IsAiming ? 0.35f : 0.92f);
                _crosshairTicks[0].anchoredPosition = new Vector2(0f, spread);
                _crosshairTicks[1].anchoredPosition = new Vector2(0f, -spread);
                _crosshairTicks[2].anchoredPosition = new Vector2(-spread, 0f);
                _crosshairTicks[3].anchoredPosition = new Vector2(spread, 0f);
                Color tickCol = Palette.WithAlpha(Palette.CodTextPrimary, alpha);
                for (int i = 0; i < 4; i++)
                    _crosshairTicks[i].GetComponent<UnityEngine.UI.Image>().color = tickCol;
                if (_crosshairDot != null)
                    _crosshairDot.color = Palette.WithAlpha(Palette.CodTextPrimary, hideForScope ? 0f : 0.92f);
            }

            // Smooth trailing damage bar on player vitals
            if (_healthTrailFill != null)
            {
                if (_healthTrailVal < _targetHealthFill)
                    _healthTrailVal = _targetHealthFill;
                else
                    _healthTrailVal = Mathf.MoveTowards(_healthTrailVal, _targetHealthFill, Time.unscaledDeltaTime * 0.45f);
                _healthTrailFill.fillAmount = _healthTrailVal;
            }

            // Live stance silhouette + lean indicator
            if (_stanceText != null && loop.Player != null)
            {
                var p = loop.Player;
                string st = p.IsProne ? "PRONE" : (p.IsCrouching ? "CROUCH" : "STAND");
                string lean = p.CurrentLean < -0.25f ? "  ‹ LEAN L" : (p.CurrentLean > 0.25f ? "  LEAN R ›" : "");
                _stanceText.text = $"NIKTO   {st}{lean}";
                if (_stanceIconImg != null)
                {
                    _stanceIconImg.sprite = p.IsProne
                        ? TacticalUiSprites.StanceProneIcon
                        : (p.IsCrouching ? TacticalUiSprites.StanceCrouchIcon : TacticalUiSprites.StanceStandIcon);
                }
            }

            if (_reloadBarObj != null && _reloadBarObj.activeSelf && loop.Weapon != null)
                _reloadFill.fillAmount = loop.Weapon.ReloadProgress;

            if (_reloadWarnObj != null && _reloadWarnObj.activeSelf && _reloadWarnText != null)
            {
                float pulse = 0.62f + 0.38f * Mathf.Sin(Time.unscaledTime * 7.5f);
                _reloadWarnText.color = Palette.WithAlpha(Palette.CodGold, pulse);
            }

            UpdateCompassAndStuntHud();
            UpdateLowHealthEffect();
            UpdateStimSlotHud();
            UpdateEnemyHealthBars();
            UpdateSniperScopeOverlay();
        }

        void UpdateStimSlotHud()
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.Weapon == null || _stimStatusText == null) return;
            var w = loop.Weapon;
            var p = loop.Player;

            if (_stimFill != null)
                _stimFill.fillAmount = w.SyringeCooldownNormalized;

            if (w.IsUsingSyringe)
            {
                _stimStatusText.text = "HEAL";
                _stimStatusText.color = Palette.CodSuccess;
                if (_stimIcon != null) _stimIcon.color = Palette.CodSuccess;
                if (_stimBorder != null) _stimBorder.color = Palette.CodSuccess;
            }
            else if (w.IsSyringeReady)
            {
                bool lowHp = p != null && p.CurrentHealth <= p.maxHealth * 0.55f;
                float pulse = lowHp ? (0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 7f)) : 1f;
                _stimStatusText.text = lowHp ? "HEAL" : "READY";
                _stimStatusText.color = lowHp ? Palette.WithAlpha(Palette.CodGold, pulse) : Palette.CodSuccess;
                if (_stimIcon != null) _stimIcon.color = lowHp ? Palette.WithAlpha(Palette.CodSuccess, pulse) : Palette.CodTextPrimary;
                if (_stimBorder != null) _stimBorder.color = lowHp ? Palette.WithAlpha(Palette.CodSuccess, pulse) : Palette.WithAlpha(Palette.CodSuccess, 0.72f);
            }
            else
            {
                _stimStatusText.text = $"{Mathf.CeilToInt(w.SyringeCooldownRemaining)}s";
                _stimStatusText.color = Palette.CodTextSecondary;
                if (_stimIcon != null) _stimIcon.color = Palette.WithAlpha(Palette.CodTextSecondary, 0.45f);
                if (_stimBorder != null) _stimBorder.color = Palette.WithAlpha(Palette.CodBorderSubtle, 0.55f);
            }
        }

        void OnSyringeInjected()
        {
            if (_healVignette == null) return;
            if (_healVignetteRoutine != null) StopCoroutine(_healVignetteRoutine);
            _healVignetteRoutine = StartCoroutine(Ease.Tween(0.70f, k =>
            {
                float a = Mathf.Sin(k * Mathf.PI) * 0.32f;
                _healVignette.color = new Color(0.24f, 0.90f, 0.62f, a);
            }, Ease.OutCubic, true));
        }

        void UpdateCompassAndStuntHud()
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.Player == null) return;
            var player = loop.Player;
            float yaw = Mathf.Repeat(player.Yaw, 360f);

            if (_compassBearingText != null)
                _compassBearingText.text = $"{Mathf.RoundToInt(yaw):000}";

            // Scroll degree & cardinal ticks smoothly across the masked compass tape
            if (_compassTicks.Count > 0)
            {
                const float pixelsPerDeg = 3.2f;
                for (int i = 0; i < _compassTicks.Count; i++)
                {
                    var tick = _compassTicks[i];
                    float delta = Mathf.DeltaAngle(yaw, tick.degrees);
                    bool vis = Mathf.Abs(delta) <= 88f;
                    if (tick.rt.gameObject.activeSelf != vis)
                        tick.rt.gameObject.SetActive(vis);
                    if (vis)
                        tick.rt.anchoredPosition = new Vector2(delta * pixelsPerDeg, 0f);
                }
            }

            if (_compassBar != null)
            {
                int pipIdx = 0;
                float halfW = _compassBar.rect.width * 0.5f - 18f;
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();

                foreach (var e in loop.ActiveEnemies)
                {
                    if (e == null || !e.IsAlive) continue;
                    while (pipIdx >= _compassPips.Count)
                    {
                        var pip = CreateImage(_compassBar, $"Pip_{_compassPips.Count}", TacticalUiSprites.TargetDiamondIcon,
                            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-5f, -5f), new Vector2(5f, 5f), Palette.CodAlert);
                        _compassPips.Add(pip);
                    }

                    Vector3 toE = e.transform.position - player.transform.position;
                    float dy = toE.y;
                    toE.y = 0f;
                    float dist = toE.magnitude;
                    float angle = dist > 0.1f ? Vector3.SignedAngle(fwd, toE / dist, Vector3.up) : 0f;
                    float normX = Mathf.Clamp(angle / 90f, -1f, 1f);
                    float yOff = Mathf.Abs(dy) > 2.5f ? (dy > 0f ? 6f : -6f) : 0f;

                    var img = _compassPips[pipIdx];
                    img.gameObject.SetActive(true);
                    img.rectTransform.anchoredPosition = new Vector2(normX * halfW, -18f + yOff * 0.45f);
                    float scale = Mathf.Lerp(1.15f, 0.72f, Mathf.Clamp01(dist / 75f));
                    img.rectTransform.localScale = Vector3.one * scale;
                    img.color = e.CurrentAlertLevel == AlertLevel.Combat
                        ? Palette.CodAlert
                        : (e.CurrentAlertLevel == AlertLevel.Suspicious ? Palette.CodGold : Palette.WithAlpha(Palette.CodTextSecondary, 0.55f));
                    pipIdx++;
                }

                for (int i = pipIdx; i < _compassPips.Count; i++)
                    _compassPips[i].gameObject.SetActive(false);
            }

            if (_stuntPill != null && _stuntPillText != null)
            {
                string stunt = player.ActiveStuntLabel;
                float spd = player.CurrentHorizontalSpeed;
                bool show = !string.IsNullOrEmpty(stunt) || spd > 8.8f;
                _stuntPill.SetActive(show);
                if (show)
                {
                    _stuntPillText.text = string.IsNullOrEmpty(stunt)
                        ? $"{spd:0.0} M/S"
                        : $"{stunt}   {spd:0.0} M/S";
                }
            }
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        void BuildCanvas()
        {
            var canvasGo = new GameObject("GameShellCanvas");
            canvasGo.transform.SetParent(transform);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var lowHpGo = new GameObject("LowHealthVignette");
            lowHpGo.transform.SetParent(canvasGo.transform, false);
            _lowHealthVignette = lowHpGo.AddComponent<UnityEngine.UI.Image>();
            _lowHealthVignette.sprite = VignetteSprite;
            _lowHealthVignette.color = new Color(1f, 1f, 1f, 0f);
            _lowHealthVignette.raycastTarget = false;
            SetRect(_lowHealthVignette.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var dmgGo = new GameObject("DamageVignette");
            dmgGo.transform.SetParent(canvasGo.transform, false);
            _damageVignette = dmgGo.AddComponent<UnityEngine.UI.Image>();
            _damageVignette.sprite = VignetteSprite;
            _damageVignette.color = new Color(1f, 1f, 1f, 0f);
            _damageVignette.raycastTarget = false;
            SetRect(_damageVignette.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var healGo = new GameObject("HealVignette");
            healGo.transform.SetParent(canvasGo.transform, false);
            _healVignette = healGo.AddComponent<UnityEngine.UI.Image>();
            _healVignette.sprite = VignetteSprite;
            _healVignette.color = new Color(0.24f, 0.90f, 0.62f, 0f);
            _healVignette.raycastTarget = false;
            SetRect(_healVignette.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _flashOverlay = CreatePanel(canvasGo.transform, "FlashOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodAccentBright, 0f));
            _flashOverlay.raycastTarget = false;

            BuildHud(canvasGo.transform);
            BuildTitleScreen(canvasGo.transform);
            BuildPauseScreen(canvasGo.transform);
            BuildEndScreen(canvasGo.transform);
        }

        // ============================================================
        // 1. WARZONE / MW FLOATING TACTICAL GAMEPLAY HUD
        // ============================================================
        void BuildHud(Transform parent)
        {
            _hudRoot = new GameObject("HUD");
            _hudRoot.transform.SetParent(parent, false);
            var rt = _hudRoot.AddComponent<RectTransform>();
            SetRect(rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Overhead enemy health bars layer (behind crosshair, medals & HUD clusters)
            var barsGo = new GameObject("EnemyHealthBars");
            barsGo.transform.SetParent(_hudRoot.transform, false);
            _enemyBarsRoot = barsGo.AddComponent<RectTransform>();
            SetRect(_enemyBarsRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            BuildSniperScopeOverlay(_hudRoot.transform);

            // Top-left: Floating Operation Telemetry over soft directional scrim (no heavy slab!)
            var topLeft = CreateImage(_hudRoot.transform, "ObjectiveCluster", TacticalUiSprites.ScrimLeftToRight,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -104f), new Vector2(416f, -32f),
                Palette.WithAlpha(Palette.CodBgDeep, 0.70f));
            CreatePanel(topLeft.transform, "LeftHairline", new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), Vector2.zero, new Vector2(2f, 0f), Palette.CodAccent).raycastTarget = false;

            string lvlName = SceneManager.GetActiveScene().name.ToUpperInvariant();
            string opLabel = lvlName == "SNIPERRANGE"
                ? "SNIPER PLAYTEST RANGE"
                : (lvlName == "LEVEL2" ? "DESERT BASE COMPOUND" : "KILLHOUSE CARGO YARD");
            _objectiveSectorText = CreateText(topLeft.transform, "SectorText", opLabel, 13, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 2.0f);
            SetRect(_objectiveSectorText.rectTransform, new Vector2(0f, 0.56f), new Vector2(1f, 0.94f), new Vector2(16f, 0f), new Vector2(-12f, 0f));

            _targetsText = CreateText(topLeft.transform, "TargetsText", "14 / 14 HOSTILES", 18, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 1.2f);
            _targetsText.textWrappingMode = TextWrappingModes.NoWrap;
            SetRect(_targetsText.rectTransform, new Vector2(0f, 0.08f), new Vector2(0.60f, 0.56f), new Vector2(16f, 0f), Vector2.zero);

            CreatePanel(topLeft.transform, "StatDiv", new Vector2(0.61f, 0.18f), new Vector2(0.61f, 0.48f), Vector2.zero, new Vector2(1f, 0f), Palette.WithAlpha(Palette.CodBorderLight, 0.28f)).raycastTarget = false;

            _scoreText = CreateText(topLeft.transform, "ScoreText", "SCORE 0", 15, TextAlignmentOptions.MidlineLeft, Palette.CodAccentBright, true, 1.4f);
            _scoreText.textWrappingMode = TextWrappingModes.NoWrap;
            SetRect(_scoreText.rectTransform, new Vector2(0.64f, 0.08f), new Vector2(1f, 0.56f), new Vector2(4f, 0f), new Vector2(-10f, 0f));

            // Top-center: Scrolling Degree Tactical Compass (soft center-fade scrim + RectMask2D tape)
            var compassPanel = CreateImage(_hudRoot.transform, "ThreatCompass", TacticalUiSprites.ScrimCenterFade,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-290f, -72f), new Vector2(290f, -26f),
                Palette.WithAlpha(Palette.CodBgDeep, 0.62f));
            _compassBar = compassPanel.rectTransform;

            var tapeMaskGo = new GameObject("CompassTapeMask");
            tapeMaskGo.transform.SetParent(compassPanel.transform, false);
            var tapeMaskRt = tapeMaskGo.AddComponent<RectTransform>();
            SetRect(tapeMaskRt, new Vector2(0.06f, 0.22f), new Vector2(0.94f, 1f), Vector2.zero, Vector2.zero);
            tapeMaskGo.AddComponent<RectMask2D>();

            _compassTicks.Clear();
            for (int deg = 0; deg < 360; deg += 15)
            {
                bool cardinal = deg % 90 == 0;
                bool inter = deg % 45 == 0 && !cardinal;
                string label = deg switch
                {
                    0 => "N", 45 => "NE", 90 => "E", 135 => "SE",
                    180 => "S", 225 => "SW", 270 => "W", 315 => "NW",
                    _ => deg.ToString("000")
                };

                var tickGo = new GameObject($"Tick_{deg}");
                tickGo.transform.SetParent(tapeMaskRt, false);
                var trt = tickGo.AddComponent<RectTransform>();
                SetRect(trt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-22f, -16f), new Vector2(22f, 16f));

                float markH = cardinal ? 7f : (inter ? 5f : 3.5f);
                CreatePanel(trt, "Mark", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-0.75f, -markH), new Vector2(0.75f, 0f),
                    cardinal ? Palette.CodTextPrimary : Palette.WithAlpha(Palette.CodTextSecondary, 0.65f)).raycastTarget = false;

                var lbl = CreateText(trt, "Lbl", label, cardinal ? 14 : (inter ? 13 : 12), TextAlignmentOptions.Bottom,
                    cardinal ? Palette.CodTextPrimary : (inter ? Palette.CodGold : Palette.CodTextSecondary), cardinal, 1.2f);
                SetRect(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 2f), new Vector2(0f, -8f));

                _compassTicks.Add(new CompassTick { degrees = deg, rt = trt });
            }

            // Gold center caret & bearing readout
            CreatePanel(compassPanel.transform, "CenterCaret", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-1f, -10f), new Vector2(1f, 2f), Palette.CodGold).raycastTarget = false;
            _compassBearingText = CreateText(compassPanel.transform, "Bearing", "000", 13, TextAlignmentOptions.Top, Palette.CodGold, true, 1.8f);
            SetRect(_compassBearingText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-36f, -26f), new Vector2(36f, -8f));

            // Top-right: Live Kill Feed container
            var kfGo = new GameObject("KillFeed");
            kfGo.transform.SetParent(_hudRoot.transform, false);
            var kfRt = kfGo.AddComponent<RectTransform>();
            SetRect(kfRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-460f, -200f), new Vector2(-36f, -32f));
            _killFeedRoot = kfGo.transform;

            // Bottom-left: Warzone Vitals Cluster (Stance Silhouette + Segmented Health Bar)
            var botLeft = CreateImage(_hudRoot.transform, "VitalsCluster", TacticalUiSprites.ScrimLeftToRight,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 36f), new Vector2(376f, 118f),
                Palette.WithAlpha(Palette.CodBgDeep, 0.72f));
            CreatePanel(botLeft.transform, "VitalsRule", new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), Vector2.zero, new Vector2(2f, 0f), Palette.CodHealth).raycastTarget = false;

            _stanceIconImg = CreateImage(botLeft.transform, "StanceIcon", TacticalUiSprites.StanceStandIcon,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -22f), new Vector2(56f, 22f), Palette.CodTextPrimary);
            _stanceIconImg.preserveAspect = true;

            _stanceText = CreateText(botLeft.transform, "Callsign", "NIKTO   STAND", 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, true, 1.8f);
            SetRect(_stanceText.rectTransform, new Vector2(0f, 0.56f), new Vector2(0.76f, 0.92f), new Vector2(66f, 0f), Vector2.zero);

            _healthText = CreateText(botLeft.transform, "HealthText", "100", 30, TextAlignmentOptions.MidlineRight, Palette.CodTextPrimary, true, 0.8f);
            SetRect(_healthText.rectTransform, new Vector2(0.66f, 0.44f), new Vector2(1f, 0.94f), Vector2.zero, new Vector2(-18f, 0f));

            var barBg = CreatePanel(botLeft.transform, "HealthBg", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(66f, 18f), new Vector2(-18f, 30f), Palette.WithAlpha(Palette.CodBgDeep, 0.86f));
            barBg.raycastTarget = false;

            _healthTrailFill = CreatePanel(barBg.transform, "HealthTrail", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.WithAlpha(Palette.CodGold, 0.75f));
            _healthTrailFill.type = UnityEngine.UI.Image.Type.Filled;
            _healthTrailFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _healthTrailFill.fillAmount = 1f;
            _healthTrailFill.raycastTarget = false;

            _healthFill = CreatePanel(barBg.transform, "HealthFill", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.CodHealth);
            _healthFill.type = UnityEngine.UI.Image.Type.Filled;
            _healthFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _healthFill.fillAmount = 1f;
            _healthFill.raycastTarget = false;

            // Subtle 4-segment CoD health bar dividers
            for (int s = 1; s <= 3; s++)
            {
                float fx = s * 0.25f;
                CreatePanel(barBg.transform, $"Seg_{s}", new Vector2(fx, 0f), new Vector2(fx, 1f),
                    new Vector2(-1f, 0f), new Vector2(1f, 0f), Palette.WithAlpha(Palette.CodBgDeep, 0.85f)).raycastTarget = false;
            }

            _lowHealthWarnText = CreateText(_hudRoot.transform, "LowHealthWarn", "CRITICAL VITALS", 13, TextAlignmentOptions.MidlineLeft, Palette.CodAlert, true, 2.4f);
            SetRect(_lowHealthWarnText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 124f), new Vector2(260f, 146f));
            _lowHealthWarnText.gameObject.SetActive(false);

            // Bottom-left Tactical Stim / Heal Syringe Slot (sits cleanly beside VitalsCluster)
            var stimSlot = CreatePanel(_hudRoot.transform, "StimSlot", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(384f, 36f), new Vector2(458f, 118f), Palette.WithAlpha(Palette.CodBgDeep, 0.72f));
            stimSlot.raycastTarget = false;

            _stimFill = CreatePanel(stimSlot.transform, "StimFill", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.WithAlpha(Palette.CodSuccess, 0.16f));
            _stimFill.type = UnityEngine.UI.Image.Type.Filled;
            _stimFill.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
            _stimFill.fillAmount = 1f;
            _stimFill.raycastTarget = false;

            _stimBorder = CreateSlicedImage(stimSlot.transform, "StimBorder", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodSuccess, 0.72f));

            CreateKeycap(stimSlot.transform, "KeyH", "H", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(5f, -21f), new Vector2(25f, -5f));

            _stimIcon = CreateImage(stimSlot.transform, "StimIcon", TacticalUiSprites.SyringeIcon,
                new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), new Vector2(-18f, -18f), new Vector2(18f, 18f), Palette.CodTextPrimary);
            _stimIcon.preserveAspect = true;

            _stimStatusText = CreateText(stimSlot.transform, "StimStatus", "READY", 11, TextAlignmentOptions.Center, Palette.CodSuccess, true, 1.4f);
            SetRect(_stimStatusText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.28f), Vector2.zero, new Vector2(0f, 2f));

            // Bottom-right: Dynamic Weapon Loadout Strip (right-aligned)
            _slotBgs = new UnityEngine.UI.Image[6];
            _slotTopBars = new UnityEngine.UI.Image[6];
            _slotIcons = new UnityEngine.UI.Image[6];
            _slotLabels = new TextMeshProUGUI[6];
            const float slotW = 58f;
            const float slotGap = 5f;
            for (int i = 0; i < 6; i++)
            {
                float rightEdge = -36f - (5 - i) * (slotW + slotGap);
                var slotBg = CreatePanel(_hudRoot.transform, $"WeaponSlot_{i + 1}", new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(rightEdge - slotW, 140f), new Vector2(rightEdge, 184f), Palette.WithAlpha(Palette.CodBgDeep, 0.62f));
                slotBg.raycastTarget = false;
                _slotBgs[i] = slotBg;

                var frame = CreateSlicedImage(slotBg.transform, "Frame", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.55f));
                frame.raycastTarget = false;

                var topBar = CreatePanel(slotBg.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero, Palette.CodBorderSubtle);
                topBar.raycastTarget = false;
                _slotTopBars[i] = topBar;

                var num = CreateText(slotBg.transform, "Num", $"{i + 1}", 12, TextAlignmentOptions.TopLeft, Palette.CodTextSecondary, true, 0.5f);
                SetRect(num.rectTransform, Vector2.zero, Vector2.one, new Vector2(5f, 3f), new Vector2(-4f, -3f));

                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(slotBg.transform, false);
                var icon = iconGo.AddComponent<UnityEngine.UI.Image>();
                icon.sprite = TacticalUiSprites.Solid;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.color = Palette.CodTextSecondary;
                SetRect(icon.rectTransform, new Vector2(0.18f, 0.14f), new Vector2(0.92f, 0.84f), Vector2.zero, Vector2.zero);
                _slotIcons[i] = icon;

                var lbl = CreateText(slotBg.transform, "Name", "", 11, TextAlignmentOptions.BottomRight, Palette.CodTextSecondary, true, 0.5f);
                SetRect(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-5f, -4f));
                _slotLabels[i] = lbl;
            }

            // Bottom-right: Warzone Floating Ammo & Active Weapon Cluster
            var botRight = CreateImage(_hudRoot.transform, "AmmoCluster", TacticalUiSprites.ScrimRightToLeft,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-430f, 36f), new Vector2(-36f, 130f),
                Palette.WithAlpha(Palette.CodBgDeep, 0.72f));
            CreatePanel(botRight.transform, "AmmoRule", new Vector2(1f, 0.14f), new Vector2(1f, 0.86f), new Vector2(-2f, 0f), Vector2.zero, Palette.CodAccent).raycastTarget = false;

            // Active weapon silhouette on the left side of the ammo cluster (just like Warzone!)
            var wIconGo = new GameObject("ActiveWeaponIcon");
            wIconGo.transform.SetParent(botRight.transform, false);
            _activeWeaponIcon = wIconGo.AddComponent<UnityEngine.UI.Image>();
            _activeWeaponIcon.preserveAspect = true;
            _activeWeaponIcon.raycastTarget = false;
            _activeWeaponIcon.color = Palette.WithAlpha(Palette.CodTextPrimary, 0.90f);
            SetRect(_activeWeaponIcon.rectTransform, new Vector2(0f, 0.16f), new Vector2(0.36f, 0.64f), new Vector2(18f, 0f), new Vector2(-6f, 0f));

            _weaponNameText = CreateText(botRight.transform, "WeaponNameText", "MK-4 CARBINE", 14, TextAlignmentOptions.MidlineRight, Palette.CodTextSecondary, true, 1.8f);
            SetRect(_weaponNameText.rectTransform, new Vector2(0.18f, 0.66f), new Vector2(0.80f, 0.96f), Vector2.zero, new Vector2(-6f, 0f));

            var modePill = CreatePanel(botRight.transform, "FireModePill", new Vector2(0.81f, 0.70f), new Vector2(0.96f, 0.92f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodPanelDark, 0.85f));
            modePill.raycastTarget = false;
            _fireModeText = CreateText(modePill.transform, "ModeTxt", "AUTO", 11, TextAlignmentOptions.Center, Palette.CodGold, true, 1.2f);
            SetRect(_fireModeText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _magText = CreateText(botRight.transform, "MagText", "24", 48, TextAlignmentOptions.MidlineRight, Palette.CodTextPrimary, true, 0.5f);
            SetRect(_magText.rectTransform, new Vector2(0.36f, 0.08f), new Vector2(0.71f, 0.68f), Vector2.zero, Vector2.zero);

            CreatePanel(botRight.transform, "AmmoDiv", new Vector2(0.73f, 0.20f), new Vector2(0.73f, 0.58f), Vector2.zero, new Vector2(1f, 0f), Palette.WithAlpha(Palette.CodBorderLight, 0.30f)).raycastTarget = false;

            var bulletIcon = CreateImage(botRight.transform, "BulletIcon", TacticalUiSprites.BulletStackIcon,
                new Vector2(0.75f, 0.24f), new Vector2(0.75f, 0.24f), new Vector2(2f, 0f), new Vector2(18f, 22f), Palette.CodTextSecondary);
            bulletIcon.preserveAspect = true;

            _reserveText = CreateText(botRight.transform, "ReserveText", "120", 22, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, false, 0.8f);
            SetRect(_reserveText.rectTransform, new Vector2(0.79f, 0.14f), new Vector2(0.97f, 0.58f), new Vector2(4f, 0f), Vector2.zero);

            // Keycap reload prompt [R] RELOAD
            var rldWarnGo = new GameObject("ReloadWarnGroup");
            rldWarnGo.transform.SetParent(botRight.transform, false);
            SetRect(rldWarnGo.AddComponent<RectTransform>(), new Vector2(0f, 0.66f), new Vector2(0.42f, 0.94f), new Vector2(14f, 0f), Vector2.zero);
            CreateKeycap(rldWarnGo.transform, "KeyR", "R", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, -10f), new Vector2(22f, 10f));
            _reloadWarnText = CreateText(rldWarnGo.transform, "ReloadWarn", "RELOAD", 13, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 1.8f);
            SetRect(_reloadWarnText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(28f, 0f), Vector2.zero);
            _reloadWarnObj = rldWarnGo;
            _reloadWarnObj.SetActive(false);

            _reloadBarObj = CreatePanel(botRight.transform, "ReloadBg", new Vector2(0.36f, 0f), new Vector2(0.96f, 0f), new Vector2(0f, 6f), new Vector2(0f, 10f), Palette.WithAlpha(Palette.CodBgDeep, 0.85f)).gameObject;
            _reloadFill = CreatePanel(_reloadBarObj.transform, "ReloadFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.CodGold);
            _reloadFill.type = UnityEngine.UI.Image.Type.Filled;
            _reloadFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _reloadFill.raycastTarget = false;
            _reloadBarObj.SetActive(false);

            // Center Reticle with crisp dark shadow + True 4-Spoke CoD X-Hitmarker
            _crosshairTicks = new RectTransform[4];
            Vector2[] sizes = { new Vector2(2f, 9f), new Vector2(2f, 9f), new Vector2(9f, 2f), new Vector2(9f, 2f) };
            for (int i = 0; i < 4; i++)
            {
                var tick = CreatePanel(_hudRoot.transform, $"Crosshair_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), -sizes[i] * 0.5f, sizes[i] * 0.5f, Palette.CodTextPrimary);
                tick.raycastTarget = false;
                var sh = tick.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
                sh.effectDistance = new Vector2(1f, -1f);
                _crosshairTicks[i] = tick.rectTransform;
            }
            _crosshairDot = CreatePanel(_hudRoot.transform, "CrosshairDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, -1.5f), new Vector2(1.5f, 1.5f), Palette.CodTextPrimary);
            _crosshairDot.raycastTarget = false;
            var dotSh = _crosshairDot.gameObject.AddComponent<Shadow>();
            dotSh.effectColor = new Color(0f, 0f, 0f, 0.65f);
            dotSh.effectDistance = new Vector2(1f, -1f);

            var hmGo = new GameObject("HitmarkerRoot");
            hmGo.transform.SetParent(_hudRoot.transform, false);
            _hitmarkerRoot = hmGo.AddComponent<RectTransform>();
            SetRect(_hitmarkerRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _hitmarkerSpokes = new UnityEngine.UI.Image[4];
            float[] angles = { 45f, 135f, 225f, 315f };
            for (int i = 0; i < 4; i++)
            {
                var spoke = CreatePanel(_hitmarkerRoot, $"Spoke_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, 5f), new Vector2(1.5f, 16f), Palette.WithAlpha(Palette.CodTextPrimary, 0f));
                spoke.rectTransform.pivot = new Vector2(0.5f, 0f);
                spoke.rectTransform.anchoredPosition = Vector2.zero;
                spoke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angles[i]);
                spoke.raycastTarget = false;
                _hitmarkerSpokes[i] = spoke;
            }

            // Toast banner
            _toastText = CreateText(_hudRoot.transform, "ToastText", "", 20, TextAlignmentOptions.Center, Palette.CodGold, true, 2.2f);
            SetRect(_toastText.rectTransform, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), new Vector2(-260f, -22f), new Vector2(260f, 22f));
            _toastText.alpha = 0f;

            // Top-Center CoD Medal Pop-In Banner with soft center-fade ribbon
            var medalGo = new GameObject("MedalBanner");
            medalGo.transform.SetParent(_hudRoot.transform, false);
            _medalBannerRoot = medalGo.AddComponent<RectTransform>();
            SetRect(_medalBannerRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-220f, -230f), new Vector2(220f, -88f));
            _medalBannerGroup = medalGo.AddComponent<CanvasGroup>();
            _medalBannerGroup.alpha = 0f;
            _medalBannerGroup.blocksRaycasts = false;
            _medalBannerGroup.interactable = false;

            CreateImage(_medalBannerRoot, "RibbonBg", TacticalUiSprites.ScrimCenterFade,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -142f), new Vector2(0f, -92f),
                Palette.WithAlpha(Palette.CodBgDeep, 0.68f));

            var medalIconGo = new GameObject("MedalIcon");
            medalIconGo.transform.SetParent(_medalBannerRoot, false);
            _medalIconImg = medalIconGo.AddComponent<UnityEngine.UI.Image>();
            _medalIconImg.preserveAspect = true;
            _medalIconImg.raycastTarget = false;
            SetRect(_medalIconImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-46f, -92f), new Vector2(46f, 0f));

            _medalTitleText = CreateText(_medalBannerRoot, "MedalTitle", "KINGSLAYER", 22, TextAlignmentOptions.Center, Palette.CodTextPrimary, true, 2.6f);
            SetRect(_medalTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -118f), new Vector2(0f, -92f));

            _medalSubText = CreateText(_medalBannerRoot, "MedalSub", "HEAVY ELIMINATED  +100", 13, TextAlignmentOptions.Center, Palette.CodGold, true, 1.8f);
            SetRect(_medalSubText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -140f), new Vector2(0f, -118f));
            medalGo.SetActive(false);

            // Bottom-center Tactical Movement Telemetry Pill
            var stuntBg = CreateImage(_hudRoot.transform, "StuntPill", TacticalUiSprites.ScrimCenterFade,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 40f), new Vector2(150f, 72f),
                Palette.WithAlpha(Palette.CodBgDeep, 0.72f));
            CreatePanel(stuntBg.transform, "StuntAccent", new Vector2(0.25f, 1f), new Vector2(0.75f, 1f), new Vector2(0f, -2f), Vector2.zero, Palette.CodAccent).raycastTarget = false;
            _stuntPill = stuntBg.gameObject;
            _stuntPillText = CreateText(stuntBg.transform, "StuntText", "SLIDE   14.0 M/S", 14, TextAlignmentOptions.Center, Palette.CodTextPrimary, true, 2.0f);
            SetRect(_stuntPillText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _stuntPill.SetActive(false);
        }

        // ============================================================
        // 2. CALL OF DUTY MODERN WARFARE 2019 MAIN MENU (3-COLUMN LOBBY)
        // ============================================================
        void BuildTitleScreen(Transform parent)
        {
            _titleRoot = new GameObject("TitleScreen");
            _titleRoot.transform.SetParent(parent, false);
            var rt = _titleRoot.AddComponent<RectTransform>();
            SetRect(rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Top Nav Bar over soft top-down gradient scrim (no heavy dark block!)
            var topBar = CreateImage(_titleRoot.transform, "TopHeader", TacticalUiSprites.ScrimTopDown,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f), Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.78f));
            CreatePanel(topBar.transform, "HeaderRule", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f), Palette.WithAlpha(Palette.CodBorderLight, 0.14f)).raycastTarget = false;

            var brand = CreateText(topBar.transform, "BrandTitle", "REVOKER", 26, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 5.0f);
            SetRect(brand.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(44f, 4f), new Vector2(220f, 0f));

            // Interactive Nav Tabs with live selection state
            _navTabFx = new TacticalButtonFX[3];
            _navTabFx[0] = CreateLobbyNavTab(topBar.transform, "TabPlay", "PLAY", 228f, 94f, true, () => SetActiveLobbyDrawer(0));
            _navTabFx[1] = CreateLobbyNavTab(topBar.transform, "TabArmory", "ARMORY", 328f, 114f, false, () => SetActiveLobbyDrawer(_armoryDrawer.activeSelf ? 0 : 1));
            _navTabFx[2] = CreateLobbyNavTab(topBar.transform, "TabSettings", "SETTINGS", 448f, 122f, false, () => SetActiveLobbyDrawer(_settingsDrawer.activeSelf ? 0 : 2));

            // Compact Warm-Gold SEASON 01 emblem pill
            var seasonPill = CreateSlicedImage(topBar.transform, "SeasonPill", TacticalUiSprites.KeycapPill,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(590f, -13f), new Vector2(706f, 13f), Palette.CodGold);
            var seasonTxt = CreateText(seasonPill.transform, "SeasonTxt", "SEASON 01", 13, TextAlignmentOptions.Center, Palette.CodBgDeep, true, 2.0f);
            SetRect(seasonTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Right operator status badge
            var hexRank = CreateImage(topBar.transform, "RankHex", TacticalUiSprites.HexXpIcon,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-248f, -14f), new Vector2(-220f, 14f), Palette.CodGold);
            hexRank.preserveAspect = true;
            var rankNum = CreateText(hexRank.transform, "RankNum", "55", 12, TextAlignmentOptions.Center, Palette.CodTextPrimary, true, 0f);
            SetRect(rankNum.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var topRight = CreateText(topBar.transform, "TopRightStatus", "TASK FORCE 141", 14, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 2.2f);
            SetRect(topRight.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-210f, 4f), new Vector2(-44f, 0f));

            // Floating Diegetic Overhead Operator Nameplate above Nikto
            var opTagGo = new GameObject("LobbyOperatorTag");
            opTagGo.transform.SetParent(_titleRoot.transform, false);
            var opTagRt = opTagGo.AddComponent<RectTransform>();
            SetRect(opTagRt, new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.78f), new Vector2(-84f, -14f), new Vector2(84f, 14f));
            var lvlBox = CreatePanel(opTagRt, "LvlBox", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, -10f), new Vector2(36f, 10f), Palette.WithAlpha(Palette.CodAccent, 0.85f));
            lvlBox.raycastTarget = false;
            var lvlTxt = CreateText(lvlBox.transform, "Lvl", "55", 12, TextAlignmentOptions.Center, Palette.CodBgDeep, true, 0f);
            SetRect(lvlTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var opName = CreateText(opTagRt, "OpName", "NIKTO", 15, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 2.6f);
            SetRect(opName.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(44f, 0f), Vector2.zero);
            _lobbyOperatorTag = opTagGo;

            // ========================================================
            // LEFT COLUMN: QUICK DEPLOY HERO + TRANSLUCENT PLAYLIST STACK
            // ========================================================
            var leftCol = new GameObject("LeftPlaylistCol");
            leftCol.transform.SetParent(_titleRoot.transform, false);
            var leftRt = leftCol.AddComponent<RectTransform>();
            SetRect(leftRt, new Vector2(0.032f, 0.12f), new Vector2(0.275f, 0.87f), Vector2.zero, Vector2.zero);

            // Featured QUICK DEPLOY Hero Tile
            var heroCard = CreatePanel(leftRt, "QuickDeployCard", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -148f), Vector2.zero, Palette.WithAlpha(Palette.CodPanelSelected, 0.84f));
            var hatch = CreateImage(heroCard.transform, "Hatch", TacticalUiSprites.TacticalHatch, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.045f));
            hatch.type = UnityEngine.UI.Image.Type.Tiled;
            var heroFrame = CreateSlicedImage(heroCard.transform, "BracketFrame", TacticalUiSprites.BracketFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodAccentBright, 0.55f));
            var heroTopRule = CreatePanel(heroCard.transform, "TopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero, Palette.CodAccent);
            heroTopRule.raycastTarget = false;

            var qTitle = CreateText(heroCard.transform, "QTitle", "QUICK DEPLOY", 24, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 2.6f);
            SetRect(qTitle.rectTransform, new Vector2(0f, 0.64f), new Vector2(0.86f, 0.96f), new Vector2(18f, 0f), Vector2.zero);

            _sectorTitleText = CreateText(heroCard.transform, "SecTitle", "KILLHOUSE CARGO YARD", 15, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 1.8f);
            SetRect(_sectorTitleText.rectTransform, new Vector2(0f, 0.42f), new Vector2(1f, 0.66f), new Vector2(18f, 0f), new Vector2(-16f, 0f));

            _sectorIntelText = CreateText(heroCard.transform, "SecIntel", "12 Hostiles  •  Close-quarters 3-lane cargo yard", 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, false, 0.4f);
            SetRect(_sectorIntelText.rectTransform, new Vector2(0f, 0.22f), new Vector2(1f, 0.44f), new Vector2(18f, 0f), new Vector2(-16f, 0f));

            var coreTag = CreateText(heroCard.transform, "CoreTag", "CORE", 12, TextAlignmentOptions.MidlineLeft, Palette.CodAccentBright, true, 2.4f);
            SetRect(coreTag.rectTransform, new Vector2(0f, 0.02f), new Vector2(0.45f, 0.22f), new Vector2(18f, 2f), Vector2.zero);

            var deployCue = CreateText(heroCard.transform, "DeployCue", "DEPLOY", 12, TextAlignmentOptions.MidlineRight, Palette.CodTextPrimary, true, 2.0f);
            SetRect(deployCue.rectTransform, new Vector2(0.55f, 0.02f), new Vector2(1f, 0.22f), Vector2.zero, new Vector2(-34f, 2f));
            var chev = CreateImage(heroCard.transform, "Chev", TacticalUiSprites.ChevronRightIcon,
                new Vector2(1f, 0.12f), new Vector2(1f, 0.12f), new Vector2(-28f, -7f), new Vector2(-14f, 7f), Palette.CodAccentBright);
            chev.preserveAspect = true;

            var heroBtn = heroCard.gameObject.AddComponent<UnityEngine.UI.Button>();
            heroBtn.transition = Selectable.Transition.None;
            heroBtn.onClick.AddListener(() =>
            {
                GameAudio.Instance?.PlayUiClick();
                SceneManager.LoadScene(_selectedScene);
            });
            var heroFx = heroCard.gameObject.AddComponent<TacticalButtonFX>();
            heroFx.targetBg = heroCard;
            heroFx.borderOverlay = heroFrame;
            heroFx.accentBar = heroTopRule;
            heroFx.shiftTarget = qTitle.rectTransform;
            heroFx.normalBg = Palette.WithAlpha(Palette.CodPanelSelected, 0.84f);
            heroFx.hoverBg = Palette.WithAlpha(Palette.CodPanelHover, 0.94f);
            heroFx.normalBorderAlpha = 0.50f;
            heroFx.hoverBorderAlpha = 1.0f;

            // Stacked Translucent Playlist Rows
            _modeRowFx = new TacticalButtonFX[3];
            float rowY = -160f;
            const float rowH = 46f;
            const float rowGap = 6f;

            _modeRowFx[0] = CreateLobbyListRow(leftRt, "Row_Killhouse", "KILLHOUSE CARGO YARD", "12 HOSTILES", rowY, rowH, Palette.CodAccent, Palette.CodSuccess, () => SelectLobbySector("Level1", false));
            rowY -= (rowH + rowGap);
            _modeRowFx[1] = CreateLobbyListRow(leftRt, "Row_DesertBase", "DESERT BASE COMPOUND", "16 HOSTILES", rowY, rowH, Palette.CodAccent, Palette.CodSuccess, () => SelectLobbySector("Level2", false));
            rowY -= (rowH + rowGap);
            _modeRowFx[2] = CreateLobbyListRow(leftRt, "Row_SniperRange", "SNIPER PLAYTEST RANGE", "12 TARGETS", rowY, rowH, Palette.CodAccent, Palette.CodGold, () => SelectLobbySector("SniperRange", false));
            rowY -= (rowH + rowGap + 10f);

            CreateLobbyListRow(leftRt, "Row_Armory", "TACTICAL ARMORY", "7 WEAPONS", rowY, rowH, Palette.CodGold, Palette.CodTextSecondary, () => SetActiveLobbyDrawer(_armoryDrawer.activeSelf ? 0 : 1));
            rowY -= (rowH + rowGap);
            CreateLobbyListRow(leftRt, "Row_Settings", "SETTINGS & CONTROLS", "", rowY, rowH, Palette.CodAccent, Palette.CodTextSecondary, () => SetActiveLobbyDrawer(_settingsDrawer.activeSelf ? 0 : 2));
            rowY -= (rowH + rowGap);
            CreateLobbyListRow(leftRt, "Row_Exit", "EXIT TO DESKTOP", "", rowY, rowH, Palette.CodAlert, Palette.CodAlert, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                Application.Quit();
            });

            // ========================================================
            // RIGHT COLUMN: ACTIVE OPERATION + DAILY CHALLENGES
            // ========================================================
            var rightCol = new GameObject("RightChallengesCol");
            rightCol.transform.SetParent(_titleRoot.transform, false);
            var rightRt = rightCol.AddComponent<RectTransform>();
            SetRect(rightRt, new Vector2(0.735f, 0.18f), new Vector2(0.968f, 0.87f), Vector2.zero, Vector2.zero);

            // Card 1: Active Operation Briefing
            var missionCard = CreatePanel(rightRt, "MissionCard", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -132f), Vector2.zero, Palette.WithAlpha(Palette.CodPanelDark, 0.70f));
            missionCard.raycastTarget = false;
            CreateSlicedImage(missionCard.transform, "Frame", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.70f));
            CreatePanel(missionCard.transform, "TopRule", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero, Palette.CodAccent).raycastTarget = false;

            var mHdr = CreateText(missionCard.transform, "MHdr", "ACTIVE OPERATION", 14, TextAlignmentOptions.MidlineLeft, Palette.CodAccentBright, true, 2.2f);
            SetRect(mHdr.rectTransform, new Vector2(0f, 0.68f), new Vector2(1f, 0.96f), new Vector2(16f, 0f), new Vector2(-14f, 0f));
            CreatePanel(missionCard.transform, "Div", new Vector2(0.04f, 0.66f), new Vector2(0.96f, 0.66f), Vector2.zero, new Vector2(0f, 1f), Palette.WithAlpha(Palette.CodBorderLight, 0.14f)).raycastTarget = false;

            _lobbyMissionDescText = CreateText(missionCard.transform, "MDesc", "Clear all 12 hostiles in the Killhouse Cargo Yard. 6-slot tactical loadout ready.", 14, TextAlignmentOptions.TopLeft, Palette.CodTextPrimary, false, 0.3f);
            SetRect(_lobbyMissionDescText.rectTransform, new Vector2(0f, 0.10f), new Vector2(0.80f, 0.60f), new Vector2(16f, 0f), Vector2.zero);

            var xpHex = CreateImage(missionCard.transform, "XpHex", TacticalUiSprites.HexXpIcon,
                new Vector2(1f, 0.36f), new Vector2(1f, 0.36f), new Vector2(-50f, -18f), new Vector2(-14f, 18f), Palette.CodGold);
            xpHex.preserveAspect = true;
            var xpTxt = CreateText(xpHex.transform, "Xp", "XP", 12, TextAlignmentOptions.Center, Palette.CodGold, true, 0.5f);
            SetRect(xpTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Card 2: Daily Combat Challenges
            var chalCard = CreatePanel(rightRt, "ChallengesCard", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -412f), new Vector2(0f, -148f), Palette.WithAlpha(Palette.CodPanelDark, 0.70f));
            chalCard.raycastTarget = false;
            CreateSlicedImage(chalCard.transform, "Frame", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.70f));
            CreatePanel(chalCard.transform, "TopRule", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.30f)).raycastTarget = false;

            var cHdr = CreateText(chalCard.transform, "CHdr", "DAILY CHALLENGES", 14, TextAlignmentOptions.MidlineLeft, Palette.CodAccentBright, true, 2.2f);
            SetRect(cHdr.rectTransform, new Vector2(0f, 0.82f), new Vector2(0.72f, 0.98f), new Vector2(16f, 0f), Vector2.zero);
            var cTimer = CreateText(chalCard.transform, "CTimer", "ACTIVE", 12, TextAlignmentOptions.MidlineRight, Palette.CodSuccess, true, 1.8f);
            SetRect(cTimer.rectTransform, new Vector2(0.70f, 0.82f), new Vector2(1f, 0.98f), Vector2.zero, new Vector2(-16f, 0f));
            CreatePanel(chalCard.transform, "Div", new Vector2(0.04f, 0.81f), new Vector2(0.96f, 0.81f), Vector2.zero, new Vector2(0f, 1f), Palette.WithAlpha(Palette.CodBorderLight, 0.14f)).raycastTarget = false;

            CreateChallengeRow(chalCard.transform, "Score a Headshot or Long Shot with AX-50 Sniper", "+250", 0.76f, 0.53f);
            CreateChallengeRow(chalCard.transform, "Eliminate a Hostile with K-BAR Stealth Backstab", "+150", 0.50f, 0.27f);
            CreateChallengeRow(chalCard.transform, "Eliminate a Heavy Target for Kingslayer Medal", "+100", 0.24f, 0.03f);

            // Centered Armory & Settings Modals (70-76% screen width)
            BuildArmoryDrawer(_titleRoot.transform);
            BuildSettingsDrawer(_titleRoot.transform);

            // Bottom Footer Bar with soft bottom-up gradient & real keycap badges
            var footer = CreateImage(_titleRoot.transform, "FooterBar", TacticalUiSprites.ScrimBottomUp,
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 48f),
                Palette.WithAlpha(Palette.CodBgDeep, 0.78f));
            BuildKeycapHintStrip(footer.transform);

            SelectLobbySector("Level1", silent: true);
        }

        void BuildKeycapHintStrip(Transform parent)
        {
            (string key, string label, float keyW)[] hints =
            {
                ("WASD", "Move", 48f),
                ("SHIFT", "Sprint / Steady", 52f),
                ("C", "Slide", 24f),
                ("ALT", "Prone", 36f),
                ("Q / E", "Lean", 44f),
                ("F", "Melee", 24f),
                ("H", "Heal Stim", 24f),
                ("RMB", "Aim / Scope", 40f)
            };

            var rowGo = new GameObject("KeycapStrip");
            rowGo.transform.SetParent(parent, false);
            var rrt = rowGo.AddComponent<RectTransform>();
            SetRect(rrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, -14f), new Vector2(460f, 14f));

            float x = 0f;
            for (int i = 0; i < hints.Length; i++)
            {
                var h = hints[i];
                CreateKeycap(rrt, $"K_{i}", h.key, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, -10f), new Vector2(x + h.keyW, 10f));
                x += h.keyW + 7f;
                float lblW = h.label.Length * 7.8f + 16f;
                var lbl = CreateText(rrt, $"L_{i}", h.label, 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, false, 0.4f);
                SetRect(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(x, 0f), new Vector2(x + lblW, 0f));
                x += lblW + 12f;
            }
            rrt.sizeDelta = new Vector2(x, 28f);
        }

        void SetActiveLobbyDrawer(int idx)
        {
            GameAudio.Instance?.PlayUiClick();
            if (_armoryDrawer != null) _armoryDrawer.SetActive(idx == 1);
            if (_settingsDrawer != null) _settingsDrawer.SetActive(idx == 2);
            if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(idx == 0);
            if (_navTabFx != null)
            {
                for (int i = 0; i < _navTabFx.Length; i++)
                    _navTabFx[i]?.SetSelected(i == idx);
            }
        }

        TacticalButtonFX CreateLobbyNavTab(Transform parent, string name, string label, float x, float width, bool active, System.Action onClick)
        {
            var bg = CreatePanel(parent, name, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(x, 0f), new Vector2(x + width, 0f), new Color(0f, 0f, 0f, 0f));
            var topBar = CreatePanel(bg.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -3f), new Vector2(-6f, 0f), Palette.CodAccent);
            topBar.raycastTarget = false;
            var txt = CreateText(bg.transform, "Txt", label, 15, TextAlignmentOptions.Center, Palette.CodTextPrimary, true, 2.4f);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 2f), Vector2.zero);

            var btn = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var fx = bg.gameObject.AddComponent<TacticalButtonFX>();
            fx.targetBg = bg;
            fx.accentBar = topBar;
            fx.normalBg = new Color(0f, 0f, 0f, 0f);
            fx.hoverBg = Palette.WithAlpha(Palette.CodPanelHover, 0.55f);
            fx.selectedBg = Palette.WithAlpha(Palette.CodPanelSelected, 0.45f);
            fx.pressedBg = Palette.WithAlpha(Palette.CodPanelSelected, 0.72f);
            fx.normalAccent = Palette.WithAlpha(Palette.CodAccent, 0f);
            fx.activeAccent = Palette.CodAccent;
            fx.hoverShiftX = 0f;
            fx.SetSelected(active);
            return fx;
        }

        TacticalButtonFX CreateLobbyListRow(Transform parent, string name, string label, string subTag, float yTop, float height, Color accentCol, Color pipCol, System.Action onClick)
        {
            var row = CreateImage(parent, name, TacticalUiSprites.ScrimLeftToRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, yTop - height), new Vector2(0f, yTop),
                Palette.WithAlpha(Palette.CodPanelDark, 0.72f));
            row.raycastTarget = true;

            var border = CreateSlicedImage(row.transform, "Border", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.16f));
            var leftAccent = CreatePanel(row.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f), Palette.WithAlpha(accentCol, 0.25f));
            leftAccent.raycastTarget = false;

            var lbl = CreateText(row.transform, "Label", label, 15, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 1.8f);
            SetRect(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-102f, 0f));

            if (!string.IsNullOrEmpty(subTag))
            {
                var sub = CreateText(row.transform, "Sub", subTag, 12, TextAlignmentOptions.MidlineRight, Palette.CodTextSecondary, false, 1.0f);
                SetRect(sub.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-26f, 0f));
            }

            var pip = CreatePanel(row.transform, "Pip", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, -3.5f), new Vector2(-9f, 3.5f), pipCol);
            pip.raycastTarget = false;

            var btn = row.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var fx = row.gameObject.AddComponent<TacticalButtonFX>();
            fx.targetBg = row;
            fx.borderOverlay = border;
            fx.accentBar = leftAccent;
            fx.shiftTarget = lbl.rectTransform;
            fx.normalBg = Palette.WithAlpha(Palette.CodPanelDark, 0.72f);
            fx.hoverBg = Palette.WithAlpha(Palette.CodPanelHover, 0.90f);
            fx.selectedBg = Palette.WithAlpha(Palette.CodPanelSelected, 0.86f);
            fx.normalAccent = Palette.WithAlpha(accentCol, 0.22f);
            fx.activeAccent = accentCol;
            fx.normalBorderAlpha = 0.16f;
            fx.hoverBorderAlpha = 0.82f;
            return fx;
        }

        void CreateChallengeRow(Transform parent, string desc, string xpVal, float yTop, float yBot)
        {
            var row = new GameObject("ChallengeRow");
            row.transform.SetParent(parent, false);
            var rrt = row.AddComponent<RectTransform>();
            SetRect(rrt, new Vector2(0f, yBot), new Vector2(1f, yTop), new Vector2(16f, 0f), new Vector2(-14f, 0f));

            var txt = CreateText(rrt, "Desc", desc, 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, false, 0.3f);
            SetRect(txt.rectTransform, new Vector2(0f, 0.28f), new Vector2(0.78f, 1f), Vector2.zero, Vector2.zero);

            var bar = CreatePanel(rrt, "Track", new Vector2(0f, 0.10f), new Vector2(0.74f, 0.20f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.16f));
            bar.raycastTarget = false;

            var xpHex = CreateImage(rrt, "XpHex", TacticalUiSprites.HexXpIcon,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-46f, -19f), new Vector2(0f, 19f), Palette.WithAlpha(Palette.CodGold, 0.78f));
            xpHex.preserveAspect = true;
            var xpTxt = CreateText(rrt, "Val", xpVal, 11, TextAlignmentOptions.Center, Palette.CodGold, true, 0f);
            SetRect(xpTxt.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-46f, -12f), new Vector2(0f, 12f));
        }

        void SelectLobbySector(string sceneName, bool silent)
        {
            if (!silent)
            {
                GameAudio.Instance?.PlayUiClick();
                if (_selectedScene == sceneName)
                {
                    SceneManager.LoadScene(_selectedScene);
                    return;
                }
            }

            _selectedScene = sceneName;
            if (_modeRowFx != null && _modeRowFx.Length >= 3)
            {
                _modeRowFx[0]?.SetSelected(sceneName == "Level1");
                _modeRowFx[1]?.SetSelected(sceneName == "Level2");
                _modeRowFx[2]?.SetSelected(sceneName == "SniperRange");
            }

            if (sceneName == "Level2")
            {
                _sectorTitleText.text = "DESERT BASE COMPOUND";
                _sectorIntelText.text = "16 Hostiles  •  Fortified multi-level outpost";
                if (_lobbyMissionDescText != null)
                    _lobbyMissionDescText.text = "Assault the Desert Base Compound and eliminate 16 fortified hostiles across multi-level lanes.";
            }
            else if (sceneName == "SniperRange")
            {
                _sectorTitleText.text = "SNIPER PLAYTEST RANGE";
                _sectorIntelText.text = "12 Moving Targets  •  Dedicated sniper arsenal";
                if (_lobbyMissionDescText != null)
                    _lobbyMissionDescText.text = "Zero in the AX-50 Marksman and M200 Intervention against 12 non-hostile moving targets out to 125m.";
            }
            else
            {
                _sectorTitleText.text = "KILLHOUSE CARGO YARD";
                _sectorIntelText.text = "12 Hostiles  •  Close-quarters 3-lane cargo yard";
                if (_lobbyMissionDescText != null)
                    _lobbyMissionDescText.text = "Clear all 12 hostiles in the Killhouse Cargo Yard. 6-slot tactical loadout ready.";
            }
        }

        static readonly (string slot, string name, string role, string desc, float dmg, float rof, float mob, float rng)[] ArmorySpecs =
        {
            ("01", "PX-9 PISTOL", "SEMI-AUTO SIDEARM", "Fast-handling 9mm tactical sidearm with crisp sight recovery for close-range emergencies.", 0.55f, 0.62f, 0.94f, 0.42f),
            ("02", "VX-45 SMG", "CLOSE-QUARTERS AUTO", "High-cadence submachine gun tuned for aggressive room clearing and slide-cancel pushes.", 0.38f, 0.95f, 0.88f, 0.48f),
            ("03", "MK-4 CARBINE", "TACTICAL ASSAULT RIFLE", "Balanced 5.56mm service carbine with controllable recoil across mid-range engagements.", 0.64f, 0.78f, 0.76f, 0.74f),
            ("04", "M8 BREACHER", "PUMP-ACTION SHOTGUN", "Devastating 12-gauge close-quarters breacher capable of single-blast eliminations.", 0.96f, 0.30f, 0.72f, 0.28f),
            ("05", "K-BAR TACTICAL", "SILENT MELEE", "Combat blade granting +15% sprint mobility and silent one-hit rear takedowns.", 0.85f, 0.68f, 1.00f, 0.14f),
            ("06", "AX-50 MARKSMAN", "BOLT-ACTION SNIPER", "Anti-materiel .50 BMG precision rifle fitted with an open-periphery variable optic.", 1.00f, 0.24f, 0.64f, 0.98f),
            ("07", "M200 INTERVENTION", "LONG-RANGE SNIPER", "Classic .408 bolt-action precision system paired with a full-mask ballistic scope.", 0.98f, 0.22f, 0.62f, 1.00f)
        };

        void BuildArmoryDrawer(Transform parent)
        {
            var backdrop = CreatePanel(parent, "ArmoryDrawer", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.82f));
            var panel = CreatePanel(backdrop.transform, "ArmoryModal", new Vector2(0.13f, 0.12f), new Vector2(0.87f, 0.88f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodPanelDark, 0.96f));
            CreateSlicedImage(panel.transform, "Bracket", TacticalUiSprites.BracketFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.38f));
            CreatePanel(panel.transform, "TopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero, Palette.CodGold).raycastTarget = false;

            var hdr = CreateText(panel.transform, "Hdr", "TACTICAL ARMORY", 24, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 3.0f);
            SetRect(hdr.rectTransform, new Vector2(0f, 0.88f), new Vector2(0.75f, 1f), new Vector2(28f, 0f), new Vector2(0f, -4f));
            var subHdr = CreateText(panel.transform, "SubHdr", "7-WEAPON OPERATOR ARSENAL", 13, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 2.0f);
            SetRect(subHdr.rectTransform, new Vector2(0f, 0.84f), new Vector2(0.75f, 0.90f), new Vector2(28f, 0f), Vector2.zero);

            CreateTacticalButton(panel.transform, "CloseArmory", "CLOSE", new Vector2(0.86f, 0.89f), new Vector2(0.97f, 0.96f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.85f), Palette.CodTextPrimary, Palette.CodAlert, () => SetActiveLobbyDrawer(0));

            CreatePanel(panel.transform, "HdrDiv", new Vector2(0.02f, 0.83f), new Vector2(0.98f, 0.83f), Vector2.zero, new Vector2(0f, 1f), Palette.WithAlpha(Palette.CodBorderLight, 0.14f)).raycastTarget = false;

            // Left Column: Clickable Weapon Roster
            _armoryRowFx = new TacticalButtonFX[ArmorySpecs.Length];
            for (int i = 0; i < ArmorySpecs.Length; i++)
            {
                int idx = i;
                float yTop = 0.80f - i * 0.108f;
                float yBot = yTop - 0.094f;
                var row = CreatePanel(panel.transform, $"ArmoryRow_{i}", new Vector2(0.03f, yBot), new Vector2(0.42f, yTop), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.72f));
                var border = CreateSlicedImage(row.transform, "Border", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.55f));
                var accent = CreatePanel(row.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f), Palette.WithAlpha(Palette.CodAccent, 0.25f));
                accent.raycastTarget = false;

                var title = CreateText(row.transform, "WName", $"{ArmorySpecs[i].slot}   {ArmorySpecs[i].name}", 15, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 1.6f);
                SetRect(title.rectTransform, new Vector2(0f, 0.44f), new Vector2(1f, 0.96f), new Vector2(16f, 0f), new Vector2(-12f, 0f));
                var role = CreateText(row.transform, "WRole", ArmorySpecs[i].role, 12, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, false, 1.0f);
                SetRect(role.rectTransform, new Vector2(0f, 0.04f), new Vector2(1f, 0.48f), new Vector2(16f, 0f), new Vector2(-12f, 0f));

                var btn = row.gameObject.AddComponent<UnityEngine.UI.Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectArmoryWeapon(idx));

                var fx = row.gameObject.AddComponent<TacticalButtonFX>();
                fx.targetBg = row;
                fx.borderOverlay = border;
                fx.accentBar = accent;
                fx.shiftTarget = title.rectTransform;
                fx.normalBg = Palette.WithAlpha(Palette.CodBgDeep, 0.72f);
                fx.hoverBg = Palette.WithAlpha(Palette.CodPanelHover, 0.92f);
                fx.selectedBg = Palette.WithAlpha(Palette.CodPanelSelected, 0.90f);
                _armoryRowFx[i] = fx;
            }

            // Right Column: Weapon Inspector Detail Pane
            var detail = CreatePanel(panel.transform, "ArmoryDetail", new Vector2(0.45f, 0.05f), new Vector2(0.97f, 0.80f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.65f));
            detail.raycastTarget = false;
            CreateSlicedImage(detail.transform, "Frame", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.65f));

            _armoryDetailName = CreateText(detail.transform, "DName", "MK-4 CARBINE", 28, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 2.4f);
            SetRect(_armoryDetailName.rectTransform, new Vector2(0f, 0.84f), new Vector2(1f, 0.97f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            _armoryDetailRole = CreateText(detail.transform, "DRole", "TACTICAL ASSAULT RIFLE", 13, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 2.0f);
            SetRect(_armoryDetailRole.rectTransform, new Vector2(0f, 0.77f), new Vector2(1f, 0.85f), new Vector2(24f, 0f), new Vector2(-24f, 0f));

            var previewBox = CreatePanel(detail.transform, "PreviewBox", new Vector2(0.05f, 0.44f), new Vector2(0.95f, 0.74f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodPanelDark, 0.65f));
            previewBox.raycastTarget = false;
            var previewHatch = CreateImage(previewBox.transform, "Hatch", TacticalUiSprites.TacticalHatch, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.035f));
            previewHatch.type = UnityEngine.UI.Image.Type.Tiled;
            var dIconGo = new GameObject("PreviewIcon");
            dIconGo.transform.SetParent(previewBox.transform, false);
            _armoryDetailIcon = dIconGo.AddComponent<UnityEngine.UI.Image>();
            _armoryDetailIcon.preserveAspect = true;
            _armoryDetailIcon.raycastTarget = false;
            _armoryDetailIcon.color = Palette.CodTextPrimary;
            SetRect(_armoryDetailIcon.rectTransform, new Vector2(0.12f, 0.14f), new Vector2(0.88f, 0.86f), Vector2.zero, Vector2.zero);

            _armoryDetailDesc = CreateText(detail.transform, "DDesc", "", 14, TextAlignmentOptions.TopLeft, Palette.CodTextSecondary, false, 0.3f);
            SetRect(_armoryDetailDesc.rectTransform, new Vector2(0.05f, 0.30f), new Vector2(0.95f, 0.42f), Vector2.zero, Vector2.zero);

            string[] statNames = { "DAMAGE", "FIRE RATE", "MOBILITY", "RANGE" };
            _armoryStatFills = new UnityEngine.UI.Image[4];
            _armoryStatVals = new TextMeshProUGUI[4];
            for (int s = 0; s < 4; s++)
            {
                float syTop = 0.28f - s * 0.062f;
                float syBot = syTop - 0.050f;
                CreateLabeledStatBar(detail.transform, statNames[s], new Vector2(0.05f, syBot), new Vector2(0.95f, syTop), out _armoryStatFills[s], out _armoryStatVals[s]);
            }

            SelectArmoryWeapon(2);
            _armoryDrawer = backdrop.gameObject;
            _armoryDrawer.SetActive(false);
        }

        void SelectArmoryWeapon(int idx)
        {
            if (idx < 0 || idx >= ArmorySpecs.Length) return;
            var spec = ArmorySpecs[idx];
            for (int i = 0; i < _armoryRowFx.Length; i++)
                _armoryRowFx[i]?.SetSelected(i == idx);

            if (_armoryDetailName != null) _armoryDetailName.text = spec.name;
            if (_armoryDetailRole != null) _armoryDetailRole.text = $"{spec.slot}  •  {spec.role}";
            if (_armoryDetailDesc != null) _armoryDetailDesc.text = spec.desc;

            if (_armoryDetailIcon != null)
            {
                Sprite icon = null;
                var ws = GameLoop.Instance?.Weapon;
                if (ws != null && idx < ws.LoadoutCount)
                    icon = ws.GetSlotDefinition(idx)?.silhouetteIcon;
                _armoryDetailIcon.sprite = icon != null ? icon : TacticalUiSprites.BulletStackIcon;
                _armoryDetailIcon.color = icon != null ? Palette.CodTextPrimary : Palette.WithAlpha(Palette.CodTextSecondary, 0.45f);
            }

            float[] vals = { spec.dmg, spec.rof, spec.mob, spec.rng };
            for (int s = 0; s < 4; s++)
            {
                if (_armoryStatFills[s] != null) _armoryStatFills[s].fillAmount = vals[s];
                if (_armoryStatVals[s] != null) _armoryStatVals[s].text = Mathf.RoundToInt(vals[s] * 100f).ToString();
            }
        }

        void BuildSettingsDrawer(Transform parent)
        {
            var backdrop = CreatePanel(parent, "SettingsDrawer", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.82f));
            var panel = CreatePanel(backdrop.transform, "SettingsModal", new Vector2(0.17f, 0.16f), new Vector2(0.83f, 0.84f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodPanelDark, 0.96f));
            CreateSlicedImage(panel.transform, "Bracket", TacticalUiSprites.BracketFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.38f));
            CreatePanel(panel.transform, "TopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero, Palette.CodAccent).raycastTarget = false;

            var hdr = CreateText(panel.transform, "Hdr", "SETTINGS & CONTROLS", 24, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 3.0f);
            SetRect(hdr.rectTransform, new Vector2(0f, 0.86f), new Vector2(0.75f, 1f), new Vector2(28f, 0f), new Vector2(0f, -4f));

            CreateTacticalButton(panel.transform, "CloseSettings", "CLOSE", new Vector2(0.84f, 0.88f), new Vector2(0.96f, 0.95f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.85f), Palette.CodTextPrimary, Palette.CodAlert, () => SetActiveLobbyDrawer(0));

            CreatePanel(panel.transform, "HdrDiv", new Vector2(0.03f, 0.84f), new Vector2(0.97f, 0.84f), Vector2.zero, new Vector2(0f, 1f), Palette.WithAlpha(Palette.CodBorderLight, 0.14f)).raycastTarget = false;

            // Left: Audio & Input Sliders
            var audioHdr = CreateText(panel.transform, "AudioHdr", "AUDIO & SENSITIVITY", 14, TextAlignmentOptions.MidlineLeft, Palette.CodAccentBright, true, 2.2f);
            SetRect(audioHdr.rectTransform, new Vector2(0.04f, 0.74f), new Vector2(0.48f, 0.82f), Vector2.zero, Vector2.zero);

            CreateVolumeSlider(panel.transform, "SFX VOLUME", new Vector2(0.04f, 0.62f), new Vector2(0.48f, 0.71f), GameAudio.SFXVol, 0f, 1f, true, v => GameAudio.SFXVol = v);
            CreateVolumeSlider(panel.transform, "AMBIENT VOLUME", new Vector2(0.04f, 0.49f), new Vector2(0.48f, 0.58f), GameAudio.MusicVol, 0f, 1f, true, v => GameAudio.MusicVol = v);
            CreateVolumeSlider(panel.transform, "MOUSE SENSITIVITY", new Vector2(0.04f, 0.36f), new Vector2(0.48f, 0.45f), FPSController.GlobalSensitivity, 0.04f, 0.40f, false, v => FPSController.GlobalSensitivity = v);

            // Right: Tactical Controls Reference
            var ctrlHdr = CreateText(panel.transform, "CtrlHdr", "TACTICAL CONTROLS", 14, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 2.2f);
            SetRect(ctrlHdr.rectTransform, new Vector2(0.54f, 0.74f), new Vector2(0.96f, 0.82f), Vector2.zero, Vector2.zero);
            BuildControlsReferenceTable(panel.transform, new Vector2(0.54f, 0.12f), new Vector2(0.96f, 0.72f));

            _settingsDrawer = backdrop.gameObject;
            _settingsDrawer.SetActive(false);
        }

        // ============================================================
        // 3. CALL OF DUTY TACTICAL PAUSE OVERLAY (2-COLUMN MODAL)
        // ============================================================
        void BuildPauseScreen(Transform parent)
        {
            _pauseRoot = CreatePanel(parent, "PauseScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.80f)).gameObject;
            var card = CreatePanel(_pauseRoot.transform, "PauseCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, -260f), new Vector2(460f, 260f), Palette.WithAlpha(Palette.CodPanelDark, 0.96f));
            CreateSlicedImage(card.transform, "Bracket", TacticalUiSprites.BracketFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.38f));
            CreatePanel(card.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero, Palette.CodAccent).raycastTarget = false;

            var header = CreateText(card.transform, "PauseHeader", "OPERATIONS PAUSED", 28, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 3.0f);
            SetRect(header.rectTransform, new Vector2(0.04f, 0.84f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero);
            CreatePanel(card.transform, "HdrDiv", new Vector2(0.04f, 0.82f), new Vector2(0.96f, 0.82f), Vector2.zero, new Vector2(0f, 1f), Palette.WithAlpha(Palette.CodBorderLight, 0.14f)).raycastTarget = false;

            // Left Column: Action Buttons
            CreateTacticalButton(card.transform, "ResumeBtn", "RESUME OPERATION", new Vector2(0.04f, 0.62f), new Vector2(0.44f, 0.74f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodPanelSelected, 0.92f), Palette.CodTextPrimary, Palette.CodAccent, () =>
                {
                    GameAudio.Instance?.PlayUiClick();
                    GameLoop.Instance?.Resume();
                });
            CreateTacticalButton(card.transform, "RestartBtn", "REDEPLOY SECTOR", new Vector2(0.04f, 0.46f), new Vector2(0.44f, 0.58f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.82f), Palette.CodTextPrimary, Palette.CodGold, () =>
                {
                    GameAudio.Instance?.PlayUiClick();
                    GameLoop.Instance?.RestartLevel();
                });
            CreateTacticalButton(card.transform, "MenuBtn", "ABORT TO HQ", new Vector2(0.04f, 0.30f), new Vector2(0.44f, 0.42f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.82f), Palette.CodTextSecondary, Palette.CodAlert, () =>
                {
                    GameAudio.Instance?.PlayUiClick();
                    GameLoop.Instance?.ReturnToMenu();
                });

            // Right Column: Sliders + Compact Controls
            CreateVolumeSlider(card.transform, "SFX VOLUME", new Vector2(0.49f, 0.67f), new Vector2(0.96f, 0.76f), GameAudio.SFXVol, 0f, 1f, true, v => GameAudio.SFXVol = v);
            CreateVolumeSlider(card.transform, "AMBIENT VOLUME", new Vector2(0.49f, 0.56f), new Vector2(0.96f, 0.65f), GameAudio.MusicVol, 0f, 1f, true, v => GameAudio.MusicVol = v);
            CreateVolumeSlider(card.transform, "SENSITIVITY", new Vector2(0.49f, 0.45f), new Vector2(0.96f, 0.54f), FPSController.GlobalSensitivity, 0.04f, 0.40f, false, v => FPSController.GlobalSensitivity = v);

            BuildControlsReferenceTable(card.transform, new Vector2(0.49f, 0.07f), new Vector2(0.96f, 0.41f));
        }

        // ============================================================
        // 4. CALL OF DUTY AFTER-ACTION REPORT (END SCREEN)
        // ============================================================
        void BuildEndScreen(Transform parent)
        {
            _endRoot = CreatePanel(parent, "EndScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.86f)).gameObject;
            var card = CreatePanel(_endRoot.transform, "EndCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430f, -280f), new Vector2(430f, 280f), Palette.WithAlpha(Palette.CodPanelDark, 0.96f));
            CreateSlicedImage(card.transform, "Bracket", TacticalUiSprites.BracketFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.38f));
            _endTopBar = CreatePanel(card.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero, Palette.CodSuccess);

            _endTitleText = CreateText(card.transform, "EndTitle", "MISSION ACCOMPLISHED", 36, TextAlignmentOptions.Center, Palette.CodTextPrimary, true, 3.2f);
            SetRect(_endTitleText.rectTransform, new Vector2(0f, 0.80f), new Vector2(1f, 0.95f), Vector2.zero, Vector2.zero);

            _endSubtitleText = CreateText(card.transform, "EndSub", "AFTER-ACTION REPORT  •  TASK FORCE 141", 13, TextAlignmentOptions.Center, Palette.CodGold, true, 2.4f);
            SetRect(_endSubtitleText.rectTransform, new Vector2(0f, 0.72f), new Vector2(1f, 0.80f), Vector2.zero, Vector2.zero);

            // 4-cell AAR Telemetry Grid
            _aarScoreVal = CreateAarCell(card.transform, "FINAL SCORE", "0", new Vector2(0.04f, 0.50f), new Vector2(0.26f, 0.69f), Palette.CodGold);
            _aarKillsVal = CreateAarCell(card.transform, "ELIMINATIONS", "0 / 0", new Vector2(0.28f, 0.50f), new Vector2(0.50f, 0.69f), Palette.CodTextPrimary);
            _aarTimeVal = CreateAarCell(card.transform, "MISSION TIME", "0.0s", new Vector2(0.52f, 0.50f), new Vector2(0.74f, 0.69f), Palette.CodTextPrimary);
            _aarRatingVal = CreateAarCell(card.transform, "GRADE", "A", new Vector2(0.76f, 0.50f), new Vector2(0.96f, 0.69f), Palette.CodAccentBright);

            // AAR Earned Medals Strip
            var medalsBg = CreatePanel(card.transform, "AarMedalsBg", new Vector2(0.04f, 0.25f), new Vector2(0.96f, 0.46f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.78f));
            CreateSlicedImage(medalsBg.transform, "Frame", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.60f));
            var medalsLbl = CreateText(medalsBg.transform, "MedalsLbl", "MEDALS EARNED", 12, TextAlignmentOptions.TopLeft, Palette.CodTextSecondary, true, 2.0f);
            SetRect(medalsLbl.rectTransform, new Vector2(0f, 0.76f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -6f));
            var stripGo = new GameObject("MedalsStrip");
            stripGo.transform.SetParent(medalsBg.transform, false);
            var stripRt = stripGo.AddComponent<RectTransform>();
            SetRect(stripRt, new Vector2(0f, 0f), new Vector2(1f, 0.76f), new Vector2(12f, 6f), new Vector2(-12f, -2f));
            _aarMedalsStrip = stripRt;

            // Clean Horizontal Action Bar
            _nextButton = CreateTacticalButton(card.transform, "NextBtn", "NEXT OPERATION", new Vector2(0.04f, 0.07f), new Vector2(0.34f, 0.18f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodPanelSelected, 0.92f), Palette.CodTextPrimary, Palette.CodAccent, () =>
                {
                    GameAudio.Instance?.PlayUiClick();
                    GameLoop.Instance?.LoadNextLevel();
                });
            CreateTacticalButton(card.transform, "RetryBtn", "REDEPLOY", new Vector2(0.36f, 0.07f), new Vector2(0.65f, 0.18f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.85f), Palette.CodTextPrimary, Palette.CodGold, () =>
                {
                    GameAudio.Instance?.PlayUiClick();
                    GameLoop.Instance?.RestartLevel();
                });
            CreateTacticalButton(card.transform, "EndMenuBtn", "RETURN TO HQ", new Vector2(0.67f, 0.07f), new Vector2(0.96f, 0.18f), Vector2.zero, Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.85f), Palette.CodTextSecondary, Palette.CodBorderLight, () =>
                {
                    GameAudio.Instance?.PlayUiClick();
                    GameLoop.Instance?.ReturnToMenu();
                });
        }

        TextMeshProUGUI CreateAarCell(Transform parent, string label, string val, Vector2 aMin, Vector2 aMax, Color valCol)
        {
            var box = CreatePanel(parent, $"Aar_{label}", aMin, aMax, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.78f));
            CreateSlicedImage(box.transform, "Frame", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.65f));
            CreatePanel(box.transform, "TopLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero, Palette.WithAlpha(valCol, 0.75f)).raycastTarget = false;
            var lbl = CreateText(box.transform, "Lbl", label, 12, TextAlignmentOptions.Center, Palette.CodTextSecondary, true, 1.8f);
            SetRect(lbl.rectTransform, new Vector2(0f, 0.60f), new Vector2(1f, 0.94f), Vector2.zero, Vector2.zero);
            var v = CreateText(box.transform, "Val", val, 28, TextAlignmentOptions.Center, valCol, true, 1.0f);
            SetRect(v.rectTransform, new Vector2(0f, 0.06f), new Vector2(1f, 0.62f), Vector2.zero, Vector2.zero);
            return v;
        }

        // ============================================================
        // EVENTS & RUNTIME FEEDBACK
        // ============================================================
        void OnStateChanged(RunState state)
        {
            bool isTitle = GameLoop.Instance != null && GameLoop.Instance.isTitleScene;
            _titleRoot.SetActive(isTitle);
            _hudRoot.SetActive(!isTitle && state == RunState.Running);
            _pauseRoot.SetActive(!isTitle && state == RunState.Paused);
            _endRoot.SetActive(!isTitle && (state == RunState.Won || state == RunState.Lost));

            if (state != RunState.Running)
            {
                _lowHealthAlpha = 0f;
                if (_lowHealthVignette != null)
                {
                    _lowHealthVignette.color = new Color(1f, 1f, 1f, 0f);
                    _lowHealthVignette.rectTransform.localScale = Vector3.one;
                }
                if (_damageVignette != null)
                    _damageVignette.color = new Color(1f, 1f, 1f, 0f);
                if (_lowHealthWarnText != null)
                    _lowHealthWarnText.gameObject.SetActive(false);
                if (_enemyBarsRoot != null)
                    _enemyBarsRoot.gameObject.SetActive(false);
                if (_sniperScopeRoot != null)
                    _sniperScopeRoot.SetActive(false);
                if (_classicScopeRoot != null)
                    _classicScopeRoot.SetActive(false);
                VisibleEnemyBarCount = 0;
            }
            else if (_enemyBarsRoot != null)
            {
                _enemyBarsRoot.gameObject.SetActive(true);
            }

            if (state == RunState.Won || state == RunState.Lost)
            {
                bool won = state == RunState.Won;
                _endTitleText.text = won ? "MISSION ACCOMPLISHED" : "K.I.A.  •  OPERATIVE DOWN";
                _endTitleText.color = won ? Palette.CodTextPrimary : Palette.CodAlert;
                _endTopBar.color = won ? Palette.CodSuccess : Palette.CodAlert;

                var loop = GameLoop.Instance;
                int score = loop != null ? loop.Score : 0;
                int kills = loop != null ? loop.EnemiesDefeated : 0;
                int total = loop != null ? loop.EnemiesTotal : 0;
                float sec = loop != null ? loop.ElapsedSeconds : 0f;

                _aarScoreVal.text = score.ToString();
                _aarKillsVal.text = $"{kills} / {total}";
                _aarTimeVal.text = $"{sec:0.0}s";
                _aarRatingVal.text = !won ? "C" : (sec < 75f ? "S" : (sec < 130f ? "A" : "B"));

                bool hasNext = won && loop != null && !string.IsNullOrEmpty(loop.nextSceneName);
                _nextButton.gameObject.SetActive(hasNext);
                PopulateAarMedals();

                if (won) TriggerScreenFlash(Palette.CodAccentBright, 0.28f, 0.25f);
            }
        }

        void OnProgressChanged(int remaining, int total, int score)
        {
            if (_targetsText != null) _targetsText.text = $"{remaining} / {total} HOSTILES";
            if (_scoreText != null) _scoreText.text = $"SCORE {score}";
        }

        void OnHealthChanged(float current, float max)
        {
            _healthText.text = $"{Mathf.CeilToInt(current)}";
            float target = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _healthFill.color = target > 0.45f ? Palette.CodHealth : (target > 0.28f ? Palette.CodWarn : Palette.CodAlert);

            if (_healthTween != null) StopCoroutine(_healthTween);
            float start = _targetHealthFill;
            _targetHealthFill = target;
            _healthTween = StartCoroutine(Ease.Tween(0.24f, k =>
            {
                _healthFill.fillAmount = Mathf.Lerp(start, target, k);
            }, Ease.OutCubic, true));
        }

        void OnPlayerDamaged() => TriggerDamageVignette();

        void RefreshWeaponSlots(WeaponSystem weapon)
        {
            if (_slotBgs == null || weapon == null) return;
            int activeCount = Mathf.Min(weapon.LoadoutCount, _slotBgs.Length);
            const float slotW = 58f;
            const float slotGap = 5f;
            for (int i = 0; i < _slotBgs.Length; i++)
            {
                var def = weapon.GetSlotDefinition(i);
                bool valid = def != null && i < activeCount;
                _slotBgs[i].gameObject.SetActive(valid);
                if (!valid) continue;

                float rightEdge = -36f - (activeCount - 1 - i) * (slotW + slotGap);
                SetRect(_slotBgs[i].rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(rightEdge - slotW, 140f), new Vector2(rightEdge, 184f));

                if (def.silhouetteIcon != null)
                {
                    _slotIcons[i].sprite = def.silhouetteIcon;
                    _slotIcons[i].enabled = true;
                    _slotLabels[i].text = "";
                }
                else
                {
                    _slotIcons[i].enabled = false;
                    _slotLabels[i].text = def.weaponId.ToUpperInvariant();
                }
            }
        }

        void OnWeaponSwitched(int activeIdx, WeaponDefinition def)
        {
            if (def != null && _weaponNameText != null)
            {
                _weaponNameText.text = def.displayName.ToUpperInvariant();
                if (_fireModeText != null)
                    _fireModeText.text = def.isMelee ? "MELEE" : (def.fireMode == FireMode.FullAuto ? "AUTO" : "SEMI");
            }

            if (_activeWeaponIcon != null && def != null)
            {
                _activeWeaponIcon.sprite = def.silhouetteIcon;
                _activeWeaponIcon.enabled = def.silhouetteIcon != null;
            }

            if (def != null && def.isMelee && _magText != null)
            {
                _magText.text = "—";
                _magText.color = Palette.CodTextPrimary;
                if (_reserveText != null) _reserveText.text = "MELEE";
                if (_reloadBarObj != null) _reloadBarObj.SetActive(false);
                if (_reloadWarnObj != null) _reloadWarnObj.SetActive(false);
            }

            if (_slotBgs != null)
            {
                for (int i = 0; i < _slotBgs.Length; i++)
                {
                    bool active = i == activeIdx;
                    _slotBgs[i].color = active ? Palette.WithAlpha(Palette.CodPanelSelected, 0.90f) : Palette.WithAlpha(Palette.CodBgDeep, 0.56f);
                    if (_slotTopBars[i] != null)
                        _slotTopBars[i].color = active ? Palette.CodTextPrimary : Palette.WithAlpha(Palette.CodBorderSubtle, 0.45f);
                    if (_slotIcons[i] != null)
                        _slotIcons[i].color = active ? Palette.CodTextPrimary : Palette.WithAlpha(Palette.CodTextSecondary, 0.55f);
                }
            }
        }

        void OnAmmoChanged(int current, int reserve, bool reloading)
        {
            var ws = GameLoop.Instance?.Weapon;
            if (ws != null && ws.IsMeleeActive)
            {
                _magText.text = "—";
                _magText.color = Palette.CodTextPrimary;
                _reserveText.text = "MELEE";
                _reloadBarObj.SetActive(false);
                _reloadWarnObj.SetActive(false);
                return;
            }

            int magMax = ws?.ActiveDefinition != null ? ws.ActiveDefinition.magazineSize : 24;
            bool low = !reloading && current <= Mathf.Max(3, magMax / 4);

            _magText.text = reloading ? "RLD" : current.ToString();
            _magText.color = low ? Palette.CodAlert : (reloading ? Palette.CodGold : Palette.CodTextPrimary);
            _reserveText.text = reserve.ToString();
            _reloadBarObj.SetActive(reloading);
            _reloadWarnObj.SetActive(low && reserve > 0);
        }

        void OnHitConfirmed(bool critical)
        {
            if (_hitmarkerRoutine != null) StopCoroutine(_hitmarkerRoutine);
            _hitmarkerRoutine = StartCoroutine(HitmarkerCoroutine(critical));
        }

        public void PushKillFeed(string targetName, int points)
        {
            if (this == null || !isActiveAndEnabled || _killFeedRoot == null) return;
            string weaponTag = GameLoop.Instance?.Weapon?.ActiveDefinition != null
                ? GameLoop.Instance.Weapon.ActiveDefinition.displayName
                : "WEAPON";

            var rowBg = CreateImage(_killFeedRoot, "KFRow", TacticalUiSprites.ScrimRightToLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f), Vector2.zero,
                Palette.WithAlpha(Palette.CodBgDeep, 0.68f));
            var cg = rowBg.gameObject.AddComponent<CanvasGroup>();
            CreatePanel(rowBg.transform, "Tick", new Vector2(1f, 0.15f), new Vector2(1f, 0.85f), new Vector2(-2f, 0f), Vector2.zero, Palette.CodGold).raycastTarget = false;

            string rich = $"<color=#7CC4ED>NIKTO</color>  <color=#9BA7AF>[{weaponTag}]</color>  {targetName}  <color=#D8B25C>+{points}</color>";
            var line = CreateText(rowBg.transform, "KFLine", rich, 13, TextAlignmentOptions.MidlineRight, Palette.CodTextPrimary, true, 0.8f);
            SetRect(line.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-10f, 0f));

            _killFeedRows.Insert(0, rowBg.rectTransform);
            while (_killFeedRows.Count > 4)
            {
                var old = _killFeedRows[_killFeedRows.Count - 1];
                _killFeedRows.RemoveAt(_killFeedRows.Count - 1);
                if (old != null) Destroy(old.gameObject);
            }
            LayoutKillFeed();
            StartCoroutine(FadeKillFeedRow(rowBg.rectTransform, cg));
        }

        void LayoutKillFeed()
        {
            for (int i = 0; i < _killFeedRows.Count; i++)
            {
                if (_killFeedRows[i] == null) continue;
                float y = -i * 30f;
                SetRect(_killFeedRows[i], new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - 26f), new Vector2(0f, y));
            }
        }

        IEnumerator FadeKillFeedRow(RectTransform row, CanvasGroup cg)
        {
            yield return new WaitForSecondsRealtime(2.8f);
            yield return Ease.Tween(0.55f, k =>
            {
                if (cg != null) cg.alpha = 1f - k;
            }, Ease.OutCubic, true);
            if (row != null)
            {
                _killFeedRows.Remove(row);
                Destroy(row.gameObject);
                LayoutKillFeed();
            }
        }

        public void EnqueueMedal(MedalAward award)
        {
            if (this == null || !isActiveAndEnabled || _medalBannerRoot == null) return;
            _medalQueue.Enqueue(award);
            if (_medalRoutine == null)
                _medalRoutine = StartCoroutine(MedalQueueCoroutine());
        }

        IEnumerator MedalQueueCoroutine()
        {
            _medalBannerRoot.gameObject.SetActive(true);
            while (_medalQueue.Count > 0)
            {
                var award = _medalQueue.Dequeue();
                if (_toastText != null) _toastText.alpha = 0f;

                _medalIconImg.sprite = award.icon != null ? award.icon : MedalSystem.Instance?.GetIcon(award.type);
                _medalIconImg.enabled = _medalIconImg.sprite != null;
                _medalTitleText.text = award.title;
                _medalSubText.text = $"{award.subtitle}  +{award.bonusPoints}";
                _medalSubText.color = award.highTier ? Palette.CodGold : Palette.CodAccentBright;

                GameAudio.Instance?.PlayMedalEarned(award.highTier);

                yield return Ease.Tween(0.22f, k =>
                {
                    float s = Mathf.Lerp(1.65f, 1.0f, k);
                    _medalIconImg.rectTransform.localScale = Vector3.one * s;
                    _medalBannerGroup.alpha = Mathf.Clamp01(k * 1.4f);
                }, Ease.OutBack, true);

                _medalIconImg.rectTransform.localScale = Vector3.one;
                _medalBannerGroup.alpha = 1f;

                float hold = _medalQueue.Count > 0 ? 1.15f : 1.85f;
                yield return new WaitForSecondsRealtime(hold);

                yield return Ease.Tween(0.28f, k =>
                {
                    _medalBannerGroup.alpha = 1f - k;
                }, Ease.OutCubic, true);
            }

            _medalBannerGroup.alpha = 0f;
            _medalBannerRoot.gameObject.SetActive(false);
            _medalRoutine = null;
        }

        void PopulateAarMedals()
        {
            if (_aarMedalsStrip == null) return;
            for (int i = _aarMedalsStrip.childCount - 1; i >= 0; i--)
                Destroy(_aarMedalsStrip.GetChild(i).gameObject);

            var ms = MedalSystem.Instance;
            if (ms == null || ms.EarnedCounts.Count == 0)
            {
                var none = CreateText(_aarMedalsStrip, "None", "NO MEDALS EARNED THIS OPERATION", 13, TextAlignmentOptions.Center, Palette.CodTextSecondary, false, 1.4f);
                SetRect(none.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                return;
            }

            int idx = 0;
            const int maxShow = 6;
            float slotW = 1f / maxShow;
            foreach (var kv in ms.EarnedCounts)
            {
                if (idx >= maxShow) break;
                float x0 = idx * slotW;
                float x1 = x0 + slotW;

                var cell = new GameObject($"Medal_{kv.Key}");
                cell.transform.SetParent(_aarMedalsStrip, false);
                var crt = cell.AddComponent<RectTransform>();
                SetRect(crt, new Vector2(x0, 0f), new Vector2(x1, 1f), new Vector2(2f, 0f), new Vector2(-2f, 0f));

                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(crt, false);
                var img = iconGo.AddComponent<UnityEngine.UI.Image>();
                img.sprite = ms.GetIcon(kv.Key);
                img.preserveAspect = true;
                img.raycastTarget = false;
                SetRect(img.rectTransform, new Vector2(0.5f, 0.28f), new Vector2(0.5f, 0.96f), new Vector2(-24f, 0f), new Vector2(24f, 0f));

                var cnt = CreateText(crt, "Cnt", $"x{kv.Value}", 13, TextAlignmentOptions.Center, Palette.CodGold, true, 0.8f);
                SetRect(cnt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.30f), Vector2.zero, Vector2.zero);
                idx++;
            }
        }

        public void ShowBannerToast(string message, Color color)
        {
            if (this == null || !isActiveAndEnabled) return;
            if (_medalRoutine != null) return;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastCoroutine(message, color));
        }

        IEnumerator HitmarkerCoroutine(bool critical)
        {
            Color col = critical ? Palette.CodAlert : Palette.CodTextPrimary;
            _hitmarkerRoot.localScale = Vector3.one * (critical ? 1.30f : 1.0f);
            yield return Ease.Tween(0.15f, k =>
            {
                Color c = Palette.WithAlpha(col, 1f - k);
                for (int i = 0; i < _hitmarkerSpokes.Length; i++)
                    _hitmarkerSpokes[i].color = c;
            }, Ease.OutCubic, true);
        }

        IEnumerator ToastCoroutine(string msg, Color col)
        {
            _toastText.text = msg;
            _toastText.color = col;
            _toastText.alpha = 1f;
            Vector2 startPos = new Vector2(0f, -8f);
            Vector2 endPos = new Vector2(0f, 20f);

            yield return Ease.Tween(0.85f, k =>
            {
                _toastText.rectTransform.anchoredPosition = Vector2.Lerp(startPos, endPos, k);
                _toastText.alpha = 1f - Mathf.Pow(k, 2f);
            }, Ease.OutCubic, true);

            _toastText.alpha = 0f;
        }

        void TriggerDamageVignette()
        {
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(Ease.Tween(0.32f, k =>
            {
                _damageVignette.color = new Color(1f, 1f, 1f, 0.72f * (1f - k));
            }, Ease.OutCubic, true));
        }

        void UpdateLowHealthEffect()
        {
            if (_lowHealthVignette == null) return;
            var player = GameLoop.Instance != null ? GameLoop.Instance.Player : null;
            float hpRatio = (player != null && player.maxHealth > 0f)
                ? Mathf.Clamp01(player.CurrentHealth / player.maxHealth)
                : 1f;

            if (player == null || hpRatio > 0.40f)
            {
                _lowHealthAlpha = Mathf.MoveTowards(_lowHealthAlpha, 0f, Time.unscaledDeltaTime * 2.4f);
                _lowHealthVignette.color = new Color(1f, 1f, 1f, _lowHealthAlpha);
                _lowHealthVignette.rectTransform.localScale = Vector3.one;
                if (_lowHealthWarnText != null && _lowHealthWarnText.gameObject.activeSelf)
                    _lowHealthWarnText.gameObject.SetActive(false);
                return;
            }

            float sev = Mathf.Clamp01((0.40f - hpRatio) / 0.30f);
            float bpm = Mathf.Lerp(68f, 122f, sev);
            float period = 60f / bpm;
            _heartbeatPhase += Time.unscaledDeltaTime / period;
            if (_heartbeatPhase >= 1f)
            {
                _heartbeatPhase -= 1f;
                if (hpRatio <= 0.32f)
                    GameAudio.Instance?.PlayHeartbeat(0.35f + 0.65f * sev);
            }

            float p = _heartbeatPhase;
            float beat1 = Mathf.Exp(-Mathf.Pow((p - 0.08f) / 0.07f, 2f));
            float beat2 = 0.55f * Mathf.Exp(-Mathf.Pow((p - 0.28f) / 0.08f, 2f));
            float pulse = Mathf.Clamp01(beat1 + beat2);

            float baseAlpha = Mathf.Lerp(0.14f, 0.52f, sev);
            float pulseAlpha = pulse * Mathf.Lerp(0.18f, 0.44f, sev);
            float targetAlpha = Mathf.Clamp01(baseAlpha + pulseAlpha);
            _lowHealthAlpha = Mathf.Lerp(_lowHealthAlpha, targetAlpha, Mathf.Clamp01(Time.unscaledDeltaTime * 14f));

            _lowHealthVignette.color = new Color(1f, 1f, 1f, _lowHealthAlpha);
            float scale = 1f + pulse * 0.025f * (0.4f + 0.6f * sev);
            _lowHealthVignette.rectTransform.localScale = Vector3.one * scale;

            if (_lowHealthWarnText != null)
            {
                bool showWarn = hpRatio <= 0.30f;
                if (_lowHealthWarnText.gameObject.activeSelf != showWarn)
                    _lowHealthWarnText.gameObject.SetActive(showWarn);
                if (showWarn)
                    _lowHealthWarnText.color = Palette.WithAlpha(Palette.CodAlert, 0.55f + 0.45f * pulse);
            }
        }

        EnemyBarWidget AcquireEnemyBarWidget(EnemyTarget enemy)
        {
            if (_activeBars.TryGetValue(enemy, out var existing))
                return existing;

            EnemyBarWidget widget = null;
            for (int i = 0; i < _barPool.Count; i++)
            {
                if (_barPool[i].boundEnemy == null)
                {
                    widget = _barPool[i];
                    break;
                }
            }

            if (widget == null)
            {
                widget = CreateEnemyBarWidget();
                _barPool.Add(widget);
            }

            widget.boundEnemy = enemy;
            widget.displayedTrailFill = enemy.maxHealth > 0f ? Mathf.Clamp01(enemy.CurrentHealth / enemy.maxHealth) : 1f;
            _activeBars[enemy] = widget;
            return widget;
        }

        EnemyBarWidget CreateEnemyBarWidget()
        {
            var go = new GameObject($"EnemyBar_{_barPool.Count}");
            go.transform.SetParent(_enemyBarsRoot, false);
            var root = go.AddComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(102f, 28f);

            var group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var pip = CreateImage(root, "AlertPip", TacticalUiSprites.TargetDiamondIcon,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, -12f), new Vector2(9f, -4f), Palette.CodTextSecondary);

            var roleText = CreateText(root, "RoleLabel", "RIFLEMAN", 11, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, true, 1.4f);
            SetRect(roleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(13f, -15f), Vector2.zero);

            var frame = CreatePanel(root, "Frame", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 9f), Palette.CodBorderSubtle);
            frame.raycastTarget = false;

            var bg = CreatePanel(frame.transform, "Bg", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.WithAlpha(Palette.CodBgDeep, 0.88f));
            bg.raycastTarget = false;

            var trail = CreatePanel(bg.transform, "TrailFill", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.WithAlpha(Palette.CodGold, 0.85f));
            trail.type = UnityEngine.UI.Image.Type.Filled;
            trail.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            trail.fillAmount = 1f;
            trail.raycastTarget = false;

            var hp = CreatePanel(bg.transform, "HpFill", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.CodAlert);
            hp.type = UnityEngine.UI.Image.Type.Filled;
            hp.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            hp.fillAmount = 1f;
            hp.raycastTarget = false;

            go.SetActive(false);
            return new EnemyBarWidget
            {
                root = root,
                group = group,
                frameBorder = frame,
                bg = bg,
                trailFill = trail,
                hpFill = hp,
                alertPip = pip,
                roleText = roleText
            };
        }

        bool HasBarLineOfSight(Vector3 camPos, EnemyTarget enemy)
        {
            Vector3 target = enemy.CenterMassPosition;
            Vector3 delta = target - camPos;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;

            int count = Physics.RaycastNonAlloc(camPos, delta / dist, _barLosHits, dist, ~0, QueryTriggerInteraction.Ignore);
            float maxClearDist = dist - 0.35f;
            for (int i = 0; i < count; i++)
            {
                var h = _barLosHits[i];
                if (h.collider == null || h.distance >= maxClearDist) continue;
                if (h.collider.GetComponentInParent<FPSController>() != null) continue;
                var hitEnemy = h.collider.GetComponentInParent<EnemyTarget>();
                if (hitEnemy == enemy) continue;
                return false;
            }
            return true;
        }

        // ============================================================
        // 5. DUAL SNIPER SCOPES (WARZONE OPEN-HOUSING + CLASSIC M200)
        // ============================================================
        void BuildSniperScopeOverlay(Transform parent)
        {
            _sniperScopeRoot = new GameObject("SniperScopeOverlay");
            _sniperScopeRoot.transform.SetParent(parent, false);
            var rootRt = _sniperScopeRoot.AddComponent<RectTransform>();
            SetRect(rootRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _sniperScopeGroup = _sniperScopeRoot.AddComponent<CanvasGroup>();
            _sniperScopeGroup.alpha = 0f;
            _sniperScopeGroup.blocksRaycasts = false;
            _sniperScopeGroup.interactable = false;

            var periph = CreatePanel(rootRt, "ScopePeriphTint", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.03f, 0.24f));
            periph.raycastTarget = false;

            var lensGo = new GameObject("ScopeLensMask");
            lensGo.transform.SetParent(rootRt, false);
            var lensImg = lensGo.AddComponent<UnityEngine.UI.Image>();
            lensImg.sprite = ScopeMaskSprite;
            lensImg.color = Color.white;
            lensImg.raycastTarget = false;
            _scopeHousingRt = lensImg.rectTransform;
            SetRect(_scopeHousingRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-580f, -580f), new Vector2(580f, 580f));

            Color etched = new Color(0.03f, 0.04f, 0.04f, 0.94f);
            float lensRad = 376f;
            CreatePanel(lensImg.transform, "HairH", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-lensRad, -0.75f), new Vector2(lensRad, 0.75f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "HairV", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.75f, -lensRad), new Vector2(0.75f, lensRad), etched).raycastTarget = false;

            CreatePanel(lensImg.transform, "PostL", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-lensRad, -2.5f), new Vector2(-132f, 2.5f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "PostR", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(132f, -2.5f), new Vector2(lensRad, 2.5f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "PostB", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2.2f, -lensRad), new Vector2(2.2f, -118f), etched).raycastTarget = false;

            for (int m = 1; m <= 4; m++)
            {
                float d = m * 28f;
                float halfH = (m % 2 == 0) ? 7f : 4.5f;
                CreatePanel(lensImg.transform, $"MilL_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-d - 0.75f, -halfH), new Vector2(-d + 0.75f, halfH), etched).raycastTarget = false;
                CreatePanel(lensImg.transform, $"MilR_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(d - 0.75f, -halfH), new Vector2(d + 0.75f, halfH), etched).raycastTarget = false;
                CreatePanel(lensImg.transform, $"MilU_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-halfH, d - 0.75f), new Vector2(halfH, d + 0.75f), etched).raycastTarget = false;
                if (m <= 3)
                    CreatePanel(lensImg.transform, $"MilD_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-halfH, -d - 0.75f), new Vector2(halfH, -d + 0.75f), etched).raycastTarget = false;
            }

            CreatePanel(lensImg.transform, "StadiaBar1", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-285f, -120.75f), new Vector2(285f, -119.25f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "StadiaBar2", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-215f, -210.75f), new Vector2(215f, -209.25f), etched).raycastTarget = false;
            var diagL = CreatePanel(lensImg.transform, "StadiaDiagL", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.85f, -85f), new Vector2(0.85f, 85f), etched);
            diagL.rectTransform.anchoredPosition = new Vector2(-218f, -195f);
            diagL.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            diagL.raycastTarget = false;
            var diagR = CreatePanel(lensImg.transform, "StadiaDiagR", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.85f, -85f), new Vector2(0.85f, 85f), etched);
            diagR.rectTransform.anchoredPosition = new Vector2(218f, -195f);
            diagR.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -28f);
            diagR.raycastTarget = false;

            CreatePanel(lensImg.transform, "CenterDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2.2f, -2.2f), new Vector2(2.2f, 2.2f), Palette.CodAlert).raycastTarget = false;

            _scopeLockText = CreateText(lensImg.transform, "OpticTag", "AX-50 OPTIC", 13, TextAlignmentOptions.Center, Palette.WithAlpha(Palette.CodTextPrimary, 0.80f), true, 2.2f);
            SetRect(_scopeLockText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-160f, 308f), new Vector2(160f, 332f));

            CreateKeycap(lensImg.transform, "KeyZ", "Z", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-235f, -242f), new Vector2(-203f, -220f));
            _scopeZoomText = CreateText(lensImg.transform, "ZoomText", "Change Zoom (3.9x)", 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, false, 0.6f);
            SetRect(_scopeZoomText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-194f, -244f), new Vector2(-20f, -218f));

            _scopeRangeText = CreateText(lensImg.transform, "RangeText", "RNG  ---.- M", 13, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 1.4f);
            SetRect(_scopeRangeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-235f, -268f), new Vector2(-40f, -246f));

            CreateKeycap(lensImg.transform, "KeyShift", "L SHIFT", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(48f, -242f), new Vector2(114f, -220f));
            _scopeBreathText = CreateText(lensImg.transform, "BreathText", "Hold Steady Aim", 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, false, 0.6f);
            SetRect(_scopeBreathText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(122f, -244f), new Vector2(285f, -218f));

            var breathBg = CreatePanel(lensImg.transform, "BreathBg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(48f, -262f), new Vector2(240f, -256f), Palette.WithAlpha(Palette.CodBgDeep, 0.85f));
            breathBg.raycastTarget = false;
            _scopeBreathFill = CreatePanel(breathBg.transform, "BreathFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.CodHealth);
            _scopeBreathFill.type = UnityEngine.UI.Image.Type.Filled;
            _scopeBreathFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _scopeBreathFill.fillAmount = 1f;
            _scopeBreathFill.raycastTarget = false;

            _sniperScopeRoot.SetActive(false);
            BuildClassicScopeOverlay(parent);
        }

        void BuildClassicScopeOverlay(Transform parent)
        {
            _classicScopeRoot = new GameObject("ClassicSniperScopeOverlay");
            _classicScopeRoot.transform.SetParent(parent, false);
            var rootRt = _classicScopeRoot.AddComponent<RectTransform>();
            SetRect(rootRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _classicScopeGroup = _classicScopeRoot.AddComponent<CanvasGroup>();
            _classicScopeGroup.alpha = 0f;
            _classicScopeGroup.blocksRaycasts = false;
            _classicScopeGroup.interactable = false;

            Color matteBlack = new Color(0.016f, 0.020f, 0.022f, 1f);
            CreatePanel(rootRt, "CSideMaskL", new Vector2(0f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-538f, 0f), matteBlack).raycastTarget = false;
            CreatePanel(rootRt, "CSideMaskR", new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(538f, 0f), Vector2.zero, matteBlack).raycastTarget = false;

            var lensGo = new GameObject("ClassicLensMask");
            lensGo.transform.SetParent(rootRt, false);
            var lensImg = lensGo.AddComponent<UnityEngine.UI.Image>();
            lensImg.sprite = ClassicScopeMaskSprite;
            lensImg.color = Color.white;
            lensImg.raycastTarget = false;
            SetRect(lensImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-540f, -540f), new Vector2(540f, 540f));

            Color etched = new Color(0.04f, 0.05f, 0.05f, 0.92f);
            CreatePanel(lensImg.transform, "CHairH", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-470f, -0.75f), new Vector2(470f, 0.75f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "CHairV", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.75f, -470f), new Vector2(0.75f, 470f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "CPostL", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-475f, -2.5f), new Vector2(-175f, 2.5f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "CPostR", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(175f, -2.5f), new Vector2(475f, 2.5f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "CPostB", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2.5f, -475f), new Vector2(2.5f, -175f), etched).raycastTarget = false;

            for (int m = 1; m <= 5; m++)
            {
                float d = m * 32f;
                float halfH = (m % 2 == 0) ? 7f : 4.5f;
                CreatePanel(lensImg.transform, $"CMilL_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-d - 0.75f, -halfH), new Vector2(-d + 0.75f, halfH), etched).raycastTarget = false;
                CreatePanel(lensImg.transform, $"CMilR_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(d - 0.75f, -halfH), new Vector2(d + 0.75f, halfH), etched).raycastTarget = false;
                CreatePanel(lensImg.transform, $"CMilU_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-halfH, d - 0.75f), new Vector2(halfH, d + 0.75f), etched).raycastTarget = false;
                float stadiaW = halfH + m * 2.5f;
                CreatePanel(lensImg.transform, $"CMilD_{m}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-stadiaW, -d - 0.75f), new Vector2(stadiaW, -d + 0.75f), etched).raycastTarget = false;
            }
            CreatePanel(lensImg.transform, "CCenterDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2.2f, -2.2f), new Vector2(2.2f, 2.2f), Palette.CodAlert).raycastTarget = false;

            _classicLockText = CreateText(lensImg.transform, "COpticTag", "M200 BALLISTIC OPTIC", 13, TextAlignmentOptions.Center, Palette.WithAlpha(Palette.CodGold, 0.85f), true, 2.2f);
            SetRect(_classicLockText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, 320f), new Vector2(180f, 346f));

            _classicRangeText = CreateText(lensImg.transform, "CRangeText", "RNG  ---.- M", 16, TextAlignmentOptions.MidlineLeft, Palette.CodGold, true, 1.4f);
            SetRect(_classicRangeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -260f), new Vector2(-120f, -234f));

            _classicZoomText = CreateText(lensImg.transform, "CZoomText", "ZOOM 4.4X  [Z / SCROLL]", 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextPrimary, false, 0.8f);
            SetRect(_classicZoomText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -284f), new Vector2(-110f, -260f));

            _classicBreathText = CreateText(lensImg.transform, "CBreathText", "HOLD BREATH [SHIFT]", 13, TextAlignmentOptions.MidlineRight, Palette.CodAccentBright, true, 1.0f);
            SetRect(_classicBreathText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(120f, -260f), new Vector2(340f, -236f));

            var cBreathBg = CreatePanel(lensImg.transform, "CBreathBg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190f, -276f), new Vector2(340f, -268f), Palette.WithAlpha(Palette.CodBgDeep, 0.90f));
            cBreathBg.raycastTarget = false;
            _classicBreathFill = CreatePanel(cBreathBg.transform, "CBreathFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.CodAccentBright);
            _classicBreathFill.type = UnityEngine.UI.Image.Type.Filled;
            _classicBreathFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _classicBreathFill.fillAmount = 1f;
            _classicBreathFill.raycastTarget = false;

            _classicScopeRoot.SetActive(false);
        }

        void UpdateSniperScopeOverlay()
        {
            if (_sniperScopeRoot == null) return;
            var w = GameLoop.Instance?.Weapon;
            float blend = (w != null && w.IsSniperActive) ? w.ScopeBlend : 0f;
            float alpha = Mathf.Clamp01((blend - 0.55f) / 0.35f);

            if (alpha <= 0.01f)
            {
                if (_sniperScopeRoot.activeSelf) _sniperScopeRoot.SetActive(false);
                if (_classicScopeRoot != null && _classicScopeRoot.activeSelf) _classicScopeRoot.SetActive(false);
                return;
            }

            bool useClassic = w.ActiveScopeStyle == SniperScopeStyle.ClassicFullMask;
            if (_sniperScopeRoot.activeSelf != !useClassic) _sniperScopeRoot.SetActive(!useClassic);
            if (_classicScopeRoot != null && _classicScopeRoot.activeSelf != useClassic) _classicScopeRoot.SetActive(useClassic);

            var activeGroup = useClassic ? _classicScopeGroup : _sniperScopeGroup;
            if (activeGroup != null) activeGroup.alpha = alpha;

            if (!useClassic && _scopeHousingRt != null)
                _scopeHousingRt.anchoredPosition = Vector2.zero;

            var rngTxt = useClassic ? _classicRangeText : _scopeRangeText;
            var lockTxt = useClassic ? _classicLockText : _scopeLockText;
            var zoomTxt = useClassic ? _classicZoomText : _scopeZoomText;
            var breathTxt = useClassic ? _classicBreathText : _scopeBreathText;
            var breathFill = useClassic ? _classicBreathFill : _scopeBreathFill;
            string defaultTag = useClassic ? "M200 BALLISTIC OPTIC" : "AX-50 OPTIC";

            if (_hudCam == null || !_hudCam.isActiveAndEnabled) _hudCam = Camera.main;
            if (_hudCam != null)
            {
                Ray ray = _hudCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (Physics.Raycast(ray, out var hit, 260f, ~0, QueryTriggerInteraction.Ignore))
                {
                    rngTxt.text = $"RNG  {hit.distance:000.0} M";
                    var enemy = hit.collider.GetComponentInParent<EnemyTarget>();
                    bool locked = enemy != null && enemy.IsAlive;
                    lockTxt.text = locked ? $"TARGET LOCKED  •  {enemy.role.ToString().ToUpperInvariant()}" : defaultTag;
                    lockTxt.color = locked ? Palette.CodAlert : Palette.WithAlpha(useClassic ? Palette.CodGold : Palette.CodTextPrimary, 0.80f);
                }
                else
                {
                    rngTxt.text = "RNG  ---.- M";
                    lockTxt.text = defaultTag;
                    lockTxt.color = Palette.WithAlpha(useClassic ? Palette.CodGold : Palette.CodTextPrimary, 0.80f);
                }
            }

            zoomTxt.text = useClassic
                ? $"ZOOM {w.CurrentZoomFactor:0.0}X  [Z / SCROLL]"
                : $"Change Zoom ({w.CurrentZoomFactor:0.0}x)";
            breathFill.fillAmount = w.BreathRemaining01;
            if (w.IsHoldingBreath)
            {
                breathTxt.text = useClassic ? "BREATH STEADY" : "Steady Aim Active";
                breathTxt.color = Palette.CodGold;
                breathFill.color = Palette.CodGold;
            }
            else if (w.BreathRemaining01 < 0.25f)
            {
                breathTxt.text = useClassic ? "RECOVERING BREATH" : "Recovering Breath";
                breathTxt.color = Palette.CodAlert;
                breathFill.color = Palette.CodAlert;
            }
            else
            {
                breathTxt.text = useClassic ? "HOLD BREATH [SHIFT]" : "Hold Steady Aim";
                breathTxt.color = useClassic ? Palette.CodAccentBright : Palette.CodTextPrimary;
                breathFill.color = useClassic ? Palette.CodAccentBright : Palette.CodHealth;
            }
        }

        void UpdateEnemyHealthBars()
        {
            if (_enemyBarsRoot == null || !_enemyBarsRoot.gameObject.activeInHierarchy)
            {
                VisibleEnemyBarCount = 0;
                return;
            }

            if (_hudCam == null || !_hudCam.isActiveAndEnabled)
                _hudCam = Camera.main;
            if (_hudCam == null)
            {
                VisibleEnemyBarCount = 0;
                return;
            }

            var loop = GameLoop.Instance;
            if (loop == null) return;

            _visibleEnemiesThisFrame.Clear();
            Vector3 camPos = _hudCam.transform.position;
            int visibleCount = 0;

            foreach (var enemy in loop.ActiveEnemies)
            {
                if (enemy == null || !enemy.IsAlive) continue;

                float maxDist = enemy.role == EnemyRole.Marksman ? 55f : 42f;
                float dist = Vector3.Distance(camPos, enemy.CenterMassPosition);
                if (dist > maxDist) continue;

                Vector3 screenPos = _hudCam.WorldToScreenPoint(enemy.OverheadAnchorPosition);
                if (screenPos.z <= 0.5f) continue;
                if (screenPos.x < -60f || screenPos.x > Screen.width + 60f ||
                    screenPos.y < -40f || screenPos.y > Screen.height + 40f)
                    continue;

                if (!HasBarLineOfSight(camPos, enemy))
                    continue;

                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_enemyBarsRoot, screenPos, null, out Vector2 localPt))
                    continue;

                _visibleEnemiesThisFrame.Add(enemy);
                var w = AcquireEnemyBarWidget(enemy);
                if (!w.root.gameObject.activeSelf)
                    w.root.gameObject.SetActive(true);

                bool isHeavy = enemy.role == EnemyRole.Heavy;
                w.root.sizeDelta = new Vector2(isHeavy ? 118f : 102f, 28f);
                w.root.anchoredPosition = localPt;
                float scale = Mathf.Lerp(1.04f, 0.74f, Mathf.Clamp01((dist - 6f) / 34f));
                w.root.localScale = Vector3.one * scale;

                float hpRatio = enemy.maxHealth > 0f ? Mathf.Clamp01(enemy.CurrentHealth / enemy.maxHealth) : 0f;
                if (w.displayedTrailFill < hpRatio)
                    w.displayedTrailFill = hpRatio;
                else
                    w.displayedTrailFill = Mathf.MoveTowards(w.displayedTrailFill, hpRatio, Time.unscaledDeltaTime * 0.85f);

                w.hpFill.fillAmount = hpRatio;
                w.trailFill.fillAmount = w.displayedTrailFill;

                bool hitFlash = (Time.time - enemy.LastDamagedTime) < 0.10f;
                w.hpFill.color = hitFlash ? Palette.CodTextPrimary : Palette.CodAlert;
                w.frameBorder.color = isHeavy ? Palette.CodGold : Palette.CodBorderSubtle;
                w.roleText.text = enemy.role.ToString().ToUpperInvariant();
                w.roleText.color = isHeavy ? Palette.CodGold : Palette.CodTextPrimary;
                w.alertPip.color = enemy.CurrentAlertLevel == AlertLevel.Combat
                    ? Palette.CodAlert
                    : (enemy.CurrentAlertLevel == AlertLevel.Suspicious ? Palette.CodGold : Palette.CodTextSecondary);

                float baseAlpha = (hpRatio < 0.99f || enemy.CurrentAlertLevel == AlertLevel.Combat) ? 1.0f : 0.85f;
                float distFade = dist > 34f ? Mathf.Clamp01(1f - (dist - 34f) / Mathf.Max(1f, maxDist - 34f)) : 1f;
                w.group.alpha = baseAlpha * distFade;
                visibleCount++;
            }

            VisibleEnemyBarCount = visibleCount;

            _staleEnemiesBuffer.Clear();
            foreach (var kv in _activeBars)
            {
                var enemy = kv.Key;
                var w = kv.Value;
                if (enemy == null || !enemy.IsAlive)
                {
                    if (w.root != null) w.root.gameObject.SetActive(false);
                    w.boundEnemy = null;
                    _staleEnemiesBuffer.Add(enemy);
                }
                else if (!_visibleEnemiesThisFrame.Contains(enemy))
                {
                    if (w.root != null && w.root.gameObject.activeSelf)
                        w.root.gameObject.SetActive(false);
                }
            }
            for (int i = 0; i < _staleEnemiesBuffer.Count; i++)
                _activeBars.Remove(_staleEnemiesBuffer[i]);
        }

        void TriggerScreenFlash(Color col, float maxAlpha, float duration)
        {
            StartCoroutine(Ease.Tween(duration, k =>
            {
                _flashOverlay.color = Palette.WithAlpha(col, maxAlpha * (1f - k));
            }, Ease.OutCubic, true));
        }

        // ============================================================
        // UI BUILDER HELPERS (UGUI + TMP)
        // ============================================================
        static UnityEngine.UI.Image CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = TacticalUiSprites.Solid;
            img.color = color;
            SetRect(img.rectTransform, anchorMin, anchorMax, offsetMin, offsetMax);
            return img;
        }

        static UnityEngine.UI.Image CreateImage(Transform parent, string name, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            SetRect(img.rectTransform, anchorMin, anchorMax, offsetMin, offsetMax);
            return img;
        }

        static UnityEngine.UI.Image CreateSlicedImage(Transform parent, string name, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var img = CreateImage(parent, name, sprite, anchorMin, anchorMax, offsetMin, offsetMax, color);
            img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size, TextAlignmentOptions align, Color color, bool bold = true, float spacing = 1.4f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (DinFont != null) tmp.font = DinFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.characterSpacing = spacing;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        static void CreateKeycap(Transform parent, string name, string keyLabel, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var pill = CreateSlicedImage(parent, name, TacticalUiSprites.KeycapPill, aMin, aMax, oMin, oMax, Palette.CodTextPrimary);
            var txt = CreateText(pill.transform, "Key", keyLabel, 11, TextAlignmentOptions.Center, Palette.CodBgDeep, true, 0.5f);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        static UnityEngine.UI.Button CreateTacticalButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bgColor, Color textColor, Color accentColor, UnityEngine.Events.UnityAction onClick)
        {
            var img = CreatePanel(parent, name, aMin, aMax, oMin, oMax, bgColor);
            var border = CreateSlicedImage(img.transform, "Border", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderLight, 0.22f));
            var accent = CreatePanel(img.transform, "AccentL", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3.5f, 0f), accentColor);
            accent.raycastTarget = false;

            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);

            var txt = CreateText(img.transform, "Label", label, 16, TextAlignmentOptions.MidlineLeft, textColor, true, 2.0f);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-14f, 0f));

            var fx = img.gameObject.AddComponent<TacticalButtonFX>();
            fx.targetBg = img;
            fx.borderOverlay = border;
            fx.accentBar = accent;
            fx.shiftTarget = txt.rectTransform;
            fx.normalBg = bgColor;
            fx.hoverBg = Color.Lerp(bgColor, Palette.CodPanelHover, 0.65f);
            fx.pressedBg = Color.Lerp(bgColor, Palette.CodAccent, 0.25f);
            fx.normalAccent = accentColor;
            fx.activeAccent = Color.Lerp(accentColor, Color.white, 0.25f);
            fx.normalBorderAlpha = 0.22f;
            fx.hoverBorderAlpha = 0.90f;
            return btn;
        }

        static void CreateLabeledStatBar(Transform parent, string label, Vector2 aMin, Vector2 aMax, out UnityEngine.UI.Image fillImg, out TextMeshProUGUI valText)
        {
            var row = new GameObject($"Stat_{label}");
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), aMin, aMax, Vector2.zero, Vector2.zero);

            var lbl = CreateText(row.transform, "Lbl", label, 12, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, true, 1.6f);
            SetRect(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0.22f, 1f), Vector2.zero, Vector2.zero);

            var bg = CreatePanel(row.transform, "Bg", new Vector2(0.24f, 0.30f), new Vector2(0.88f, 0.70f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodPanelDark, 0.95f));
            bg.raycastTarget = false;
            fillImg = CreatePanel(bg.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.CodAccent);
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.raycastTarget = false;

            valText = CreateText(row.transform, "Val", "75", 13, TextAlignmentOptions.MidlineRight, Palette.CodTextPrimary, true, 0.6f);
            SetRect(valText.rectTransform, new Vector2(0.89f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        }

        static void CreateVolumeSlider(Transform parent, string label, Vector2 aMin, Vector2 aMax, float initialVal, float minVal, float maxVal, bool asPercent, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = new GameObject(label);
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), aMin, aMax, Vector2.zero, Vector2.zero);

            var txt = CreateText(row.transform, "Label", label, 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, true, 1.6f);
            SetRect(txt.rectTransform, new Vector2(0f, 0f), new Vector2(0.44f, 1f), Vector2.zero, Vector2.zero);

            var sliderGo = new GameObject("Slider");
            sliderGo.transform.SetParent(row.transform, false);
            SetRect(sliderGo.AddComponent<RectTransform>(), new Vector2(0.45f, 0.34f), new Vector2(0.85f, 0.66f), Vector2.zero, Vector2.zero);

            CreatePanel(sliderGo.transform, "Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.90f));
            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            SetRect(fillArea.AddComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fill = CreatePanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.CodAccent);
            fill.raycastTarget = false;

            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(sliderGo.transform, false);
            SetRect(handleArea.AddComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handle = CreatePanel(handleArea.transform, "Handle", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-4f, -4f), new Vector2(4f, 4f), Palette.CodTextPrimary);

            var valTxt = CreateText(row.transform, "Val", asPercent ? $"{Mathf.RoundToInt(initialVal * 100f)}%" : $"{initialVal:0.00}", 13, TextAlignmentOptions.MidlineRight, Palette.CodTextPrimary, true, 0.6f);
            SetRect(valTxt.rectTransform, new Vector2(0.86f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            var slider = sliderGo.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.value = initialVal;
            slider.onValueChanged.AddListener(v =>
            {
                valTxt.text = asPercent ? $"{Mathf.RoundToInt(v * 100f)}%" : $"{v:0.00}";
                onChanged?.Invoke(v);
            });
        }

        static void BuildControlsReferenceTable(Transform parent, Vector2 aMin, Vector2 aMax)
        {
            var box = CreatePanel(parent, "ControlsRef", aMin, aMax, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBgDeep, 0.60f));
            box.raycastTarget = false;
            CreateSlicedImage(box.transform, "Frame", TacticalUiSprites.BevelFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.CodBorderSubtle, 0.55f));

            (string key, string action)[] binds =
            {
                ("WASD", "Move / Strafe"),
                ("SHIFT", "Sprint / Steady Aim"),
                ("C / CTRL", "Crouch / Slide"),
                ("ALT", "Prone Stance"),
                ("Q / E", "Tactical Lean"),
                ("SPACE", "Jump / Mantle"),
                ("F", "Melee / Takedown"),
                ("H / X", "Heal Syringe")
            };

            for (int i = 0; i < binds.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float x0 = col == 0 ? 0.04f : 0.52f;
                float x1 = col == 0 ? 0.49f : 0.96f;
                float yTop = 0.92f - row * 0.22f;
                float yBot = yTop - 0.18f;

                var item = new GameObject($"Bind_{i}");
                item.transform.SetParent(box.transform, false);
                var irt = item.AddComponent<RectTransform>();
                SetRect(irt, new Vector2(x0, yBot), new Vector2(x1, yTop), Vector2.zero, Vector2.zero);

                CreateKeycap(irt, "K", binds[i].key, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, -10f), new Vector2(64f, 10f));
                var act = CreateText(irt, "A", binds[i].action, 13, TextAlignmentOptions.MidlineLeft, Palette.CodTextSecondary, false, 0.3f);
                SetRect(act.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(72f, 0f), Vector2.zero);
            }
        }

        static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
