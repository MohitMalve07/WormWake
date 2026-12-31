using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Turns one finger into WormWake's three moves: press (down), swipe up (up), drag sideways (lean).
    /// Works in millimetres, so a swipe is the same thumb movement on a small phone and a tablet.
    /// </summary>
    public sealed class ThumbGestureReader
    {
        /// <summary>Slower than this is a thumb settling or drifting, never a swipe.</summary>
        private const float DriftMmPerSecond = 15f;

        private Vector2 _swipeFrom;
        private float _leanAnchorX;
        private float _peakY;
        private bool _swiped;
        private bool _swipeLatched;
        private bool _pressLatched;

        /// <summary>The finger is down and has not been used for a swipe.</summary>
        public bool IsPressing { get; private set; }
        public float Lean { get; private set; }

        public static float PixelsPerMm(float dpi, int width, int height)
        {
            // Some phones report no dpi or nonsense: assume a screen about 68 mm across its short side.
            return dpi >= 60f && dpi <= 1000f ? dpi / 25.4f : Mathf.Max(1f, Mathf.Min(width, height) / 68f);
        }

        public void Begin(Vector2 pos)
        {
            _swipeFrom = pos;
            _leanAnchorX = pos.x;
            _peakY = pos.y;
            _swiped = false;
            _pressLatched = true;
            IsPressing = true;
            Lean = 0f;
        }

        public void Move(Vector2 pos, float dt, float pixelsPerMm, float swipeMm, float leanDeadMm, float leanFullMm)
        {
            float swipePx = swipeMm * pixelsPerMm;
            if (_swiped)
            {
                // Same touch can swipe again once the thumb has come back down.
                _peakY = Mathf.Max(_peakY, pos.y);
                if (_peakY - pos.y < swipePx) return;
                _swiped = false;
                _swipeFrom = pos;
            }

            _swipeFrom.y = Mathf.Min(_swipeFrom.y, pos.y);
            Vector2 d = pos - _swipeFrom;
            if (d.y >= swipePx && d.y >= Mathf.Abs(d.x))
            {
                _swipeLatched = true;
                _swiped = true;
                _peakY = pos.y;
                IsPressing = false;
                Lean = 0f;
                return;
            }
            _swipeFrom = Vector2.MoveTowards(_swipeFrom, pos, DriftMmPerSecond * pixelsPerMm * dt);

            if (!IsPressing) return;
            float full = leanFullMm * pixelsPerMm;
            // The anchor follows a long drag, so turning back answers at once.
            _leanAnchorX = Mathf.Clamp(_leanAnchorX, pos.x - full, pos.x + full);
            float dx = pos.x - _leanAnchorX;
            Lean = Mathf.Sign(dx) * Mathf.InverseLerp(leanDeadMm * pixelsPerMm, full, Mathf.Abs(dx));
        }

        public void End()
        {
            IsPressing = false;
            _swiped = false;
            Lean = 0f;
        }

        public void Reset()
        {
            End();
            _swipeLatched = false;
            _pressLatched = false;
        }

        public bool TakeSwipeUp() => Take(ref _swipeLatched);
        public bool TakePress() => Take(ref _pressLatched);

        private static bool Take(ref bool latch)
        {
            bool was = latch;
            latch = false;
            return was;
        }
    }
}
