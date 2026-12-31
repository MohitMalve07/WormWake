using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>Keeps a scrolling list on whole art pixels. Runs after ScrollRect has moved it.</summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(ScrollRect))]
    public class PixelScroll : MonoBehaviour
    {
        private RectTransform _content;

        private void Awake() => _content = GetComponent<ScrollRect>().content;

        private void LateUpdate()
        {
            Vector2 at = _content.anchoredPosition;
            float snapped = PixelText.Snap(at.y);
            if (!Mathf.Approximately(snapped, at.y)) _content.anchoredPosition = new Vector2(at.x, snapped);
        }
    }
}
