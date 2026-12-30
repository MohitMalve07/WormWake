using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Press feedback for uGUI buttons: the face sinks onto its base and takes its label and icon with it.
    /// Also dims the label while the button is off.
    /// IMPORTANT (Hell Fall audit fix): never disables this Behaviour, because setting
    /// enabled = false blocks uGUI ExecuteEvents pointer callbacks permanently.
    /// </summary>
    public class UIButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        /// <summary>How far the pressed art's face sinks. Scaling would break the pixel grid.</summary>
        private const float PressPx = 3f * PixelText.UnitsPerPixel;

        [SerializeField] private Image targetImage;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite pressedSprite;
        [SerializeField] private bool playHaptic = true;

        private Selectable _selectable;
        private bool _isPressed;
        private TMP_Text _label;
        private Color _labelColor;
        private bool _shownOff;

        public void ConfigureSprites(Image img, Sprite normal, Sprite pressed)
        {
            targetImage = img;
            normalSprite = normal;
            pressedSprite = pressed;
            if (targetImage != null && normalSprite != null)
            {
                targetImage.sprite = normalSprite;
            }
        }

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            if (targetImage == null) targetImage = GetComponent<Image>();
            _label = GetComponentInChildren<TMP_Text>(true);
            if (_label != null) _labelColor = _label.color;
        }

        private void LateUpdate()
        {
            bool off = _selectable != null && !_selectable.interactable;
            if (off == _shownOff || _label == null) return;
            _shownOff = off;
            _label.color = off ? MiragePalette.Linen : _labelColor;
        }

        private void OnDisable()
        {
            if (_isPressed) Release();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.interactable) return;
            if (_isPressed) return;
            _isPressed = true;
            if (playHaptic) MobileHaptics.UiTap();
            AudioManager.Instance?.PlaySfx("ui_tap");
            if (targetImage != null && pressedSprite != null) targetImage.sprite = pressedSprite;
            Move(-PressPx);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed) return;
            Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isPressed) return;
            Release();
        }

        private void Release()
        {
            _isPressed = false;
            if (targetImage != null && normalSprite != null) targetImage.sprite = normalSprite;
            Move(PressPx);
        }

        private void Move(float y)
        {
            var offset = new Vector2(0f, y);
            if (pressedSprite == null)
            {
                ((RectTransform)transform).anchoredPosition += offset;
                return;
            }
            foreach (Transform child in transform) ((RectTransform)child).anchoredPosition += offset;
        }
    }
}
