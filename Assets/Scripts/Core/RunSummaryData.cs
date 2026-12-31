using UnityEngine;

namespace WormWake
{
    public struct RunSummaryData
    {
        public int DistanceMeters;
        /// <summary>Where the milestones start counting: 0, or the end of the tutorial on a first run.</summary>
        public int ScheduleStartMeters;
        public FlowStage BestFlowStage;
        public float SecondsInTeeth;
        public int RelicsSaved;
        public int RunDew;
        public float RunDurationSeconds;
        public bool DefeatedTollCrab;
        public bool BefriendedMabel;
        public string DeathCause;
        public bool IsNewBest;
        public int DeltaVsLastRun;
        public string[] SavedRelicIds;
        public bool DoubleDewClaimed;

        // Phase 7 — economy, unlocks, daily route, and Dig Again metadata.
        public bool IsDailyRoute;
        public DailyTwistType DailyTwist;
        public int CleanLandingsInRun;
        public int MaxConsecutiveCleanLandings;
        public int SlamsInRun;
        public int MaxSlamChainInRun;
        public int GustSavesInRun;
        public int DentalWorksInRun;
        public int ThreadersInRun;
        public int MaxRelicsInSingleRide;
        public string[] LostWormRideRelicIds;
        public bool DigAgainClaimed;
        public int DuplicateRelicDew;
        public string[] NewlyUnlockedItems;
        public bool MatchedMabelMood;
    }

    /// <summary>
    /// Selects a short expressive Results headline per Art Bible p. 10.
    /// </summary>
    public static class ResultsHeadlineSelector
    {
        public static string Pick(in RunSummaryData summary, int nextMilestoneMeters)
        {
            if (summary.BefriendedMabel) return "YOU TAMED MABEL!";
            if (summary.DefeatedTollCrab) return "TOWER CRACKED!";
            if (summary.IsNewBest) return "NEW BEST!";
            if (nextMilestoneMeters > summary.DistanceMeters && nextMilestoneMeters - summary.DistanceMeters <= 150)
                return "SO CLOSE!";
            if (summary.SecondsInTeeth >= 15f || summary.RelicsSaved >= 2)
                return "MABEL LOVED THAT!";
            if (summary.DeathCause == "PRICKLER") return "SPIKED!";
            if (summary.DeathCause == "BITE") return "CRUNCH!";
            return "NICE RIDE!";
        }

        public static int GetNextMilestoneMeters(int distanceMeters, GameTuningConfig tuning)
        {
            int salt = tuning != null ? tuning.saltMirrorDistance : 3000;
            int crab = tuning != null ? tuning.tollCrabDistance : 5000;
            int city = tuning != null ? tuning.sunkenCityDistance : 6000;
            int baron = tuning != null ? tuning.kiteBaronDistance : 8500;
            int glass = tuning != null ? tuning.blackGlassDistance : 9000;
            int mabel = tuning != null ? tuning.mabelBossDistance : 12000;

            if (distanceMeters < salt) return salt;
            if (distanceMeters < crab) return crab;
            if (distanceMeters < city) return city;
            if (distanceMeters < baron) return baron;
            if (distanceMeters < glass) return glass;
            if (distanceMeters < mabel) return mabel;
            return ((distanceMeters / 3000) + 1) * 3000;
        }
    }

    /// <summary>
    /// Computes the single "One Next Goal" spotlight displayed on the Results screen (GDD p. 12).
    /// </summary>
    public static class NextGoalEvaluator
    {
        public static string Evaluate(WormWakeSaveData save, MuseumShelfConfig[] shelves, GameTuningConfig tuning)
        {
            return Evaluate(save, shelves, tuning, null);
        }

