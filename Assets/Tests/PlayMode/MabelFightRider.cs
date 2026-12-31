using UnityEngine;

namespace WormWake.Tests
{
    /// <summary>Plays Mabel's fight with nothing but a thumb: taps and swipes, some time after there is something to see.</summary>
    public class MabelFightRider
    {
        public enum Style { Idle, DodgesOnly, Fights }

        private const float Dt = 1f / 60f;
        private readonly Style _style;
        private readonly float _reaction;
        private MabelState _lastState;
        private float _seen, _lastSnapIn, _tap, _sinceSwipe = 9f;

        private readonly float _slop;
        private readonly System.Random _rng;
        private float _swipeIn = -1f, _tapIn = -1f;

        /// <param name="slop">Up to this many seconds late on top, different every time.</param>
        public MabelFightRider(Style style, float reaction = 0.25f, float slop = 0f, int seed = 0)
        {
            _style = style;
            _reaction = reaction;
            _slop = slop;
            _rng = new System.Random(seed);
        }

        /// <summary>The thumb decided; it moves a little later.</summary>
        private bool Late(bool now, ref float wait)
        {
            if (now && wait < 0f) wait = _slop * (float)_rng.NextDouble();
            if (wait < 0f) return false;
            wait -= Dt;
            return wait < 0f;
        }

        public InputFrame Decide(TaviSurfSimulation tavi, MabelSimulation mabel, DuneHeightfield terrain, GameTuningConfig tuning)
        {
            if (_style == Style.Idle) return default;
            bool newSnap = mabel.SnapIn > _lastSnapIn;
            _seen = mabel.State != _lastState || newSnap ? 0f : _seen + Dt;
            _lastState = mabel.State;
            _lastSnapIn = mabel.SnapIn;
            _tap -= Dt;
            _sinceSwipe += Dt;

            bool swipe = false, tap = false;
            bool air = tavi.Mode == TaviRideMode.Airborne;
            if (_seen < _reaction) { }
            else if (mabel.State == MabelState.Snapping && mabel.SnapIn > 0f)
            {
                float then = Height(tavi, terrain, tuning, mabel.SnapIn);
                if (mabel.IsHighSnap) tap = air && !tavi.IsDiving && then > MabelSimulation.HighBiteBottomMeters - 3f;
                else swipe = mabel.SnapIn < 0.75f && then < MabelSimulation.LowBiteTopMeters + 4f;
            }
            else if (mabel.State == MabelState.Riding) swipe = true;
            else if (_style == Style.Fights && mabel.IsThornUp && mabel.State == MabelState.Arching)
            {
                if (air) tap = !tavi.IsDiving && MabelBossSimulation.DiveWouldHitThorn(tavi, mabel, tuning);
                else swipe = mabel.Leap >= 0.8f && JumpLandsOnBack(tavi, mabel, terrain, tuning);
            }
            else if (!mabel.IsThornUp && mabel.State != MabelState.Snapping) tap = terrain.GetSlope(tavi.X + tavi.Vx * 0.1f) < -0.12f && !tavi.IsDiving && !tavi.IsTucked;

            swipe = Late(swipe && _sinceSwipe > 0.4f && tavi.Mode != TaviRideMode.FacePlantStuck, ref _swipeIn);
            tap = Late(tap, ref _tapIn);
            if (swipe) _sinceSwipe = 0f;
            if (tap && _tap < -0.1f) _tap = 0.1f;
            return new InputFrame { IsHolding = _tap > 0f, GustFlickTriggered = swipe };
        }

        private static float Height(TaviSurfSimulation tavi, DuneHeightfield terrain, GameTuningConfig tuning, float seconds)
        {
            if (tavi.Mode != TaviRideMode.Airborne) return 0f;
            float x = tavi.X, y = tavi.Y, vx = tavi.Vx, vy = tavi.Vy;
            for (float t = 0f; t < seconds; t += Dt)
            {
                TaviSurfSimulation.StepFlight(ref x, ref y, ref vx, ref vy, tavi.IsDiving, 0f, 1f, Dt, tuning);
                if (y <= terrain.GetHeight(x)) return 0f;
            }
            return y - terrain.GetHeight(x);
        }

        private static bool JumpLandsOnBack(TaviSurfSimulation tavi, MabelSimulation mabel, DuneHeightfield terrain, GameTuningConfig tuning)
        {
            float x = tavi.X, y = tavi.Y, vx = tavi.Vx * tuning.swipeUpSpeedKeep, vy = Mathf.Max(0f, tavi.Vy) * 0.5f + tuning.gustUpSpeed * tavi.SwipeStrength;
            float start = mabel.ArchStartX;
            for (float t = 0f; t < 1.4f; t += Dt)
            {
                TaviSurfSimulation.StepFlight(ref x, ref y, ref vx, ref vy, false, 0f, 1f, Dt, tuning);
                start += (vx - 34f) * Dt;
                float u = (x - start) / mabel.ArchWidth;
                if (vy > 25f || u < 0.03f || u > 0.97f) continue;
                float back = mabel.ArchBaseY + mabel.ArchPeakHeight * Mathf.Sin(Mathf.PI * u);
                if (y <= back) return y >= back - 6f;
            }
            return false;
        }
    }
}
