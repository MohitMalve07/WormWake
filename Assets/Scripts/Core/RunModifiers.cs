using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    [Flags]
    public enum KiteComboFlags
    {
        None = 0,
        WormTaxi = 1 << 0,
        Meteor = 1 << 1,
        CometPip = 1 << 2
    }

    /// <summary>
    /// Flat zero-GC snapshot of permanent upgrades plus equipped board modifiers for a single run.
    /// </summary>
    public struct RunProgressionModifiers
    {
        public int MaxCanteens;
        public float DewMagnetMeters;
        public float PipDamageMultiplier;
        public float SlamSplashBonusMeters;
        public float CleanLandingAngleBonusDeg;
        public float CleanLandingBonusMultiplier;
        public float GustLiftMultiplier;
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
            int pipLv = save != null ? save.GetUpgradeLevel(UpgradeType.PipsSlingshot) : 0;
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
                PipDamageMultiplier = 1f + pipLv * 0.10f,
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

    /// <summary>
    /// Flat zero-GC snapshot of active in-run kites and their three GDD pair synergies.
    /// </summary>
    public struct RunKiteModifiers
    {
        public bool HasTailwind;
        public bool HasHeavyHeart;
        public bool HasSnakeCharmer;
        public bool HasDewCatcher;
        public bool HasSilkScarf;
        public bool HasHotSand;
        public bool HasFoxFire;
        public bool HasCactusBoots;
        public bool HasSweetTooth;
        public bool HasEmptyCanteen;

        public KiteComboFlags ActiveCombos;

        public bool HasWormTaxi => (ActiveCombos & KiteComboFlags.WormTaxi) != 0;
        public bool HasMeteor => (ActiveCombos & KiteComboFlags.Meteor) != 0;
        public bool HasCometPip => (ActiveCombos & KiteComboFlags.CometPip) != 0;

        public int MaxGustsPerFlight => HasTailwind ? 2 : 1;
        public float SlamAoERadiusMeters => HasHeavyHeart ? 40f : 0f;
        public float WormRideExtraSeconds => HasSnakeCharmer ? 3f : 0f;
        public float LungeIntervalMultiplier => HasSweetTooth ? 0.5f : 1f;
        public float DewMultiplier => HasEmptyCanteen ? 2f : 1f;
        public int CanteenDelta => HasEmptyCanteen ? -1 : 0;

        public static RunKiteModifiers Build(IReadOnlyList<KiteType> activeKites)
        {
            var mods = default(RunKiteModifiers);
            if (activeKites != null)
            {
                for (int i = 0; i < activeKites.Count; i++)
                {
                    switch (activeKites[i])
                    {
                        case KiteType.Tailwind: mods.HasTailwind = true; break;
                        case KiteType.HeavyHeart: mods.HasHeavyHeart = true; break;
                        case KiteType.SnakeCharmer: mods.HasSnakeCharmer = true; break;
                        case KiteType.DewCatcher: mods.HasDewCatcher = true; break;
                        case KiteType.SilkScarf: mods.HasSilkScarf = true; break;
                        case KiteType.HotSand: mods.HasHotSand = true; break;
                        case KiteType.FoxFire: mods.HasFoxFire = true; break;
                        case KiteType.CactusBoots: mods.HasCactusBoots = true; break;
                        case KiteType.SweetTooth: mods.HasSweetTooth = true; break;
                        case KiteType.EmptyCanteen: mods.HasEmptyCanteen = true; break;
                    }
                }
            }

            if (mods.HasSnakeCharmer && mods.HasSweetTooth) mods.ActiveCombos |= KiteComboFlags.WormTaxi;
            if (mods.HasTailwind && mods.HasHeavyHeart) mods.ActiveCombos |= KiteComboFlags.Meteor;
            if (mods.HasHotSand && mods.HasFoxFire) mods.ActiveCombos |= KiteComboFlags.CometPip;

            return mods;
        }
    }
}
