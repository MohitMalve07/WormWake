using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pure C# simulation of WormWake's Phase 2 core reward loop:
    /// Wake dew payouts, Flow stages (Still/Breeze/Gale/Storm), Slam chains,
    /// Named Tricks, Worm Ride relics, Golden Hour, and earned Oasis healing.
    /// </summary>
    public class FlowAndRewardSimulation
    {
        private static readonly string[] GoldsandRelicIds =
        {
            "relic_anchor", "relic_compass", "relic_spyglass", "relic_helm", "relic_bottle", "relic_bell",
            "relic_teapot", "relic_kettle", "relic_ladle", "relic_mug", "relic_clock", "relic_spoon"
        };

        private const float FirstRelicDelaySeconds = 0.35f;
        private const float ToothFairyCooldownSeconds = 5f;

        private DewAccumulator _dewAccumulator;
        private float _lastToothFairyTime = -100f;
        private float _runTime;
        private int _runRelicSpawnOffset;
        private readonly List<string> _relicPool = new List<string>(64);

        public int CleanMoves { get; private set; }
        public int CleanMovesSinceLastOasis { get; private set; }
        public FlowStage Stage { get; private set; } = FlowStage.Still;
        public FlowStage BestFlowStage { get; private set; } = FlowStage.Still;
        public int FlowMultiplier => (int)Stage + 1;
        public bool HasActiveFlow => CleanMoves > 0;

        public int RunDew { get; private set; }
        public float DailyDewMultiplier { get; set; } = 1f;
        public float DailyTeethDewMultiplier { get; set; } = 1f;
        public float SecondsInSafe { get; private set; }
        public float SecondsInRumble { get; private set; }
        public float SecondsInTeeth { get; private set; }
        public int TricksAwardedCount { get; private set; }
        public int DentalWorkCount { get; private set; }
        public int ThreaderCount { get; private set; }
        public int MaxRelicsSavedInSingleRide { get; private set; }
        public int TotalWormRidesCompleted { get; private set; }

        public readonly List<string> UnsavedWormRideRelics = new List<string>(8);
        public readonly List<string> SavedRunRelics = new List<string>(16);
        public readonly List<string> LastLostWormRideRelics = new List<string>(8);
        public float WormRideRelicTimer { get; private set; }
        public int WormRideRelicCounter { get; private set; }

        public bool IsGoldenHourActive { get; private set; }
        public float GoldenHourCooldown { get; private set; }
        public float GoldenHourRemaining { get; private set; }

        public event Action<FlowStage, int> OnFlowChanged;
        public event Action<int> OnDewChanged;
        public event Action<TrickType, int> OnTrickAwarded;
        public event Action<string, int> OnWormRideRelicSpawned;
        public event Action<string> OnRelicSaved;
        public event Action<bool> OnGoldenHourStateChanged;

        public void Reset(GameTuningConfig tuning)
        {
            _dewAccumulator.Reset();
            _lastToothFairyTime = -100f;
            _runTime = 0f;

            CleanMoves = 0;
            CleanMovesSinceLastOasis = 0;
            Stage = FlowStage.Still;
            BestFlowStage = FlowStage.Still;

            RunDew = 0;
            DailyDewMultiplier = 1f;
            DailyTeethDewMultiplier = 1f;
            SecondsInSafe = 0f;
            SecondsInRumble = 0f;
            SecondsInTeeth = 0f;
            TricksAwardedCount = 0;
            DentalWorkCount = 0;
            ThreaderCount = 0;
            MaxRelicsSavedInSingleRide = 0;
            TotalWormRidesCompleted = 0;

            UnsavedWormRideRelics.Clear();
            SavedRunRelics.Clear();
            LastLostWormRideRelics.Clear();
            WormRideRelicTimer = 0f;
            WormRideRelicCounter = 0;
            _runRelicSpawnOffset = 0;
            _relicPool.Clear();

            IsGoldenHourActive = false;
            GoldenHourCooldown = tuning != null ? tuning.goldenHourIntervalSeconds : 60f;
            GoldenHourRemaining = 0f;
        }

        public void RegisterCleanMove(GameTuningConfig tuning)
        {
            CleanMoves++;
            CleanMovesSinceLastOasis++;
            UpdateFlowStage(tuning);
        }

        public void HandlePlainLanding()
        {
            // Plain landings preserve Flow without adding or removing progress (GDD p. 5).
        }

        public void HandleFacePlant(GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            CleanMoves = kiteMods.HasSilkScarf ? CleanMoves / 2 : 0;
            UpdateFlowStage(tuning);
        }

        public void HandleHit(GameTuningConfig tuning)
        {
            CleanMoves = 0;
            UpdateFlowStage(tuning);
        }

        public void ConfigureRelicPool(RelicConfig[] catalog, IReadOnlyList<string> ownedIds, string wantedCategory)
        {
            _relicPool.Clear();
            if (catalog == null || catalog.Length == 0) return;

            var moodUnowned = new List<string>(8);
            var unowned = new List<string>(60);
            var owned = new List<string>(60);

            for (int i = 0; i < catalog.Length; i++)
            {
                var r = catalog[i];
                if (r == null || string.IsNullOrEmpty(r.relicId)) continue;
                bool isOwned = ownedIds != null && ContainsString(ownedIds, r.relicId);
                bool matchesMood = !string.IsNullOrEmpty(wantedCategory)
                    && string.Equals(r.category, wantedCategory, StringComparison.OrdinalIgnoreCase);

                if (!isOwned && matchesMood) moodUnowned.Add(r.relicId);
                else if (!isOwned) unowned.Add(r.relicId);
                else owned.Add(r.relicId);
            }

            _relicPool.AddRange(moodUnowned);
            _relicPool.AddRange(unowned);
            _relicPool.AddRange(owned);
        }

        private static bool ContainsString(IReadOnlyList<string> list, string target)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == target) return true;
            return false;
        }

        public int RecoverLostWormRideRelics()
        {
            int count = LastLostWormRideRelics.Count;
            if (count == 0) return 0;
            SavedRunRelics.AddRange(LastLostWormRideRelics);
            LastLostWormRideRelics.Clear();
            return count;
        }

        public int StepWake(float dt, WakeZone zone, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            _runTime += dt;
            switch (zone)
            {
                case WakeZone.Safe: SecondsInSafe += dt; break;
                case WakeZone.Rumble: SecondsInRumble += dt; break;
                case WakeZone.Teeth: SecondsInTeeth += dt; break;
            }

            // GDD p. 5: With no Flow, the Wake pays nothing.
            if (!HasActiveFlow || tuning == null) return 0;

            float baseRate;
            float zoneMult = DailyDewMultiplier;
            switch (zone)
            {
                case WakeZone.Rumble:
                    baseRate = kiteMods.HasDewCatcher
                        ? tuning.wakeTeethDewPerSec * 0.5f
                        : tuning.wakeRumbleDewPerSec;
                    break;
                case WakeZone.Teeth:
                    baseRate = tuning.wakeTeethDewPerSec;
                    zoneMult *= DailyTeethDewMultiplier;
                    break;
                default:
                    baseRate = 0f;
                    break;
            }

            if (baseRate <= 0f) return 0;

            int gained = _dewAccumulator.Add(baseRate * dt, FlowMultiplier * kiteMods.DewMultiplier * zoneMult);
            if (gained > 0)
            {
                RunDew += gained;
                OnDewChanged?.Invoke(RunDew);
            }
            return gained;
        }

        public int AwardPickupDew(int baseDew, RunKiteModifiers kiteMods)
        {
            if (baseDew <= 0) return 0;
            int gained = _dewAccumulator.Add(baseDew, FlowMultiplier * kiteMods.DewMultiplier * DailyDewMultiplier);
            if (gained > 0)
            {
                RunDew += gained;
                OnDewChanged?.Invoke(RunDew);
            }
            return gained;
        }

        public int StealDew(int amount)
        {
            if (amount <= 0) return 0;
            int stolen = Mathf.Min(RunDew, amount);
            if (stolen > 0)
            {
                RunDew -= stolen;
                OnDewChanged?.Invoke(RunDew);
            }
            return stolen;
        }

        public int AwardSlam(int chainIndex, WakeZone zone, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            RegisterCleanMove(tuning);

            int basePay = 2 * Mathf.Max(1, chainIndex);
            int gained = _dewAccumulator.Add(basePay, FlowMultiplier * kiteMods.DewMultiplier * DailyDewMultiplier);
            if (gained > 0)
            {
                RunDew += gained;
                OnDewChanged?.Invoke(RunDew);
            }

            if (chainIndex == 5)
            {
                AwardTrick(TrickType.AirMail, tuning, kiteMods);
            }

            if (zone == WakeZone.Teeth)
            {
                AwardTrick(TrickType.DentalWork, tuning, kiteMods);
            }

            return gained;
        }

        public int AwardTrick(TrickType trick, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            int baseDew = GetTrickBaseDew(trick);
            RegisterCleanMove(tuning);

            int gained = _dewAccumulator.Add(baseDew, FlowMultiplier * kiteMods.DewMultiplier * DailyDewMultiplier);
            if (gained > 0)
            {
                RunDew += gained;
                OnDewChanged?.Invoke(RunDew);
            }

            TricksAwardedCount++;
            if (trick == TrickType.DentalWork) DentalWorkCount++;
            else if (trick == TrickType.Threader) ThreaderCount++;
            OnTrickAwarded?.Invoke(trick, gained);
            return gained;
        }

        public void EvaluateToothFairyTransition(
            WakeZone previousZone,
            WakeZone newZone,
            int currentCanteens,
            GameTuningConfig tuning,
            RunKiteModifiers kiteMods,
            float runTime)
        {
            if (previousZone == WakeZone.Teeth
                && newZone != WakeZone.Teeth
                && currentCanteens == 1
                && runTime - _lastToothFairyTime >= ToothFairyCooldownSeconds)
            {
                _lastToothFairyTime = runTime;
                AwardTrick(TrickType.ToothFairy, tuning, kiteMods);
            }
        }

        public void BeginWormRide()
        {
            UnsavedWormRideRelics.Clear();
            WormRideRelicCounter = 0;
            WormRideRelicTimer = FirstRelicDelaySeconds;
        }

        public bool StepWormRideRelics(float dt, GameTuningConfig tuning)
        {
            WormRideRelicTimer -= dt;
            if (WormRideRelicTimer > 0f) return false;

            float interval = tuning != null ? Mathf.Max(0.25f, tuning.wormRideRelicInterval) : 1.2f;
            WormRideRelicTimer += interval;

            int rarityTier = Mathf.Min(4, 1 + WormRideRelicCounter);
            string relicId = _relicPool.Count > 0
                ? _relicPool[(_runRelicSpawnOffset + WormRideRelicCounter) % _relicPool.Count]
                : GoldsandRelicIds[(_runRelicSpawnOffset + WormRideRelicCounter) % GoldsandRelicIds.Length];
            WormRideRelicCounter++;
            UnsavedWormRideRelics.Add(relicId);
            OnWormRideRelicSpawned?.Invoke(relicId, rarityTier);
            return true;
        }

        public int CompleteWormRideSafe(float rideTimeRemaining, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            int count = UnsavedWormRideRelics.Count;
            int poolLen = _relicPool.Count > 0 ? _relicPool.Count : GoldsandRelicIds.Length;
            _runRelicSpawnOffset = (_runRelicSpawnOffset + count) % poolLen;
            if (count > MaxRelicsSavedInSingleRide) MaxRelicsSavedInSingleRide = count;
            for (int i = 0; i < count; i++)
            {
                string id = UnsavedWormRideRelics[i];
                SavedRunRelics.Add(id);
                OnRelicSaved?.Invoke(id);
            }
            UnsavedWormRideRelics.Clear();
            TotalWormRidesCompleted++;

            if (rideTimeRemaining <= 0.5f)
            {
                AwardTrick(TrickType.LastStop, tuning, kiteMods);
            }
            return count;
        }

        public int FailWormRideDive()
        {
            int lost = UnsavedWormRideRelics.Count;
            LastLostWormRideRelics.Clear();
            LastLostWormRideRelics.AddRange(UnsavedWormRideRelics);
            UnsavedWormRideRelics.Clear();
            return lost;
        }

        public void StepGoldenHour(float dt, GameTuningConfig tuning)
        {
            if (tuning == null) return;

            if (IsGoldenHourActive)
            {
                GoldenHourRemaining -= dt;
                if (GoldenHourRemaining <= 0f)
                {
                    IsGoldenHourActive = false;
                    GoldenHourRemaining = 0f;
                    GoldenHourCooldown = tuning.goldenHourIntervalSeconds;
                    OnGoldenHourStateChanged?.Invoke(false);
                }
            }
            else
            {
                GoldenHourCooldown -= dt;
                if (GoldenHourCooldown <= 0f)
                {
                    ForceStartGoldenHour(tuning.goldenHourDurationSeconds);
                }
            }
        }

        public void ForceStartGoldenHour(float durationSeconds)
        {
            IsGoldenHourActive = true;
            GoldenHourRemaining = Mathf.Max(0.1f, durationSeconds);
            OnGoldenHourStateChanged?.Invoke(true);
        }

        public bool TryOasisHeal(TaviSurfSimulation tavi, GameTuningConfig tuning)
        {
            int required = tuning != null ? tuning.oasisHealMovesRequired : 5;
            bool earned = CleanMovesSinceLastOasis >= required;
            CleanMovesSinceLastOasis = 0;

            if (earned && tavi != null && tavi.Canteens < tavi.MaxCanteens)
            {
                tavi.RefillCanteen(1);
                return true;
            }
            return false;
        }

        private void UpdateFlowStage(GameTuningConfig tuning)
        {
            int breeze = tuning != null ? tuning.flowBreezeThreshold : 3;
            int gale = tuning != null ? tuning.flowGaleThreshold : 6;
            int storm = tuning != null ? tuning.flowStormThreshold : 9;

            FlowStage nextStage;
            if (CleanMoves >= storm) nextStage = FlowStage.Storm;
            else if (CleanMoves >= gale) nextStage = FlowStage.Gale;
            else if (CleanMoves >= breeze) nextStage = FlowStage.Breeze;
            else nextStage = FlowStage.Still;

            Stage = nextStage;
            if (nextStage > BestFlowStage) BestFlowStage = nextStage;
            OnFlowChanged?.Invoke(Stage, CleanMoves);
        }

        private static int GetTrickBaseDew(TrickType trick)
        {
            switch (trick)
            {
                case TrickType.AirMail: return 12;
                case TrickType.DentalWork: return 8;
                case TrickType.Threader: return 6;
                case TrickType.Express: return 6;
                case TrickType.LastStop: return 10;
                case TrickType.ToothFairy: return 10;
                default: return 6;
            }
        }
    }
}
