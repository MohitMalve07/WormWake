using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase7PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        private SaveSystem BindTempSave(WormWakeProfileService profile, string name)
        {
            string tempPath = Path.Combine(Application.temporaryCachePath, name);
            if (File.Exists(tempPath)) File.Delete(tempPath);
            if (File.Exists(tempPath + ".bak")) File.Delete(tempPath + ".bak");
            var ss = new SaveSystem(tempPath);
            profile.ConfigureForTest(ss);
            return ss;
        }

        private static void CleanTemp(SaveSystem ss)
        {
            if (ss == null) return;
            if (File.Exists(ss.FilePath)) File.Delete(ss.FilePath);
            if (File.Exists(ss.BackupPath)) File.Delete(ss.BackupPath);
        }

        [UnityTest]
        public IEnumerator MetaLoop_PurchaseUpgradeEquipBoardAndBrowseAll10MuseumShelves()
        {
            yield return LoadScene();

            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var router = Object.FindAnyObjectByType<ScreenRouter>();
            var ss = BindTempSave(profile, "wormwake_p7_pm_meta.json");

            ss.Data.totalDew = 200;
            Assert.IsTrue(profile.TryPurchaseUpgrade(UpgradeType.DewMagnet, out PurchaseResult res, out int spent));
            Assert.AreEqual(PurchaseResult.Success, res);
            Assert.AreEqual(80, spent);
            Assert.AreEqual(120, profile.Data.totalDew);
            Assert.AreEqual(1, profile.Data.GetUpgradeLevel(UpgradeType.DewMagnet));

            // Browse all 10 shelves cleanly in Museum modal.
            router.OpenModal(UiModalKind.Museum);
            yield return null;
            var museum = router.SubPanels.MuseumModal;
            Assert.IsNotNull(museum);
            Assert.AreEqual(0, museum.CurrentShelfIndex);
            for (int i = 0; i < 10; i++) museum.StepShelf(1);
            Assert.AreEqual(0, museum.CurrentShelfIndex);
            router.CloseModal();

            CleanTemp(ss);
        }

        [UnityTest]
        public IEnumerator KitchenShelfCompletion_UnlocksTeaTrayAndGrowsLastWellTown()
        {
            yield return LoadScene();

            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var router = Object.FindAnyObjectByType<ScreenRouter>();
            var ss = BindTempSave(profile, "wormwake_p7_pm_town.json");

            var kitchen = profile.Shelves[1];
            var ids = new string[kitchen.relics.Length];
            for (int i = 0; i < kitchen.relics.Length; i++) ids[i] = kitchen.relics[i].relicId;

            var summary = new RunSummaryData
            {
                DistanceMeters = 1600,
                RunDew = 50,
                SavedRelicIds = ids
            };
            profile.RecordRunResult(ref summary);
            Assert.IsTrue(profile.Data.unlockedBoards.Contains(BoardType.TeaTray));
            Assert.IsTrue(profile.TryEquipBoard(BoardType.TeaTray));

            router.MainMenu.Refresh();
            yield return null;
            Assert.IsTrue(router.MainMenu.TownGrowthProps[0].activeSelf, "Town growth prop should activate when shelf 1 completes.");
            Assert.IsFalse(router.MainMenu.TownGrowthProps[1].activeSelf);

            CleanTemp(ss);
        }

        [UnityTest]
        public IEnumerator DailyRoute_IsolatesEndlessBestAndSupportsExtraRouteAd()
        {
            yield return LoadScene();

            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var ads = Object.FindAnyObjectByType<RewardedAdManager>();
            var ss = BindTempSave(profile, "wormwake_p7_pm_daily.json");
            ads.MockProvider.SimulatedResult = RewardedAdResult.Completed;

            profile.EnsureDailyRolled(20261230);
            ss.Data.bestDistanceMeters = 1200;

            var dailyRun = new RunSummaryData { IsDailyRoute = true, DistanceMeters = 2800, RunDew = 40 };
            profile.RecordRunResult(ref dailyRun);
            Assert.AreEqual(1200, profile.Data.bestDistanceMeters, "Daily Route must NOT overwrite Endless best.");
            Assert.AreEqual(2800, profile.Data.dailyBestDistance);

            Assert.IsTrue(profile.ConsumeDailyRouteAttempt());
            Assert.IsTrue(profile.ConsumeDailyRouteAttempt());
            Assert.IsTrue(profile.ConsumeDailyRouteAttempt());
            Assert.IsFalse(profile.CanStartDailyRoute());
            Assert.IsTrue(profile.TryGrantExtraDailyRoute());
            Assert.IsTrue(profile.CanStartDailyRoute());
            Assert.IsFalse(profile.TryGrantExtraDailyRoute(), "Extra Route is once per day.");

            CleanTemp(ss);
        }

        [UnityTest]
        public IEnumerator RewardedAds_TickleReviveDigAgainAndPeddlerRespectCaps()
        {
            yield return LoadScene();

            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var ads = Object.FindAnyObjectByType<RewardedAdManager>();
            var gm = GameStateManager.Instance;
            var ss = BindTempSave(profile, "wormwake_p7_pm_ads.json");
            ads.MockProvider.SimulatedResult = RewardedAdResult.Completed;
            profile.EnsureDailyRolled(20261230);

            // Peddler cap: 3/day.
            Assert.IsTrue(profile.TryClaimPeddlerCrate(out _, out _));
            Assert.IsTrue(profile.TryClaimPeddlerCrate(out _, out _));
            Assert.IsTrue(profile.TryClaimPeddlerCrate(out _, out _));
            Assert.IsFalse(profile.TryClaimPeddlerCrate(out _, out _));

            // Dig Again recovers lost relics once.
            var lostSummary = new RunSummaryData
            {
                DistanceMeters = 900,
                RunDew = 30,
                LostWormRideRelicIds = new[] { "relic_teapot", "relic_kettle" }
            };
            Assert.IsTrue(profile.TryClaimDigAgain(ref lostSummary, out int recovered, out _));
            Assert.AreEqual(2, recovered);
            Assert.IsTrue(profile.Data.collectedRelicIds.Contains("relic_teapot"));
            Assert.IsFalse(profile.TryClaimDigAgain(ref lostSummary, out _, out _));

            // Tickle Revive pauses at 0 canteens, revives with 1 canteen on ad completion.
            run.StartNewRun(707);
            tavi.Simulation.ApplyDamage(3, gm.Tuning, "PRICKLER");
            run.StepFixed(1f / 60f);
            Assert.IsTrue(run.AwaitingTickleDecision);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);

            run.AcceptTickleRevive();
            yield return null;
            Assert.IsFalse(run.AwaitingTickleDecision);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            Assert.AreEqual(1, tavi.Simulation.Canteens);
            Assert.AreEqual(GameState.Playing, gm.CurrentState);

            CleanTemp(ss);
        }

        [UnityTest]
        public IEnumerator BestRunFlag_HidesBelow50mAndCelebratesWhenPassed()
        {
            yield return LoadScene();

            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            var flag = Object.FindAnyObjectByType<BestRunFlagMarker>();
            Assert.IsNotNull(flag);

            terrain.ResetTerrain(new SeededGeneratorRng(777), 500f);
            flag.SetTarget(30, terrain.Heightfield);
            Assert.IsFalse(flag.IsVisible);

            flag.SetTarget(200, terrain.Heightfield);
            Assert.IsTrue(flag.IsVisible);
            Assert.IsFalse(flag.CheckAndStep(WorldScale.TraveledToWorldX(195f), terrain.Heightfield));
            Assert.IsTrue(flag.CheckAndStep(WorldScale.TraveledToWorldX(205f), terrain.Heightfield));
            Assert.IsTrue(flag.IsPassed);
            Assert.IsFalse(flag.CheckAndStep(WorldScale.TraveledToWorldX(210f), terrain.Heightfield), "Should trigger celebration only once.");
        }
    }
}
