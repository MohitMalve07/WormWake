using TMPro;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Keeps a TextMeshPro label true pixel art: whole-number glyph sizes only, the largest one that fits its box,
    /// with every line shifted onto the canvas pixel grid.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    [DisallowMultipleComponent]
    public class PixelText : MonoBehaviour
    {
        /// <summary>One art pixel on the canvas, in units.</summary>
        public const float UnitsPerPixel = ResponsiveCanvasScaler.UnitsPerArtPixel;

        [SerializeField] private TMP_FontAsset regularFont;
        [SerializeField] private TMP_FontAsset smallFont;
        [SerializeField, Range(1, 4)] private int maxScale = 1;

        private TMP_Text _text;
        private Canvas _canvas;
        private string _fittedText;
        private Vector2 _fittedBox;

        public void Configure(TMP_FontAsset regular, TMP_FontAsset small, int scale)
        {
            regularFont = regular;
            smallFont = small;
            SetMaxScale(scale);
        }

        public void SetMaxScale(int scale)
        {
            maxScale = Mathf.Clamp(scale, 1, 4);
            _fittedText = null;
            Fit();
        }

        private void OnEnable()
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            _text.OnPreRenderText += SnapLines;
            _canvas = GetComponentInParent<Canvas>();
            if (_canvas != null) _canvas = _canvas.rootCanvas;
            Fit();
        }

        private void OnDisable()
        {
            if (_text != null) _text.OnPreRenderText -= SnapLines;
        }

        private void LateUpdate() => Fit();

        /// <summary>Tries big to small: whole scales on one line, then wrapped, then the small font.</summary>
        public void Fit()
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (regularFont == null || smallFont == null) return;
            Vector2 box = _text.rectTransform.rect.size;
            string text = _text.text ?? string.Empty;
            if (ReferenceEquals(text, _fittedText) && box == _fittedBox) return;
            _fittedText = text;
            _fittedBox = box;

            for (int scale = maxScale; scale >= 1; scale--)
            {
                if (Measure(regularFont, text, float.MaxValue, out _) * scale * UnitsPerPixel > box.x) continue;
                Apply(regularFont, scale, false);
                return;
            }

            float columns = box.x / UnitsPerPixel;
            float width = Measure(regularFont, text, columns, out int lines);
            bool wrapped = width <= columns && lines * regularFont.faceInfo.lineHeight * UnitsPerPixel <= box.y + 2f * UnitsPerPixel;
            Apply(wrapped ? regularFont : smallFont, 1, true);
        }

        private void Apply(TMP_FontAsset font, int scale, bool wrap)
        {
            if (_text.font != font) _text.font = font;
            _text.enableAutoSizing = false;
            _text.fontSize = font.faceInfo.pointSize * scale * UnitsPerPixel;
            _text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        }

        /// <summary>Widest line in font pixels when words wrap at <paramref name="columns"/>.</summary>
        public static float Measure(TMP_FontAsset font, string text, float columns, out int lines)
        {
            lines = 1;
            float widest = 0f, line = 0f, word = 0f;
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i < text.Length ? text[i] : '\n';
                if (c == ' ' || c == '\n')
                {
                    if (line > 0f && line + word > columns) { lines++; line = 0f; }
                    line += word;
                    word = 0f;
                    widest = Mathf.Max(widest, line - 1f);
                    if (c == ' ') line += Advance(font, c);
                    else if (i < text.Length) { lines++; line = 0f; }
                    continue;
                }
                word += Advance(font, c);
            }
            return widest;
        }

        private static float Advance(TMP_FontAsset font, char c) =>
            font.characterLookupTable.TryGetValue(c, out TMP_Character ch) ? ch.glyph.metrics.horizontalAdvance : font.faceInfo.pointSize;

        private void SnapLines(TMP_TextInfo info)
        {
            if (_canvas == null) return;
            var root = (RectTransform)_canvas.transform;
            Matrix4x4 toCanvas = root.worldToLocalMatrix * _text.transform.localToWorldMatrix;
            Vector2 origin = root.rect.min;
            int line = -1;
            Vector3 shift = Vector3.zero;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                Vector3[] vertices = info.meshInfo[ch.materialReferenceIndex].vertices;
                if (ch.lineNumber != line)
                {
                    line = ch.lineNumber;
                    Vector2 p = (Vector2)toCanvas.MultiplyPoint3x4(vertices[ch.vertexIndex]) - origin;
                    shift = new Vector3(Snap(p.x) - p.x, Snap(p.y) - p.y, 0f);
                }
                for (int v = 0; v < 4; v++) vertices[ch.vertexIndex + v] += shift;
            }
        }

        /// <summary>Nearest whole art pixel, in canvas units.</summary>
        public static float Snap(float units) => Mathf.Round(units / UnitsPerPixel) * UnitsPerPixel;
    }
}
