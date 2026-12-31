using TMPro;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Single pooled floating text label. Audit fix: Deactivate() explicitly clears IsActive.
    /// </summary>
    public class FloatingTextItem : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI label;
        [SerializeField] private RectTransform rectTransform;

        private PixelText _pixelText;
        private float _elapsed;
        private float _duration;
        private Vector2 _startPos;
        private float _risePx;
        private const float WipeSeconds = 0.12f;

        public bool IsActive { get; private set; }

        public void Setup(TextMeshProUGUI tmp, RectTransform rt)
        {
            label = tmp;
            rectTransform = rt;
        }

        public void Show(string text, Vector2 anchoredPos, Color color, float fontSize, float duration, float risePx)
        {
            if (label == null) label = GetComponent<TextMeshProUGUI>();
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();

            label.text = text;
            label.color = color;
            if (_pixelText == null) _pixelText = GetComponent<PixelText>();
            if (_pixelText != null) _pixelText.SetMaxScale(fontSize >= 18f ? 2 : 1);
            else label.fontSize = fontSize;
            label.raycastTarget = false;

            _startPos = anchoredPos;
            label.maxVisibleCharacters = 1;
            _elapsed = 0f;
            _duration = Mathf.Max(0.1f, duration);
            _risePx = risePx;
            rectTransform.anchoredPosition = anchoredPos;

            IsActive = true;
            gameObject.SetActive(true);
        }

        public bool Tick(float dt)
        {
            if (!IsActive) return false;
            _elapsed += dt;
            if (_elapsed >= _duration)
            {
                Deactivate();
                return false;
            }

            // Written in and wiped out letter by letter; the Art Bible has no see-through fades.
            float shown = Mathf.Min(_elapsed, _duration - _elapsed) / WipeSeconds;
            if (label != null) label.maxVisibleCharacters = Mathf.CeilToInt(Mathf.Clamp01(shown) * label.text.Length);

            float t = JuiceEase.OutCubic(Mathf.Clamp01(_elapsed / _duration));
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = new Vector2(_startPos.x, _startPos.y + PixelText.Snap(_risePx * t));
            }
            return true;
        }

        public void Deactivate()
        {
            IsActive = false;
            gameObject.SetActive(false);
        }
    }
}
