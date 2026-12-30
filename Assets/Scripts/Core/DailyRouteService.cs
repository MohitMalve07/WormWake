using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    public enum DailyTwistType
    {
        None,
        TailwindAllDay,
        TeethDoubleDew,
        LowGravityFloat,
        GoldenHourRush,
        HeavySlamParty,
        SwiftMabel
    }

    public struct DailyRouteSpec
    {
        public int DateInt;
        public int Seed;
        public DailyTwistType Twist;
        public string TwistTitle;
        public string TwistDescription;
        public KiteType[] GuaranteedKiteOffer;
        /// <summary>Every kite of the day in deal order, three per offer, so all players see the same ones.</summary>
        public KiteType[] KiteDeck;
    }

    /// <summary>
    /// Offline deterministic Daily Route, 3 Daily Bounties (>= 1 style bounty),
    /// and Mabel's daily wanted relic mood with monotonic date rollover.
    /// </summary>
    public static class DailyRouteService
    {
        public const int BaseDailyAttempts = 3;
        public const int MaxPeddlerCratesPerDay = 3;
        public const int MabelMoodGiftDew = 75;
        public const int MabelMoodAllOwnedBonusDew = 30;

        private static readonly string[] MoodCategories =
        {
            "shipwreck", "kitchen", "music", "royal", "toys",
            "travel", "clockwork", "fossils", "pottery", "oddballs"
        };

        private static readonly DailyTwistType[] TwistPool =
        {
            DailyTwistType.TailwindAllDay,
            DailyTwistType.TeethDoubleDew,
            DailyTwistType.LowGravityFloat,
            DailyTwistType.GoldenHourRush,
            DailyTwistType.HeavySlamParty,
            DailyTwistType.SwiftMabel
        };

        public static int GetTodayDateInt()
        {
            var now = DateTime.Now;
            return now.Year * 10000 + now.Month * 100 + now.Day;
        }

        public static DailyRouteSpec BuildDailyRouteSpec(int dateInt)
        {
            int seed = SeededGeneratorRng.HashDateKey(dateInt.ToString(), "DAILY_ROUTE");
            var rng = new SeededGeneratorRng(seed);

            DailyTwistType twist = TwistPool[rng.Range(0, TwistPool.Length)];
            GetTwistCopy(twist, out string title, out string desc);

            var pool = new List<KiteType>(KiteOfferManager.GoldsandKitePool);
            var rest = new List<KiteType>(KiteOfferManager.FullKitePool);
            // The day's free kite is already flying, so it is never dealt.
            if (TryGetTwistKite(twist, out KiteType free))
            {
                pool.Remove(free);
                rest.Remove(free);
            }

            var deck = new List<KiteType>(rest.Count);
            for (int i = 0; i < 3; i++) DealOne(pool, deck, rng);
            foreach (var dealt in deck) rest.Remove(dealt);
            KiteType[] offer = deck.ToArray();
            while (rest.Count > 0) DealOne(rest, deck, rng);

            return new DailyRouteSpec
            {
                DateInt = dateInt,
                Seed = seed,
                Twist = twist,
                TwistTitle = title,
                TwistDescription = desc,
                GuaranteedKiteOffer = offer,
                KiteDeck = deck.ToArray()
            };
        }

        private static void DealOne(List<KiteType> from, List<KiteType> to, IGeneratorRng rng)
        {
            int idx = rng.Range(0, from.Count);
            to.Add(from[idx]);
            from.RemoveAt(idx);
        }

        /// <summary>The kite a daily twist hands out at the start, if any.</summary>
        public static bool TryGetTwistKite(DailyTwistType twist, out KiteType kite)
        {
            kite = twist == DailyTwistType.HeavySlamParty ? KiteType.HeavyHeart : KiteType.Tailwind;
            return twist == DailyTwistType.HeavySlamParty || twist == DailyTwistType.TailwindAllDay;
        }

        /// <summary>The three kites of the given offer (0 is the first kite oasis).</summary>
        public static KiteType[] GetDailyKiteOffer(in DailyRouteSpec spec, int offerIndex)
        {
            var offer = new KiteType[3];
            for (int i = 0; i < 3; i++) offer[i] = spec.KiteDeck[(offerIndex * 3 + i) % spec.KiteDeck.Length];
            return offer;
        }

        public static void GetTwistCopy(DailyTwistType twist, out string title, out string desc)
        {
            switch (twist)
            {
                case DailyTwistType.TailwindAllDay:
                    title = "TAILWIND DAY";
                    desc = "START WITH TWO GUSTS PER FLIGHT";
                    break;
                case DailyTwistType.TeethDoubleDew:
                    title = "BIG TEETH";
                    desc = "2X TEETH DEW, MABEL STARTS CLOSER";
                    break;
                case DailyTwistType.LowGravityFloat:
                    title = "LIGHT SAND";
                    desc = "FLOATY AIRTIME ON EVERY CREST";
                    break;
                case DailyTwistType.GoldenHourRush:
                    title = "GOLD RUSH";
                    desc = "GOLDEN HOUR ARRIVES TWICE AS OFTEN";
                    break;
                case DailyTwistType.HeavySlamParty:
                    title = "HEAVY SLAM";
                    desc = "START WITH HEAVY HEART 40M SPLASH";
                    break;
                case DailyTwistType.SwiftMabel:
                    title = "SWIFT MABEL";
                    desc = "+14 M/S MABEL, +25% DEW";
                    break;
                default:
                    title = "CLEAR SKIES";
                    desc = "STANDARD DUNES";
                    break;
            }
        }

        public static bool EnsureDailyState(
            SaveSystem saveSystem,
            int todayDateInt,
            BountyConfig[] bountyPool,
            MuseumShelfConfig[] shelves)
        {
            if (saveSystem == null) return false;
            var save = saveSystem.Data;
            save.EnsureDefaults();

            bool rolled = saveSystem.TryRollDailyDate(todayDateInt);
            bool needBounties = save.activeBounties == null || save.activeBounties.Count == 0;
            bool needMood = string.IsNullOrEmpty(save.mabelWantedCategory);

            if (!rolled && !needBounties && !needMood) return false;

            int activeDate = save.lastDailyDateInt > 0 ? save.lastDailyDateInt : todayDateInt;
            if (rolled || needMood)
            {
                int moodSeed = SeededGeneratorRng.HashDateKey(activeDate.ToString(), "MABEL_MOOD");
                var moodRng = new SeededGeneratorRng(moodSeed);
                save.mabelWantedCategory = PickMoodCategory(moodRng, shelves);
                save.mabelMoodDateInt = activeDate;
                if (rolled)
                {
                    save.mabelGiftReady = false;
                    save.mabelGiftClaimed = false;
                }
            }

            if (rolled || needBounties)
            {
                SelectDailyBounties(save, activeDate, bountyPool);
            }

            saveSystem.Save();
            return rolled;
        }

        private static string PickMoodCategory(SeededGeneratorRng rng, MuseumShelfConfig[] shelves)
        {
            if (shelves != null && shelves.Length > 0)
            {
                var cats = new List<string>(shelves.Length);
                for (int i = 0; i < shelves.Length; i++)
                {
                    var sh = shelves[i];
                    if (sh?.relics == null || sh.relics.Length == 0 || sh.relics[0] == null) continue;
                    string cat = sh.relics[0].category;
                    if (!string.IsNullOrEmpty(cat) && !cats.Contains(cat)) cats.Add(cat);
                }
                if (cats.Count > 0) return cats[rng.Range(0, cats.Count)];
            }
            return MoodCategories[rng.Range(0, MoodCategories.Length)];
        }

        private static void SelectDailyBounties(WormWakeSaveData save, int dateInt, BountyConfig[] bountyPool)
        {
            save.activeBounties.Clear();
            if (bountyPool == null || bountyPool.Length == 0) return;

            var styleCandidates = new List<BountyConfig>(8);
            var generalCandidates = new List<BountyConfig>(8);
            int best = save.bestDistanceMeters;

            for (int i = 0; i < bountyPool.Length; i++)
            {
                var b = bountyPool[i];
                if (b == null || string.IsNullOrEmpty(b.bountyId)) continue;
                if (b.minBestDistance > best) continue;
                if (b.isStyleBounty) styleCandidates.Add(b);
                else generalCandidates.Add(b);
            }

            // Fallback to full pool if best distance filtered everything out.
            if (styleCandidates.Count == 0)
            {
                for (int i = 0; i < bountyPool.Length; i++)
                {
                    if (bountyPool[i] != null && bountyPool[i].isStyleBounty) styleCandidates.Add(bountyPool[i]);
                }
            }
            if (generalCandidates.Count == 0)
            {
                for (int i = 0; i < bountyPool.Length; i++)
                {
                    if (bountyPool[i] != null && !bountyPool[i].isStyleBounty) generalCandidates.Add(bountyPool[i]);
                }
            }

            int seed = SeededGeneratorRng.HashDateKey(dateInt.ToString(), "DAILY_BOUNTIES");
            var rng = new SeededGeneratorRng(seed);

            // Guarantee at least 1 style bounty per GDD p. 12.
            if (styleCandidates.Count > 0)
            {
                int idx = rng.Range(0, styleCandidates.Count);
                AddEntry(save, styleCandidates[idx]);
                styleCandidates.RemoveAt(idx);
            }

            var remaining = new List<BountyConfig>(styleCandidates.Count + generalCandidates.Count);
            remaining.AddRange(generalCandidates);
            remaining.AddRange(styleCandidates);

            while (save.activeBounties.Count < 3 && remaining.Count > 0)
            {
                int idx = rng.Range(0, remaining.Count);
                AddEntry(save, remaining[idx]);
                remaining.RemoveAt(idx);
            }
        }

        private static void AddEntry(WormWakeSaveData save, BountyConfig cfg)
        {
            save.activeBounties.Add(new BountyProgressEntry
            {
                bountyId = cfg.bountyId,
                progress = 0,
                completed = false,
                rewardClaimed = false
            });
        }

        public static int GetMaxDailyAttempts(WormWakeSaveData save)
        {
            return BaseDailyAttempts + (save != null && save.dailyExtraAttemptUsed ? 1 : 0);
        }

        public static int GetDailyAttemptsRemaining(WormWakeSaveData save)
        {
            if (save == null) return BaseDailyAttempts;
            return Mathf.Max(0, GetMaxDailyAttempts(save) - save.dailyAttemptsUsed);
        }

        public static bool CanStartDailyAttempt(WormWakeSaveData save)
        {
            return GetDailyAttemptsRemaining(save) > 0;
        }

        public static bool ConsumeDailyAttempt(WormWakeSaveData save)
        {
            if (!CanStartDailyAttempt(save)) return false;
            save.dailyAttemptsUsed++;
            return true;
        }

        public static int EvaluateRunBounties(
            WormWakeSaveData save,
            in RunSummaryData summary,
            BountyConfig[] catalog,
            List<BountyConfig> newlyCompletedOut = null)
        {
            if (save?.activeBounties == null || catalog == null) return 0;
            int completedNow = 0;

            for (int i = 0; i < save.activeBounties.Count; i++)
            {
                var entry = save.activeBounties[i];
                if (entry == null || entry.completed) continue;

                var cfg = FindBounty(catalog, entry.bountyId);
                if (cfg == null) continue;

                int metric = MeasureBountyMetric(cfg.goalType, in summary);
                if (metric > entry.progress) entry.progress = metric;
                if (entry.progress >= Mathf.Max(1, cfg.targetCount))
                {
                    entry.progress = Mathf.Max(1, cfg.targetCount);
                    entry.completed = true;
                    newlyCompletedOut?.Add(cfg);
                    completedNow++;
                }
            }
            return completedNow;
        }

        public static bool TryClaimBounty(
            WormWakeSaveData save,
            string bountyId,
            BountyConfig[] catalog,
            out int dewAwarded)
        {
            dewAwarded = 0;
            if (save?.activeBounties == null || string.IsNullOrEmpty(bountyId)) return false;

            for (int i = 0; i < save.activeBounties.Count; i++)
            {
                var entry = save.activeBounties[i];
                if (entry == null || entry.bountyId != bountyId || !entry.completed || entry.rewardClaimed) continue;

                var cfg = FindBounty(catalog, bountyId);
                dewAwarded = cfg != null ? Mathf.Max(10, cfg.dewReward) : 50;
                entry.rewardClaimed = true;
                save.totalDew += dewAwarded;
                save.lifetimeDewEarned += dewAwarded;
                return true;
            }
            return false;
        }

        public static bool HasClaimableBounty(WormWakeSaveData save)
        {
            if (save?.activeBounties == null) return false;
            for (int i = 0; i < save.activeBounties.Count; i++)
            {
                var e = save.activeBounties[i];
                if (e != null && e.completed && !e.rewardClaimed) return true;
            }
            return false;
        }

        public static bool TryClaimMabelMoodGift(
            WormWakeSaveData save,
            RelicConfig[] allRelics,
            MuseumShelfConfig[] shelves,
            int seed,
            out int dewAwarded,
            out string bonusRelicId)
        {
            dewAwarded = 0;
            bonusRelicId = null;
            if (save == null || !save.mabelGiftReady || save.mabelGiftClaimed) return false;

            save.mabelGiftReady = false;
            save.mabelGiftClaimed = true;
            dewAwarded = MabelMoodGiftDew;

            bonusRelicId = PickUnownedRelicId(save, allRelics, seed);
            if (!string.IsNullOrEmpty(bonusRelicId))
            {
                save.collectedRelicIds.Add(bonusRelicId);
                EconomyAndProgressionService.EvaluateCompletedShelves(save, shelves);
            }
            else
            {
                dewAwarded += MabelMoodAllOwnedBonusDew;
            }

            save.totalDew += dewAwarded;
            save.lifetimeDewEarned += dewAwarded;
            return true;
        }

        public static string PickUnownedRelicId(WormWakeSaveData save, RelicConfig[] allRelics, int seed)
        {
            if (allRelics == null || allRelics.Length == 0 || save == null) return null;
            var missing = new List<string>(allRelics.Length);
            for (int i = 0; i < allRelics.Length; i++)
            {
                var r = allRelics[i];
                if (r != null && !string.IsNullOrEmpty(r.relicId) && !save.collectedRelicIds.Contains(r.relicId))
                {
                    missing.Add(r.relicId);
                }
            }
            if (missing.Count == 0) return null;
            var rng = new SeededGeneratorRng(seed);
            return missing[rng.Range(0, missing.Count)];
        }

        public static BountyConfig FindBounty(BountyConfig[] catalog, string bountyId)
        {
            if (catalog == null || string.IsNullOrEmpty(bountyId)) return null;
            for (int i = 0; i < catalog.Length; i++)
            {
                if (catalog[i] != null && catalog[i].bountyId == bountyId) return catalog[i];
            }
            return null;
        }

        private static int MeasureBountyMetric(BountyGoalType goalType, in RunSummaryData summary)
        {
            switch (goalType)
            {
                case BountyGoalType.DistanceMeters: return summary.DistanceMeters;
                case BountyGoalType.CleanLandings: return summary.CleanLandingsInRun;
                case BountyGoalType.Slams: return summary.SlamsInRun;
                case BountyGoalType.DewInRun: return summary.RunDew;
                case BountyGoalType.RelicsSaved: return summary.RelicsSaved;
                case BountyGoalType.DentalWorks: return summary.DentalWorksInRun;
                case BountyGoalType.Threaders: return summary.ThreadersInRun;
                case BountyGoalType.SecondsInTeeth: return Mathf.FloorToInt(summary.SecondsInTeeth);
                case BountyGoalType.ReachGale: return summary.BestFlowStage >= FlowStage.Gale ? 1 : 0;
                case BountyGoalType.SlamChain: return summary.MaxSlamChainInRun;
                default: return 0;
            }
        }
    }
}
