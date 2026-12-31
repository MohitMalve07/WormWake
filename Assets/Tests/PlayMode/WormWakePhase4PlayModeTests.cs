using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase4PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator GoldsandSeaScene_FinalArtParallaxPipAndVfxPoolRunCleanly()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var parallax = Object.FindAnyObjectByType<ParallaxBackdropController>();
            Assert.IsNotNull(run);
            Assert.IsNotNull(parallax);
            Assert.IsNotNull(run.Vfx);
            Assert.IsNotNull(run.PipCombat);
            Assert.IsNotNull(run.TollCrab);

            run.StartNewRun(601);
            for (int i = 0; i < 20; i++) run.StepFixed(1f / 60f);
            Assert.IsNotNull(run.Vfx);
        }

        [UnityTest]
        public IEnumerator GoldsandSeaScene_SnatcherStealsDewAndSlamRecoversTwenty()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var spawner = Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(602);
            spawner.ResetSpawner(new SeededGeneratorRng(602));
            run.Rewards.AwardPickupDew(15);

            // Non-slam collision steals 10 dew and makes Snatcher flee.
            tavi.Simulation.PlaceForTest(200f, 50f, 100f, 30f, TaviRideMode.GroundedDune, 1);
            var thief = spawner.SpawnDirect(EnemyType.Snatcher, 200f, 65f);
            spawner.CheckInteractions(tavi, gm.Tuning);
            Assert.AreEqual(5, run.Rewards.RunDew);
            Assert.IsTrue(thief.IsFleeing);

            // Slamming a Snatcher recovers 20 dew and bounces Tavi.
            tavi.Simulation.PlaceForTest(300f, 90f, 100f, -40f, TaviRideMode.Airborne, 1);
            spawner.SpawnDirect(EnemyType.Snatcher, 300f, 92f);
            spawner.CheckInteractions(tavi, gm.Tuning);
            Assert.GreaterOrEqual(run.Rewards.RunDew, 25);
        }

        [UnityTest]
        public IEnumerator GoldsandSeaScene_TollCrabFourOpenClawSlamsDefeatBossAndRefillCanteen()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(604);
            tavi.Simulation.ApplyDamage(1, gm.Tuning);
            Assert.AreEqual(2, tavi.Simulation.Canteens);

            run.TollCrab.StartEncounter(tavi.WorldX, terrain.Heightfield);
            Assert.IsTrue(run.TollCrab.Simulation.IsActive);

            for (int hit = 1; hit <= 4; hit++)
            {
                run.TollCrab.Simulation.ForceOpenClawForTest();
                float cx = run.TollCrab.Simulation.WorldX - 34f;
                float cy = run.TollCrab.Simulation.WorldY + 34f;
                tavi.Simulation.PlaceForTest(cx, cy - 10f, 100f, -20f, TaviRideMode.Airborne, 1);
                run.TollCrab.StepBoss(1f / 60f, tavi, terrain.Heightfield, gm.Tuning, null, run.Vfx, null);
                Assert.AreEqual(hit - 1, run.TollCrab.Simulation.HitsTaken, "a touch is not a hit");
                for (int i = 0; i < 4 && !tavi.Simulation.IsDiving; i++)
                    tavi.Simulation.Step(1f / 60f, new InputFrame { IsHolding = i > 0 }, terrain.Heightfield, null, gm.Tuning, RunProgressionModifiers.Compute(gm.Tuning, null, null));
                run.TollCrab.StepBoss(1f / 60f, tavi, terrain.Heightfield, gm.Tuning, null, run.Vfx, null);
                Assert.AreEqual(hit, run.TollCrab.Simulation.HitsTaken);
            }

            Assert.AreEqual(TollCrabPhase.Defeated, run.TollCrab.Simulation.Phase);
            Assert.AreEqual(3, tavi.Simulation.Canteens, "Defeating Toll Crab must refill 1 canteen.");
        }
    }
}
