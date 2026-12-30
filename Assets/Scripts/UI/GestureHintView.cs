using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    public enum GestureHint { None, Tap, SwipeUp, DragSideways, DragBack }

    /// <summary>A ghost hand that acts out the move the sign asks for. Moves in whole steps and never blocks touches.</summary>
    public class GestureHintView : MonoBehaviour
    {
        private const float StepSeconds = 0.12f;
        private const int Steps = 8;
        private const float TravelPx = 44f;

        private Image _image;
        private RectTransform _rect;
        private Vector2 _home;
        private GestureHint _hint;

        public GestureHint Current => _hint;

        public static GestureHintView Create(RectTransform signPill)
        {
            var go = new GameObject("GestureHint", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(signPill.parent, false);
            rect.anchorMin = signPill.anchorMin;
            rect.anchorMax = signPill.anchorMax;
            var view = go.AddComponent<GestureHintView>();
            view._rect = rect;
            // Pinned by its corner: the hand is an odd number of pixels tall.
            rect.pivot = Vector2.zero;
            view._home = signPill.anchoredPosition + new Vector2(-14f, -184f);
            view._image = go.AddComponent<Image>();
            view._image.raycastTarget = false;
            view.Show(GestureHint.None);
            return view;
        }

        public void Show(GestureHint hint)
        {
            _hint = hint;
            _image.enabled = hint != GestureHint.None;
            if (hint != GestureHint.None) Pose(0);
        }

        private void Update()
        {
            if (_hint != GestureHint.None) Pose(Mathf.FloorToInt(Time.unscaledTime / StepSeconds) % Steps);
        }

        private void Pose(int step)
        {
            // Finger down for most of the loop, lifted for the last two steps.
            bool down = _hint == GestureHint.Tap ? step >= 2 && step < 5 : step < Steps - 2;
            float t = Mathf.Clamp01(step / (Steps - 3f));
            Vector2 offset = Vector2.zero;
            if (_hint == GestureHint.SwipeUp) offset.y = t * TravelPx;
            else if (_hint == GestureHint.DragBack) offset.x = -t * TravelPx;
            else if (_hint == GestureHint.DragSideways) offset.x = Mathf.Round(Mathf.Sin(step / (float)Steps * Mathf.PI * 2f) * TravelPx);
            if (_hint == GestureHint.DragSideways) down = true;

            _image.sprite = PixelSpriteFactory.GetHandSprite(down);
            _image.SetNativeSize();
            // Native size is one unit per pixel at 16 px per unit; the HUD draws art at 2x.
            _rect.sizeDelta = new Vector2(_image.sprite.rect.width, _image.sprite.rect.height) * 2f;
            _rect.anchoredPosition = _home + offset;
        }
    }
}
