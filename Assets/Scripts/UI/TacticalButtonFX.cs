using UnityEngine;
using UnityEngine.EventSystems;

namespace Revoker
{
    /// <summary>
    /// Smooth 120ms MW2019-style hover, focus, press, and active-selection transitions
    /// for uGUI buttons, playlist rows, and navigation tabs.
    /// </summary>
    public class TacticalButtonFX : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler
    {
        public UnityEngine.UI.Image targetBg;
        public UnityEngine.UI.Image borderOverlay;
        public UnityEngine.UI.Image accentBar;
        public RectTransform shiftTarget;

        public Color normalBg = new Color(0.07f, 0.09f, 0.11f, 0.72f);
        public Color hoverBg = new Color(0.11f, 0.16f, 0.20f, 0.88f);
        public Color selectedBg = new Color(0.09f, 0.17f, 0.23f, 0.86f);
        public Color pressedBg = new Color(0.14f, 0.22f, 0.28f, 0.94f);

        public Color normalAccent = new Color(0.31f, 0.66f, 0.87f, 0.22f);
        public Color activeAccent = new Color(0.31f, 0.66f, 0.87f, 1.0f);

        public float normalBorderAlpha = 0.18f;
        public float hoverBorderAlpha = 0.90f;
        public float hoverShiftX = 5f;
        public bool playHoverSfx = true;

        bool _hovered;
        bool _focused;
        bool _pressed;
        bool _selected;
        float _blend;
        Vector2 _baseShiftPos;
        bool _capturedShift;

        void Awake()
        {
            CaptureBase();
            ApplyInstant();
        }

        void OnEnable()
        {
            _hovered = false;
            _pressed = false;
            CaptureBase();
            ApplyInstant();
        }

        void CaptureBase()
        {
            if (!_capturedShift && shiftTarget != null)
            {
                _baseShiftPos = shiftTarget.anchoredPosition;
                _capturedShift = true;
            }
        }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            ApplyVisuals(_blend);
        }

        void Update()
        {
            float target = (_hovered || _focused) ? 1f : 0f;
            if (!Mathf.Approximately(_blend, target))
            {
                _blend = Mathf.MoveTowards(_blend, target, Time.unscaledDeltaTime * 8.5f);
                ApplyVisuals(_blend);
            }
        }

        void ApplyInstant()
        {
            _blend = (_hovered || _focused) ? 1f : 0f;
            ApplyVisuals(_blend);
        }

        void ApplyVisuals(float k)
        {
            if (targetBg != null)
            {
                Color baseCol = _selected ? selectedBg : normalBg;
                Color c = _pressed ? pressedBg : Color.Lerp(baseCol, hoverBg, k);
                targetBg.color = c;
            }

            if (borderOverlay != null)
            {
                float targetA = _selected ? Mathf.Max(0.75f, hoverBorderAlpha * k) : Mathf.Lerp(normalBorderAlpha, hoverBorderAlpha, k);
                var bc = borderOverlay.color;
                bc.a = targetA;
                borderOverlay.color = bc;
            }

            if (accentBar != null)
            {
                float ak = _selected ? 1f : k;
                accentBar.color = Color.Lerp(normalAccent, activeAccent, ak);
            }

            if (shiftTarget != null && _capturedShift)
            {
                shiftTarget.anchoredPosition = _baseShiftPos + new Vector2(hoverShiftX * k, 0f);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (playHoverSfx) GameAudio.Instance?.PlayUiHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _pressed = true;
            ApplyVisuals(_blend);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
            ApplyVisuals(_blend);
        }

        public void OnSelect(BaseEventData eventData) => _focused = true;
        public void OnDeselect(BaseEventData eventData) => _focused = false;
    }
}
