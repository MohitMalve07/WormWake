using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    public class WormWakePhase7EditModeTests
    {
        private static UpgradeConfig[] LoadUpgrades()
        {
            return new[]
            {
                AssetDatabase.LoadAssetAtPath<UpgradeConfig>("Assets/Data/Upgrades/Upgrade_01_DewMagnet.asset"),
                AssetDatabase.LoadAssetAtPath<UpgradeConfig>("Assets/Data/Upgrades/Upgrade_02_PipsSlingshot.asset"),
                AssetDatabase.LoadAssetAtPath<UpgradeConfig>("Assets/Data/Upgrades/Upgrade_03_Canteens.asset"),
                AssetDatabase.LoadAssetAtPath<UpgradeConfig>("Assets/Data/Upgrades/Upgrade_04_SlamPower.asset"),
                AssetDatabase.LoadAssetAtPath<UpgradeConfig>("Assets/Data/Upgrades/Upgrade_05_SoftKnees.asset"),
                AssetDatabase.LoadAssetAtPath<UpgradeConfig>("Assets/Data/Upgrades/Upgrade_06_GustLift.asset"),
                AssetDatabase.LoadAssetAtPath<UpgradeConfig>("Assets/Data/Upgrades/Upgrade_07_StickyBoots.asset"),
            };
        }

        private static BoardConfig[] LoadBoards()
        {
            return new[]
            {
                AssetDatabase.LoadAssetAtPath<BoardConfig>("Assets/Data/Boards/Board_01_MabelsScale.asset"),
                AssetDatabase.LoadAssetAtPath<BoardConfig>("Assets/Data/Boards/Board_02_TeaTray.asset"),
                AssetDatabase.LoadAssetAtPath<BoardConfig>("Assets/Data/Boards/Board_03_ChurchDoor.asset"),
                AssetDatabase.LoadAssetAtPath<BoardConfig>("Assets/Data/Boards/Board_04_TuningFork.asset"),
                AssetDatabase.LoadAssetAtPath<BoardConfig>("Assets/Data/Boards/Board_05_Crocodile.asset"),
            };
        }

        [Test]
        public void Phase7Assets_All7Upgrades5Boards60Relics10ShelvesAnd10BountiesExist()
        {
            var upgrades = LoadUpgrades();
            Assert.AreEqual(7, upgrades.Length);
            foreach (var u in upgrades) Assert.IsNotNull(u);

            var boards = LoadBoards();
            Assert.AreEqual(5, boards.Length);
            foreach (var b in boards) Assert.IsNotNull(b);

            string[] shelfGuids = AssetDatabase.FindAssets("t:MuseumShelfConfig", new[] { "Assets/Data/Shelves" });
            Assert.AreEqual(10, shelfGuids.Length);

            string[] relicGuids = AssetDatabase.FindAssets("t:RelicConfig", new[] { "Assets/Data/Relics" });
            Assert.AreEqual(60, relicGuids.Length);

            string[] bountyGuids = AssetDatabase.FindAssets("t:BountyConfig", new[] { "Assets/Data/Bounties" });
            Assert.AreEqual(10, bountyGuids.Length);

            int styleCount = 0;
            foreach (var g in bountyGuids)
            {
                var bc = AssetDatabase.LoadAssetAtPath<BountyConfig>(AssetDatabase.GUIDToAssetPath(g));
                Assert.IsNotNull(bc);
                if (bc.isStyleBounty) styleCount++;
            }
            Assert.GreaterOrEqual(styleCount, 1);
        }

        [Test]
        public void Upgrades_UseGatedUnlockAndDoublingCostEnforced()
        {
            var upgrades = LoadUpgrades();
            var save = new WormWakeSaveData { totalDew = 500 };
            save.EnsureDefaults();

            var magnet = upgrades[0];
            Assert.AreEqual(PurchaseResult.Success, EconomyAndProgressionService.TryPurchaseUpgrade(save, magnet, out int spent1));
            Assert.AreEqual(80, spent1);
            Assert.AreEqual(1, save.GetUpgradeLevel(UpgradeType.DewMagnet));
            Assert.AreEqual(PurchaseResult.Success, EconomyAndProgressionService.TryPurchaseUpgrade(save, magnet, out int spent2));
            Assert.AreEqual(160, spent2);

            var slamPower = upgrades[3];
            Assert.IsFalse(EconomyAndProgressionService.CanPurchaseUpgrade(save, slamPower, out _, out PurchaseResult lockReason));
            Assert.AreEqual(PurchaseResult.Locked, lockReason);

            var run = new RunSummaryData
            {
                SlamsInRun = 5,
                BestFlowStage = FlowStage.Gale,
                GustSavesInRun = 3,
                MaxRelicsInSingleRide = 2,
                DefeatedTollCrab = true,
                MaxConsecutiveCleanLandings = 10,
                SecondsInTeeth = 32f
            };
            var unlocked = new List<string>();
            EconomyAndProgressionService.EvaluateRunUnlocks(save, in run, unlocked);

            Assert.IsTrue(save.unlockedUpgrades.Contains(UpgradeType.SlamPower));
            Assert.IsTrue(save.unlockedUpgrades.Contains(UpgradeType.SoftKnees));
            Assert.IsTrue(save.unlockedUpgrades.Contains(UpgradeType.GustLift));
            Assert.IsTrue(save.unlockedUpgrades.Contains(UpgradeType.StickyBoots));
            Assert.IsTrue(save.unlockedBoards.Contains(BoardType.ChurchDoor));
            Assert.IsTrue(save.unlockedBoards.Contains(BoardType.TuningFork));
            Assert.IsTrue(save.unlockedBoards.Contains(BoardType.Crocodile));
            Assert.AreEqual(PurchaseResult.Success, EconomyAndProgressionService.TryPurchaseUpgrade(save, slamPower, out _));
        }

        [Test]
        public void Boards_CrocodileCapsCanteensAtTwoAndModifiersApply()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            var boards = LoadBoards();
            var save = new WormWakeSaveData();
            save.EnsureDefaults();
            save.SetUpgradeLevel(UpgradeType.Canteens, 2);

            var croc = boards[4];
            var mods = RunProgressionModifiers.Compute(tuning, croc, save);
            Assert.AreEqual(2, mods.MaxCanteens, "Crocodile must cap canteens at 2 even with Canteens upgrades.");
            Assert.AreEqual(90f, mods.TeethDistanceMeters, 0.001f);

            var fork = boards[3];
            var forkMods = RunProgressionModifiers.Compute(tuning, fork, save);
            Assert.AreEqual(2f, forkMods.CleanLandingBonusMultiplier, 0.001f);
            Assert.AreEqual(-6f, forkMods.CleanLandingAngleBonusDeg, 0.001f);
        }

        [Test]
        public void Museum_DuplicateConvertsToDewAndKitchenShelfUnlocksTeaTray()
        {
            var kitchen = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>("Assets/Data/Shelves/Shelf_02_Kitchen.asset");
            var save = new WormWakeSaveData { mabelWantedCategory = "kitchen" };
            save.EnsureDefaults();

            var ids = new string[kitchen.relics.Length];
            for (int i = 0; i < kitchen.relics.Length; i++) ids[i] = kitchen.relics[i].relicId;

            var completed = new List<MuseumShelfConfig>();
            EconomyAndProgressionService.ProcessSavedRelics(
                save, ids, kitchen.relics, new[] { kitchen },
                out int newCount, out int dupDew, completed, out bool matchedMood);

            Assert.AreEqual(6, newCount);
            Assert.AreEqual(0, dupDew);
            Assert.AreEqual(1, completed.Count);
            Assert.IsTrue(matchedMood);
            Assert.IsTrue(save.mabelGiftReady);
            Assert.IsTrue(save.unlockedBoards.Contains(BoardType.TeaTray));
            Assert.AreEqual(1, EconomyAndProgressionService.GetTownGrowthLevel(save));
            int dewAfterComplete = save.totalDew;

            // Feeding same relic again yields duplicate dew.
            EconomyAndProgressionService.ProcessSavedRelics(
                save, new[] { ids[0] }, kitchen.relics, new[] { kitchen },
                out int newCount2, out int dupDew2, null, out _);
            Assert.AreEqual(0, newCount2);
            Assert.Greater(dupDew2, 0);
            Assert.AreEqual(dewAfterComplete + dupDew2, save.totalDew);
        }

        [Test]
        public void DailyRoute_MonotonicRolloverBlocksClockRollbackAndGuaranteesStyleBounty()
        {
            string tempPath = Path.Combine(Application.temporaryCachePath, "wormwake_p7_daily_test.json");
            if (File.Exists(tempPath)) File.Delete(tempPath);
            var saveSys = new SaveSystem(tempPath);

            var bountyGuids = AssetDatabase.FindAssets("t:BountyConfig", new[] { "Assets/Data/Bounties" });
            var bounties = new BountyConfig[bountyGuids.Length];
            for (int i = 0; i < bountyGuids.Length; i++)
                bounties[i] = AssetDatabase.LoadAssetAtPath<BountyConfig>(AssetDatabase.GUIDToAssetPath(bountyGuids[i]));

            var s1 = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>("Assets/Data/Shelves/Shelf_01_Shipwreck.asset");
            var s2 = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>("Assets/Data/Shelves/Shelf_02_Kitchen.asset");

            Assert.IsTrue(DailyRouteService.EnsureDailyState(saveSys, 20261230, bounties, new[] { s1, s2 }));
            Assert.AreEqual(3, saveSys.Data.activeBounties.Count);

            bool hasStyle = false;
            foreach (var entry in saveSys.Data.activeBounties)
            {
                var cfg = DailyRouteService.FindBounty(bounties, entry.bountyId);
                if (cfg != null && cfg.isStyleBounty) hasStyle = true;
            }
            Assert.IsTrue(hasStyle, "Daily bounties must include at least one style bounty.");

            // Consume attempts, then roll clock BACKWARD — must NOT reset.
            Assert.IsTrue(DailyRouteService.ConsumeDailyAttempt(saveSys.Data));
            Assert.IsTrue(DailyRouteService.ConsumeDailyAttempt(saveSys.Data));
            Assert.IsFalse(DailyRouteService.EnsureDailyState(saveSys, 20261229, bounties, new[] { s1, s2 }));
            Assert.AreEqual(2, saveSys.Data.dailyAttemptsUsed);

            // Roll clock FORWARD — must reset cleanly.
            Assert.IsTrue(DailyRouteService.EnsureDailyState(saveSys, 20261231, bounties, new[] { s1, s2 }));
            Assert.AreEqual(0, saveSys.Data.dailyAttemptsUsed);

            // Same date produces identical seed, twist, and kite offer.
            var specA = DailyRouteService.BuildDailyRouteSpec(20261230);
            var specB = DailyRouteService.BuildDailyRouteSpec(20261230);
            Assert.AreEqual(specA.Seed, specB.Seed);
            Assert.AreEqual(specA.Twist, specB.Twist);
            CollectionAssert.AreEqual(specA.GuaranteedKiteOffer, specB.GuaranteedKiteOffer);

            if (File.Exists(tempPath)) File.Delete(tempPath);
            if (File.Exists(tempPath + ".bak")) File.Delete(tempPath + ".bak");
        }

        [Test]
        public void MabelMoodGift_AwardsDewAndRelicAndRespectsOncePerDay()
        {
            var kitchen = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>("Assets/Data/Shelves/Shelf_02_Kitchen.asset");
            var save = new WormWakeSaveData { mabelGiftReady = true, mabelGiftClaimed = false };
            save.EnsureDefaults();

            Assert.IsTrue(DailyRouteService.TryClaimMabelMoodGift(save, kitchen.relics, new[] { kitchen }, 123, out int dew, out string relicId));
            Assert.AreEqual(DailyRouteService.MabelMoodGiftDew, dew);
            Assert.IsFalse(string.IsNullOrEmpty(relicId));
            Assert.IsTrue(save.collectedRelicIds.Contains(relicId));
            Assert.IsFalse(DailyRouteService.TryClaimMabelMoodGift(save, kitchen.relics, new[] { kitchen }, 124, out _, out _));
        }

        [Test]
        public void RewardedAds_All5PlacementsDiscloseRewardAndHandleDecline()
        {
            var mock = new MockRewardedAdService();
            RewardedAdPlacement[] all =
            {
                RewardedAdPlacement.DoubleDew,
                RewardedAdPlacement.Tickle,
                RewardedAdPlacement.DigAgain,
                RewardedAdPlacement.Peddler,
                RewardedAdPlacement.ExtraRoute
            };
            foreach (var p in all)
            {
                string text = mock.GetUpfrontDisclosure(p);
                Assert.IsFalse(string.IsNullOrEmpty(text), $"Missing disclosure for {p}");
                Assert.IsTrue(text.Contains("WATCH AD"), $"Disclosure should clearly state ad requirement: {text}");
            }

            mock.SimulatedResult = RewardedAdResult.Declined;
            RewardedAdResult got = RewardedAdResult.Completed;
            mock.ShowRewardedAd(RewardedAdPlacement.Tickle, r => got = r);
            Assert.AreEqual(RewardedAdResult.Declined, got);
        }

        [Test]
        public void SaveMigration_V1DefaultsUpgradeCleanlyToV2()
        {
            var v1 = JsonUtility.FromJson<WormWakeSaveData>("{\"version\":1,\"totalDew\":250,\"bestDistanceMeters\":1400}");
            v1.EnsureDefaults();
            Assert.AreEqual(WormWakeSaveData.CurrentVersion, v1.version);
            Assert.IsNotNull(v1.unlockedMuseumRewards);
            Assert.AreEqual(250, v1.totalDew);
            Assert.AreEqual(840, v1.bestDistanceMeters, "Old records move to the new meters once.");
            v1.EnsureDefaults();
            Assert.AreEqual(840, v1.bestDistanceMeters);
        }
    }
}
