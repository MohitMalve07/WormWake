using System;
using UnityEngine;

namespace WormWake
{
    public enum MabelBossPhase
    {
        Inactive,
        Active,
        Befriended
    }

    /// <summary>
    /// Boss 3: Mabel herself (12,000 m, GDD p. 9). She bites low (jump it) and high (stay down), then leaps with one of her
    /// three old thorns on her back. Dive onto the thorn to knock it out. The third one makes her a friend.
    /// MabelSimulation moves her; this keeps the score and the clock.
    /// </summary>
    public class MabelBossSimulation
    {
        public const int RequiredThorns = 3;
        public const int MaxSnapsPerRound = 3;
        /// <summary>Like the other bosses: unbeaten after this long, she leaves with no reward.</summary>
        public const float MaxEncounterSeconds = 60f;
        private const float ThornReachMeters = 16f;
        private const float ThornHeightMeters = 16f;

        private float _seconds;
        private bool _thornWasUp;

        public MabelBossPhase Phase { get; private set; } = MabelBossPhase.Inactive;
        public int ThornsPulled { get; private set; }
        public int MissedOpenings { get; private set; }
        public int ThornsRemaining => Mathf.Max(0, RequiredThorns - ThornsPulled);
        public bool IsActive => Phase == MabelBossPhase.Active;
        public float HealthNormalized => 1f - Mathf.Clamp01(ThornsPulled / (float)RequiredThorns);
        /// <summary>She gets angrier with every thorn, and with every chance let go.</summary>
        public int SnapsPerRound => Mathf.Min(MaxSnapsPerRound, 1 + ThornsPulled + MissedOpenings);

        public event Action<int, int> OnThornPulled;
        public event Action OnMabelBefriended;
        public event Action OnLeft;

        public void Reset()
        {
            Phase = MabelBossPhase.Inactive;
            ThornsPulled = MissedOpenings = 0;
            _seconds = 0f;
            _thornWasUp = false;
        }

        public void StartEncounter(MabelSimulation mabel)
        {
            Reset();
            Phase = MabelBossPhase.Active;
            mabel.SetBossLungeCadence(true);
        }

        /// <summary>Call after Tavi and Mabel have moved.</summary>
        public void Step(float dt, TaviSurfSimulation tavi, MabelSimulation mabel, GameTuningConfig tuning)
        {
            if (!IsActive) return;
            _seconds += dt;

            if (IsSlammingThorn(tavi, mabel))
            {
                mabel.PullThorn();
                _thornWasUp = false;
                ThornsPulled++;
                tavi.ApplySlamBounce(tuning);
                OnThornPulled?.Invoke(ThornsPulled, RequiredThorns);
                if (ThornsPulled >= RequiredThorns)
                {
                    Phase = MabelBossPhase.Befriended;
                    mabel.SetBossLungeCadence(false);
                    OnMabelBefriended?.Invoke();
                    return;
                }
            }

            if (_thornWasUp && !mabel.IsThornUp) MissedOpenings++;
            _thornWasUp = mabel.IsThornUp;
            mabel.SnapsPerRound = SnapsPerRound;

            // Never in the middle of a bite or a chance.
            if (_seconds < MaxEncounterSeconds || mabel.State != MabelState.Stalking) return;
            Phase = MabelBossPhase.Inactive;
            mabel.EndFight(tavi.X, tuning);
            OnLeft?.Invoke();
        }

        /// <summary>For the landing marker: would a dive started now end on the thorn?</summary>
        public static bool DiveWouldHitThorn(TaviSurfSimulation tavi, MabelSimulation mabel, GameTuningConfig tuning, float dt = 1f / 60f)
        {
            if (!mabel.IsThornUp || mabel.Leap < 1f || tavi.Mode != TaviRideMode.Airborne) return false;
            float x = 0f, y = tavi.Y, vx = 0f, vy = tavi.IsDiving ? tavi.Vy : TaviSurfSimulation.DiveStartVy(tavi.Vy);
            for (float t = 0f; t < 0.8f && y > mabel.ThornY - ThornHeightMeters; t += dt)
            {
                TaviSurfSimulation.StepFlight(ref x, ref y, ref vx, ref vy, true, 0f, 1f, dt, tuning);
                if (y <= mabel.ThornY + ThornHeightMeters && vy <= 0f)
                    return Mathf.Abs(mabel.ThornX - tavi.X + mabel.ThornDrift * t) <= ThornReachMeters * 0.8f;
            }
            return false;
        }

        /// <summary>Only a dive counts, like on the crab's claw from above. Just riding over the thorn does nothing.</summary>
        private static bool IsSlammingThorn(TaviSurfSimulation tavi, MabelSimulation mabel)
        {
            float dy = tavi.Y - mabel.ThornY;
            return mabel.IsThornUp && mabel.IsArchRideable && mabel.Leap >= 1f
                && tavi.Mode == TaviRideMode.Airborne && tavi.IsDiving && tavi.Vy <= 0f
                && Mathf.Abs(tavi.X - mabel.ThornX) <= ThornReachMeters && dy <= ThornHeightMeters && dy >= -ThornHeightMeters;
        }
    }
}
