using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Scales the UI by the same whole number as the Pixel Perfect Camera, so one art pixel is the same size in the
    /// menus and in the world. The canvas is at least 432 x 768 units on every screen; 1 art pixel is 2 units.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class ResponsiveCanvasScaler : MonoBehaviour
    {
        [SerializeField] private CanvasScaler scaler;

        private int _lastWidth;
        private int _lastHeight;

        public const float UnitsPerArtPixel = 2f;

        public static int WholeZoom(int width, int height) =>
            Mathf.Max(1, Mathf.Min(width / (int)WorldScale.RefWidthMeters, height / (int)WorldScale.RefHeightMeters));

        private void Awake()
        {
            if (scaler == null) scaler = GetComponent<CanvasScaler>();
            ApplyForResolution(Screen.width, Screen.height);
        }

        private void Update()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                ApplyForResolution(Screen.width, Screen.height);
            }
        }

        public void ApplyForResolution(int width, int height)
        {
            if (scaler == null) scaler = GetComponent<CanvasScaler>();
            if (scaler == null || width <= 0 || height <= 0) return;

            _lastWidth = width;
            _lastHeight = height;

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = WholeZoom(width, height) / UnitsPerArtPixel;
        }
    }
}
