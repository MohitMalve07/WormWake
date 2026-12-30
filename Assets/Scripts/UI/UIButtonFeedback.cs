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
        [SerializeField] private float pressedScale = 0.93f;
        [SerializeField] private float pressDuration = 0.06f;
        [SerializeField] private float releaseDuration = 0.16f;
        [SerializeField] private Image targetImage;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite pressedSprite;
        [SerializeField] private bool playHaptic = true;

        private Selectable _selectable;
        private Vector3 _baseScale = Vector3.one;
        private bool _baseScaleCaptured;
        private bool _isPressed;
        private Coroutine _animRoutine;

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
            CaptureBaseScale();
        }

        private void OnDisable()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            _isPressed = false;
            if (_baseScaleCaptured) transform.localScale = _baseScale;
            if (targetImage != null && normalSprite != null) targetImage.sprite = normalSprite;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.interactable) return;
            CaptureBaseScale();
            _isPressed = true;
            if (playHaptic) MobileHaptics.UiTap();
            AudioManager.Instance?.PlaySfx("ui_tap");
            if (targetImage != null && pressedSprite != null) targetImage.sprite = pressedSprite;
            StartScaleAnim(pressedScale, pressDuration, JuiceEase.OutCubic);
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
            StartScaleAnim(1f, releaseDuration, JuiceEase.OutBack);
        }

        private void CaptureBaseScale()
        {
            if (_baseScaleCaptured) return;
            _baseScale = transform.localScale;
            _baseScaleCaptured = true;
        }

        private void StartScaleAnim(float targetMultiplier, float duration, System.Func<float, float> ease)
        {
            if (!isActiveAndEnabled) return;
            if (_animRoutine != null) StopCoroutine(_animRoutine);
            Vector3 from = transform.localScale;
            Vector3 to = _baseScale * targetMultiplier;
            _animRoutine = StartCoroutine(RunScale(from, to, duration, ease));
        }

        private IEnumerator RunScale(Vector3 from, Vector3 to, float duration, System.Func<float, float> ease)
        {
            yield return JuiceEase.Tween(
                duration,
                k => transform.localScale = Vector3.LerpUnclamped(from, to, k),
                ease,
                unscaled: true);
            transform.localScale = to;
            _animRoutine = null;
        }
    }
}
