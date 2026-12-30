using System;
using UnityEngine;

namespace WormWake
{
    public enum KiteBaronPhase
    {
        Inactive,
        Hovering,
        Warning,
        Vulnerable,
        HitStagger,
        Defeated,
        Leaving
    }

    /// <summary>
    /// Pure C# simulation for Boss 2: The Kite Baron (8,500 m, GDD p. 9).
    /// Bounce off his escort birds/Scuttles and pop all 4 white knots holding his magenta kite.
    /// </summary>
    public class KiteBaronSimulation
    {
        public const int RequiredKnots = 4;
        public const float HoverSeconds = 1.8f;
        public const float WarningFlashSeconds = 0.5f;
        public const float VulnerableSeconds = 2.0f;
        public const float StaggerSeconds = 0.45f;
        public const float BirdSupplyInterval = 2.2f;
        /// <summary>Seconds an unbeaten boss stays before leaving with no reward.</summary>
        public const float MaxEncounterSeconds = 60f;
        private const float LeaveSeconds = 1.2f;
        private const float LeaveGapMeters = 260f;
        private const float FarGapMeters = 96f;
        private const float ReachGapMeters = 20f;
        private const float GapSpeed = 180f;
        private const float KnotRadius = 44f;

        private float _hoverClock;
        private float _gap = FarGapMeters;
        private float _encounterSeconds;

        public KiteBaronPhase Phase { get; private set; } = KiteBaronPhase.Inactive;
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public int KnotsPopped { get; private set; }
        public int MaxKnots => RequiredKnots;
        public float HealthNormalized => 1f - Mathf.Clamp01(KnotsPopped / (float)RequiredKnots);
        public float PhaseTimer { get; private set; }
        public float BirdSupplyTimer { get; private set; }
        public bool IsActive => Phase != KiteBaronPhase.Inactive && Phase != KiteBaronPhase.Defeated;
        public bool IsKnotVulnerable => Phase == KiteBaronPhase.Warning || Phase == KiteBaronPhase.Vulnerable;

        public event Action<int, int> OnKnotPopped;
        public event Action OnDefeated;
        public event Action OnLeft;

        private float TargetGap
        {
            get
            {
                if (Phase == KiteBaronPhase.Leaving) return LeaveGapMeters;
                return IsKnotVulnerable ? ReachGapMeters : FarGapMeters;
            }
        }

        public bool IsKnotTouching(float taviX, float taviY)
        {
            float dx = taviX - WorldX;
            float dy = (taviY + 12f) - WorldY;
            return dx * dx + dy * dy <= KnotRadius * KnotRadius;
        }

        public void Reset()
        {
            Phase = KiteBaronPhase.Inactive;
            KnotsPopped = 0;
            PhaseTimer = 0f;
            BirdSupplyTimer = BirdSupplyInterval;
            _hoverClock = 0f;
        }

        public void FinishDefeatTransition()
        {
            if (Phase == KiteBaronPhase.Defeated) Phase = KiteBaronPhase.Inactive;
        }

        public void StartEncounter(float taviX, DuneHeightfield terrain)
        {
            KnotsPopped = 0;
            Phase = KiteBaronPhase.Hovering;
            PhaseTimer = HoverSeconds;
            BirdSupplyTimer = 1.0f;
            _hoverClock = 0f;
            _encounterSeconds = 0f;
            _gap = FarGapMeters;
            WorldX = taviX + _gap;
            float gy = terrain != null ? terrain.GetHeight(WorldX) : 0f;
            WorldY = gy + 66f;
        }

        public void ForceVulnerableForTest()
        {
            if (Phase == KiteBaronPhase.Inactive) return;
            Phase = KiteBaronPhase.Vulnerable;
            PhaseTimer = VulnerableSeconds;
            _gap = ReachGapMeters;
        }

        public void Step(float dt, float taviX, DuneHeightfield terrain, out bool requestBird)
        {
            requestBird = false;
            if (!IsActive) return;

            _hoverClock += dt;
            // Ease the gap to Tavi, not a world position, so top speed can never outrun or lag the boss.
            _encounterSeconds += dt;
            _gap = Mathf.MoveTowards(_gap, TargetGap, GapSpeed * dt);
            WorldX = taviX + _gap;
            float gy = terrain != null ? terrain.GetHeight(WorldX) : 0f;
            WorldY = gy + 62f + Mathf.Sin(_hoverClock * 2.2f) * 8f;

            if (Phase == KiteBaronPhase.Leaving)
            {
                PhaseTimer -= dt;
                if (PhaseTimer <= 0f)
                {
                    Phase = KiteBaronPhase.Inactive;
                    OnLeft?.Invoke();
                }
                return;
            }

            if (_encounterSeconds >= MaxEncounterSeconds && !IsKnotVulnerable)
            {
                Phase = KiteBaronPhase.Leaving;
                PhaseTimer = LeaveSeconds;
                return;
            }

            BirdSupplyTimer -= dt;
            if (BirdSupplyTimer <= 0f)
            {
                BirdSupplyTimer = BirdSupplyInterval;
                requestBird = true;
            }

            PhaseTimer -= dt;
            if (PhaseTimer > 0f) return;

            switch (Phase)
            {
                case KiteBaronPhase.Hovering:
                    Phase = KiteBaronPhase.Warning;
                    PhaseTimer = WarningFlashSeconds;
                    break;
                case KiteBaronPhase.Warning:
                    Phase = KiteBaronPhase.Vulnerable;
                    PhaseTimer = VulnerableSeconds;
                    break;
                case KiteBaronPhase.Vulnerable:
                case KiteBaronPhase.HitStagger:
                    Phase = KiteBaronPhase.Hovering;
                    PhaseTimer = HoverSeconds;
                    break;
            }
        }

        public bool TryPopKnot()
        {
            if (!IsKnotVulnerable) return false;
            KnotsPopped = Mathf.Min(RequiredKnots, KnotsPopped + 1);
            OnKnotPopped?.Invoke(KnotsPopped, RequiredKnots);

            if (KnotsPopped >= RequiredKnots)
            {
                Phase = KiteBaronPhase.Defeated;
                PhaseTimer = 1.2f;
                OnDefeated?.Invoke();
            }
            else
            {
                Phase = KiteBaronPhase.HitStagger;
                PhaseTimer = StaggerSeconds;
            }
            return true;
        }
    }
}
