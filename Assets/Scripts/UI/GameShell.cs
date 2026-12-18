using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Revoker
{
    /// <summary>
    /// Palette-styled FPS HUD and Title/Pause/End shell built cleanly with uGUI + TMP.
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

        TextMeshProUGUI _targetsText;
        TextMeshProUGUI _scoreText;
        TextMeshProUGUI _healthText;
        Image _healthFill;
        TextMeshProUGUI _weaponNameText;
        TextMeshProUGUI _ammoText;
        Image _reloadFill;
        GameObject _reloadBarObj;
        Image[] _slotBgs;
        Image[] _slotIcons;
        TextMeshProUGUI[] _slotLabels;
        TextMeshProUGUI _toastText;
        TextMeshProUGUI _titlePromptText;
        TextMeshProUGUI _endTitleText;
        TextMeshProUGUI _endStatsText;
        Button _nextButton;
        Image _flashOverlay;
        Image _damageVignette;

        RectTransform[] _crosshairTicks;
        Image _hitmarker;

        // Tactical Threat Compass & Stunt Telemetry
        RectTransform _compassBar;
        TextMeshProUGUI _compassBearingText;
        readonly System.Collections.Generic.List<Image> _compassPips = new System.Collections.Generic.List<Image>();
        GameObject _stuntPill;
        TextMeshProUGUI _stuntPillText;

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
            if (GameLoop.Instance != null && GameLoop.Instance.isTitleScene && _titlePromptText != null)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.8f);
                _titlePromptText.color = Palette.WithAlpha(Palette.TextLight, pulse);
            }

            if (_crosshairTicks != null && GameLoop.Instance?.Weapon != null)
            {
                var w = GameLoop.Instance.Weapon;
                float spread = (w.IsAiming ? 4f : 11f) + w.SpreadKick * 18f;
                float alpha = w.IsAiming ? 0.5f : 1f;
                _crosshairTicks[0].anchoredPosition = new Vector2(0f, spread);
                _crosshairTicks[1].anchoredPosition = new Vector2(0f, -spread);
                _crosshairTicks[2].anchoredPosition = new Vector2(-spread, 0f);
                _crosshairTicks[3].anchoredPosition = new Vector2(spread, 0f);
                for (int i = 0; i < 4; i++)
                    _crosshairTicks[i].GetComponent<Image>().color = Palette.WithAlpha(Palette.WeaponAccent, alpha);
            }

            if (_reloadBarObj != null && _reloadBarObj.activeSelf && GameLoop.Instance?.Weapon != null)
            {
                _reloadFill.fillAmount = GameLoop.Instance.Weapon.ReloadProgress;
            }

            UpdateCompassAndStuntHud();
        }

        void UpdateCompassAndStuntHud()
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.isTitleScene || loop.State != RunState.Running || loop.Player == null) return;
            var player = loop.Player;

            if (_compassBearingText != null)
            {
                float yaw = Mathf.Repeat(player.Yaw, 360f);
                string card = yaw < 22.5f || yaw >= 337.5f ? "N"
                    : yaw < 67.5f ? "NE" : yaw < 112.5f ? "E" : yaw < 157.5f ? "SE"
                    : yaw < 202.5f ? "S" : yaw < 247.5f ? "SW" : yaw < 292.5f ? "W" : "NW";
                _compassBearingText.text = $"{card}  {Mathf.RoundToInt(yaw):000}";
            }

            if (_compassBar != null)
            {
                var enemies = FindObjectsByType<EnemyTarget>();
                int pipIdx = 0;
                float halfW = _compassBar.rect.width * 0.5f - 10f;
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
                        var pip = CreatePanel(_compassBar, $"Pip_{_compassPips.Count}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-5f, -5f), new Vector2(5f, 5f), Palette.EnemyCore);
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
                    float scale = Mathf.Lerp(1.25f, 0.7f, Mathf.Clamp01(dist / 75f));
                    img.rectTransform.localScale = Vector3.one * scale;
                    img.color = e.role == EnemyRole.Marksman ? Palette.PickupAmmo : Palette.EnemyCore;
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
                        : $"{stunt}   |   {spd:0.0} M/S";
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

            _damageVignette = CreatePanel(canvasGo.transform, "DamageVignette", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.DamageFlash, 0f));
            _damageVignette.raycastTarget = false;

            _flashOverlay = CreatePanel(canvasGo.transform, "FlashOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.WeaponAccent, 0f));
            _flashOverlay.raycastTarget = false;

            BuildHud(canvasGo.transform);
            BuildTitleScreen(canvasGo.transform);
            BuildPauseScreen(canvasGo.transform);
            BuildEndScreen(canvasGo.transform);
        }

        void BuildHud(Transform parent)
        {
            _hudRoot = new GameObject("HUD");
            _hudRoot.transform.SetParent(parent, false);
            var rt = _hudRoot.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // Top-left: Targets & Score card
            var topLeft = CreatePanel(_hudRoot.transform, "TargetsCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -124f), new Vector2(440f, -28f), Palette.WithAlpha(Palette.Shadow, 0.80f));
            CreatePanel(topLeft.transform, "AccentStrip", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 0f), Palette.WeaponAccent);

            string lvlName = SceneManager.GetActiveScene().name.ToUpperInvariant();
            _targetsText = CreateStyledText(topLeft.transform, "TargetsText", $"{lvlName}  |  TARGETS 0 / 0", 22, TextAlignmentOptions.MidlineLeft, Palette.TextLight);
            SetRect(_targetsText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-12f, -4f));

            _scoreText = CreateStyledText(topLeft.transform, "ScoreText", "SCORE  0", 20, TextAlignmentOptions.MidlineLeft, Palette.PickupAmmo);
            SetRect(_scoreText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(20f, 6f), new Vector2(-12f, 0f));

            // Bottom-left: Health card
            var botLeft = CreatePanel(_hudRoot.transform, "HealthCard", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 28f), new Vector2(340f, 118f), Palette.WithAlpha(Palette.Shadow, 0.80f));
            _healthText = CreateStyledText(botLeft.transform, "HealthText", "HP  100", 28, TextAlignmentOptions.MidlineLeft, Palette.TextLight);
            SetRect(_healthText.rectTransform, new Vector2(0f, 0.48f), new Vector2(1f, 1f), new Vector2(18f, 0f), new Vector2(-14f, -4f));

            var barBg = CreatePanel(botLeft.transform, "HealthBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 16f), new Vector2(-18f, 34f), Palette.FloorTrim);
            _healthFill = CreatePanel(barBg.transform, "HealthFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.PickupHealth);
            _healthFill.type = Image.Type.Filled;
            _healthFill.fillMethod = Image.FillMethod.Horizontal;
            _healthFill.fillAmount = 1f;

            // Bottom-right: 4-slot Weapon Strip + Ammo card
            _slotBgs = new Image[4];
            _slotIcons = new Image[4];
            _slotLabels = new TextMeshProUGUI[4];
            float slotW = 86f;
            float slotGap = 8f;
            for (int i = 0; i < 4; i++)
            {
                float rightEdge = -32f - (3 - i) * (slotW + slotGap);
                var slotBg = CreatePanel(_hudRoot.transform, $"WeaponSlot_{i + 1}", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(rightEdge - slotW, 138f), new Vector2(rightEdge, 190f), Palette.WithAlpha(Palette.Shadow, 0.72f));
                slotBg.raycastTarget = false;
                _slotBgs[i] = slotBg;

                var num = CreateStyledText(slotBg.transform, "Num", $"{i + 1}", 13, TextAlignmentOptions.TopLeft, Palette.TextMuted);
                SetRect(num.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 4f), new Vector2(-4f, -4f));

                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(slotBg.transform, false);
                var icon = iconGo.AddComponent<Image>();
                icon.sprite = SolidSprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.color = Palette.TextMuted;
                SetRect(icon.rectTransform, new Vector2(0.18f, 0.14f), new Vector2(0.92f, 0.86f), Vector2.zero, Vector2.zero);
                _slotIcons[i] = icon;

                var lbl = CreateStyledText(slotBg.transform, "Name", "", 11, TextAlignmentOptions.BottomRight, Palette.TextMuted);
                SetRect(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 3f), new Vector2(-6f, -4f));
                _slotLabels[i] = lbl;
            }

            var botRight = CreatePanel(_hudRoot.transform, "AmmoCard", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-396f, 28f), new Vector2(-32f, 128f), Palette.WithAlpha(Palette.Shadow, 0.82f));
            CreatePanel(botRight.transform, "AccentStripR", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-6f, 0f), Vector2.zero, Palette.WeaponAccent);

            _weaponNameText = CreateStyledText(botRight.transform, "WeaponNameText", "MK-4 CARBINE  [AUTO]", 15, TextAlignmentOptions.MidlineRight, Palette.WeaponAccent);
            SetRect(_weaponNameText.rectTransform, new Vector2(0f, 0.56f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-22f, -6f));

            _ammoText = CreateStyledText(botRight.transform, "AmmoText", "24 / 120", 34, TextAlignmentOptions.MidlineRight, Palette.TextLight);
            SetRect(_ammoText.rectTransform, new Vector2(0f, 0.12f), new Vector2(1f, 0.62f), new Vector2(16f, 0f), new Vector2(-22f, 0f));

            _reloadBarObj = CreatePanel(botRight.transform, "ReloadBg", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 8f), new Vector2(-22f, 16f), Palette.FloorTrim).gameObject;
            _reloadFill = CreatePanel(_reloadBarObj.transform, "ReloadFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.PickupAmmo);
            _reloadFill.type = Image.Type.Filled;
            _reloadFill.fillMethod = Image.FillMethod.Horizontal;
            _reloadBarObj.SetActive(false);

            // Center crosshair + hitmarker
            _crosshairTicks = new RectTransform[4];
            Vector2[] sizes = { new Vector2(3f, 10f), new Vector2(3f, 10f), new Vector2(10f, 3f), new Vector2(10f, 3f) };
            for (int i = 0; i < 4; i++)
            {
                var tick = CreatePanel(_hudRoot.transform, $"Crosshair_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), -sizes[i] * 0.5f, sizes[i] * 0.5f, Palette.WeaponAccent);
                tick.raycastTarget = false;
                _crosshairTicks[i] = tick.rectTransform;
            }
            var centerDot = CreatePanel(_hudRoot.transform, "CrosshairDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2f, -2f), new Vector2(2f, 2f), Palette.TextLight);
            centerDot.raycastTarget = false;

            _hitmarker = CreatePanel(_hudRoot.transform, "Hitmarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(14f, 14f), Palette.WithAlpha(Palette.HitConfirm, 0f));
            _hitmarker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _hitmarker.raycastTarget = false;

            // Toast banner
            _toastText = CreateStyledText(_hudRoot.transform, "ToastText", "", 26, TextAlignmentOptions.Center, Palette.HitConfirm);
            SetRect(_toastText.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(-260f, -24f), new Vector2(260f, 24f));
            _toastText.alpha = 0f;

            // Top-center Tactical Threat Compass
            var compassPanel = CreatePanel(_hudRoot.transform, "ThreatCompass", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-230f, -64f), new Vector2(230f, -24f), Palette.WithAlpha(Palette.Shadow, 0.78f));
            compassPanel.raycastTarget = false;
            CreatePanel(compassPanel.transform, "CompassLine", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f), Palette.WeaponAccent).raycastTarget = false;
            _compassBar = compassPanel.rectTransform;
            _compassBearingText = CreateStyledText(compassPanel.transform, "Bearing", "N  000", 13, TextAlignmentOptions.Top, Palette.TextMuted);
            SetRect(_compassBearingText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, -22f), new Vector2(0f, -2f));

            // Bottom-center Stunt Telemetry & Speedometer Pill
            var stuntBg = CreatePanel(_hudRoot.transform, "StuntPill", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-160f, 44f), new Vector2(160f, 82f), Palette.WithAlpha(Palette.Shadow, 0.80f));
            stuntBg.raycastTarget = false;
            CreatePanel(stuntBg.transform, "StuntAccent", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f), Palette.WeaponAccent).raycastTarget = false;
            _stuntPill = stuntBg.gameObject;
            _stuntPillText = CreateStyledText(stuntBg.transform, "StuntText", "WALLRUN  |  14.0 M/S", 17, TextAlignmentOptions.Center, Palette.WeaponAccent);
            SetRect(_stuntPillText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _stuntPill.SetActive(false);
        }

        void BuildTitleScreen(Transform parent)
        {
            _titleRoot = new GameObject("TitleScreen");
            _titleRoot.transform.SetParent(parent, false);
            var rt = _titleRoot.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var scrim = CreatePanel(_titleRoot.transform, "TitleScrim", new Vector2(0.18f, 0.22f), new Vector2(0.82f, 0.78f), Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.Shadow, 0.72f));
            CreatePanel(scrim.transform, "TopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), Vector2.zero, Palette.WeaponAccent);

            var title = CreateStyledText(scrim.transform, "GameTitle", "REVOKER", 88, TextAlignmentOptions.Center, Palette.WeaponAccent);
            SetRect(title.rectTransform, new Vector2(0f, 0.56f), new Vector2(1f, 0.90f), Vector2.zero, Vector2.zero);

            var sub = CreateStyledText(scrim.transform, "Subtitle", "TACTICAL ARENA PROTOTYPE", 24, TextAlignmentOptions.Center, Palette.TextMuted);
            SetRect(sub.rectTransform, new Vector2(0f, 0.44f), new Vector2(1f, 0.58f), Vector2.zero, Vector2.zero);

            CreatePaletteButton(scrim.transform, "PlayButton", "DEPLOY", new Vector2(0.5f, 0.28f), new Vector2(260f, 64f), Palette.WeaponAccent, Palette.Shadow, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                SceneManager.LoadScene("Level1");
            });

            CreatePaletteButton(scrim.transform, "QuitButton", "QUIT", new Vector2(0.5f, 0.13f), new Vector2(260f, 52f), Palette.Cover, Palette.TextLight, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                Application.Quit();
            });

            _titlePromptText = CreateStyledText(_titleRoot.transform, "Prompt", "WASD MOVE  |  SHIFT SPRINT  |  C/CTRL SLIDE  |  SPACE DOUBLE JUMP & WALLRUN  |  1-4 WEAPONS  |  V VIEW", 16, TextAlignmentOptions.Center, Palette.TextLight);
            SetRect(_titlePromptText.rectTransform, new Vector2(0.1f, 0.08f), new Vector2(0.9f, 0.16f), Vector2.zero, Vector2.zero);
        }

        void BuildPauseScreen(Transform parent)
        {
            _pauseRoot = CreatePanel(parent, "PauseScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.Shadow, 0.80f)).gameObject;
            var card = CreatePanel(_pauseRoot.transform, "PauseCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240f, -230f), new Vector2(240f, 230f), Palette.Floor);
            CreatePanel(card.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), Vector2.zero, Palette.WeaponAccent);

            var header = CreateStyledText(card.transform, "PauseHeader", "PAUSED", 42, TextAlignmentOptions.Center, Palette.TextLight);
            SetRect(header.rectTransform, new Vector2(0f, 0.78f), new Vector2(1f, 0.96f), Vector2.zero, Vector2.zero);

            CreateVolumeSlider(card.transform, "SFX VOLUME", new Vector2(0.5f, 0.65f), GameAudio.SFXVol, v => GameAudio.SFXVol = v);
            CreateVolumeSlider(card.transform, "AMBIENT VOLUME", new Vector2(0.5f, 0.51f), GameAudio.MusicVol, v => GameAudio.MusicVol = v);

            CreatePaletteButton(card.transform, "ResumeBtn", "RESUME", new Vector2(0.5f, 0.34f), new Vector2(260f, 52f), Palette.WeaponAccent, Palette.Shadow, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.Resume();
            });
            CreatePaletteButton(card.transform, "RestartBtn", "RESTART", new Vector2(0.5f, 0.21f), new Vector2(260f, 48f), Palette.Cover, Palette.TextLight, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.RestartLevel();
            });
            CreatePaletteButton(card.transform, "MenuBtn", "MAIN MENU", new Vector2(0.5f, 0.08f), new Vector2(260f, 48f), Palette.FloorTrim, Palette.TextLight, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.ReturnToMenu();
            });
        }

        void BuildEndScreen(Transform parent)
        {
            _endRoot = CreatePanel(parent, "EndScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.Shadow, 0.82f)).gameObject;
            var card = CreatePanel(_endRoot.transform, "EndCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-260f, -190f), new Vector2(260f, 190f), Palette.Floor);
            CreatePanel(card.transform, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), Vector2.zero, Palette.PickupHealth);

            _endTitleText = CreateStyledText(card.transform, "EndTitle", "AREA CLEARED", 44, TextAlignmentOptions.Center, Palette.PickupHealth);
            SetRect(_endTitleText.rectTransform, new Vector2(0f, 0.66f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero);

            _endStatsText = CreateStyledText(card.transform, "EndStats", "SCORE 0  |  TIME 0.0s", 22, TextAlignmentOptions.Center, Palette.TextLight);
            SetRect(_endStatsText.rectTransform, new Vector2(0.08f, 0.48f), new Vector2(0.92f, 0.64f), Vector2.zero, Vector2.zero);

            _nextButton = CreatePaletteButton(card.transform, "NextBtn", "NEXT ARENA", new Vector2(0.5f, 0.34f), new Vector2(260f, 52f), Palette.PickupHealth, Palette.Shadow, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.LoadNextLevel();
            });
            CreatePaletteButton(card.transform, "RetryBtn", "RETRY", new Vector2(0.5f, 0.20f), new Vector2(260f, 48f), Palette.Cover, Palette.TextLight, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.RestartLevel();
            });
            CreatePaletteButton(card.transform, "EndMenuBtn", "MAIN MENU", new Vector2(0.5f, 0.07f), new Vector2(260f, 46f), Palette.FloorTrim, Palette.TextLight, () =>
            {
                GameAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.ReturnToMenu();
            });
        }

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
                _endTitleText.text = won ? "AREA CLEARED" : "SIGNAL LOST";
                _endTitleText.color = won ? Palette.PickupHealth : Palette.DamageFlash;

                int score = GameLoop.Instance != null ? GameLoop.Instance.Score : 0;
                float sec = GameLoop.Instance != null ? GameLoop.Instance.ElapsedSeconds : 0f;
                _endStatsText.text = $"SCORE  {score}   |   TIME  {sec:0.0}s";

                bool hasNext = won && GameLoop.Instance != null && !string.IsNullOrEmpty(GameLoop.Instance.nextSceneName);
                _nextButton.gameObject.SetActive(hasNext);

                if (won)
                    TriggerScreenFlash(Palette.WeaponAccent, 0.55f, 0.18f);
            }
        }

        void OnProgressChanged(int remaining, int total, int score)
        {
            string lvlName = SceneManager.GetActiveScene().name.ToUpperInvariant();
            _targetsText.text = $"{lvlName}  |  TARGETS {remaining} / {total}";
            _scoreText.text = $"SCORE  {score}";
        }

        void OnHealthChanged(float current, float max)
        {
            _healthText.text = $"HP  {Mathf.CeilToInt(current)}";
            float target = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _healthFill.color = target > 0.35f ? Palette.PickupHealth : Palette.DamageFlash;

            if (_healthTween != null) StopCoroutine(_healthTween);
            float start = _targetHealthFill;
            _targetHealthFill = target;
            _healthTween = StartCoroutine(Ease.Tween(0.28f, k =>
            {
                _healthFill.fillAmount = Mathf.Lerp(start, target, k);
            }, Ease.OutCubic, true));
        }

        void OnPlayerDamaged()
        {
            TriggerDamageVignette();
        }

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
                string mode = def.fireMode == FireMode.FullAuto ? "AUTO" : "SEMI";
                _weaponNameText.text = $"{def.displayName}  [{mode}]";
            }

            if (_slotBgs != null)
            {
                for (int i = 0; i < _slotBgs.Length; i++)
                {
                    bool active = i == activeIdx;
                    _slotBgs[i].color = active ? Palette.WithAlpha(Palette.FloorTrim, 0.94f) : Palette.WithAlpha(Palette.Shadow, 0.72f);
                    if (_slotIcons[i] != null)
                        _slotIcons[i].color = active ? Palette.WeaponAccent : Palette.TextMuted;
                }
            }
        }

        void OnAmmoChanged(int current, int reserve, bool reloading)
        {
            _ammoText.text = reloading ? $"RELOAD  /  {reserve}" : $"{current} / {reserve}";
            _ammoText.color = current <= 3 && !reloading ? Palette.EnemyCore : Palette.TextLight;
            _reloadBarObj.SetActive(reloading);
        }

        void OnHitConfirmed(bool critical)
        {
            if (_hitmarkerRoutine != null) StopCoroutine(_hitmarkerRoutine);
            _hitmarkerRoutine = StartCoroutine(HitmarkerCoroutine(critical));
        }

        public void ShowBannerToast(string message, Color color)
        {
            if (this == null || !isActiveAndEnabled) return;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastCoroutine(message, color));
        }

        IEnumerator HitmarkerCoroutine(bool critical)
        {
            Color col = critical ? Palette.HitConfirm : Palette.TextLight;
            _hitmarker.rectTransform.localScale = Vector3.one * (critical ? 1.35f : 1.0f);
            yield return Ease.Tween(0.14f, k =>
            {
                _hitmarker.color = Palette.WithAlpha(col, 1f - k);
            }, Ease.OutCubic, true);
        }

        IEnumerator ToastCoroutine(string msg, Color col)
        {
            _toastText.text = msg;
            _toastText.color = col;
            _toastText.alpha = 1f;
            Vector2 startPos = new Vector2(0f, -10f);
            Vector2 endPos = new Vector2(0f, 22f);

            yield return Ease.Tween(0.75f, k =>
            {
                _toastText.rectTransform.anchoredPosition = Vector2.Lerp(startPos, endPos, k);
                _toastText.alpha = 1f - Mathf.Pow(k, 2f);
            }, Ease.OutCubic, true);

            _toastText.alpha = 0f;
        }

        void TriggerDamageVignette()
        {
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(Ease.Tween(0.24f, k =>
            {
                _damageVignette.color = Palette.WithAlpha(Palette.DamageFlash, 0.35f * (1f - k));
            }, Ease.OutCubic, true));
        }

        void TriggerScreenFlash(Color col, float maxAlpha, float duration)
        {
            StartCoroutine(Ease.Tween(duration, k =>
            {
                _flashOverlay.color = Palette.WithAlpha(col, maxAlpha * (1f - k));
            }, Ease.OutCubic, true));
        }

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
            tmp.characterSpacing = 4f;
            tmp.alignment = align;
            tmp.color = color;
            tmp.outlineWidth = 0.16f;
            tmp.outlineColor = Palette.Shadow;
            tmp.raycastTarget = false;
            return tmp;
        }

        static Button CreatePaletteButton(Transform parent, string name, string label, Vector2 anchorPos, Vector2 size, Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            var img = CreatePanel(parent, name, anchorPos, anchorPos, -size * 0.5f, size * 0.5f, bgColor);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var txt = CreateStyledText(img.transform, "Label", label, 24, TextAlignmentOptions.Center, textColor);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return btn;
        }

        static void CreateVolumeSlider(Transform parent, string label, Vector2 anchorPos, float initialVal, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = new GameObject(label);
            row.transform.SetParent(parent, false);
            var rt = row.AddComponent<RectTransform>();
            SetRect(rt, anchorPos, anchorPos, new Vector2(-180f, -22f), new Vector2(180f, 22f));

            var txt = CreateStyledText(row.transform, "Label", label, 16, TextAlignmentOptions.MidlineLeft, Palette.TextMuted);
            SetRect(txt.rectTransform, new Vector2(0f, 0f), new Vector2(0.48f, 1f), Vector2.zero, Vector2.zero);

            var sliderGo = new GameObject("Slider");
            sliderGo.transform.SetParent(row.transform, false);
            var sRt = sliderGo.AddComponent<RectTransform>();
            SetRect(sRt, new Vector2(0.50f, 0.25f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero);

            var bg = CreatePanel(sliderGo.transform, "Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.FloorTrim);
            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGo.transform, false);
            SetRect(fillArea.AddComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fill = CreatePanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WeaponAccent);

            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(sliderGo.transform, false);
            SetRect(handleArea.AddComponent<RectTransform>(), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handle = CreatePanel(handleArea.transform, "Handle", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-8f, -4f), new Vector2(8f, 4f), Palette.TextLight);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.minValue = 0f;
            slider.maxValue = 1f;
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
