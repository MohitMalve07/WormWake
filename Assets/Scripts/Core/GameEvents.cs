using System;

namespace WormWake
{
    /// <summary>
    /// Centralized static event bus decoupling simulation, VFX, audio, and UI presenters.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<GameState> OnGameStateChanged;
        public static event Action<bool> OnRunStarted;
        public static event Action<int, int, int> OnRunEnded;
        public static event Action<WakeZone> OnWakeZoneChanged;
        public static event Action<FlowStage, int> OnFlowChanged;
        public static event Action<LandingOutcome> OnLandingResolved;
        public static event Action<int, int> OnSlam;
        public static event Action<TrickType, int> OnTrickAwarded;
        public static event Action<int, int> OnCanteensChanged;
        public static event Action<int> OnDewChanged;
        public static event Action<string> OnRelicCollected;
        public static event Action<KiteType> OnKiteSelected;
        public static event Action<RegionId> OnRegionChanged;
        public static event Action<BossType> OnBossEncounterStarted;
        public static event Action<BossType> OnBossDefeated;

        public static void RaiseGameStateChanged(GameState state) => OnGameStateChanged?.Invoke(state);
        public static void RaiseRunStarted(bool isDaily) => OnRunStarted?.Invoke(isDaily);
        public static void RaiseRunEnded(int distanceMeters, int dewEarned, int relicsSaved) =>
            OnRunEnded?.Invoke(distanceMeters, dewEarned, relicsSaved);
        public static void RaiseWakeZoneChanged(WakeZone zone) => OnWakeZoneChanged?.Invoke(zone);
        public static void RaiseFlowChanged(FlowStage stage, int cleanCount) => OnFlowChanged?.Invoke(stage, cleanCount);
        public static void RaiseLandingResolved(LandingOutcome outcome) => OnLandingResolved?.Invoke(outcome);
        public static void RaiseSlam(int chainIndex, int dewAwarded) => OnSlam?.Invoke(chainIndex, dewAwarded);
        public static void RaiseTrickAwarded(TrickType trick, int dewAwarded) => OnTrickAwarded?.Invoke(trick, dewAwarded);
        public static void RaiseCanteensChanged(int current, int max) => OnCanteensChanged?.Invoke(current, max);
        public static void RaiseDewChanged(int runDew) => OnDewChanged?.Invoke(runDew);
        public static void RaiseRelicCollected(string relicId) => OnRelicCollected?.Invoke(relicId);
        public static void RaiseKiteSelected(KiteType kite) => OnKiteSelected?.Invoke(kite);
        public static void RaiseRegionChanged(RegionId region) => OnRegionChanged?.Invoke(region);
        public static void RaiseBossEncounterStarted(BossType boss) => OnBossEncounterStarted?.Invoke(boss);
        public static void RaiseBossDefeated(BossType boss) => OnBossDefeated?.Invoke(boss);

        public static void ClearAllListeners()
        {
            OnGameStateChanged = null;
            OnRunStarted = null;
            OnRunEnded = null;
            OnWakeZoneChanged = null;
            OnFlowChanged = null;
            OnLandingResolved = null;
            OnSlam = null;
            OnTrickAwarded = null;
            OnCanteensChanged = null;
            OnDewChanged = null;
            OnRelicCollected = null;
            OnKiteSelected = null;
            OnRegionChanged = null;
            OnBossEncounterStarted = null;
            OnBossDefeated = null;
        }
    }
}
