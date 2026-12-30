using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Horizontal micro-shake + brief Hot Magenta flash when tapping a locked or unavailable control.
    /// Audit fixes: captures _restPosition at shake start (not pre-layout), zero idle Update(),
    /// and restores position/color cleanly in OnDisable().
    /// </summary>
    public class DeniedTapFeedback : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private float shakeDistance = 7f;
        [SerializeField] private float shakeDuration = 0.22f;
        [SerializeField] private Selectable targetSelectable;
        [SerializeField] private Graphic tintGraphic;

        private RectTransform _rect;
        private Vector2 _restPosition;
        private Color _restColor = Color.white;
        private bool _shaking;
        private Coroutine _routine;

        public int TriggerCount { get; private set; }

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            if (targetSelectable == null) targetSelectable = GetComponent<Selectable>();
            if (tintGraphic == null) tintGraphic = GetComponent<Image>();
        }

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            if (_shaking)
            {
                _shaking = false;
                if (_rect != null) _rect.anchoredPosition = _restPosition;
                if (tintGraphic != null) tintGraphic.color = _restColor;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (targetSelectable != null && !targetSelectable.interactable)
            {
                Trigger();
            }
        }

        public void Trigger()
        {
            TriggerCount++;
            MobileHaptics.UiDenied();
            AudioManager.Instance?.PlaySfx("ui_denied");
            if (!isActiveAndEnabled || _rect == null) return;

            if (!_shaking)
            {
                _restPosition = _rect.anchoredPosition;
                if (tintGraphic != null) _restColor = tintGraphic.color;
            }

            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            _shaking = true;
            float elapsed = 0f;
            while (elapsed < shakeDuration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float t = Mathf.Clamp01(elapsed / shakeDuration);
                float damp = 1f - t;
                float offsetX = Mathf.Sin(t * Mathf.PI * 6f) * shakeDistance * damp;
                _rect.anchoredPosition = new Vector2(_restPosition.x + PixelText.Snap(offsetX), _restPosition.y);

                if (tintGraphic != null)
                {
                    tintGraphic.color = t < 0.35f ? MiragePalette.HotMagenta : _restColor;
                }
                yield return null;
            }

            _rect.anchoredPosition = _restPosition;
            if (tintGraphic != null) tintGraphic.color = _restColor;
            _shaking = false;
            _routine = null;
        }
    }
}
