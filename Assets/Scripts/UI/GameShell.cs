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

        Canvas _canvas;
        GameObject _hudRoot;
        GameObject _titleRoot;
        GameObject _pauseRoot;
        GameObject _endRoot;

        // Main Menu drawers & mission selector
        GameObject _armoryDrawer;
        GameObject _settingsDrawer;
        TextMeshProUGUI _sectorTitleText;
        TextMeshProUGUI _sectorIntelText;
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
                float spread = (w.IsAiming ? 5f : (w.IsMeleeActive ? 7f : 12f)) + w.SpreadKick * 18f;
                float alpha = w.IsAiming ? 0.35f : 0.90f;
                _crosshairTicks[0].anchoredPosition = new Vector2(0f, spread);
                _crosshairTicks[1].anchoredPosition = new Vector2(0f, -spread);
                _crosshairTicks[2].anchoredPosition = new Vector2(-spread, 0f);
                _crosshairTicks[3].anchoredPosition = new Vector2(spread, 0f);
                Color tickCol = Palette.WithAlpha(Palette.MilSand, alpha);
                for (int i = 0; i < 4; i++)
                    _crosshairTicks[i].GetComponent<Image>().color = tickCol;
            }

            if (_reloadBarObj != null && _reloadBarObj.activeSelf && loop.Weapon != null)
                _reloadFill.fillAmount = loop.Weapon.ReloadProgress;

            if (_reloadWarnText != null && _reloadWarnText.gameObject.activeSelf)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                _reloadWarnText.color = Palette.WithAlpha(Palette.MilBrass, pulse);
            }

            UpdateCompassAndStuntHud();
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

            _damageVignette = CreatePanel(canvasGo.transform, "DamageVignette", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilAlert, 0f));
            _damageVignette.raycastTarget = false;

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

            // Top-left: Mission Objective & Score block
            var topLeft = CreatePanel(_hudRoot.transform, "ObjectiveCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -124f), new Vector2(396f, -32f), Palette.WithAlpha(Palette.MilBgDark, 0.82f));
            topLeft.raycastTarget = false;
            CreatePanel(topLeft.transform, "OliveBar", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), Palette.MilOlive).raycastTarget = false;
            CreatePanel(topLeft.transform, "TopHairline", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1.5f), Vector2.zero, Palette.MilBorder).raycastTarget = false;

            string lvlName = SceneManager.GetActiveScene().name.ToUpperInvariant();
            string opLabel = lvlName == "LEVEL2" ? "OP 02  //  DESERT BASE COMPOUND" : "OP 01  //  KILLHOUSE CARGO YARD";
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

            var callsign = CreateStyledText(botLeft.transform, "Callsign", "NIKTO  //  VITALS", 13, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
            SetRect(callsign.rectTransform, new Vector2(0f, 0.62f), new Vector2(0.65f, 1f), new Vector2(18f, 0f), new Vector2(0f, -4f));

            _healthText = CreateStyledText(botLeft.transform, "HealthText", "100", 30, TextAlignmentOptions.MidlineRight, Palette.MilSand);
            SetRect(_healthText.rectTransform, new Vector2(0.55f, 0.42f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-18f, -2f));

            var barBg = CreatePanel(botLeft.transform, "HealthBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 18f), new Vector2(-18f, 32f), Palette.MilPanel);
            barBg.raycastTarget = false;
            _healthFill = CreatePanel(barBg.transform, "HealthFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.MilOliveBright);
            _healthFill.type = Image.Type.Filled;
            _healthFill.fillMethod = Image.FillMethod.Horizontal;
            _healthFill.fillAmount = 1f;
            _healthFill.raycastTarget = false;

            // Bottom-right: 5-Slot Compact Loadout Strip + CoD Ammo Cluster
            _slotBgs = new Image[5];
            _slotUnderlines = new Image[5];
            _slotIcons = new Image[5];
            _slotLabels = new TextMeshProUGUI[5];
            float slotW = 70f;
            float slotGap = 6f;
            for (int i = 0; i < 5; i++)
            {
                float rightEdge = -36f - (4 - i) * (slotW + slotGap);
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
            _stuntPillText = CreateStyledText(stuntBg.transform, "StuntText", "WALLRUN  //  14.0 M/S", 15, TextAlignmentOptions.Center, Palette.MilBrass);
            SetRect(_stuntPillText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _stuntPill.SetActive(false);
        }

        // ============================================================
        // 2. CALL OF DUTY MODERN WARFARE MAIN MENU (OPERATOR LOBBY)
        // ============================================================
        void BuildTitleScreen(Transform parent)
        {
            _titleRoot = new GameObject("TitleScreen");
            _titleRoot.transform.SetParent(parent, false);
            var rt = _titleRoot.AddComponent<RectTransform>();
            SetRect(rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Left translucent military backdrop rail (keeps NiktoHero visible on right 58%!)
            var leftScrim = CreatePanel(_titleRoot.transform, "LeftRailScrim", new Vector2(0f, 0f), new Vector2(0.42f, 1f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.78f));
            leftScrim.raycastTarget = false;
            CreatePanel(leftScrim.transform, "RightDivider", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-2f, 0f), Vector2.zero, Palette.WithAlpha(Palette.MilOlive, 0.55f)).raycastTarget = false;

            // Top Military Header Bar
            var topBar = CreatePanel(_titleRoot.transform, "TopHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -86f), Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.88f));
            topBar.raycastTarget = false;
            CreatePanel(topBar.transform, "HeaderLine", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f), Palette.MilOlive).raycastTarget = false;

            var brand = CreateStyledText(topBar.transform, "BrandTitle", "REVOKER", 40, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(brand.rectTransform, new Vector2(0f, 0f), new Vector2(0.4f, 1f), new Vector2(56f, 0f), Vector2.zero);

            var subTag = CreateStyledText(topBar.transform, "SubTag", "//  TASK FORCE 141  •  TACTICAL OPS", 15, TextAlignmentOptions.MidlineLeft, Palette.MilBrass);
            SetRect(subTag.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(310f, 0f), Vector2.zero);

            // Operator Callsign Tag (top-right)
            var callsignCard = CreatePanel(topBar.transform, "OperatorTag", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-340f, -24f), new Vector2(-42f, 24f), Palette.MilPanel);
            CreatePanel(callsignCard.transform, "RankStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), Palette.MilBrass).raycastTarget = false;
            var opTxt = CreateStyledText(callsignCard.transform, "OpName", "[TIER-1]  NIKTO  •  SPEC-OPS", 14, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(opTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-10f, 0f));

            // Left Operations Rail Content
            var rail = new GameObject("OpsRail");
            rail.transform.SetParent(_titleRoot.transform, false);
            var railRt = rail.AddComponent<RectTransform>();
            SetRect(railRt, new Vector2(0f, 0f), new Vector2(0.40f, 1f), new Vector2(56f, 96f), new Vector2(-36f, -120f));

            // Mission / Sector Selector Card
            var sectorCard = CreatePanel(rail.transform, "SectorCard", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -152f), new Vector2(0f, -16f), Palette.WithAlpha(Palette.MilPanel, 0.94f));
            CreatePanel(sectorCard.transform, "TopOlive", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero, Palette.MilBrass).raycastTarget = false;

            var secLbl = CreateStyledText(sectorCard.transform, "SecLbl", "ACTIVE OPERATION  [CLICK TO SWITCH]", 12, TextAlignmentOptions.MidlineLeft, Palette.MilMuted);
            SetRect(secLbl.rectTransform, new Vector2(0f, 0.72f), new Vector2(1f, 1f), new Vector2(18f, 0f), new Vector2(-12f, -4f));

            _sectorTitleText = CreateStyledText(sectorCard.transform, "SecTitle", "OP 01 // KILLHOUSE CARGO YARD", 22, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(_sectorTitleText.rectTransform, new Vector2(0f, 0.36f), new Vector2(1f, 0.74f), new Vector2(18f, 0f), new Vector2(-12f, 0f));

            _sectorIntelText = CreateStyledText(sectorCard.transform, "SecIntel", "12 HOSTILES  •  CQB 3-LANE MILITARY YARD", 13, TextAlignmentOptions.MidlineLeft, Palette.MilOliveBright);
            SetRect(_sectorIntelText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.38f), new Vector2(18f, 6f), new Vector2(-12f, 0f));

            var secBtn = sectorCard.gameObject.AddComponent<Button>();
            secBtn.onClick.AddListener(ToggleSelectedSector);

            // Primary Military Action Buttons
            CreateMilitaryButton(rail.transform, "DeployBtn", "DEPLOY TO SECTOR", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -242f), new Vector2(0f, -176f), Palette.MilOlive, Palette.MilSand, Palette.MilBrass, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                SceneManager.LoadScene(_selectedScene);
            });

            CreateMilitaryButton(rail.transform, "ArmoryBtn", "ARMORY  //  LOADOUT", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -322f), new Vector2(0f, -260f), Palette.MilPanel, Palette.MilSand, Palette.MilOlive, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                bool next = !_armoryDrawer.activeSelf;
                _armoryDrawer.SetActive(next);
                if (next) _settingsDrawer.SetActive(false);
            });

            CreateMilitaryButton(rail.transform, "SettingsBtn", "SETTINGS  &  INTEL", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -400f), new Vector2(0f, -338f), Palette.MilPanel, Palette.MilSand, Palette.MilOlive, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                bool next = !_settingsDrawer.activeSelf;
                _settingsDrawer.SetActive(next);
                if (next) _armoryDrawer.SetActive(false);
            });

            CreateMilitaryButton(rail.transform, "QuitBtn", "EXIT TO DESKTOP", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -478f), new Vector2(0f, -418f), Palette.WithAlpha(Palette.MilBgDark, 0.92f), Palette.MilMuted, Palette.MilAlert, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                Application.Quit();
            });

            // Inline Armory Drawer (opens cleanly beside left rail)
            BuildArmoryDrawer(_titleRoot.transform);
            BuildSettingsDrawer(_titleRoot.transform);

            // Bottom Keycap Footer Bar
            var footer = CreatePanel(_titleRoot.transform, "FooterBar", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 52f), Palette.WithAlpha(Palette.MilBgDark, 0.88f));
            footer.raycastTarget = false;
            CreatePanel(footer.transform, "FooterLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1.5f), Vector2.zero, Palette.MilBorder).raycastTarget = false;
            var controls = CreateStyledText(footer.transform, "ControlsHint", "[WASD] MOVE   •   [SHIFT] SPRINT   •   [C/CTRL] SLIDE / CROUCH   •   [SPACE] JUMP / VAULT   •   [F] MELEE   •   [1-5] LOADOUT   •   [V] 1P/3P", 14, TextAlignmentOptions.Center, Palette.MilMuted);
            SetRect(controls.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        void ToggleSelectedSector()
        {
            GameAudio.Instance?.PlayUiClick();
            if (_selectedScene == "Level1")
            {
                _selectedScene = "Level2";
                _sectorTitleText.text = "OP 02 // DESERT BASE COMPOUND";
                _sectorIntelText.text = "16 HOSTILES  •  FORTIFIED OUTPOST";
            }
            else
            {
                _selectedScene = "Level1";
                _sectorTitleText.text = "OP 01 // KILLHOUSE CARGO YARD";
                _sectorIntelText.text = "12 HOSTILES  •  CQB 3-LANE MILITARY YARD";
            }
        }

        void BuildArmoryDrawer(Transform parent)
        {
            var panel = CreatePanel(parent, "ArmoryDrawer", new Vector2(0.43f, 0.16f), new Vector2(0.84f, 0.84f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.94f));
            CreatePanel(panel.transform, "TopBrass", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero, Palette.MilBrass).raycastTarget = false;

            var hdr = CreateStyledText(panel.transform, "Hdr", "TACTICAL ARMORY  //  5-SLOT LOADOUT", 24, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(hdr.rectTransform, new Vector2(0f, 0.88f), new Vector2(1f, 1f), new Vector2(28f, 0f), new Vector2(-20f, -6f));

            (string slot, string name, string role, float dmg, float rof, float mob)[] specs =
            {
                ("01", "PX-9 PISTOL", "SEMI-AUTO SIDEARM", 0.55f, 0.62f, 0.92f),
                ("02", "VX-45 SMG", "CLOSE-QUARTERS AUTO", 0.36f, 0.95f, 0.88f),
                ("03", "MK-4 CARBINE", "TACTICAL ASSAULT RIFLE", 0.62f, 0.78f, 0.76f),
                ("04", "M8 BREACHER", "PUMP-ACTION SHOTGUN", 0.96f, 0.30f, 0.72f),
                ("05", "K-BAR TACTICAL", "SILENT MELEE  •  +15% SPEED", 0.85f, 0.68f, 1.00f)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                float yTop = 0.84f - i * 0.155f;
                float yBot = yTop - 0.135f;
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
            var panel = CreatePanel(parent, "SettingsDrawer", new Vector2(0.43f, 0.24f), new Vector2(0.84f, 0.80f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.MilBgDark, 0.94f));
            CreatePanel(panel.transform, "TopOlive", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero, Palette.MilOlive).raycastTarget = false;

            var hdr = CreateStyledText(panel.transform, "Hdr", "SETTINGS  //  AUDIO & CONTROLS", 24, TextAlignmentOptions.MidlineLeft, Palette.MilSand);
            SetRect(hdr.rectTransform, new Vector2(0f, 0.84f), new Vector2(1f, 1f), new Vector2(28f, 0f), new Vector2(-20f, -6f));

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
            for (int i = 0; i < _slotBgs.Length; i++)
            {
                var def = weapon.GetSlotDefinition(i);
                bool valid = def != null;
                _slotBgs[i].gameObject.SetActive(valid);
                if (!valid) continue;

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
            _flashRoutine = StartCoroutine(Ease.Tween(0.28f, k =>
            {
                _damageVignette.color = Palette.WithAlpha(Palette.MilAlert, 0.36f * (1f - k));
            }, Ease.OutCubic, true));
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
