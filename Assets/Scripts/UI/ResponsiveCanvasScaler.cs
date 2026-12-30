using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Dynamically tunes CanvasScaler.matchWidthOrHeight from scaler.referenceResolution so portrait
    /// UI stays crisp and unclipped across narrow phones (9:19.5, 9:20, 9:21), 9:16, and tablets.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class ResponsiveCanvasScaler : MonoBehaviour
    {
        [SerializeField] private CanvasScaler scaler;

        private int _lastWidth;
        private int _lastHeight;

        public float CurrentMatch => scaler != null ? scaler.matchWidthOrHeight : 0f;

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

            Vector2 refRes = scaler.referenceResolution;
            float refAspect = refRes.y > 0f ? refRes.x / refRes.y : (9f / 16f);
            float aspect = width / (float)height;

            // Match width on 9:16 and taller phones so horizontal buttons never clip.
            // Match height on wider screens (tablets/desktop) so vertical menus never overflow.
            scaler.matchWidthOrHeight = aspect <= refAspect + 0.005f ? 0f : 1f;
        }
    }
}
