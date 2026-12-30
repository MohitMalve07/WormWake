using System.Collections;
using UnityEngine;

namespace WormWake
{
    /// <summary>Drops a window into place by whole art pixels each time it opens. Runs while the game is paused.</summary>
    public class PanelSlideIn : MonoBehaviour
    {
        private const float DropPx = 40f;
        private const float Seconds = 0.24f;

        private Vector2? _home;

        private void OnEnable()
        {
            var rect = (RectTransform)transform;
            _home ??= rect.anchoredPosition;
            Place(0f);
            StartCoroutine(Slide());
        }

        private void OnDisable()
        {
            if (_home.HasValue) ((RectTransform)transform).anchoredPosition = _home.Value;
        }

        private IEnumerator Slide()
        {
            yield return JuiceEase.Tween(Seconds, Place, JuiceEase.OutBack, unscaled: true);
            Place(1f);
        }

        private void Place(float k) =>
            ((RectTransform)transform).anchoredPosition = _home.Value + new Vector2(0f, PixelText.Snap(DropPx * (1f - k)));
    }
}
