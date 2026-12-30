using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase1PlayModeTests
    {
        private IEnumerator LoadGrayBoxScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator GrayBoxScene_SurfHoldReleaseSteerAndBrakeWorkEndToEnd()
        {
            yield return LoadGrayBoxScene();

            var run = Object.FindFirstObjectByType<GrayBoxRunController>();
            var tavi = Object.FindFirstObjectByType<TaviController>();
            var terrain = Object.FindFirstObjectByType<DuneTerrainSystem>();
            Assert.IsNotNull(run);
            Assert.IsNotNull(tavi);
            Assert.IsNotNull(terrain);

            run.StartNewRun(101);
            float startX = tavi.WorldX;

            // Hold downhill to accelerate.
            tavi.InputHandler.SetSimulatedInput(true, true, 0f);
            for (int i = 0; i < 30; i++) run.StepFixed(1f / 60f);
            Assert.Greater(tavi.WorldX, startX + 20f);

            // Brake on sand by sliding back while holding.
            float preBrakeSpeed = tavi.Speed;
            tavi.InputHandler.SetSimulatedInput(true, true, -1f);
            for (int i = 0; i < 20; i++) run.StepFixed(1f / 60f);
            Assert.LessOrEqual(tavi.Speed, preBrakeSpeed + 5f);

            // Release off next crest launches into air.
            bool wentAirborne = false;
            tavi.InputHandler.SetSimulatedInput(true, false, 0f);
            for (int i = 0; i < 180; i++)
            {
                run.StepFixed(1f / 60f);
                if (tavi.Mode == TaviRideMode.Airborne)
                {
                    wentAirborne = true;
                    break;
                }
            }
            Assert.IsTrue(wentAirborne, "Releasing hold off a crest must launch Tavi airborne.");
            tavi.InputHandler.SetSimulatedInput(false, false, 0f);
        }

        [UnityTest]
        public IEnumerator GrayBoxScene_ScuttleSlamBouncesAndPricklerDamagesWithIFrames()
        {
            yield return LoadGrayBoxScene();

            var run = Object.FindFirstObjectByType<GrayBoxRunController>();
            var tavi = Object.FindFirstObjectByType<TaviController>();
            var spawner = Object.FindFirstObjectByType<GrayBoxEntitySpawner>();
            var gm = GameStateManager.Instance;
            Assert.IsNotNull(spawner);

            run.StartNewRun(202);
            spawner.ResetSpawner(new SeededGeneratorRng(202));
            tavi.InputHandler.SetSimulatedInput(true, true, 0f);

            // Spawn Scuttle right beneath airborne Tavi.
            tavi.Simulation.PlaceForTest(100f, 90f, 100f, -20f, TaviRideMode.Airborne, 1);
            spawner.SpawnDirect(EnemyType.Scuttle, 102f, 95f);
            run.StepFixed(1f / 60f);
            Assert.AreEqual(1, tavi.Simulation.SlamCount, "Slamming Scuttle must register a slam bounce.");
            Assert.AreEqual(gm.Tuning.slamBounceUp, tavi.Simulation.Vy, 1f);

            // Spawn Prickler overlapping Tavi: first hit deducts 1 canteen, second hit blocked by i-frames.
            int beforeCanteens = tavi.Simulation.Canteens;
            tavi.Simulation.PlaceForTest(200f, 80f, 80f, 0f, TaviRideMode.Airborne, 1);
            spawner.SpawnDirect(EnemyType.Prickler, 200f, 86f);
            spawner.CheckInteractions(tavi, gm.Tuning, RunKiteModifiers.Build(null));
            Assert.AreEqual(beforeCanteens - 1, tavi.Simulation.Canteens);
            Assert.Greater(tavi.Simulation.InvulnerabilityTimer, 0f);

            spawner.SpawnDirect(EnemyType.Prickler, tavi.WorldX, tavi.WorldY + 6f);
            spawner.CheckInteractions(tavi, gm.Tuning, RunKiteModifiers.Build(null));
            Assert.AreEqual(beforeCanteens - 1, tavi.Simulation.Canteens, "I-frames must block consecutive hits.");
            tavi.InputHandler.SetSimulatedInput(false, false, 0f);
        }

        [UnityTest]
        public IEnumerator GrayBoxScene_MabelLungeCreatesRideableWormRideArch()
        {
            yield return LoadGrayBoxScene();

            var run = Object.FindFirstObjectByType<GrayBoxRunController>();
            var tavi = Object.FindFirstObjectByType<TaviController>();
            var mabel = Object.FindFirstObjectByType<MabelController>();
            var terrain = Object.FindFirstObjectByType<DuneTerrainSystem>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(303);
            var prog = RunProgressionModifiers.Compute(gm.Tuning, null, null);
            var kite = RunKiteModifiers.Build(null);

            mabel.Simulation.ForceTriggerLunge(tavi.WorldX, terrain.Heightfield, gm.Tuning, prog, kite);
            Assert.IsTrue(mabel.Simulation.IsArchRideable);

            float midArchX = (mabel.Simulation.ArchStartX + mabel.Simulation.ArchEndX) * 0.5f;
            Assert.IsTrue(mabel.Simulation.TrySampleArch(midArchX, out float archY, out _));

            tavi.InputHandler.SetSimulatedInput(true, true, 0f);
            tavi.Simulation.PlaceForTest(midArchX, archY + 1f, 110f, -25f, TaviRideMode.Airborne, 1);
            run.StepFixed(1f / 60f);

            Assert.AreEqual(TaviRideMode.WormRide, tavi.Mode);
            Assert.AreEqual(MabelState.Riding, mabel.Simulation.State);
            tavi.InputHandler.SetSimulatedInput(false, false, 0f);
        }
    }
}
