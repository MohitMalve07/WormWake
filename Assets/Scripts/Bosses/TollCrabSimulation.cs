using System;
using UnityEngine;

namespace WormWake
{
    public enum TollCrabPhase
    {
        Inactive,
        Idle,
        ClawWarning,
        ClawOpen,
        ClawStrike,
        HitStagger,
        Defeated,
        Leaving
    }

    /// <summary>
    /// Pure C# simulation for Boss 1: The Toll Crab (5,000 m).
    /// Four slams on its opening claw crack the tower shell and defeat it (GDD p. 9).
    /// </summary>
    public class TollCrabSimulation
    {
        public const int RequiredHits = 4;
        public const float IdleSeconds = 2.0f;
        public const float WarningFlashSeconds = 0.5f;
        public const float ClawOpenSeconds = 1.6f;
        public const float StrikeSeconds = 0.4f;
        public const float StaggerSeconds = 0.45f;
        public const float ScuttleSupplyInterval = 2.6f;
        /// <summary>Seconds an unbeaten boss stays before leaving with no reward.</summary>
        public const float MaxEncounterSeconds = 60f;
        private const float LeaveSeconds = 1.2f;
        private const float LeaveGapMeters = 260f;
        private const float FarGapMeters = 104f;
        private const float ReachGapMeters = 50f;
        private const float GapSpeed = 150f;
        private const float ClawOffsetX = -34f;
        private const float ClawOffsetY = 34f;
        private const float ClawRadius = 34f;

        private float _gap = FarGapMeters;
        private float _encounterSeconds;

        public TollCrabPhase Phase { get; private set; } = TollCrabPhase.Inactive;
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public int HitsTaken { get; private set; }
        public int MaxHits => RequiredHits;
        public float HealthNormalized => 1f - Mathf.Clamp01(HitsTaken / (float)RequiredHits);
        public float PhaseTimer { get; private set; }
        public float ScuttleSupplyTimer { get; private set; }
        public bool IsActive => Phase != TollCrabPhase.Inactive && Phase != TollCrabPhase.Defeated;
        public bool IsClawVulnerable => Phase == TollCrabPhase.ClawWarning || Phase == TollCrabPhase.ClawOpen;

        public event Action<int, int> OnTowerCracked;
        public event Action OnDefeated;
        public event Action OnLeft;

        public float ClawX => WorldX + ClawOffsetX;
        public float ClawY => WorldY + ClawOffsetY;

        private float TargetGap
        {
            get
            {
                if (Phase == TollCrabPhase.Leaving) return LeaveGapMeters;
                return IsClawVulnerable || Phase == TollCrabPhase.ClawStrike ? ReachGapMeters : FarGapMeters;
            }
        }

        public bool IsClawTouching(float taviX, float taviY)
        {
            float dx = taviX - ClawX;
            float dy = (taviY + 10f) - ClawY;
            return dx * dx + dy * dy <= ClawRadius * ClawRadius;
        }

        public void Reset()
        {
            Phase = TollCrabPhase.Inactive;
            HitsTaken = 0;
            PhaseTimer = 0f;
            ScuttleSupplyTimer = ScuttleSupplyInterval;
        }

        public void FinishDefeatTransition()
        {
            if (Phase == TollCrabPhase.Defeated) Phase = TollCrabPhase.Inactive;
        }

        public void StartEncounter(float taviX, DuneHeightfield terrain)
        {
            HitsTaken = 0;
            Phase = TollCrabPhase.Idle;
            PhaseTimer = IdleSeconds;
            ScuttleSupplyTimer = 1.2f;
            _encounterSeconds = 0f;
            _gap = FarGapMeters;
            WorldX = taviX + _gap;
            WorldY = terrain != null ? terrain.GetHeight(WorldX) : 0f;
        }

        public void ForceOpenClawForTest()
        {
            if (Phase == TollCrabPhase.Inactive) return;
            Phase = TollCrabPhase.ClawOpen;
            PhaseTimer = ClawOpenSeconds;
            _gap = ReachGapMeters;
        }

        public void Step(float dt, float taviX, DuneHeightfield terrain, out bool requestSupplyScuttle)
        {
            requestSupplyScuttle = false;
            if (!IsActive) return;

            // Ease the gap to Tavi, not a world position, so top speed can never outrun or lag the boss.
            _encounterSeconds += dt;
            _gap = Mathf.MoveTowards(_gap, TargetGap, GapSpeed * dt);
            WorldX = taviX + _gap;
            WorldY = terrain != null ? terrain.GetHeight(WorldX) : 0f;

            if (Phase == TollCrabPhase.Leaving)
            {
                PhaseTimer -= dt;
                if (PhaseTimer <= 0f)
                {
                    Phase = TollCrabPhase.Inactive;
                    OnLeft?.Invoke();
                }
                return;
            }

            if (_encounterSeconds >= MaxEncounterSeconds && !IsClawVulnerable)
            {
                Phase = TollCrabPhase.Leaving;
                PhaseTimer = LeaveSeconds;
                return;
            }

            ScuttleSupplyTimer -= dt;
            if (ScuttleSupplyTimer <= 0f)
            {
                ScuttleSupplyTimer = ScuttleSupplyInterval;
                requestSupplyScuttle = true;
            }

            PhaseTimer -= dt;
            if (PhaseTimer > 0f) return;

            switch (Phase)
            {
                case TollCrabPhase.Idle:
                    Phase = TollCrabPhase.ClawWarning;
                    PhaseTimer = WarningFlashSeconds;
                    break;
                case TollCrabPhase.ClawWarning:
                    Phase = TollCrabPhase.ClawOpen;
                    PhaseTimer = ClawOpenSeconds;
                    break;
                case TollCrabPhase.ClawOpen:
                    Phase = TollCrabPhase.ClawStrike;
                    PhaseTimer = StrikeSeconds;
                    break;
                case TollCrabPhase.ClawStrike:
                case TollCrabPhase.HitStagger:
                    Phase = TollCrabPhase.Idle;
                    PhaseTimer = IdleSeconds;
                    break;
            }
        }

        public bool TryRegisterClawSlam()
        {
            if (!IsClawVulnerable) return false;

            HitsTaken = Mathf.Min(RequiredHits, HitsTaken + 1);
            OnTowerCracked?.Invoke(HitsTaken, RequiredHits);

            if (HitsTaken >= RequiredHits)
            {
                Phase = TollCrabPhase.Defeated;
                PhaseTimer = 1.2f;
                OnDefeated?.Invoke();
            }
            else
            {
                Phase = TollCrabPhase.HitStagger;
                PhaseTimer = StaggerSeconds;
            }
            return true;
        }
    }
}
