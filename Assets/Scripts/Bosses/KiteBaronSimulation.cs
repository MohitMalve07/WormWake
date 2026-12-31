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
        Leaving,
        SwoopWarning,
        Swooping
    }

    /// <summary>
    /// Pure C# simulation for Boss 2: The Kite Baron (8,500 m, GDD p. 9).
    /// Bounce off his escort birds/Scuttles and pop all 4 white knots holding his magenta kite.
    /// After every chance, taken or not, he swoops through the air: stay low, or be far above him.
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
        public const float SwoopWarnSeconds = 0.6f;
        private const float SwoopSeconds = 0.55f;
        private const float SwoopFromGapMeters = 78f;
        private const float SwoopToGapMeters = -150f;
        /// <summary>Beyond the right edge of the screen, where he comes back in.</summary>
        private const float ReturnGapMeters = 215f;
        private const float SwoopReachMeters = 20f;
        private const float SwoopTopMeters = 62f;
        private const float LeaveSeconds = 1.2f;
        private const float LeaveGapMeters = 260f;
        private const float FarGapMeters = 96f;
        private const float ReachGapMeters = 20f;
        private const float GapSpeed = 180f;
        private const float KnotRadius = 44f;

        private float _hoverClock;
        private float _gap = FarGapMeters;
        private float _encounterSeconds;
        private float _height;
        private bool _swoopSpent;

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

        public bool IsSwooping => Phase == KiteBaronPhase.SwoopWarning || Phase == KiteBaronPhase.Swooping;

        public event Action<int, int> OnKnotPopped;
        public event Action OnDefeated;
        public event Action OnLeft;

        private float TargetGap
        {
            get
            {
                if (Phase == KiteBaronPhase.Leaving) return LeaveGapMeters;
                if (Phase == KiteBaronPhase.SwoopWarning) return SwoopFromGapMeters;
                return IsKnotVulnerable ? ReachGapMeters : FarGapMeters;
            }
        }

        public bool IsKnotTouching(float taviX, float taviY)
        {
            float dx = taviX - WorldX;
            float dy = (taviY + 12f) - WorldY;
            return dx * dx + dy * dy <= KnotRadius * KnotRadius;
        }

        /// <summary>True once per swoop, if he flies through a Tavi who is up in the air.</summary>
        public bool TrySwoopHit(float taviHeight)
        {
            if (Phase != KiteBaronPhase.Swooping || _swoopSpent || Mathf.Abs(_gap) > SwoopReachMeters || taviHeight < MabelSimulation.HighBiteBottomMeters || taviHeight > SwoopTopMeters) return false;
            return _swoopSpent = true;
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
            _height = 62f;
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
            _gap = Phase == KiteBaronPhase.Swooping
                ? Mathf.Lerp(SwoopToGapMeters, SwoopFromGapMeters, PhaseTimer / SwoopSeconds)
                : Mathf.MoveTowards(_gap, TargetGap, GapSpeed * dt);
            _height = Mathf.MoveTowards(_height, IsSwooping ? 44f : 62f, 60f * dt);
            WorldX = taviX + _gap;
            float gy = terrain != null ? terrain.GetHeight(WorldX) : 0f;
            WorldY = gy + _height + Mathf.Sin(_hoverClock * 2.2f) * 8f;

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

            if (_encounterSeconds >= MaxEncounterSeconds && !IsKnotVulnerable && !IsSwooping)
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
                    Phase = KiteBaronPhase.SwoopWarning;
                    PhaseTimer = SwoopWarnSeconds;
                    break;
                case KiteBaronPhase.SwoopWarning:
                    Phase = KiteBaronPhase.Swooping;
                    PhaseTimer = SwoopSeconds;
                    _swoopSpent = false;
                    break;
                case KiteBaronPhase.Swooping:
                    _gap = ReturnGapMeters;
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
