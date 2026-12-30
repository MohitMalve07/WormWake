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

            float minX = applyLeft ? Mathf.Clamp01(safeArea.xMin / screenWidth) : 0f;
            float minY = applyBottom ? Mathf.Clamp01(safeArea.yMin / screenHeight) : 0f;
            float maxX = applyRight ? Mathf.Clamp01(safeArea.xMax / screenWidth) : 1f;
            float maxY = applyTop ? Mathf.Clamp01(safeArea.yMax / screenHeight) : 1f;

            _rect.anchorMin = new Vector2(minX, minY);
            _rect.anchorMax = new Vector2(maxX, maxY);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
