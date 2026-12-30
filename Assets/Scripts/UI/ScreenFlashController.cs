using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Controls Art Bible p. 9 one-frame Hot Magenta hit border and Mabel Teeth left-edge shadow.
    /// Bottom quarter stays clear of the shadow overlay. Respects FlashesEnabled accessibility toggle.
    /// </summary>
    public class ScreenFlashController : MonoBehaviour
    {
        [SerializeField] private GameObject hitBorderRoot;
        [SerializeField] private GameObject teethShadowOverlay;

        private int _borderFrames;

        public bool FlashesEnabled { get; set; } = true;
        public bool IsBorderVisible => hitBorderRoot != null && hitBorderRoot.activeSelf;
        public bool IsTeethShadowVisible => teethShadowOverlay != null && teethShadowOverlay.activeSelf;

        public void Configure(GameObject hitBorder, GameObject teethShadow)
        {
            hitBorderRoot = hitBorder;
            teethShadowOverlay = teethShadow;
            ResetOverlays();
        }

        public void TriggerHitBorder()
        {
            if (!FlashesEnabled || hitBorderRoot == null) return;
            hitBorderRoot.SetActive(true);
            _borderFrames = 1;
        }

        public void SetTeethShadowVisible(bool visible)
        {
            if (teethShadowOverlay == null) return;
            teethShadowOverlay.SetActive(visible);
        }

        public void ResetOverlays()
        {
            _borderFrames = 0;
            if (hitBorderRoot != null) hitBorderRoot.SetActive(false);
            if (teethShadowOverlay != null) teethShadowOverlay.SetActive(false);
        }

        private void Update()
        {
            if (_borderFrames <= 0) return;
            _borderFrames--;
            if (_borderFrames == 0 && hitBorderRoot != null)
            {
                hitBorderRoot.SetActive(false);
            }
        }
    }
}
