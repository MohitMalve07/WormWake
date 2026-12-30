using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Tactile spring press feedback + optional pixel sprite swap for uGUI buttons.
    /// IMPORTANT (Hell Fall audit fix): never disables this Behaviour, because setting
    /// enabled = false blocks uGUI ExecuteEvents pointer callbacks permanently.
    /// </summary>
    public class UIButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        /// <summary>Two art pixels down while held. Scaling would break the pixel grid.</summary>
        private const float PressPx = 2f * PixelText.UnitsPerPixel;

        [SerializeField] private Image targetImage;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite pressedSprite;
        [SerializeField] private bool playHaptic = true;

        private Selectable _selectable;
        private bool _isPressed;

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

        private void Move(float y) => ((RectTransform)transform).anchoredPosition += new Vector2(0f, y);
    }
}
