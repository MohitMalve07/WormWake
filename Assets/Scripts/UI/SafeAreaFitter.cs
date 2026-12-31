using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Fits a RectTransform inside Screen.safeArea with per-edge toggles for notched portrait phones.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] private bool applyTop = true;
        [SerializeField] private bool applyBottom = true;
        [SerializeField] private bool applyLeft = true;
        [SerializeField] private bool applyRight = true;

        private RectTransform _rect;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private ScreenOrientation _lastOrientation;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (_lastSafeArea != Screen.safeArea ||
                _lastScreenSize.x != Screen.width ||
                _lastScreenSize.y != Screen.height ||
                _lastOrientation != Screen.orientation)
            {
                Apply();
            }
        }

        public void SetEdgeToggles(bool top, bool bottom, bool left, bool right)
        {
            applyTop = top;
            applyBottom = bottom;
            applyLeft = left;
            applyRight = right;
            Apply();
        }

        public void Apply()
        {
            _lastOrientation = Screen.orientation;
            ApplyCustomSafeArea(Screen.safeArea, Screen.width, Screen.height);
        }

        public void ApplyCustomSafeArea(Rect safeArea, int screenWidth, int screenHeight)
        {
            if (_rect == null) _rect = GetComponent<RectTransform>();
            if (screenWidth <= 0 || screenHeight <= 0) return;

            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(screenWidth, screenHeight);

            int zoom = ResponsiveCanvasScaler.WholeZoom(screenWidth, screenHeight);
            Vector2 x = SnapEdges(applyLeft ? safeArea.xMin : 0f, applyRight ? safeArea.xMax : screenWidth, screenWidth, zoom, (int)WorldScale.RefWidthMeters);
            Vector2 y = SnapEdges(applyBottom ? safeArea.yMin : 0f, applyTop ? safeArea.yMax : screenHeight, screenHeight, zoom, int.MaxValue);

            _rect.anchorMin = new Vector2(x.x, y.x);
            _rect.anchorMax = new Vector2(x.y, y.y);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Moves both edges inward to whole art pixels, an even number apart, so art pinned to an edge or
        /// to the middle stays on the pixel grid whatever the notch or screen size. The width stops at the
        /// playfield, so the HUD never sits on the side bars.
        /// </summary>
        private static Vector2 SnapEdges(float min, float max, int screen, int zoom, int widest)
        {
            int low = Mathf.CeilToInt(Mathf.Max(0f, min) / zoom);
            int high = Mathf.FloorToInt(Mathf.Min(max, screen) / zoom);
            high -= (high - low) & 1;
            int spare = Mathf.Max(0, high - low - widest) / 2;
            low += spare;
            high -= spare;
            return new Vector2(low, high) * zoom / screen;
        }
    }
}
