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
    /// Call of Duty: Modern Warfare inspired military-tactical UI shell:
    /// Main Menu (Operator Lobby, Sector Selector, Armory Drawer, Settings),
    /// Gameplay HUD (Compass, Objective, Kill Feed, Vitals, CoD Ammo Cluster, 4-spoke X-Hitmarker, Stunt Pill),
    /// Tactical Pause Overlay, and After-Action Report (AAR) End Screen.
    /// </summary>
    public class GameShell : MonoBehaviour
    {
        public static GameShell Instance { get; private set; }

        static Sprite _solidSprite;
        static Sprite _vignetteSprite;
        static Sprite _scopeMaskSprite;
        static Sprite _classicScopeMaskSprite;

        Canvas _canvas;
        GameObject _hudRoot;
        GameObject _titleRoot;
        GameObject _pauseRoot;
        GameObject _endRoot;

        // Main Menu drawers & mission selector
        GameObject _armoryDrawer;
        GameObject _settingsDrawer;
        GameObject _lobbyOperatorTag;
        TextMeshProUGUI _sectorTitleText;
        TextMeshProUGUI _sectorIntelText;
        TextMeshProUGUI _lobbyMissionDescText;
        Image[] _modeRowAccents;
        string _selectedScene = "Level1";

        // Gameplay HUD
        TextMeshProUGUI _objectiveSectorText;
        TextMeshProUGUI _targetsText;
        TextMeshProUGUI _scoreText;
        TextMeshProUGUI _healthText;
        Image _healthFill;
        TextMeshProUGUI _weaponNameText;
        TextMeshProUGUI _magText;
        TextMeshProUGUI _reserveText;
        TextMeshProUGUI _reloadWarnText;
        Image _reloadFill;
        GameObject _reloadBarObj;
        Image[] _slotBgs;
        Image[] _slotUnderlines;
        Image[] _slotIcons;
        TextMeshProUGUI[] _slotLabels;
        TextMeshProUGUI _toastText;
        Image _flashOverlay;
        Image _damageVignette;
        Image _lowHealthVignette;
        TextMeshProUGUI _lowHealthWarnText;
        float _lowHealthAlpha;
        float _heartbeatPhase;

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
            public Image frameBorder;
            public Image bg;
            public Image trailFill;
            public Image hpFill;
            public Image highlightStrip;
            public Image alertPip;
            public TextMeshProUGUI roleText;
            public float displayedTrailFill = 1f;
            public EnemyTarget boundEnemy;
        }

        // Reticle & 4-spoke X-Hitmarker
        RectTransform[] _crosshairTicks;
        Image[] _hitmarkerSpokes;
        RectTransform _hitmarkerRoot;

        // Compass, Kill Feed & Stunt Telemetry
        RectTransform _compassBar;
        TextMeshProUGUI _compassBearingText;
        readonly List<Image> _compassPips = new List<Image>();
        Transform _killFeedRoot;
        readonly List<TextMeshProUGUI> _killFeedLines = new List<TextMeshProUGUI>();
        GameObject _stuntPill;
        TextMeshProUGUI _stuntPillText;

        // End Screen (AAR)
        TextMeshProUGUI _endTitleText;
        TextMeshProUGUI _endSubtitleText;
        Image _endTopBar;
        TextMeshProUGUI _aarScoreVal;
        TextMeshProUGUI _aarKillsVal;
        TextMeshProUGUI _aarTimeVal;
        TextMeshProUGUI _aarRatingVal;
        Transform _aarMedalsStrip;
        Button _nextButton;

        // Top-Center CoD Medal Pop-In Banner
        RectTransform _medalBannerRoot;
        CanvasGroup _medalBannerGroup;
        Image _medalIconImg;
        TextMeshProUGUI _medalTitleText;
        TextMeshProUGUI _medalSubText;
        readonly Queue<MedalAward> _medalQueue = new Queue<MedalAward>();
        Coroutine _medalRoutine;
        public bool IsMedalBannerActive => _medalRoutine != null;

        // Tactical Sniper Scope Overlay (Warzone-style open-periphery machined housing)
        GameObject _sniperScopeRoot;
        CanvasGroup _sniperScopeGroup;
        RectTransform _scopeHousingRt;
        Vector2 _scopeParallaxOffset;
        TextMeshProUGUI _scopeRangeText;
        TextMeshProUGUI _scopeZoomText;
        TextMeshProUGUI _scopeBreathText;
        TextMeshProUGUI _scopeLockText;
        Image _scopeBreathFill;
        // Classic Full-Mask Sniper Scope Overlay (for M200 Intervention)
        GameObject _classicScopeRoot;
        CanvasGroup _classicScopeGroup;
        TextMeshProUGUI _classicRangeText;
        TextMeshProUGUI _classicZoomText;
        TextMeshProUGUI _classicBreathText;
        TextMeshProUGUI _classicLockText;
        Image _classicBreathFill;
        TextMeshProUGUI _stanceText;

        float _targetHealthFill = 1f;
        Coroutine _healthTween;
        Coroutine _toastRoutine;
        Coroutine _hitmarkerRoutine;
        Coroutine _flashRoutine;

        static Sprite SolidSprite
        {
            get
            {
                if (_solidSprite == null)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    var cols = new[] { Color.white, Color.white, Color.white, Color.white };
                    tex.SetPixels(cols);
                    tex.Apply();
                    _solidSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                }
                return _solidSprite;
            }
        }

        static Sprite VignetteSprite
        {
            get
            {
                if (_vignetteSprite == null)
                    _vignetteSprite = CreateRadialVignetteSprite(256);
                return _vignetteSprite;
            }
        }

        static Sprite ScopeMaskSprite
        {
            get
            {
                if (_scopeMaskSprite == null)
                    _scopeMaskSprite = CreateSniperScopeMaskSprite(768);
                return _scopeMaskSprite;
            }
        }

        static float SdCapsule2D(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }

        static Sprite ClassicScopeMaskSprite
        {
            get
            {
                if (_classicScopeMaskSprite == null)
                    _classicScopeMaskSprite = CreateClassicScopeMaskSprite(512);
                return _classicScopeMaskSprite;
            }
        }

        static Sprite CreateClassicScopeMaskSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            Color matteBlack = new Color(0.016f, 0.022f, 0.018f, 1f);
            Color bezelDark = new Color(0.11f, 0.13f, 0.12f, 1f);
            Color bezelRim = new Color(0.28f, 0.30f, 0.25f, 1f);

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
                        c = new Color(0.02f, 0.03f, 0.025f, vig * vig * 0.82f);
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

            Color housingMatte = new Color(0.055f, 0.060f, 0.058f, 1f);
            Color housingRim = new Color(0.24f, 0.26f, 0.25f, 1f);
            Color housingInner = new Color(0.020f, 0.023f, 0.022f, 1f);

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

                    // 1. Compact sculpted flipped-open dust cover & tubular hinge knuckle on upper-right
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

                    // 2. Machined 6 o'clock scope-mount rail clamps connecting down to rifle & hands
                    if (ny < -0.75f && Mathf.Abs(nx) < 0.16f)
                    {
                        float clampEdge = 0.16f - Mathf.Abs(nx);
                        float slot = Mathf.Abs(nx) < 0.045f ? 0.30f : 1f;
                        float aa = Mathf.Clamp01(clampEdge / 0.014f);
                        c = Color.Lerp(housingInner, housingRim, 0.28f * slot);
                        c.a = aa;
                    }

                    // 3. Sleek machined circular eyepiece housing ring (r = 0.655 .. 0.775)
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
                    // Elliptical distance (slightly tighter vertically so top/bottom frame screen crisply)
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

            if (_crosshairTicks != null && loop.Weapon != null)
            {
                var w = loop.Weapon;
                var p = loop.Player;
                bool hideForScope = w.ScopeBlend > 0.45f;
                float moveExpand = (p != null && !p.IsInAccuracyDeadZone) ? p.MovementSpreadFactor * 7.5f : 0f;
                float spread = (w.IsAiming ? 5f : (w.IsMeleeActive ? 7f : 10f)) + w.SpreadKick * 18f + moveExpand;
                float alpha = hideForScope ? 0f : (w.IsAiming ? 0.35f : 0.90f);
                _crosshairTicks[0].anchoredPosition = new Vector2(0f, spread);
                _crosshairTicks[1].anchoredPosition = new Vector2(0f, -spread);
                _crosshairTicks[2].anchoredPosition = new Vector2(-spread, 0f);
                _crosshairTicks[3].anchoredPosition = new Vector2(spread, 0f);
                Color tickCol = Palette.WithAlpha(Palette.MilSand, alpha);
                for (int i = 0; i < 4; i++)
                    _crosshairTicks[i].GetComponent<Image>().color = tickCol;
            }

            if (_stanceText != null && loop.Player != null)
            {
                var p = loop.Player;
                string st = p.IsProne ? "PRONE" : (p.IsCrouching ? "CROUCH" : "STAND");
                string lean = p.CurrentLean < -0.25f ? "  //  LEAN L" : (p.CurrentLean > 0.25f ? "  //  LEAN R" : "");
                _stanceText.text = $"NIKTO  //  {st}{lean}";
            }

            if (_reloadBarObj != null && _reloadBarObj.activeSelf && loop.Weapon != null)
                _reloadFill.fillAmount = loop.Weapon.ReloadProgress;

            if (_reloadWarnText != null && _reloadWarnText.gameObject.activeSelf)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                _reloadWarnText.color = Palette.WithAlpha(Palette.MilBrass, pulse);
            }

            UpdateCompassAndStuntHud();
            UpdateLowHealthEffect();
            UpdateEnemyHealthBars();
            UpdateSniperScopeOverlay();
        }

        void UpdateCompassAndStuntHud()
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.Player == null) return;
            var player = loop.Player;

            if (_compassBearingText != null)
            {
                float yaw = Mathf.Repeat(player.Yaw, 360f);
                string card = yaw < 22.5f || yaw >= 337.5f ? "N"
                    : yaw < 67.5f ? "NE" : yaw < 112.5f ? "E" : yaw < 157.5f ? "SE"
                    : yaw < 202.5f ? "S" : yaw < 247.5f ? "SW" : yaw < 292.5f ? "W" : "NW";
                _compassBearingText.text = $"{card}   {Mathf.RoundToInt(yaw):000}";
            }

            if (_compassBar != null)
            {
                var enemies = FindObjectsByType<EnemyTarget>();
                int pipIdx = 0;
                float halfW = _compassBar.rect.width * 0.5f - 14f;
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();

                for (int i = 0; i < enemies.Length; i++)
                {
                    var e = enemies[i];
                    if (e == null || !e.IsAlive) continue;
                    while (pipIdx >= _compassPips.Count)
                    {
                        var pip = CreatePanel(_compassBar, $"Pip_{_compassPips.Count}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-4.5f, -4.5f), new Vector2(4.5f, 4.5f), Palette.MilAlert);
                        pip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                        pip.raycastTarget = false;
                        _compassPips.Add(pip);
                    }

                    Vector3 toE = e.transform.position - player.transform.position;
                    float dy = toE.y;
                    toE.y = 0f;
                    float dist = toE.magnitude;
                    float angle = dist > 0.1f ? Vector3.SignedAngle(fwd, toE / dist, Vector3.up) : 0f;
                    float normX = Mathf.Clamp(angle / 95f, -1f, 1f);
                    float yOff = Mathf.Abs(dy) > 2.5f ? (dy > 0f ? 6f : -6f) : 0f;

                    var img = _compassPips[pipIdx];
                    img.gameObject.SetActive(true);
                    img.rectTransform.anchoredPosition = new Vector2(normX * halfW, yOff);
                    float scale = Mathf.Lerp(1.25f, 0.72f, Mathf.Clamp01(dist / 75f));
                    img.rectTransform.localScale = Vector3.one * scale;
                    img.color = e.CurrentAlertLevel == AlertLevel.Combat
                        ? Palette.MilAlert
                        : (e.CurrentAlertLevel == AlertLevel.Suspicious ? Palette.MilBrass : Palette.WithAlpha(Palette.MilMuted, 0.65f));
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
                        : $"{stunt}  //  {spd:0.0} M/S";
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
            _lowHealthVignette = lowHpGo.AddComponent<Image>();
            _lowHealthVignette.sprite = VignetteSprite;
            _lowHealthVignette.color = new Color(1f, 1f, 1f, 0f);
            _lowHealthVignette.raycastTarget = false;
            SetRect(_lowHealthVignette.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var dmgGo = new GameObject("DamageVignette");
            dmgGo.transform.SetParent(canvasGo.transform, false);
            _damageVignette = dmgGo.AddComponent<Image>();
            _damageVignette.sprite = VignetteSprite;
            _damageVignette.color = new Color(1f, 1f, 1f, 0f);
            _damageVignette.raycastTarget = false;
            SetRect(_damageVignette.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _flashOverlay = CreatePanel(canvasGo.transform, "FlashOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilOliveBright, 0f));
            _flashOverlay.raycastTarget = false;

            BuildHud(canvasGo.transform);
            BuildTitleScreen(canvasGo.transform);
            BuildPauseScreen(canvasGo.transform);
            BuildEndScreen(canvasGo.transform);
        }

        // ============================================================
        // 1. CALL OF DUTY MILITARY GAMEPLAY HUD
        // ============================================================
        void BuildHud(Transform parent)
        {
            _hudRoot = new GameObject("HUD");
            _hudRoot.transform.SetParent(parent, false);
            var rt = _hudRoot.AddComponent<RectTransform>();
            SetRect(rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Overhead enemy health bars layer (first child so it renders behind crosshair, medals & HUD cards)
            var barsGo = new GameObject("EnemyHealthBars");
            barsGo.transform.SetParent(_hudRoot.transform, false);
            _enemyBarsRoot = barsGo.AddComponent<RectTransform>();
            SetRect(_enemyBarsRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            BuildSniperScopeOverlay(_hudRoot.transform);

            // Top-left: Mission Objective & Score block
            var topLeft = CreatePanel(_hudRoot.transform, "ObjectiveCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -124f), new Vector2(396f, -32f), Palette.WithAlpha(Palette.MilBgDark, 0.82f));
            topLeft.raycastTarget = false;
            CreatePanel(topLeft.transform, "OliveBar", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), Palette.MilOlive).raycastTarget = false;
            CreatePanel(topLeft.transform, "TopHairline", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1.5f), Vector2.zero, Palette.MilBorder).raycastTarget = false;

            string lvlName = SceneManager.GetActiveScene().name.ToUpperInvariant();
            string opLabel = lvlName == "SNIPERRANGE"
                ? "OP 03  //  SNIPER PLAYTEST RANGE"
                : (lvlName == "LEVEL2" ? "OP 02  //  DESERT BASE COMPOUND" : "OP 01  //  KILLHOUSE CARGO YARD");
            _objectiveSectorText = CreateStyledText(topLeft.transform, "SectorText", opLabel, 14, TextAlignmentOptions.MidlineLeft, Palette.MilBrass);
            SetRect(_objectiveSectorText.rectTransform, new Vector2(0f, 0.66f), new Vector2(1f, 1f), new Vector2(18f, 0f), new Vector2(-12f, -2f));

            _targetsText = CreateStyledText(topLeft.transform, "TargetsText", "HOSTILES  14 / 14", 19, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(_targetsText.rectTransform, new Vector2(0f, 0.30f), new Vector2(1f, 0.68f), new Vector2(18f, 0f), new Vector2(-12f, 0f));

            _scoreText = CreateStyledText(topLeft.transform, "ScoreText", "SCORE  0", 15, TextAlignmentOptions.MidlineLeft, Palette.MilOliveBright);
            SetRect(_scoreText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.34f), new Vector2(18f, 4f), new Vector2(-12f, 0f));

            // Top-center: CoD Tactical Compass
            var compassPanel = CreatePanel(_hudRoot.transform, "ThreatCompass", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-270f, -68f), new Vector2(270f, -28f), Palette.WithAlpha(Palette.MilBgDark, 0.78f));
            compassPanel.raycastTarget = false;
            CreatePanel(compassPanel.transform, "CompassRule", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f), Palette.MilOlive).raycastTarget = false;
            CreatePanel(compassPanel.transform, "CenterCaret", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-1.5f, -8f), new Vector2(1.5f, 0f), Palette.MilBrass).raycastTarget = false;
            _compassBar = compassPanel.rectTransform;
            _compassBearingText = CreateStyledText(compassPanel.transform, "Bearing", "N   000", 13, TextAlignmentOptions.Top, Palette.MilBrass);
            SetRect(_compassBearingText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(0f, -4f));

            // Top-right: Live Kill Feed
            var kfGo = new GameObject("KillFeed");
            kfGo.transform.SetParent(_hudRoot.transform, false);
            var kfRt = kfGo.AddComponent<RectTransform>();
            SetRect(kfRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-430f, -190f), new Vector2(-36f, -32f));
            _killFeedRoot = kfGo.transform;

            // Bottom-left: CoD Military Vitals
            var botLeft = CreatePanel(_hudRoot.transform, "HealthCard", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 32f), new Vector2(364f, 114f), Palette.WithAlpha(Palette.MilBgDark, 0.84f));
            botLeft.raycastTarget = false;
            CreatePanel(botLeft.transform, "VitalsAccent", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), Palette.MilOliveBright).raycastTarget = false;

            var callsign = CreateStyledText(botLeft.transform, "Callsign", "NIKTO  //  STAND", 13, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
            SetRect(callsign.rectTransform, new Vector2(0f, 0.62f), new Vector2(0.72f, 1f), new Vector2(18f, 0f), new Vector2(0f, -4f));
            _stanceText = callsign;

            _healthText = CreateStyledText(botLeft.transform, "HealthText", "100", 30, TextAlignmentOptions.MidlineRight, Palette.MilSand);
            SetRect(_healthText.rectTransform, new Vector2(0.55f, 0.42f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-18f, -2f));

            var barBg = CreatePanel(botLeft.transform, "HealthBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 18f), new Vector2(-18f, 32f), Palette.MilPanel);
            barBg.raycastTarget = false;
            _healthFill = CreatePanel(barBg.transform, "HealthFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.MilOliveBright);
            _healthFill.type = Image.Type.Filled;
            _healthFill.fillMethod = Image.FillMethod.Horizontal;
            _healthFill.fillAmount = 1f;
            _healthFill.raycastTarget = false;

            _lowHealthWarnText = CreateStyledText(_hudRoot.transform, "LowHealthWarn", "CRITICAL VITALS", 13, TextAlignmentOptions.MidlineLeft, Palette.MilAlert);
            SetRect(_lowHealthWarnText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 118f), new Vector2(260f, 140f));
            _lowHealthWarnText.gameObject.SetActive(false);

            // Bottom-right: 6-Slot Compact Loadout Strip + CoD Ammo Cluster
            _slotBgs = new Image[6];
            _slotUnderlines = new Image[6];
            _slotIcons = new Image[6];
            _slotLabels = new TextMeshProUGUI[6];
            float slotW = 58f;
            float slotGap = 5f;
            for (int i = 0; i < 6; i++)
            {
                float rightEdge = -36f - (5 - i) * (slotW + slotGap);
                var slotBg = CreatePanel(_hudRoot.transform, $"WeaponSlot_{i + 1}", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(rightEdge - slotW, 146f), new Vector2(rightEdge, 194f), Palette.WithAlpha(Palette.MilBgDark, 0.78f));
                slotBg.raycastTarget = false;
                _slotBgs[i] = slotBg;

                var ul = CreatePanel(slotBg.transform, "Underline", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f), Palette.MilOlive);
                ul.raycastTarget = false;
                _slotUnderlines[i] = ul;

                var num = CreateStyledText(slotBg.transform, "Num", $"{i + 1}", 12, TextAlignmentOptions.TopLeft, Palette.MilMuted);
                SetRect(num.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 4f), new Vector2(-4f, -3f));

                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(slotBg.transform, false);
                var icon = iconGo.AddComponent<Image>();
                icon.sprite = SolidSprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.color = Palette.MilMuted;
                SetRect(icon.rectTransform, new Vector2(0.16f, 0.16f), new Vector2(0.92f, 0.86f), Vector2.zero, Vector2.zero);
                _slotIcons[i] = icon;

                var lbl = CreateStyledText(slotBg.transform, "Name", "", 10, TextAlignmentOptions.BottomRight, Palette.MilMuted);
                SetRect(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-6f, -4f));
                _slotLabels[i] = lbl;
            }

            var botRight = CreatePanel(_hudRoot.transform, "AmmoCard", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-410f, 32f), new Vector2(-36f, 138f), Palette.WithAlpha(Palette.MilBgDark, 0.86f));
            botRight.raycastTarget = false;
            CreatePanel(botRight.transform, "AccentStripR", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-5f, 0f), Vector2.zero, Palette.MilOlive).raycastTarget = false;

            _weaponNameText = CreateStyledText(botRight.transform, "WeaponNameText", "MK-4 CARBINE  //  AUTO", 14, TextAlignmentOptions.MidlineRight, Palette.MilBrass);
            SetRect(_weaponNameText.rectTransform, new Vector2(0f, 0.66f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-20f, -4f));

            _magText = CreateStyledText(botRight.transform, "MagText", "24", 44, TextAlignmentOptions.MidlineRight, Palette.MilSand);
            SetRect(_magText.rectTransform, new Vector2(0f, 0.14f), new Vector2(0.68f, 0.70f), new Vector2(14f, 0f), Vector2.zero);

            _reserveText = CreateStyledText(botRight.transform, "ReserveText", "/  120", 22, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
            SetRect(_reserveText.rectTransform, new Vector2(0.70f, 0.16f), new Vector2(1f, 0.62f), new Vector2(6f, 0f), new Vector2(-18f, 0f));

            _reloadWarnText = CreateStyledText(botRight.transform, "ReloadWarn", "[R] RELOAD", 13, TextAlignmentOptions.MidlineLeft, Palette.MilBrass);
            SetRect(_reloadWarnText.rectTransform, new Vector2(0f, 0.16f), new Vector2(0.42f, 0.56f), new Vector2(16f, 0f), Vector2.zero);
            _reloadWarnText.gameObject.SetActive(false);

            _reloadBarObj = CreatePanel(botRight.transform, "ReloadBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 8f), new Vector2(-20f, 14f), Palette.MilPanel).gameObject;
            _reloadFill = CreatePanel(_reloadBarObj.transform, "ReloadFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.MilBrass);
            _reloadFill.type = Image.Type.Filled;
            _reloadFill.fillMethod = Image.FillMethod.Horizontal;
            _reloadBarObj.SetActive(false);

            // Center Reticle + True 4-Spoke CoD X-Hitmarker
            _crosshairTicks = new RectTransform[4];
            Vector2[] sizes = { new Vector2(2f, 10f), new Vector2(2f, 10f), new Vector2(10f, 2f), new Vector2(10f, 2f) };
            for (int i = 0; i < 4; i++)
            {
                var tick = CreatePanel(_hudRoot.transform, $"Crosshair_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), -sizes[i] * 0.5f, sizes[i] * 0.5f, Palette.MilSand);
                tick.raycastTarget = false;
                _crosshairTicks[i] = tick.rectTransform;
            }
            var centerDot = CreatePanel(_hudRoot.transform, "CrosshairDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, -1.5f), new Vector2(1.5f, 1.5f), Palette.MilSand);
            centerDot.raycastTarget = false;

            var hmGo = new GameObject("HitmarkerRoot");
            hmGo.transform.SetParent(_hudRoot.transform, false);
            _hitmarkerRoot = hmGo.AddComponent<RectTransform>();
            SetRect(_hitmarkerRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _hitmarkerSpokes = new Image[4];
            float[] angles = { 45f, 135f, 225f, 315f };
            for (int i = 0; i < 4; i++)
            {
                var spoke = CreatePanel(_hitmarkerRoot, $"Spoke_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, 5f), new Vector2(1.5f, 16f), Palette.WithAlpha(Palette.MilSand, 0f));
                spoke.rectTransform.pivot = new Vector2(0.5f, 0f);
                spoke.rectTransform.anchoredPosition = Vector2.zero;
                spoke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angles[i]);
                spoke.raycastTarget = false;
                _hitmarkerSpokes[i] = spoke;
            }

            // Toast banner (Score pop / Stealth Takedown)
            _toastText = CreateStyledText(_hudRoot.transform, "ToastText", "", 22, TextAlignmentOptions.Center, Palette.MilBrass);
            SetRect(_toastText.rectTransform, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), new Vector2(-260f, -22f), new Vector2(260f, 22f));
            _toastText.alpha = 0f;

            // Top-Center CoD Medal Pop-In Banner (below Compass, above Crosshair)
            var medalGo = new GameObject("MedalBanner");
            medalGo.transform.SetParent(_hudRoot.transform, false);
            _medalBannerRoot = medalGo.AddComponent<RectTransform>();
            SetRect(_medalBannerRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-220f, -226f), new Vector2(220f, -84f));
            _medalBannerGroup = medalGo.AddComponent<CanvasGroup>();
            _medalBannerGroup.alpha = 0f;
            _medalBannerGroup.blocksRaycasts = false;
            _medalBannerGroup.interactable = false;

            var medalIconGo = new GameObject("MedalIcon");
            medalIconGo.transform.SetParent(_medalBannerRoot, false);
            _medalIconImg = medalIconGo.AddComponent<Image>();
            _medalIconImg.preserveAspect = true;
            _medalIconImg.raycastTarget = false;
            SetRect(_medalIconImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-46f, -92f), new Vector2(46f, 0f));

            _medalTitleText = CreateStyledText(_medalBannerRoot, "MedalTitle", "KINGSLAYER", 24, TextAlignmentOptions.Center, Palette.MilSand);
            SetRect(_medalTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -120f), new Vector2(0f, -92f));

            _medalSubText = CreateStyledText(_medalBannerRoot, "MedalSub", "HEAVY ELIMINATED  +100", 13, TextAlignmentOptions.Center, Palette.MilBrass);
            SetRect(_medalSubText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -142f), new Vector2(0f, -120f));
            medalGo.SetActive(false);

            // Bottom-center Military Stunt Telemetry Pill
            var stuntBg = CreatePanel(_hudRoot.transform, "StuntPill", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-160f, 44f), new Vector2(160f, 80f), Palette.WithAlpha(Palette.MilBgDark, 0.84f));
            stuntBg.raycastTarget = false;
            CreatePanel(stuntBg.transform, "StuntAccent", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f), Palette.MilOliveBright).raycastTarget = false;
            _stuntPill = stuntBg.gameObject;
            _stuntPillText = CreateStyledText(stuntBg.transform, "StuntText", "SLIDE  //  14.0 M/S", 15, TextAlignmentOptions.Center, Palette.MilBrass);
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

            Color mwCardBg = new Color(0.05f, 0.07f, 0.07f, 0.64f);
            Color mwHeroBg = new Color(0.08f, 0.14f, 0.20f, 0.82f);
            Color mwAccentCyan = new Color(0.32f, 0.68f, 0.88f, 1f);
            Color mwPipGreen = new Color(0.46f, 0.78f, 0.36f, 1f);

            // Slim Top Navigation Strip (transparent dark fade so dusty sky shines through)
            var topBar = CreatePanel(_titleRoot.transform, "TopHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -66f), Vector2.zero, new Color(0.04f, 0.05f, 0.05f, 0.56f));
            topBar.raycastTarget = false;
            CreatePanel(topBar.transform, "HeaderRule", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f), new Color(1f, 1f, 1f, 0.12f)).raycastTarget = false;

            var brand = CreateStyledText(topBar.transform, "BrandTitle", "REVOKER", 26, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(brand.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(44f, 0f), new Vector2(210f, 0f));

            // Nav Tabs: PLAY | ARMORY | SETTINGS + Gold SEASON 01 badge
            CreateLobbyNavTab(topBar.transform, "TabPlay", "PLAY", 218f, 92f, true, mwAccentCyan, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                _armoryDrawer.SetActive(false);
                _settingsDrawer.SetActive(false);
                if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(true);
            });
            CreateLobbyNavTab(topBar.transform, "TabArmory", "ARMORY", 316f, 112f, false, mwAccentCyan, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                bool next = !_armoryDrawer.activeSelf;
                _armoryDrawer.SetActive(next);
                _settingsDrawer.SetActive(false);
                if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(!next);
            });
            CreateLobbyNavTab(topBar.transform, "TabSettings", "SETTINGS", 434f, 120f, false, mwAccentCyan, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                bool next = !_settingsDrawer.activeSelf;
                _settingsDrawer.SetActive(next);
                _armoryDrawer.SetActive(false);
                if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(!next);
            });

            var seasonPill = CreatePanel(topBar.transform, "SeasonPill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(572f, -15f), new Vector2(706f, 15f), Palette.MilBrass);
            seasonPill.raycastTarget = false;
            var seasonTxt = CreateStyledText(seasonPill.transform, "SeasonTxt", "SEASON 01", 12, TextAlignmentOptions.Center, Palette.MilBgDark);
            SetRect(seasonTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var topRight = CreateStyledText(topBar.transform, "TopRightStatus", "LVL 55   •   TASK FORCE 141", 13, TextAlignmentOptions.MidlineRight, Palette.MilSand);
            SetRect(topRight.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-360f, 0f), new Vector2(-44f, 0f));

            // Floating Diegetic Overhead Operator Nameplate above Nikto (center)
            var opTagGo = new GameObject("LobbyOperatorTag");
            opTagGo.transform.SetParent(_titleRoot.transform, false);
            var opTagRt = opTagGo.AddComponent<RectTransform>();
            SetRect(opTagRt, new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.78f), new Vector2(-86f, -14f), new Vector2(86f, 14f));
            var lvlBox = CreatePanel(opTagRt, "LvlBox", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, -10f), new Vector2(36f, 10f), new Color(0.18f, 0.42f, 0.58f, 0.85f));
            lvlBox.raycastTarget = false;
            var lvlTxt = CreateStyledText(lvlBox.transform, "Lvl", "55", 11, TextAlignmentOptions.Center, Palette.MilSand);
            SetRect(lvlTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var opName = CreateStyledText(opTagRt, "OpName", "NIKTO", 14, TextAlignmentOptions.MidlineLeft, Palette.MilBrass);
            SetRect(opName.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(44f, 0f), Vector2.zero);
            _lobbyOperatorTag = opTagGo;

            // ========================================================
            // LEFT COLUMN: MW2019 QUICK DEPLOY + MODE PLAYLIST STACK
            // ========================================================
            var leftCol = new GameObject("LeftPlaylistCol");
            leftCol.transform.SetParent(_titleRoot.transform, false);
            var leftRt = leftCol.AddComponent<RectTransform>();
            SetRect(leftRt, new Vector2(0.032f, 0.12f), new Vector2(0.272f, 0.87f), Vector2.zero, Vector2.zero);

            // Featured QUICK DEPLOY Hero Tile
            var heroCard = CreatePanel(leftRt, "QuickDeployCard", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -138f), Vector2.zero, mwHeroBg);
            CreatePanel(heroCard.transform, "TopCyan", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero, mwAccentCyan).raycastTarget = false;
            CreatePanel(heroCard.transform, "BotRule", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f), new Color(1f, 1f, 1f, 0.15f)).raycastTarget = false;

            var qTitle = CreateStyledText(heroCard.transform, "QTitle", "QUICK DEPLOY", 23, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(qTitle.rectTransform, new Vector2(0f, 0.64f), new Vector2(1f, 0.96f), new Vector2(18f, 0f), new Vector2(-14f, 0f));

            _sectorTitleText = CreateStyledText(heroCard.transform, "SecTitle", "OP 01 // KILLHOUSE CARGO YARD", 14, TextAlignmentOptions.MidlineLeft, Palette.MilBrass);
            SetRect(_sectorTitleText.rectTransform, new Vector2(0f, 0.38f), new Vector2(1f, 0.66f), new Vector2(18f, 0f), new Vector2(-14f, 0f));

            _sectorIntelText = CreateStyledText(heroCard.transform, "SecIntel", "12 HOSTILES  •  CQB 3-LANE MILITARY YARD", 12, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
            SetRect(_sectorIntelText.rectTransform, new Vector2(0f, 0.18f), new Vector2(1f, 0.40f), new Vector2(18f, 0f), new Vector2(-14f, 0f));

            var coreTag = CreateStyledText(heroCard.transform, "CoreTag", "CORE   •   CLICK TO DEPLOY", 11, TextAlignmentOptions.MidlineLeft, mwAccentCyan);
            SetRect(coreTag.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.22f), new Vector2(18f, 4f), new Vector2(-14f, 0f));

            var heroBtn = heroCard.gameObject.AddComponent<Button>();
            heroBtn.onClick.AddListener(() =>
            {
                GameAudio.Instance?.PlayUiClick();
                SceneManager.LoadScene(_selectedScene);
            });

            // Stacked Translucent Playlist Rows
            _modeRowAccents = new Image[3];
            float rowY = -150f;
            float rowH = 48f;
            float rowGap = 7f;

            _modeRowAccents[0] = CreateLobbyListRow(leftRt, "Row_Killhouse", "KILLHOUSE CARGO YARD", "12 HOSTILES", rowY, rowH, mwCardBg, mwAccentCyan, mwPipGreen, () => SelectLobbySector("Level1", false));
            rowY -= (rowH + rowGap);
            _modeRowAccents[1] = CreateLobbyListRow(leftRt, "Row_DesertBase", "DESERT BASE COMPOUND", "16 HOSTILES", rowY, rowH, mwCardBg, mwAccentCyan, mwPipGreen, () => SelectLobbySector("Level2", false));
            rowY -= (rowH + rowGap);
            _modeRowAccents[2] = CreateLobbyListRow(leftRt, "Row_SniperRange", "SNIPER PLAYTEST RANGE", "12 TARGETS", rowY, rowH, mwCardBg, mwAccentCyan, Palette.MilBrass, () => SelectLobbySector("SniperRange", false));
            rowY -= (rowH + rowGap + 6f);

            CreateLobbyListRow(leftRt, "Row_Armory", "TACTICAL ARMORY", "6 WEAPONS", rowY, rowH, mwCardBg, Palette.MilBrass, Palette.MilMuted, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                bool next = !_armoryDrawer.activeSelf;
                _armoryDrawer.SetActive(next);
                _settingsDrawer.SetActive(false);
                if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(!next);
            });
            rowY -= (rowH + rowGap);
            CreateLobbyListRow(leftRt, "Row_Settings", "SETTINGS & CONTROLS", "", rowY, rowH, mwCardBg, Palette.MilOlive, Palette.MilMuted, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                bool next = !_settingsDrawer.activeSelf;
                _settingsDrawer.SetActive(next);
                _armoryDrawer.SetActive(false);
                if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(!next);
            });
            rowY -= (rowH + rowGap);
            CreateLobbyListRow(leftRt, "Row_Exit", "EXIT TO DESKTOP", "", rowY, rowH, mwCardBg, Palette.MilAlert, Palette.MilAlert, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                Application.Quit();
            });

            // ========================================================
            // RIGHT COLUMN: MISSION BRIEFING + COMBAT CHALLENGES
            // ========================================================
            var rightCol = new GameObject("RightChallengesCol");
            rightCol.transform.SetParent(_titleRoot.transform, false);
            var rightRt = rightCol.AddComponent<RectTransform>();
            SetRect(rightRt, new Vector2(0.735f, 0.22f), new Vector2(0.968f, 0.87f), Vector2.zero, Vector2.zero);

            // Card 1: Active Operation Mission Briefing
            var missionCard = CreatePanel(rightRt, "MissionCard", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -126f), Vector2.zero, mwCardBg);
            missionCard.raycastTarget = false;
            CreatePanel(missionCard.transform, "TopLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero, new Color(1f, 1f, 1f, 0.16f)).raycastTarget = false;
            var mHdr = CreateStyledText(missionCard.transform, "MHdr", "MISSION  —  ACTIVE OPERATION", 14, TextAlignmentOptions.MidlineLeft, mwAccentCyan);
            SetRect(mHdr.rectTransform, new Vector2(0f, 0.68f), new Vector2(1f, 0.98f), new Vector2(16f, 0f), new Vector2(-14f, 0f));
            CreatePanel(missionCard.transform, "Div", new Vector2(0.04f, 0.66f), new Vector2(0.96f, 0.66f), Vector2.zero, new Vector2(0f, 1f), new Color(1f, 1f, 1f, 0.12f)).raycastTarget = false;

            _lobbyMissionDescText = CreateStyledText(missionCard.transform, "MDesc", "Clear all 12 hostiles in the Killhouse Cargo Yard. 6-slot tactical loadout ready.", 13, TextAlignmentOptions.TopLeft, Palette.MilSand);
            SetRect(_lobbyMissionDescText.rectTransform, new Vector2(0f, 0.12f), new Vector2(0.82f, 0.60f), new Vector2(16f, 0f), Vector2.zero);

            var xpBadge = CreatePanel(missionCard.transform, "XpBadge", new Vector2(1f, 0.36f), new Vector2(1f, 0.36f), new Vector2(-54f, -16f), new Vector2(-14f, 16f), Palette.MilPanel);
            xpBadge.raycastTarget = false;
            var xpTxt = CreateStyledText(xpBadge.transform, "Xp", "XP", 12, TextAlignmentOptions.Center, Palette.MilBrass);
            SetRect(xpTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Card 2: Daily Combat Challenges (tied to real Revoker Medal System!)
            var chalCard = CreatePanel(rightRt, "ChallengesCard", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -396f), new Vector2(0f, -142f), mwCardBg);
            chalCard.raycastTarget = false;
            CreatePanel(chalCard.transform, "TopLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero, new Color(1f, 1f, 1f, 0.16f)).raycastTarget = false;
            var cHdr = CreateStyledText(chalCard.transform, "CHdr", "COMBAT CHALLENGES", 14, TextAlignmentOptions.MidlineLeft, mwAccentCyan);
            SetRect(cHdr.rectTransform, new Vector2(0f, 0.82f), new Vector2(0.72f, 0.99f), new Vector2(16f, 0f), Vector2.zero);
            var cTimer = CreateStyledText(chalCard.transform, "CTimer", "ACTIVE", 11, TextAlignmentOptions.MidlineRight, Palette.MilMuted);
            SetRect(cTimer.rectTransform, new Vector2(0.70f, 0.82f), new Vector2(1f, 0.99f), Vector2.zero, new Vector2(-16f, 0f));
            CreatePanel(chalCard.transform, "Div", new Vector2(0.04f, 0.81f), new Vector2(0.96f, 0.81f), Vector2.zero, new Vector2(0f, 1f), new Color(1f, 1f, 1f, 0.12f)).raycastTarget = false;

            CreateChallengeRow(chalCard.transform, "Score a Headshot or Long Shot with AX-50 Sniper", "+250", 0.76f, 0.54f);
            CreateChallengeRow(chalCard.transform, "Eliminate a Hostile with K-BAR Stealth Backstab", "+150", 0.51f, 0.29f);
            CreateChallengeRow(chalCard.transform, "Eliminate a Heavy Target for Kingslayer Medal", "+100", 0.26f, 0.04f);

            // Inline Centered Armory & Settings Drawers
            BuildArmoryDrawer(_titleRoot.transform);
            BuildSettingsDrawer(_titleRoot.transform);

            // Minimal Transparent Bottom Controls Strip
            var footer = CreatePanel(_titleRoot.transform, "FooterBar", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 40f), new Color(0.03f, 0.04f, 0.04f, 0.48f));
            footer.raycastTarget = false;
            var controls = CreateStyledText(footer.transform, "ControlsHint", "[WASD] MOVE   •   [SHIFT] SPRINT / HOLD BREATH   •   [C] SLIDE   •   [F] MELEE   •   [1-6] LOADOUT   •   [RMB] SCOPE", 12, TextAlignmentOptions.Center, Palette.MilMuted);
            SetRect(controls.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            SelectLobbySector("Level1", silent: true);
        }

        void CreateLobbyNavTab(Transform parent, string name, string label, float x, float width, bool active, Color accent, System.Action onClick)
        {
            var bg = CreatePanel(parent, name, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(x, 0f), new Vector2(x + width, 0f), new Color(0f, 0f, 0f, 0f));
            if (active)
                CreatePanel(bg.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -3f), new Vector2(-6f, 0f), accent).raycastTarget = false;
            var txt = CreateStyledText(bg.transform, "Txt", label, 15, TextAlignmentOptions.Center, active ? Palette.MilSand : Palette.MilMuted);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
        }

        Image CreateLobbyListRow(Transform parent, string name, string label, string subTag, float yTop, float height, Color bgCol, Color accentCol, Color pipCol, System.Action onClick)
        {
            var row = CreatePanel(parent, name, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, yTop - height), new Vector2(0f, yTop), bgCol);
            var leftAccent = CreatePanel(row.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3.5f, 0f), Palette.WithAlpha(accentCol, 0.25f));
            leftAccent.raycastTarget = false;
            CreatePanel(row.transform, "BotLine", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f), new Color(1f, 1f, 1f, 0.08f)).raycastTarget = false;

            var lbl = CreateStyledText(row.transform, "Label", label, 14, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-95f, 0f));

            if (!string.IsNullOrEmpty(subTag))
            {
                var sub = CreateStyledText(row.transform, "Sub", subTag, 11, TextAlignmentOptions.MidlineRight, Palette.MilMuted);
                SetRect(sub.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-26f, 0f));
            }

            var pip = CreatePanel(row.transform, "Pip", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, -3.5f), new Vector2(-9f, 3.5f), pipCol);
            pip.raycastTarget = false;

            var btn = row.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            return leftAccent;
        }

        void CreateChallengeRow(Transform parent, string desc, string xpVal, float yTop, float yBot)
        {
            var row = new GameObject("ChallengeRow");
            row.transform.SetParent(parent, false);
            var rrt = row.AddComponent<RectTransform>();
            SetRect(rrt, new Vector2(0f, yBot), new Vector2(1f, yTop), new Vector2(16f, 0f), new Vector2(-14f, 0f));

            var txt = CreateStyledText(rrt, "Desc", desc, 12, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(txt.rectTransform, new Vector2(0f, 0.25f), new Vector2(0.80f, 1f), Vector2.zero, Vector2.zero);

            var bar = CreatePanel(rrt, "Track", new Vector2(0f, 0.08f), new Vector2(0.76f, 0.20f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.12f));
            bar.raycastTarget = false;

            var xpBox = CreatePanel(rrt, "Xp", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-46f, -12f), new Vector2(0f, 12f), Palette.MilPanel);
            xpBox.raycastTarget = false;
            var xpTxt = CreateStyledText(xpBox.transform, "Val", xpVal, 11, TextAlignmentOptions.Center, Palette.MilBrass);
            SetRect(xpTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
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
            Color cyan = new Color(0.32f, 0.68f, 0.88f, 1f);
            Color dim = new Color(0.32f, 0.68f, 0.88f, 0.18f);

            if (_modeRowAccents != null && _modeRowAccents.Length >= 3)
            {
                _modeRowAccents[0].color = sceneName == "Level1" ? cyan : dim;
                _modeRowAccents[1].color = sceneName == "Level2" ? cyan : dim;
                _modeRowAccents[2].color = sceneName == "SniperRange" ? cyan : dim;
            }

            if (sceneName == "Level2")
            {
                _sectorTitleText.text = "OP 02 // DESERT BASE COMPOUND";
                _sectorIntelText.text = "16 HOSTILES  •  FORTIFIED OUTPOST";
                if (_lobbyMissionDescText != null)
                    _lobbyMissionDescText.text = "Assault the Desert Base Compound and eliminate 16 fortified hostiles across multi-level lanes.";
            }
            else if (sceneName == "SniperRange")
            {
                _sectorTitleText.text = "OP 03 // SNIPER PLAYTEST RANGE";
                _sectorIntelText.text = "12 MOVING TARGETS  •  NON-HOSTILE RANGE";
                if (_lobbyMissionDescText != null)
                    _lobbyMissionDescText.text = "Test the AX-50 Marksman 6x/10x ballistic optic against 12 non-hostile moving targets out to 125m.";
            }
            else
            {
                _sectorTitleText.text = "OP 01 // KILLHOUSE CARGO YARD";
                _sectorIntelText.text = "12 HOSTILES  •  CQB 3-LANE MILITARY YARD";
                if (_lobbyMissionDescText != null)
                    _lobbyMissionDescText.text = "Clear all 12 hostiles in the Killhouse Cargo Yard. 6-slot tactical loadout ready.";
            }
        }

        void BuildArmoryDrawer(Transform parent)
        {
            var panel = CreatePanel(parent, "ArmoryDrawer", new Vector2(0.29f, 0.14f), new Vector2(0.71f, 0.86f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.94f));
            CreatePanel(panel.transform, "TopBrass", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero, Palette.MilBrass).raycastTarget = false;

            var hdr = CreateStyledText(panel.transform, "Hdr", "TACTICAL ARMORY  //  6-SLOT LOADOUT", 22, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(hdr.rectTransform, new Vector2(0f, 0.88f), new Vector2(0.82f, 1f), new Vector2(24f, 0f), new Vector2(0f, -6f));

            CreateMilitaryButton(panel.transform, "CloseArmory", "CLOSE", new Vector2(0.84f, 0.90f), new Vector2(0.96f, 0.97f), Vector2.zero, Vector2.zero, Palette.MilPanel, Palette.MilSand, Palette.MilAlert, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                _armoryDrawer.SetActive(false);
                if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(true);
            });

            (string slot, string name, string role, float dmg, float rof, float mob)[] specs =
            {
                ("01", "PX-9 PISTOL", "SEMI-AUTO SIDEARM", 0.55f, 0.62f, 0.92f),
                ("02", "VX-45 SMG", "CLOSE-QUARTERS AUTO", 0.36f, 0.95f, 0.88f),
                ("03", "MK-4 CARBINE", "TACTICAL ASSAULT RIFLE", 0.62f, 0.78f, 0.76f),
                ("04", "M8 BREACHER", "PUMP-ACTION SHOTGUN", 0.96f, 0.30f, 0.72f),
                ("05", "K-BAR TACTICAL", "SILENT MELEE  •  +15% SPEED", 0.85f, 0.68f, 1.00f),
                ("06", "AX-50 MARKSMAN", "BOLT-ACTION SNIPER  •  6X/10X OPTIC", 1.00f, 0.22f, 0.68f)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                float yTop = 0.85f - i * 0.132f;
                float yBot = yTop - 0.116f;
                var row = CreatePanel(panel.transform, $"WeaponRow_{i}", new Vector2(0.04f, yBot), new Vector2(0.96f, yTop), Vector2.zero, Vector2.zero, Palette.MilPanel);
                CreatePanel(row.transform, "Stripe", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f), i == 4 ? Palette.MilBrass : Palette.MilOlive).raycastTarget = false;

                var title = CreateStyledText(row.transform, "WName", $"[{specs[i].slot}]  {specs[i].name}", 18, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
                SetRect(title.rectTransform, new Vector2(0f, 0.45f), new Vector2(0.46f, 1f), new Vector2(18f, 0f), Vector2.zero);

                var sub = CreateStyledText(row.transform, "WRole", specs[i].role, 12, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
                SetRect(sub.rectTransform, new Vector2(0f, 0f), new Vector2(0.46f, 0.48f), new Vector2(18f, 4f), Vector2.zero);

                CreateStatBar(row.transform, "DMG", specs[i].dmg, new Vector2(0.48f, 0.66f), new Vector2(0.96f, 0.92f));
                CreateStatBar(row.transform, "ROF", specs[i].rof, new Vector2(0.48f, 0.36f), new Vector2(0.96f, 0.62f));
                CreateStatBar(row.transform, "MOB", specs[i].mob, new Vector2(0.48f, 0.06f), new Vector2(0.96f, 0.32f));
            }

            _armoryDrawer = panel.gameObject;
            _armoryDrawer.SetActive(false);
        }

        void BuildSettingsDrawer(Transform parent)
        {
            var panel = CreatePanel(parent, "SettingsDrawer", new Vector2(0.29f, 0.22f), new Vector2(0.71f, 0.78f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.94f));
            CreatePanel(panel.transform, "TopOlive", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero, Palette.MilOlive).raycastTarget = false;

            var hdr = CreateStyledText(panel.transform, "Hdr", "SETTINGS  //  AUDIO & CONTROLS", 22, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(hdr.rectTransform, new Vector2(0f, 0.84f), new Vector2(0.82f, 1f), new Vector2(24f, 0f), new Vector2(0f, -6f));

            CreateMilitaryButton(panel.transform, "CloseSettings", "CLOSE", new Vector2(0.84f, 0.87f), new Vector2(0.96f, 0.95f), Vector2.zero, Vector2.zero, Palette.MilPanel, Palette.MilSand, Palette.MilAlert, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                _settingsDrawer.SetActive(false);
                if (_lobbyOperatorTag != null) _lobbyOperatorTag.SetActive(true);
            });

            CreateVolumeSlider(panel.transform, "SFX VOLUME", new Vector2(0.5f, 0.72f), GameAudio.SFXVol, 0f, 1f, v => GameAudio.SFXVol = v);
            CreateVolumeSlider(panel.transform, "AMBIENT VOLUME", new Vector2(0.5f, 0.58f), GameAudio.MusicVol, 0f, 1f, v => GameAudio.MusicVol = v);
            CreateVolumeSlider(panel.transform, "MOUSE SENSITIVITY", new Vector2(0.5f, 0.44f), FPSController.GlobalSensitivity, 0.04f, 0.40f, v => FPSController.GlobalSensitivity = v);

            var intel = CreateStyledText(panel.transform, "IntelTxt",
                "TACTICAL MOVEMENT:  Sprint + [C/CTRL] to Slide under steel shutters and into cover. Press [SPACE] at crates/ledges to Vault.\n" +
                "STEALTH OPS:  Approach unaware enemies quietly and press [F] or equip [5] K-BAR Knife for a silent 1-hit backstab takedown.",
                14, TextAlignmentOptions.TopLeft, Palette.MilMuted);
            SetRect(intel.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.34f), Vector2.zero, Vector2.zero);

            _settingsDrawer = panel.gameObject;
            _settingsDrawer.SetActive(false);
        }

        // ============================================================
        // 3. CALL OF DUTY PAUSE MENU
        // ============================================================
        void BuildPauseScreen(Transform parent)
        {
            _pauseRoot = CreatePanel(parent, "PauseScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.84f)).gameObject;
            var card = CreatePanel(_pauseRoot.transform, "PauseCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280f, -260f), new Vector2(280f, 260f), Palette.MilPanel);
            CreatePanel(card.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -5f), Vector2.zero, Palette.MilOlive).raycastTarget = false;

            var header = CreateStyledText(card.transform, "PauseHeader", "OPERATIONS PAUSED", 34, TextAlignmentOptions.Center, Palette.MilSand);
            SetRect(header.rectTransform, new Vector2(0f, 0.82f), new Vector2(1f, 0.96f), Vector2.zero, Vector2.zero);

            CreateVolumeSlider(card.transform, "SFX VOLUME", new Vector2(0.5f, 0.72f), GameAudio.SFXVol, 0f, 1f, v => GameAudio.SFXVol = v);
            CreateVolumeSlider(card.transform, "AMBIENT VOLUME", new Vector2(0.5f, 0.61f), GameAudio.MusicVol, 0f, 1f, v => GameAudio.MusicVol = v);
            CreateVolumeSlider(card.transform, "SENSITIVITY", new Vector2(0.5f, 0.50f), FPSController.GlobalSensitivity, 0.04f, 0.40f, v => FPSController.GlobalSensitivity = v);

            CreateMilitaryButton(card.transform, "ResumeBtn", "RESUME OPERATION", new Vector2(0.12f, 0.32f), new Vector2(0.88f, 0.42f), Vector2.zero, Vector2.zero, Palette.MilOlive, Palette.MilSand, Palette.MilBrass, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.Resume();
            });
            CreateMilitaryButton(card.transform, "RestartBtn", "REDEPLOY SECTOR", new Vector2(0.12f, 0.19f), new Vector2(0.88f, 0.29f), Vector2.zero, Vector2.zero, Palette.MilBgDark, Palette.MilSand, Palette.MilOlive, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.RestartLevel();
            });
            CreateMilitaryButton(card.transform, "MenuBtn", "ABORT TO HQ", new Vector2(0.12f, 0.06f), new Vector2(0.88f, 0.16f), Vector2.zero, Vector2.zero, Palette.MilBgDark, Palette.MilMuted, Palette.MilAlert, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.ReturnToMenu();
            });
        }

        // ============================================================
        // 4. CALL OF DUTY AFTER-ACTION REPORT (END SCREEN)
        // ============================================================
        void BuildEndScreen(Transform parent)
        {
            _endRoot = CreatePanel(parent, "EndScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.88f)).gameObject;
            var card = CreatePanel(_endRoot.transform, "EndCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-380f, -275f), new Vector2(380f, 275f), Palette.MilPanel);
            _endTopBar = CreatePanel(card.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), Vector2.zero, Palette.MilOlive);

            _endTitleText = CreateStyledText(card.transform, "EndTitle", "MISSION ACCOMPLISHED", 40, TextAlignmentOptions.Center, Palette.MilOliveBright);
            SetRect(_endTitleText.rectTransform, new Vector2(0f, 0.80f), new Vector2(1f, 0.95f), Vector2.zero, Vector2.zero);

            _endSubtitleText = CreateStyledText(card.transform, "EndSub", "AFTER-ACTION REPORT  //  TASK FORCE 141", 14, TextAlignmentOptions.Center, Palette.MilBrass);
            SetRect(_endSubtitleText.rectTransform, new Vector2(0f, 0.72f), new Vector2(1f, 0.81f), Vector2.zero, Vector2.zero);

            // 4-cell AAR Telemetry Grid
            _aarScoreVal = CreateAarCell(card.transform, "FINAL SCORE", "0", new Vector2(0.05f, 0.53f), new Vector2(0.27f, 0.70f), Palette.MilBrass);
            _aarKillsVal = CreateAarCell(card.transform, "ELIMINATIONS", "0 / 0", new Vector2(0.29f, 0.53f), new Vector2(0.51f, 0.70f), Palette.MilSand);
            _aarTimeVal = CreateAarCell(card.transform, "MISSION TIME", "0.0s", new Vector2(0.53f, 0.53f), new Vector2(0.75f, 0.70f), Palette.MilSand);
            _aarRatingVal = CreateAarCell(card.transform, "RATING", "A", new Vector2(0.77f, 0.53f), new Vector2(0.95f, 0.70f), Palette.MilOliveBright);

            // AAR Earned Medals Strip
            var medalsBg = CreatePanel(card.transform, "AarMedalsBg", new Vector2(0.05f, 0.36f), new Vector2(0.95f, 0.50f), Vector2.zero, Vector2.zero, Palette.MilBgDark);
            var medalsLbl = CreateStyledText(medalsBg.transform, "MedalsLbl", "MEDALS EARNED", 11, TextAlignmentOptions.TopLeft, Palette.MilMuted);
            SetRect(medalsLbl.rectTransform, new Vector2(0f, 0.72f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, -3f));
            var stripGo = new GameObject("MedalsStrip");
            stripGo.transform.SetParent(medalsBg.transform, false);
            var stripRt = stripGo.AddComponent<RectTransform>();
            SetRect(stripRt, new Vector2(0f, 0f), new Vector2(1f, 0.76f), new Vector2(10f, 4f), new Vector2(-10f, -2f));
            _aarMedalsStrip = stripRt;

            _nextButton = CreateMilitaryButton(card.transform, "NextBtn", "NEXT OPERATION", new Vector2(0.18f, 0.24f), new Vector2(0.82f, 0.33f), Vector2.zero, Vector2.zero, Palette.MilOlive, Palette.MilSand, Palette.MilBrass, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.LoadNextLevel();
            });
            CreateMilitaryButton(card.transform, "RetryBtn", "REDEPLOY", new Vector2(0.18f, 0.14f), new Vector2(0.82f, 0.22f), Vector2.zero, Vector2.zero, Palette.MilBgDark, Palette.MilSand, Palette.MilOlive, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.RestartLevel();
            });
            CreateMilitaryButton(card.transform, "EndMenuBtn", "RETURN TO HQ", new Vector2(0.18f, 0.04f), new Vector2(0.82f, 0.12f), Vector2.zero, Vector2.zero, Palette.MilBgDark, Palette.MilMuted, Palette.MilBorder, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.ReturnToMenu();
            });
        }

        TextMeshProUGUI CreateAarCell(Transform parent, string label, string val, Vector2 aMin, Vector2 aMax, Color valCol)
        {
            var box = CreatePanel(parent, $"Aar_{label}", aMin, aMax, Vector2.zero, Vector2.zero, Palette.MilBgDark);
            var lbl = CreateStyledText(box.transform, "Lbl", label, 11, TextAlignmentOptions.Center, Palette.MilMuted);
            SetRect(lbl.rectTransform, new Vector2(0f, 0.62f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            var v = CreateStyledText(box.transform, "Val", val, 24, TextAlignmentOptions.Center, valCol);
            SetRect(v.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.66f), Vector2.zero, Vector2.zero);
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
                _endTitleText.text = won ? "MISSION ACCOMPLISHED" : "K.I.A.  //  OPERATIVE DOWN";
                _endTitleText.color = won ? Palette.MilOliveBright : Palette.MilAlert;
                _endTopBar.color = won ? Palette.MilOlive : Palette.MilAlert;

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

                if (won) TriggerScreenFlash(Palette.MilOliveBright, 0.35f, 0.25f);
            }
        }

        void OnProgressChanged(int remaining, int total, int score)
        {
            if (_targetsText != null) _targetsText.text = $"HOSTILES  {remaining} / {total}";
            if (_scoreText != null) _scoreText.text = $"SCORE  {score}";
        }

        void OnHealthChanged(float current, float max)
        {
            _healthText.text = $"{Mathf.CeilToInt(current)}";
            float target = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _healthFill.color = target > 0.50f ? Palette.MilOliveBright : (target > 0.28f ? Palette.MilBrass : Palette.MilAlert);

            if (_healthTween != null) StopCoroutine(_healthTween);
            float start = _targetHealthFill;
            _targetHealthFill = target;
            _healthTween = StartCoroutine(Ease.Tween(0.28f, k =>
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
                SetRect(_slotBgs[i].rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(rightEdge - slotW, 146f), new Vector2(rightEdge, 194f));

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
                string mode = def.isMelee ? "MELEE" : (def.fireMode == FireMode.FullAuto ? "AUTO" : "SEMI");
                _weaponNameText.text = $"{def.displayName}  //  {mode}";
            }

            if (def != null && def.isMelee && _magText != null)
            {
                _magText.text = "MELEE";
                _magText.color = Palette.MilOliveBright;
                if (_reserveText != null) _reserveText.text = "";
                if (_reloadBarObj != null) _reloadBarObj.SetActive(false);
                if (_reloadWarnText != null) _reloadWarnText.gameObject.SetActive(false);
            }

            if (_slotBgs != null)
            {
                for (int i = 0; i < _slotBgs.Length; i++)
                {
                    bool active = i == activeIdx;
                    _slotBgs[i].color = active ? Palette.WithAlpha(Palette.MilPanel, 0.96f) : Palette.WithAlpha(Palette.MilBgDark, 0.72f);
                    if (_slotUnderlines[i] != null)
                        _slotUnderlines[i].color = active ? Palette.MilBrass : Palette.MilBorder;
                    if (_slotIcons[i] != null)
                        _slotIcons[i].color = active ? Palette.MilSand : Palette.MilMuted;
                }
            }
        }

        void OnAmmoChanged(int current, int reserve, bool reloading)
        {
            var ws = GameLoop.Instance?.Weapon;
            if (ws != null && ws.IsMeleeActive)
            {
                _magText.text = "MELEE";
                _magText.color = Palette.MilOliveBright;
                _reserveText.text = "";
                _reloadBarObj.SetActive(false);
                _reloadWarnText.gameObject.SetActive(false);
                return;
            }

            int magMax = ws?.ActiveDefinition != null ? ws.ActiveDefinition.magazineSize : 24;
            bool low = !reloading && current <= Mathf.Max(3, magMax / 4);

            _magText.text = reloading ? "RLD" : current.ToString();
            _magText.color = low ? Palette.MilAlert : (reloading ? Palette.MilBrass : Palette.MilSand);
            _reserveText.text = $"/  {reserve}";
            _reloadBarObj.SetActive(reloading);
            _reloadWarnText.gameObject.SetActive(low && reserve > 0);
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

            var line = CreateStyledText(_killFeedRoot, "KFLine", $"NIKTO  [{weaponTag}]  {targetName}  +{points}", 13, TextAlignmentOptions.MidlineRight, Palette.MilSand);
            _killFeedLines.Insert(0, line);
            while (_killFeedLines.Count > 4)
            {
                var old = _killFeedLines[_killFeedLines.Count - 1];
                _killFeedLines.RemoveAt(_killFeedLines.Count - 1);
                if (old != null) Destroy(old.gameObject);
            }
            LayoutKillFeed();
            StartCoroutine(FadeKillFeedLine(line));
        }

        void LayoutKillFeed()
        {
            for (int i = 0; i < _killFeedLines.Count; i++)
            {
                if (_killFeedLines[i] == null) continue;
                float y = -i * 26f;
                SetRect(_killFeedLines[i].rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - 24f), new Vector2(0f, y));
            }
        }

        IEnumerator FadeKillFeedLine(TextMeshProUGUI line)
        {
            yield return new WaitForSecondsRealtime(2.8f);
            yield return Ease.Tween(0.6f, k =>
            {
                if (line != null) line.alpha = 1f - k;
            }, Ease.OutCubic, true);
            if (line != null)
            {
                _killFeedLines.Remove(line);
                Destroy(line.gameObject);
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
                _medalSubText.color = award.highTier ? Palette.MilBrass : Palette.MilOliveBright;

                GameAudio.Instance?.PlayMedalEarned(award.highTier);

                // Elastic scale punch-in (1.65 -> 1.0)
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

                // Crisp fade-out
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
                var none = CreateStyledText(_aarMedalsStrip, "None", "NO MEDALS EARNED THIS OPERATION", 12, TextAlignmentOptions.Center, Palette.MilMuted);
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
                var img = iconGo.AddComponent<Image>();
                img.sprite = ms.GetIcon(kv.Key);
                img.preserveAspect = true;
                img.raycastTarget = false;
                SetRect(img.rectTransform, new Vector2(0.5f, 0.28f), new Vector2(0.5f, 0.96f), new Vector2(-22f, 0f), new Vector2(22f, 0f));

                var cnt = CreateStyledText(crt, "Cnt", $"x{kv.Value}", 12, TextAlignmentOptions.Center, Palette.MilBrass);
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
            Color col = critical ? Palette.MilAlert : Palette.MilSand;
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

            // Cardiac double-thump pulse curve (lub-dub)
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
                    _lowHealthWarnText.color = Palette.WithAlpha(Palette.MilAlert, 0.55f + 0.45f * pulse);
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
            root.sizeDelta = new Vector2(96f, 26f);

            var group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            // Top row: Alert diamond pip + uppercase military role label
            var pip = CreatePanel(root, "AlertPip", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(2f, -10f), new Vector2(8f, -4f), Palette.MilMuted);
            pip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            pip.raycastTarget = false;

            var roleText = CreateStyledText(root, "RoleLabel", "RIFLEMAN", 9.5f, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(roleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(13f, -14f), new Vector2(0f, 0f));

            // Bar frame: 1px border + dark backing
            var frame = CreatePanel(root, "Frame", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 10f), Palette.MilBorder);
            frame.raycastTarget = false;

            var bg = CreatePanel(frame.transform, "Bg", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.WithAlpha(Palette.MilBgDark, 0.88f));
            bg.raycastTarget = false;

            // Inner fills (trail behind active health)
            var trail = CreatePanel(bg.transform, "TrailFill", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.WithAlpha(Palette.MilBrass, 0.85f));
            trail.type = Image.Type.Filled;
            trail.fillMethod = Image.FillMethod.Horizontal;
            trail.fillAmount = 1f;
            trail.raycastTarget = false;

            var hp = CreatePanel(bg.transform, "HpFill", Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f), Palette.MilAlert);
            hp.type = Image.Type.Filled;
            hp.fillMethod = Image.FillMethod.Horizontal;
            hp.fillAmount = 1f;
            hp.raycastTarget = false;

            var sheen = CreatePanel(bg.transform, "Sheen", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, -2.5f), new Vector2(-1f, -1f), new Color(1f, 1f, 1f, 0.16f));
            sheen.raycastTarget = false;

            go.SetActive(false);
            return new EnemyBarWidget
            {
                root = root,
                group = group,
                frameBorder = frame,
                bg = bg,
                trailFill = trail,
                hpFill = hp,
                highlightStrip = sheen,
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

            // Subtle open-periphery darkening (keeps peripheral vision visible outside scope ring like Warzone!)
            var periph = CreatePanel(rootRt, "ScopePeriphTint", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.03f, 0.24f));
            periph.raycastTarget = false;

            // Dynamic spring-damped physical scope housing (1160x1160 centered)
            var lensGo = new GameObject("ScopeLensMask");
            lensGo.transform.SetParent(rootRt, false);
            var lensImg = lensGo.AddComponent<Image>();
            lensImg.sprite = ScopeMaskSprite;
            lensImg.color = Color.white;
            lensImg.raycastTarget = false;
            _scopeHousingRt = lensImg.rectTransform;
            SetRect(_scopeHousingRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-580f, -580f), new Vector2(580f, 580f));

            // Razor-sharp Warzone Ballistic Duplex Reticle & Lower Trapezoidal Drop-Stadia Grid
            Color etched = new Color(0.03f, 0.04f, 0.04f, 0.94f);
            float lensRad = 376f;
            CreatePanel(lensImg.transform, "HairH", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-lensRad, -0.75f), new Vector2(lensRad, 0.75f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "HairV", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.75f, -lensRad), new Vector2(0.75f, lensRad), etched).raycastTarget = false;

            // Outer duplex posts (Left, Right, Bottom)
            CreatePanel(lensImg.transform, "PostL", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-lensRad, -2.5f), new Vector2(-132f, 2.5f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "PostR", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(132f, -2.5f), new Vector2(lensRad, 2.5f), etched).raycastTarget = false;
            CreatePanel(lensImg.transform, "PostB", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2.2f, -lensRad), new Vector2(2.2f, -118f), etched).raycastTarget = false;

            // Precision mil-dot ticks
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

            // Warzone Lower Trapezoidal Ballistic Drop-Stadia Grid (clipped cleanly inside circular lens!)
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

            // Illuminated red ballistic center dot (dead-center aim reference)
            CreatePanel(lensImg.transform, "CenterDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2.2f, -2.2f), new Vector2(2.2f, 2.2f), Palette.MilAlert).raycastTarget = false;

            // Subtle target lock / optic tag at top of lens
            _scopeLockText = CreateStyledText(lensImg.transform, "OpticTag", "AX-50  //  OPTIC", 12, TextAlignmentOptions.Center, Palette.WithAlpha(Palette.MilSand, 0.75f));
            SetRect(_scopeLockText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-160f, 308f), new Vector2(160f, 332f));

            // Clean Warzone Keycap Prompts along the lower glass (matching reference!)
            var keyZ = CreatePanel(lensImg.transform, "KeyZ", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-235f, -242f), new Vector2(-199f, -220f), Palette.MilSand);
            keyZ.raycastTarget = false;
            var keyZTxt = CreateStyledText(keyZ.transform, "T", "Z", 12, TextAlignmentOptions.Center, Palette.MilBgDark);
            SetRect(keyZTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _scopeZoomText = CreateStyledText(lensImg.transform, "ZoomText", "Change Zoom  (3.9x)", 13, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(_scopeZoomText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-190f, -244f), new Vector2(-20f, -218f));

            _scopeRangeText = CreateStyledText(lensImg.transform, "RangeText", "RNG  ---.- M", 12, TextAlignmentOptions.MidlineLeft, Palette.MilBrass);
            SetRect(_scopeRangeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-235f, -268f), new Vector2(-40f, -246f));

            var keyShift = CreatePanel(lensImg.transform, "KeyShift", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(48f, -242f), new Vector2(118f, -220f), Palette.MilSand);
            keyShift.raycastTarget = false;
            var keyShiftTxt = CreateStyledText(keyShift.transform, "T", "L SHIFT", 11, TextAlignmentOptions.Center, Palette.MilBgDark);
            SetRect(keyShiftTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _scopeBreathText = CreateStyledText(lensImg.transform, "BreathText", "Hold Steady Aim", 13, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(_scopeBreathText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(126f, -244f), new Vector2(285f, -218f));

            var breathBg = CreatePanel(lensImg.transform, "BreathBg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(48f, -262f), new Vector2(240f, -255f), Palette.WithAlpha(Palette.MilPanel, 0.85f));
            breathBg.raycastTarget = false;
            _scopeBreathFill = CreatePanel(breathBg.transform, "BreathFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.MilOliveBright);
            _scopeBreathFill.type = Image.Type.Filled;
            _scopeBreathFill.fillMethod = Image.FillMethod.Horizontal;
            _scopeBreathFill.fillAmount = 1f;
            _scopeBreathFill.raycastTarget = false;

            _sniperScopeRoot.SetActive(false);

            // Build Classic Full-Mask Scope Overlay (for M200 Intervention)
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

            Color matteBlack = new Color(0.016f, 0.022f, 0.018f, 1f);
            CreatePanel(rootRt, "CSideMaskL", new Vector2(0f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-538f, 0f), matteBlack).raycastTarget = false;
            CreatePanel(rootRt, "CSideMaskR", new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(538f, 0f), Vector2.zero, matteBlack).raycastTarget = false;

            var lensGo = new GameObject("ClassicLensMask");
            lensGo.transform.SetParent(rootRt, false);
            var lensImg = lensGo.AddComponent<Image>();
            lensImg.sprite = ClassicScopeMaskSprite;
            lensImg.color = Color.white;
            lensImg.raycastTarget = false;
            SetRect(lensImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-540f, -540f), new Vector2(540f, 540f));

            Color etched = new Color(0.04f, 0.05f, 0.04f, 0.92f);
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
            CreatePanel(lensImg.transform, "CCenterDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2.2f, -2.2f), new Vector2(2.2f, 2.2f), Palette.MilAlert).raycastTarget = false;

            _classicLockText = CreateStyledText(lensImg.transform, "COpticTag", "M200  //  BALLISTIC OPTIC", 13, TextAlignmentOptions.Center, Palette.WithAlpha(Palette.MilBrass, 0.85f));
            SetRect(_classicLockText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, 320f), new Vector2(180f, 346f));

            _classicRangeText = CreateStyledText(lensImg.transform, "CRangeText", "RNG  ---.- M", 16, TextAlignmentOptions.MidlineLeft, Palette.MilBrass);
            SetRect(_classicRangeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -260f), new Vector2(-120f, -234f));

            _classicZoomText = CreateStyledText(lensImg.transform, "CZoomText", "ZOOM  4.4X  [Z / SCROLL]", 12, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(_classicZoomText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -284f), new Vector2(-110f, -260f));

            _classicBreathText = CreateStyledText(lensImg.transform, "CBreathText", "HOLD BREATH  [SHIFT]", 12, TextAlignmentOptions.MidlineRight, Palette.MilOliveBright);
            SetRect(_classicBreathText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(120f, -260f), new Vector2(340f, -236f));

            var cBreathBg = CreatePanel(lensImg.transform, "CBreathBg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190f, -276f), new Vector2(340f, -268f), Palette.WithAlpha(Palette.MilPanel, 0.90f));
            cBreathBg.raycastTarget = false;
            _classicBreathFill = CreatePanel(cBreathBg.transform, "CBreathFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.MilOliveBright);
            _classicBreathFill.type = Image.Type.Filled;
            _classicBreathFill.fillMethod = Image.FillMethod.Horizontal;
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
            string defaultTag = useClassic ? "M200  //  BALLISTIC OPTIC" : "AX-50  //  OPTIC";

            if (_hudCam == null || !_hudCam.isActiveAndEnabled) _hudCam = Camera.main;
            if (_hudCam != null)
            {
                Ray ray = _hudCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (Physics.Raycast(ray, out var hit, 260f, ~0, QueryTriggerInteraction.Ignore))
                {
                    rngTxt.text = $"RNG  {hit.distance:000.0} M";
                    var enemy = hit.collider.GetComponentInParent<EnemyTarget>();
                    bool locked = enemy != null && enemy.IsAlive;
                    lockTxt.text = locked ? $"TARGET LOCKED  //  {enemy.role.ToString().ToUpperInvariant()}" : defaultTag;
                    lockTxt.color = locked ? Palette.MilAlert : Palette.WithAlpha(useClassic ? Palette.MilBrass : Palette.MilSand, 0.80f);
                }
                else
                {
                    rngTxt.text = "RNG  ---.- M";
                    lockTxt.text = defaultTag;
                    lockTxt.color = Palette.WithAlpha(useClassic ? Palette.MilBrass : Palette.MilSand, 0.80f);
                }
            }

            zoomTxt.text = useClassic
                ? $"ZOOM  {w.CurrentZoomFactor:0.0}X  [Z / SCROLL]"
                : $"Change Zoom  ({w.CurrentZoomFactor:0.0}x)";
            breathFill.fillAmount = w.BreathRemaining01;
            if (w.IsHoldingBreath)
            {
                breathTxt.text = useClassic ? "BREATH STEADY" : "Steady Aim Active";
                breathTxt.color = Palette.MilBrass;
                breathFill.color = Palette.MilBrass;
            }
            else if (w.BreathRemaining01 < 0.25f)
            {
                breathTxt.text = useClassic ? "RECOVERING BREATH" : "Recovering Breath";
                breathTxt.color = Palette.MilAlert;
                breathFill.color = Palette.MilAlert;
            }
            else
            {
                breathTxt.text = useClassic ? "HOLD BREATH  [SHIFT]" : "Hold Steady Aim";
                breathTxt.color = useClassic ? Palette.MilOliveBright : Palette.MilSand;
                breathFill.color = Palette.MilOliveBright;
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
                w.root.sizeDelta = new Vector2(isHeavy ? 114f : 96f, 26f);
                w.root.anchoredPosition = localPt;
                float scale = Mathf.Lerp(1.04f, 0.72f, Mathf.Clamp01((dist - 6f) / 34f));
                w.root.localScale = Vector3.one * scale;

                float hpRatio = enemy.maxHealth > 0f ? Mathf.Clamp01(enemy.CurrentHealth / enemy.maxHealth) : 0f;
                if (w.displayedTrailFill < hpRatio)
                    w.displayedTrailFill = hpRatio;
                else
                    w.displayedTrailFill = Mathf.MoveTowards(w.displayedTrailFill, hpRatio, Time.unscaledDeltaTime * 0.85f);

                w.hpFill.fillAmount = hpRatio;
                w.trailFill.fillAmount = w.displayedTrailFill;

                bool hitFlash = (Time.time - enemy.LastDamagedTime) < 0.10f;
                w.hpFill.color = hitFlash ? Palette.MilSand : Palette.MilAlert;
                w.frameBorder.color = isHeavy ? Palette.MilBrass : Palette.MilBorder;
                w.roleText.text = enemy.role.ToString().ToUpperInvariant();
                w.roleText.color = isHeavy ? Palette.MilBrass : Palette.MilSand;
                w.alertPip.color = enemy.CurrentAlertLevel == AlertLevel.Combat
                    ? Palette.MilAlert
                    : (enemy.CurrentAlertLevel == AlertLevel.Suspicious ? Palette.MilBrass : Palette.MilMuted);

                float baseAlpha = (hpRatio < 0.99f || enemy.CurrentAlertLevel == AlertLevel.Combat) ? 1.0f : 0.85f;
                float distFade = dist > 34f ? Mathf.Clamp01(1f - (dist - 34f) / Mathf.Max(1f, maxDist - 34f)) : 1f;
                w.group.alpha = baseAlpha * distFade;
                visibleCount++;
            }

            VisibleEnemyBarCount = visibleCount;

            // Hide bars not visible this frame and release dead/destroyed enemies back to pool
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
        // UI BUILDER HELPERS
        // ============================================================
        static Image CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = SolidSprite;
            img.color = color;
            SetRect(img.rectTransform, anchorMin, anchorMax, offsetMin, offsetMax);
            return img;
        }

        static TextMeshProUGUI CreateStyledText(Transform parent, string name, string text, float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 3.5f;
            tmp.alignment = align;
            tmp.color = color;
            tmp.outlineWidth = 0.14f;
            tmp.outlineColor = Palette.MilBgDark;
            tmp.raycastTarget = false;
            return tmp;
        }

        static Button CreateMilitaryButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bgColor, Color textColor, Color accentColor, UnityEngine.Events.UnityAction onClick)
        {
            var img = CreatePanel(parent, name, aMin, aMax, oMin, oMax, bgColor);
            CreatePanel(img.transform, "AccentL", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), accentColor).raycastTarget = false;

            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.14f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var txt = CreateStyledText(img.transform, "Label", label, 18, TextAlignmentOptions.MidlineLeft, textColor);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(22f, 0f), new Vector2(-14f, 0f));
            return btn;
        }

        static void CreateStatBar(Transform parent, string label, float value, Vector2 aMin, Vector2 aMax)
        {
            var row = new GameObject($"Stat_{label}");
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), aMin, aMax, Vector2.zero, Vector2.zero);

            var lbl = CreateStyledText(row.transform, "Lbl", label, 11, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
            SetRect(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0.22f, 1f), Vector2.zero, Vector2.zero);

            var bg = CreatePanel(row.transform, "Bg", new Vector2(0.24f, 0.28f), new Vector2(0.96f, 0.72f), Vector2.zero, Vector2.zero, Palette.MilBgDark);
            var fill = CreatePanel(bg.transform, "Fill", Vector2.zero, new Vector2(Mathf.Clamp01(value), 1f), Vector2.zero, Vector2.zero, Palette.MilOliveBright);
            fill.raycastTarget = false;
        }

        static void CreateVolumeSlider(Transform parent, string label, Vector2 anchorPos, float initialVal, float minVal, float maxVal, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = new GameObject(label);
            row.transform.SetParent(parent, false);
            var rt = row.AddComponent<RectTransform>();
            SetRect(rt, anchorPos, anchorPos, new Vector2(-210f, -20f), new Vector2(210f, 20f));

            var txt = CreateStyledText(row.transform, "Label", label, 14, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
            SetRect(txt.rectTransform, new Vector2(0f, 0f), new Vector2(0.50f, 1f), Vector2.zero, Vector2.zero);

            var sliderGo = new GameObject("Slider");
            sliderGo.transform.SetParent(row.transform, false);
            SetRect(sliderGo.AddComponent<RectTransform>(), new Vector2(0.52f, 0.25f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero);

            CreatePanel(sliderGo.transform, "Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.MilBgDark);
            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            SetRect(fillArea.AddComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fill = CreatePanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.MilOlive);

            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(sliderGo.transform, false);
            SetRect(handleArea.AddComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handle = CreatePanel(handleArea.transform, "Handle", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-6f, -4f), new Vector2(6f, 4f), Palette.MilBrass);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.value = initialVal;
            slider.onValueChanged.AddListener(onChanged);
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