        public static string Evaluate(WormWakeSaveData save, MuseumShelfConfig[] shelves, GameTuningConfig tuning, UpgradeConfig[] upgrades)
        {
            int best = save != null ? save.bestDistanceMeters : 0;
            int nextMeters;
            string nextLabel;
            GetNextDistanceMilestone(best, tuning, out nextMeters, out nextLabel);

            int metersAway = nextMeters - best;
            if (metersAway > 0 && metersAway <= 500)
            {
                return $"{metersAway}M TO {nextLabel}";
            }

            if (shelves != null && save != null && save.collectedRelicIds != null)
            {
                string bestShelfTitle = null;
                int fewestMissing = int.MaxValue;
                for (int i = 0; i < shelves.Length; i++)
                {
                    var shelf = shelves[i];
                    if (shelf == null || shelf.relics == null || shelf.relics.Length == 0) continue;
                    int missing = 0;
                    for (int r = 0; r < shelf.relics.Length; r++)
                    {
                        var relic = shelf.relics[r];
                        if (relic == null) continue;
                        if (!save.collectedRelicIds.Contains(relic.relicId)) missing++;
                    }
                    if (missing > 0 && missing < fewestMissing)
                    {
                        fewestMissing = missing;
                        bestShelfTitle = string.IsNullOrEmpty(shelf.title) ? "SHELF" : shelf.title.ToUpperInvariant();
                    }
                }

                if (bestShelfTitle != null && fewestMissing < int.MaxValue)
                {
                    string word = fewestMissing == 1 ? "RELIC" : "RELICS";
                    return $"{fewestMissing} {word} TO FINISH {bestShelfTitle}";
                }
            }

            bool hasUpgradeReady = upgrades != null && upgrades.Length > 0
                ? EconomyAndProgressionService.HasAffordableUpgrade(save, upgrades)
                : (save != null && save.totalDew >= 80);
            if (hasUpgradeReady)
            {
                return "UPGRADE READY IN LAST WELL";
            }

            if (metersAway > 0)
            {
                return $"{metersAway}M TO {nextLabel}";
            }

            return "TRY TODAY'S DAILY ROUTE";
        }

        private static void GetNextDistanceMilestone(
            int bestMeters,
            GameTuningConfig tuning,
            out int targetMeters,
            out string label)
        {
            int salt = tuning != null ? tuning.saltMirrorDistance : 3000;
            int crab = tuning != null ? tuning.tollCrabDistance : 5000;
            int city = tuning != null ? tuning.sunkenCityDistance : 6000;
            int glass = tuning != null ? tuning.blackGlassDistance : 9000;
            int mabel = tuning != null ? tuning.mabelBossDistance : 12000;

            if (bestMeters < salt) { targetMeters = salt; label = "SALT MIRROR"; return; }
            if (bestMeters < crab) { targetMeters = crab; label = "TOLL CRAB"; return; }
            if (bestMeters < city) { targetMeters = city; label = "SUNKEN CITY"; return; }
            if (bestMeters < glass) { targetMeters = glass; label = "BLACK GLASS"; return; }
            if (bestMeters < mabel) { targetMeters = mabel; label = "MABEL"; return; }
            targetMeters = ((bestMeters / 3000) + 1) * 3000;
            label = "NEXT HORIZON";
        }
    }

    /// <summary>
    /// Chooses Mabel's peeking head frame and playful caption in the Last Well menu (Art Bible p. 10).
    /// Frame indices match mabel_head.png: 0 closed, 4 open, 6 biting, 8 sneezing, 10 friend.
    /// </summary>
    public static class LastWellMabelMood
    {
        public static (int headFrameIndex, string speech) Evaluate(
            bool hasLastRun,
            in RunSummaryData lastRun,
            WormWakeSaveData save)
        {
            if (!hasLastRun)
            {
                return (0, "READY TO SURF?");
            }
            if (lastRun.DefeatedTollCrab)
            {
                return (4, "CRUNCHY CRAB!");
            }
            if (lastRun.RelicsSaved >= 2)
            {
                return (8, "HEY! MY STUFF!");
            }
            if (lastRun.IsNewBest || lastRun.SecondsInTeeth >= 10f)
            {
                return (10, "WHAT A RIDE!");
            }
            if (lastRun.DeathCause == "BITE")
            {
                return (6, "YUMMY CANTEEN!");
            }
            return (0, "AGAIN? AGAIN!");
        }
    }
}
