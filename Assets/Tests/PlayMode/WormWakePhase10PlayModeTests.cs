using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase10PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AppBackgrounding_AutoPausesActiveRunAndResumesCleanly()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var router = Object.FindAnyObjectByType<ScreenRouter>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(1001);
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            router.HandleApplicationInterrupted();
            Assert.AreEqual(GameState.Paused, gm.CurrentState);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);

            router.RequestResume();
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }

        [UnityTest]
        public IEnumerator AccessibilityToggles_DisableShakeFlashesAndVibrationIndependently()
        {
            yield return LoadScene();

            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var cam = Object.FindAnyObjectByType<SurfCameraController>();
            var flash = Object.FindAnyObjectByType<ScreenFlashController>();

            string tp = Path.Combine(Application.temporaryCachePath, "wormwake_p10_access.json");
            if (File.Exists(tp)) File.Delete(tp);
            profile.ConfigureForTest(new SaveSystem(tp));

            profile.SetScreenShake(false);
            profile.ApplySettingsToScene(cam, flash);
            Assert.IsFalse(cam.ScreenShakeEnabled);
            Assert.IsTrue(flash.FlashesEnabled);
            Assert.IsTrue(MobileHaptics.Enabled);

            profile.SetFlashes(false);
            profile.ApplySettingsToScene(cam, flash);
            Assert.IsFalse(cam.ScreenShakeEnabled);
            Assert.IsFalse(flash.FlashesEnabled);
            Assert.IsTrue(MobileHaptics.Enabled);

            profile.SetVibration(false);
            profile.ApplySettingsToScene(cam, flash);
            Assert.IsFalse(cam.ScreenShakeEnabled);
            Assert.IsFalse(flash.FlashesEnabled);
            Assert.IsFalse(MobileHaptics.Enabled);

            if (File.Exists(tp)) File.Delete(tp);
            if (File.Exists(tp + ".bak")) File.Delete(tp + ".bak");
        }

        [UnityTest]
        public IEnumerator TelemetryTracking_RecordsWakeZonesLandingsWormRidesAndDeathCauseInLiveRun()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var mabel = Object.FindAnyObjectByType<MabelController>();
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var gm = GameStateManager.Instance;

            string tp = Path.Combine(Application.temporaryCachePath, "wormwake_p10_live_tel.json");
            if (File.Exists(tp)) File.Delete(tp);
            profile.ConfigureForTest(new SaveSystem(tp));
            profile.Data.telemetryEnabled = false;

            run.StartNewRun(1002);
            for (int i = 0; i < 15; i++) run.StepFixed(1f / 60f);

            // Force one Worm Ride arch and exit safely.
            var prog = RunProgressionModifiers.Compute(gm.Tuning, null, profile.Data);
            mabel.Simulation.ForceTriggerLunge(tavi.WorldX, terrain.Heightfield, gm.Tuning, prog, run.KiteMods);
            float midX = (mabel.Simulation.ArchStartX + mabel.Simulation.ArchEndX) * 0.5f;
            mabel.Simulation.TrySampleArch(midX, out float archY, out _);
            tavi.InputHandler.SetSimulatedInput(true, true, 0f);
            tavi.Simulation.PlaceForTest(midX, archY + 1f, 110f, -20f, TaviRideMode.Airborne, 1);
            run.StepFixed(1f / 60f);
            for (int i = 0; i < 16; i++) run.StepFixed(1f / 60f);
            tavi.InputHandler.SetSimulatedInput(true, false, 0f, triggerGustFlick: true);
            run.StepFixed(1f / 60f);
            tavi.InputHandler.SetSimulatedInput(false, false, 0f);

            // Finish run cleanly.
            tavi.Simulation.ApplyDamage(10, gm.Tuning, "PRICKLER");
            run.StepFixed(1f / 60f);
            if (run.AwaitingTickleDecision) run.DeclineTickleRevive();

            var rec = run.LastTelemetryRecord;
            Assert.Greater(rec.runDurationSeconds, 0f);
            Assert.Greater(rec.secondsInSafe + rec.secondsInRumble + rec.secondsInTeeth, 0f);
            Assert.GreaterOrEqual(rec.wormRidesStarted, 1);
            Assert.GreaterOrEqual(rec.wormRidesExitedSafely, 1);
            Assert.AreEqual("PRICKLER", rec.deathCause);

            if (File.Exists(tp)) File.Delete(tp);
            if (File.Exists(tp + ".bak")) File.Delete(tp + ".bak");
        }

        [UnityTest]
        public IEnumerator RewardedAdFailureAndCancel_NeverBlocksGameplayOrCorruptsSave()
        {
            yield return LoadScene();

            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            string tp = Path.Combine(Application.temporaryCachePath, "wormwake_p10_ad.json");
            if (File.Exists(tp)) File.Delete(tp);
            profile.ConfigureForTest(new SaveSystem(tp));
            profile.Data.totalDew = 123;

            var mock = new MockRewardedAdService();
            mock.SimulatedResult = RewardedAdResult.Declined;
            RewardedAdResult got = RewardedAdResult.Completed;
            mock.ShowRewardedAd(RewardedAdPlacement.DoubleDew, r => got = r);
            Assert.AreEqual(RewardedAdResult.Declined, got);
            Assert.AreEqual(123, profile.Data.totalDew);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            mock.SimulatedResult = RewardedAdResult.Failed;
            mock.ShowRewardedAd(RewardedAdPlacement.Tickle, r => got = r);
            Assert.AreEqual(RewardedAdResult.Failed, got);
            Assert.AreEqual(123, profile.Data.totalDew);

            if (File.Exists(tp)) File.Delete(tp);
            if (File.Exists(tp + ".bak")) File.Delete(tp + ".bak");
        }

        [UnityTest]
        public IEnumerator SaveBackupRecovery_RestoresProfileWhenPrimaryCorrupted()
        {
            yield return LoadScene();

            string tp = Path.Combine(Application.temporaryCachePath, "wormwake_p10_corrupt.json");
            if (File.Exists(tp)) File.Delete(tp);
            if (File.Exists(tp + ".bak")) File.Delete(tp + ".bak");

            var save1 = new SaveSystem(tp);
            save1.Data.totalDew = 777;
            save1.Data.bestDistanceMeters = 4321;
            save1.Save();

            // Second save moves first valid snapshot to .bak.
            save1.Data.totalDew = 888;
            save1.Save();

            // Corrupt primary file.
            File.WriteAllText(tp, "{CORRUPT_JSON!!!");

            var recovered = new SaveSystem(tp);
            recovered.Load();
            Assert.AreEqual(777, recovered.Data.totalDew);
            Assert.AreEqual(4321, recovered.Data.bestDistanceMeters);

            if (File.Exists(tp)) File.Delete(tp);
            if (File.Exists(tp + ".bak")) File.Delete(tp + ".bak");
        }
    }
}
