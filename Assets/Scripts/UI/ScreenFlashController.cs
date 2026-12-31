using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Controls Art Bible p. 9 one-frame Hot Magenta hit border. Respects FlashesEnabled accessibility toggle.
    /// </summary>
    public class ScreenFlashController : MonoBehaviour
    {
        [SerializeField] private GameObject hitBorderRoot;

        private int _borderFrames;

        public bool FlashesEnabled { get; set; } = true;
        public bool IsBorderVisible => hitBorderRoot != null && hitBorderRoot.activeSelf;

        public void Configure(GameObject hitBorder)
        {
            hitBorderRoot = hitBorder;
            ResetOverlays();
        }

        public void TriggerHitBorder()
        {
            if (!FlashesEnabled || hitBorderRoot == null) return;
            hitBorderRoot.SetActive(true);
            _borderFrames = 1;
        }

        public void ResetOverlays()
        {
            _borderFrames = 0;
            if (hitBorderRoot != null) hitBorderRoot.SetActive(false);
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
