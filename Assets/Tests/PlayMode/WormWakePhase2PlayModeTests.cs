using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase2PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CoreRewardsScene_WakeInTeethWithFlowEarnsDewAndOutperformsSafe()
        {
            yield return LoadScene();

            var run = Object.FindFirstObjectByType<GrayBoxRunController>();
            var tavi = Object.FindFirstObjectByType<TaviController>();
            var mabel = Object.FindFirstObjectByType<MabelController>();
            var gm = GameStateManager.Instance;
            Assert.IsNotNull(run);

            run.StartNewRun(501);
            var kite = RunKiteModifiers.Build(null);

            // Safe earns 0 Wake dew even with active Flow.
            run.Rewards.RegisterCleanMove(gm.Tuning);
            int safeDew = 0;
            for (int i = 0; i < 60; i++) safeDew += run.Rewards.StepWake(1f / 60f, WakeZone.Safe, gm.Tuning, kite);

            // Teeth earns 16+ Wake dew/sec with active Flow.
            int teethDew = 0;
            for (int i = 0; i < 60; i++) teethDew += run.Rewards.StepWake(1f / 60f, WakeZone.Teeth, gm.Tuning, kite);

            Assert.AreEqual(0, safeDew);
            Assert.GreaterOrEqual(teethDew, 16);
            Assert.Greater(run.Rewards.RunDew, 0);
            Assert.IsNotNull(mabel);
            Assert.IsNotNull(tavi);
        }

        [UnityTest]
        public IEnumerator CoreRewardsScene_FlowScarfSlicesScuttleInGaleAndStormShockwaveClearsNearby()
        {
            yield return LoadScene();

            var run = Object.FindFirstObjectByType<GrayBoxRunController>();
            var tavi = Object.FindFirstObjectByType<TaviController>();
            var spawner = Object.FindFirstObjectByType<GrayBoxEntitySpawner>();
            var gm = GameStateManager.Instance;
            Assert.IsNotNull(run.ScarfRenderer);

            run.StartNewRun(502);
            spawner.ResetSpawner(new SeededGeneratorRng(502));
            run.ScarfRenderer.SetFlowStage(FlowStage.Gale);
            run.ScarfRenderer.ResetScarf(tavi.WorldX - 4f, tavi.WorldY + 14f, FlowStage.Gale);

            Vector2 blockPos = run.ScarfRenderer.GetBlockPositionMeters(4);
            spawner.SpawnDirect(EnemyType.Scuttle, blockPos.x, blockPos.y);
            int sliced = spawner.CheckGaleScarfSlice(run.ScarfRenderer);
            Assert.AreEqual(1, sliced, "Gale scarf block must slice overlapping Scuttle.");

            // Storm shockwave clears nearby Scuttles.
            spawner.SpawnDirect(EnemyType.Scuttle, 200f, 50f);
            spawner.SpawnDirect(EnemyType.Scuttle, 220f, 50f);
            spawner.SpawnDirect(EnemyType.Scuttle, 300f, 50f);
            int popped = spawner.ApplyStormSlamShockwave(205f, 50f, 36f);
            Assert.AreEqual(2, popped, "Storm shockwave must pop only Scuttles within radius.");
        }

        [UnityTest]
        public IEnumerator CoreRewardsScene_ExpressTrickAndThreaderTrickFireInLiveSimulation()
        {
            yield return LoadScene();

            var run = Object.FindFirstObjectByType<GrayBoxRunController>();
            var tavi = Object.FindFirstObjectByType<TaviController>();
            var terrain = Object.FindFirstObjectByType<DuneTerrainSystem>();
            var spawner = Object.FindFirstObjectByType<GrayBoxEntitySpawner>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(503);
            spawner.ResetSpawner(new SeededGeneratorRng(503));

            var tricks = new List<TrickType>();
            run.Rewards.OnTrickAwarded += (t, _) => tricks.Add(t);

            // Express: jump off dune index 0 and land on dune index 2+.
            var seg2 = terrain.Heightfield.ActiveSegments[2];
            float landX = seg2.crestX + 20f;
            float landY = terrain.Heightfield.GetHeight(landX);
            tavi.InputHandler.SetSimulatedInput(true, false, 0f);
            tavi.Simulation.SetTakeoffDuneIndex(0);
            tavi.Simulation.PlaceForTest(landX, landY + 0.05f, 120f, -140f, TaviRideMode.Airborne, 1);
            for (int i = 0; i < 10 && tavi.Mode == TaviRideMode.Airborne; i++)
            {
                run.StepFixed(1f / 60f);
            }
            Assert.Contains(TrickType.Express, tricks);

            // Threader: pass within 8 px outside a Prickler hitbox without touching it.
            tavi.Simulation.PlaceForTest(500f, 100f, 120f, 0f, TaviRideMode.Airborne, 1);
            var p = spawner.SpawnDirect(EnemyType.Prickler, 500f, 83f); // dist=27 vs hitR=23 -> clearance=4 px <= 8 px.
            spawner.CheckInteractions(tavi, gm.Tuning, RunKiteModifiers.Build(null));
            Assert.IsFalse(p.HitTavi);
            tavi.Simulation.PlaceForTest(512f, 100f, 120f, 0f, TaviRideMode.Airborne, 1);
            spawner.CheckInteractions(tavi, gm.Tuning, RunKiteModifiers.Build(null));
            Assert.Contains(TrickType.Threader, tricks);
            tavi.InputHandler.SetSimulatedInput(false, false, 0f);
        }

        [UnityTest]
        public IEnumerator CoreRewardsScene_WormRideCollectsRelicsBanksOnExitAndFirstRunSneezeProtects()
        {
            yield return LoadScene();

            var run = Object.FindFirstObjectByType<GrayBoxRunController>();
            var tavi = Object.FindFirstObjectByType<TaviController>();
            var mabel = Object.FindFirstObjectByType<MabelController>();
            var terrain = Object.FindFirstObjectByType<DuneTerrainSystem>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(504, enableFirstRunOnboarding: true);
            Assert.IsTrue(run.FirstRunDirector.IsFirstRunProtected);

            // Mabel catches Tavi during First-Run protection -> zero canteen damage!
            int startCanteens = tavi.Simulation.Canteens;
            mabel.Simulation.IsDormantForOnboarding = false;
            mabel.Simulation.NotifyFreeSneezeCompleted(tavi.WorldX + 135f, gm.Tuning, RunKiteModifiers.Build(null));
            run.StepFixed(1f / 60f);
            Assert.AreEqual(startCanteens, tavi.Simulation.Canteens, "First run cannot lose canteens before first Worm Ride.");

            // Land on Worm Ride arch, collect relics, and exit safely.
            var prog = RunProgressionModifiers.Compute(gm.Tuning, null, null);
            var kite = RunKiteModifiers.Build(null);
            mabel.Simulation.ForceEasyOnboardingLunge(tavi.WorldX, terrain.Heightfield, gm.Tuning, prog, kite);
            float midX = (mabel.Simulation.ArchStartX + mabel.Simulation.ArchEndX) * 0.5f;
            mabel.Simulation.TrySampleArch(midX, out float archY, out _);

            tavi.InputHandler.SetSimulatedInput(true, true, 0f);
            tavi.Simulation.PlaceForTest(midX, archY + 1f, 110f, -20f, TaviRideMode.Airborne, 1);
            run.StepFixed(1f / 60f);
            Assert.AreEqual(TaviRideMode.WormRide, tavi.Mode);

            for (int i = 0; i < 45; i++) run.StepFixed(1f / 60f);
            Assert.GreaterOrEqual(run.Rewards.UnsavedWormRideRelics.Count, 1);

            tavi.InputHandler.SetSimulatedInput(true, false, 0f);
            run.StepFixed(1f / 60f);
            Assert.GreaterOrEqual(run.Rewards.SavedRunRelics.Count, 1);
            Assert.IsFalse(run.FirstRunDirector.IsFirstRunProtected);
            tavi.InputHandler.SetSimulatedInput(false, false, 0f);
        }
    }
}
