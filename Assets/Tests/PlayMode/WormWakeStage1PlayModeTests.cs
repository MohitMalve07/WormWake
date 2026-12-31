using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakeStage1PlayModeTests
    {
        private const float Dt = 1f / 60f;

        private static IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;
        }

        /// <summary>A rider who only holds never beats a boss, so both must leave and let the queue carry on.</summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator FullRun_ReachesMabelWithEveryEventInOrder()
        {
            yield return LoadScene();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var input = Object.FindAnyObjectByType<OneThumbInputHandler>();

            var mabel = Object.FindAnyObjectByType<MabelController>();

            run.StartNewRun(901);
            input.SetSimulatedInput(true, true, 0f);
            int total = run.Scheduler.RemainingCount;
            var fired = new List<EncounterEvent>();
            float seconds = 0f;
            var next = run.Scheduler.Next;
            int before = total;

            while (seconds < 600f && !run.MabelBoss.IsActive)
            {
                run.StepFixed(Dt);
                tavi.Simulation.RefillCanteen(3);
                // Compared with the last step, not with before StepFixed: the game also runs by itself during a yield.
                if (run.Scheduler.RemainingCount < before)
                {
                    fired.Add(next);
                    if (next.Type == EncounterType.Boss) Assert.IsFalse(mabel.Simulation.IsVisiting, "One big event at a time.");
                }
                next = run.Scheduler.HasNext ? run.Scheduler.Next : default;
                before = run.Scheduler.RemainingCount;
                seconds += Dt;
                if (Mathf.RoundToInt(seconds * 60f) % 600 == 0) yield return null;
            }

            Assert.IsTrue(run.MabelBoss.IsActive, $"Stuck at {tavi.WorldX:F0} m after {fired.Count}/{total} events.");
            Assert.AreEqual(total, fired.Count, "Every scheduled event must fire.");
            Assert.GreaterOrEqual(WorldScale.TraveledMeters(tavi.WorldX), 12000);
            for (int i = 1; i < fired.Count; i++)
                Assert.GreaterOrEqual(fired[i].TriggerDistanceMeters, fired[i - 1].TriggerDistanceMeters);
            Assert.AreEqual(RegionId.BlackGlass, run.ActiveRegion);
            AssertLooksLike(RegionId.BlackGlass);
            input.SetSimulatedInput(false, false, 0f);
        }

        /// <summary>Sky, hills, sand and the color above the sky all show one region, with nothing left half faded.</summary>
        private static void AssertLooksLike(RegionId region)
        {
            var art = Object.FindAnyObjectByType<ParallaxBackdropController>();
            Assert.IsFalse(art.IsBlending);
            Assert.AreEqual(region, art.ActiveRegion);
            string name = region == RegionId.GoldsandSea ? "env_goldsand" : region == RegionId.SaltMirror ? "env_salt"
                : region == RegionId.SunkenCity ? "env_city" : "env_glass";
            int shown = 0;
            foreach (var sr in art.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!sr.enabled || sr.name.Contains("Sun") || sr.name.Contains("Flare")) continue;
                shown++;
                StringAssert.StartsWith(name, sr.sprite.name, sr.name);
                Assert.AreEqual(1f, sr.color.a, sr.name);
            }
            Assert.AreEqual(12, shown);
            Assert.Less(ColorGap(art.GetActiveTopSkyColor(), Camera.main.backgroundColor), 0.01f);
            Assert.Less(ColorGap(((Color)MiragePalette.GetColor32(Region(region).sandLayers[0])).linear, SandColor()), 0.01f, $"sand in {region}");
        }

        private static RegionConfig Region(RegionId id) => Resources.FindObjectsOfTypeAll<RegionConfig>().First(r => r.regionId == id);

        private static Color SandColor()
        {
            var sand = Object.FindAnyObjectByType<DuneSandRenderer>();
            sand.RebuildMesh();
            return sand.GetComponent<MeshFilter>().sharedMesh.colors[0];
        }

        private static float ColorGap(Color a, Color b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

        [UnityTest]
        public IEnumerator RegionChange_BlendsEveryLayerWithoutAJump()
        {
            yield return LoadScene();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            run.StartNewRun(906);
            AssertLooksLike(RegionId.GoldsandSea);
            foreach (var region in new[] { RegionId.SaltMirror, RegionId.SunkenCity, RegionId.BlackGlass, RegionId.GoldsandSea })
            {
                run.TransitionToRegion(region);
                Color sand = SandColor(), top = Camera.main.backgroundColor;
                for (float t = 0f; t < RegionProgressionRules.TransitionDurationSeconds + 0.1f; t += Dt)
                {
                    run.StepFixed(Dt);
                    tavi.Simulation.RefillCanteen(3);
                    Assert.Less(ColorGap(sand, SandColor()), 0.03f, $"sand jumps into {region} at {t:F2} s");
                    Assert.Less(ColorGap(top, Camera.main.backgroundColor), 0.03f, $"sky jumps into {region} at {t:F2} s");
                    sand = SandColor();
                    top = Camera.main.backgroundColor;
                }
                AssertLooksLike(region);
            }
        }

        [UnityTest]
        public IEnumerator NewRun_AlwaysStartsWithACleanView()
        {
            yield return LoadScene();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var mabel = Object.FindAnyObjectByType<MabelController>();
            var sand = Object.FindAnyObjectByType<DuneSandRenderer>();
            var cam = Object.FindAnyObjectByType<SurfCameraController>();
            run.StartNewRun(907);
            Vector3 home = cam.transform.position;

            for (int i = 0; i < 12; i++)
            {
                // End the run at a different bad moment each time: mid-blend, in her shadow, in her leap, shaking, or at sunrise.
                if (i % 4 != 3) run.TransitionToRegion((RegionId)(1 + i % 3));
                for (int s = 0; s < 20 + i * 25; s++) run.StepFixed(Dt);
                if (i % 3 == 0)
                {
                    mabel.Simulation.SummonLunge(tavi.WorldX);
                    for (int s = 0; s < 30; s++) run.StepFixed(Dt);
                }
                if (i % 3 == 1) mabel.Simulation.ForceTriggerLunge(tavi.WorldX, null, GameStateManager.Instance.Tuning, default, run.KiteMods);
                if (i % 3 == 1) for (int s = 0; s < 40; s++) run.StepFixed(Dt); // Her shadow slides off after her.
                if (i % 4 == 3) Object.FindAnyObjectByType<ParallaxBackdropController>().SetSunriseMode(true, immediate: false);
                run.StepFixed(Dt);
                if (i % 3 == 0) Assert.Greater(sand.ShadowFrontX, tavi.WorldX, "Her shadow lies over Tavi.");
                if (i % 3 == 1) Assert.Less(sand.ShadowFrontX, 0f, "No shadow while she leaps.");
                cam.AddShake(1f);
                cam.PulseCleanStretch();

                run.StartNewRun(907);
                AssertLooksLike(RegionId.GoldsandSea);
                Assert.Less(sand.ShadowFrontX, 0f);
                Assert.Less(Vector3.Distance(home, cam.transform.position), 0.001f, $"camera after run {i}");
                if (i % 4 == 0) yield return null;
            }
        }

        /// <summary>Counter, queue, regions and the record flag must all mean the same meters.</summary>
        [UnityTest]
        public IEnumerator Distance_IsTheSameForCounterEventsAndRecordFlag()
        {
            yield return LoadScene();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var spawner = Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            var flag = new GameObject("Flag", typeof(SpriteRenderer)).AddComponent<BestRunFlagMarker>();

            run.StartNewRun(905);
            var mabel = Object.FindAnyObjectByType<MabelController>();
            var counter = Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include).First(t => t.name == "DistanceText");
            flag.SetTarget(1500, terrain.Heightfield);
            int before = run.Scheduler.RemainingCount;
            int last = WorldScale.TraveledMeters(tavi.WorldX);
            bool flagPassed = false;
            for (int i = 0; i < 60 * 120 && run.ActiveRegion != RegionId.SaltMirror; i++)
            {
                run.StepFixed(Dt);
                tavi.Simulation.RefillCanteen(3);
                int now = WorldScale.TraveledMeters(tavi.WorldX);
                Assert.LessOrEqual(now - last, 2, "The counter must climb smoothly.");
                last = now;
                Assert.AreEqual($"{now}M", counter.text);
                flagPassed |= flag.CheckAndStep(tavi.WorldX, terrain.Heightfield);
                if (!mabel.Simulation.IsArchRideable) // Her leap holds the queue.
                    Assert.AreEqual(now >= 1500, run.Scheduler.RemainingCount < before, $"first oasis at {now} m");
                Assert.AreEqual(WorldScale.ToTraveled(tavi.WorldX) >= 1500f, flagPassed, $"record flag at {now} m");
            }
            Assert.GreaterOrEqual(last, 3000);
            Assert.AreEqual(last, spawner.RegionStartMeters, 2f);
            Object.Destroy(flag.gameObject);
        }

        [UnityTest]
        public IEnumerator BossFight_ClearsTheRoad_AndGroupsReturnOutOfSightAfterIt()
        {
            yield return LoadScene();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var spawner = Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            var crab = Object.FindAnyObjectByType<TollCrabController>(FindObjectsInactive.Include);

            run.StartNewRun(904);
            int Ahead() => spawner.ActiveEntities.Count(e => e.WorldX > tavi.WorldX + GrayBoxEntitySpawner.BeyondScreenMeters - 5f);
            for (int i = 0; i < 60 * 200 && !run.Scheduler.IsRunning; i++) Step();
            Assert.IsTrue(run.Scheduler.IsRunning);
            Assert.AreEqual(0, Ahead(), "The road ahead is clear when the fight starts.");

            for (int i = 0; i < 60 * 60 && run.Scheduler.IsRunning; i++)
            {
                Step();
                Assert.IsTrue(spawner.ActiveEntities.All(e => e.Type == EnemyType.Scuttle || e.IsProjectile || e.WorldX < tavi.WorldX + GrayBoxEntitySpawner.BeyondScreenMeters), "Only Scuttles join a fight.");
                crab.Simulation.TryRegisterClawSlam();
            }
            Assert.IsFalse(run.Scheduler.IsRunning);
            var seen = new HashSet<GrayBoxEntity>(spawner.ActiveEntities.Where(e => e.WorldX < tavi.WorldX + GrayBoxEntitySpawner.BeyondScreenMeters));
            Step();
            Assert.Greater(Ahead(), 0, "Groups return after the fight.");
            Assert.IsTrue(spawner.ActiveEntities.All(e => seen.Contains(e) || e.WorldX > tavi.WorldX + 186f), "Nothing pops up in view.");

            void Step()
            {
                run.StepFixed(Dt);
                tavi.Simulation.RefillCanteen(3);
            }
        }

        /// <summary>A Storm slam pops neighbours from the same list the contact loop is walking.</summary>
        [UnityTest]
        public IEnumerator StormSlam_PopsNeighboursWithoutTouchingFarEnemies()
        {
            yield return LoadScene();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var spawner = Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            var tuning = GameStateManager.Instance.Tuning;

            run.StartNewRun(903);
            spawner.ResetSpawner(new SeededGeneratorRng(903));
            for (int i = 0; i < 9; i++) run.Rewards.AwardSlam(1, WakeZone.Safe, tuning, run.KiteMods);
            Assert.AreEqual(FlowStage.Storm, run.Rewards.Stage);

            tavi.Simulation.PlaceForTest(300f, 90f, 100f, -40f, TaviRideMode.Airborne, 1);
            spawner.SpawnDirect(EnemyType.Scuttle, 325f, 100f);
            spawner.SpawnDirect(EnemyType.Scuttle, 330f, 100f);
            var far = spawner.SpawnDirect(EnemyType.Scuttle, 500f, 100f);
            spawner.SpawnDirect(EnemyType.Scuttle, 300f, 100f);

            spawner.CheckInteractions(tavi, tuning, run.KiteMods);
            Assert.AreEqual(1, spawner.ActiveEntities.Count);
            Assert.AreSame(far, spawner.ActiveEntities[0]);
        }

        [UnityTest]
        public IEnumerator HealingWhileInvulnerable_KeepsFlow()
        {
            yield return LoadScene();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var tuning = GameStateManager.Instance.Tuning;

            run.StartNewRun(902);
            tavi.Simulation.ApplyDamage(2, tuning);
            for (int i = 0; i < 9; i++) run.Rewards.AwardSlam(1, WakeZone.Safe, tuning, run.KiteMods);
            Assert.AreEqual(FlowStage.Storm, run.Rewards.Stage);

            Assert.Greater(tavi.Simulation.InvulnerabilityTimer, 0f);
            tavi.Simulation.RefillCanteen(1);
            Assert.AreEqual(FlowStage.Storm, run.Rewards.Stage, "A refill is not a hit.");
        }
    }
}
