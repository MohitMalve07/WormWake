using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Flat zero-GC snapshot of permanent upgrades plus equipped board modifiers for a single run.
    /// </summary>
    public struct RunProgressionModifiers
    {
        public int MaxCanteens;
        public float DewMagnetMeters;
        /// <summary>0.1 = momentum fades 10% slower.</summary>
        public float MomentumLastsBonus;
        public float SlamSplashBonusMeters;
        public float CleanLandingAngleBonusDeg;
        public float CleanLandingBonusMultiplier;
        public float GustLiftMultiplier;
        /// <summary>Swipes up per flight on top of the one everybody has.</summary>
        public int ExtraGusts;
        public float WormRideExtraSeconds;
        public float GravityScale;
        public float SpeedAccelScale;
        public float SlamPowerScale;
        public float TeethDistanceMeters;

        public static RunProgressionModifiers Compute(
            GameTuningConfig tuning,
            BoardConfig board,
            WormWakeSaveData save)
        {
            int baseCanteens = tuning != null ? tuning.startingCanteens : 3;
            float baseTeethDistance = tuning != null ? tuning.wakeTeethDistance : 70f;

            int magnetLv = save != null ? save.GetUpgradeLevel(UpgradeType.DewMagnet) : 0;
            int waxLv = save != null ? save.GetUpgradeLevel(UpgradeType.BoardWax) : 0;
            int canteenLv = save != null ? save.GetUpgradeLevel(UpgradeType.Canteens) : 0;
            int slamLv = save != null ? save.GetUpgradeLevel(UpgradeType.SlamPower) : 0;
            int softKneesLv = save != null ? save.GetUpgradeLevel(UpgradeType.SoftKnees) : 0;
            int gustLv = save != null ? save.GetUpgradeLevel(UpgradeType.GustLift) : 0;
            int stickyLv = save != null ? save.GetUpgradeLevel(UpgradeType.StickyBoots) : 0;

            int boardCanteenDelta = board != null ? board.startingCanteensDelta : 0;
            float boardTeethOverride = board != null ? board.teethDistanceOverrideMeters : 0f;
            int maxCanteens = Mathf.Max(1, baseCanteens + canteenLv + boardCanteenDelta);
            if (board != null && board.maxCanteensCap > 0)
            {
                maxCanteens = Mathf.Min(maxCanteens, board.maxCanteensCap);
            }

            return new RunProgressionModifiers
            {
                MaxCanteens = maxCanteens,
                DewMagnetMeters = magnetLv * 6f,
                MomentumLastsBonus = waxLv * 0.10f,
                SlamSplashBonusMeters = slamLv * 10f,
                CleanLandingAngleBonusDeg = (softKneesLv * 2f) + (board != null ? board.cleanAngleDeltaDeg : 0f),
                CleanLandingBonusMultiplier = board != null ? board.cleanBonusMultiplier : 1f,
                GustLiftMultiplier = 1f + gustLv * 0.10f,
                WormRideExtraSeconds = stickyLv * 0.5f,
                GravityScale = board != null ? board.gravityScale : 1f,
                SpeedAccelScale = board != null ? board.speedAccelScale : 1f,
                SlamPowerScale = board != null ? board.slamPowerScale : 1f,
                TeethDistanceMeters = boardTeethOverride > 0f ? boardTeethOverride : baseTeethDistance
            };
        }
    }
}
