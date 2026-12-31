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
                if (run.Scheduler.RemainingCount < before) fired.Add(next);
                next = run.Scheduler.HasNext ? run.Scheduler.Next : default;
                before = run.Scheduler.RemainingCount;
                seconds += Dt;
                if (Mathf.RoundToInt(seconds * 60f) % 600 == 0) yield return null;
            }

            Assert.IsTrue(run.MabelBoss.IsActive, $"Stuck at {tavi.WorldX:F0} m after {fired.Count}/{total} events.");
            Assert.AreEqual(total, fired.Count, "Every scheduled event must fire.");
            Assert.GreaterOrEqual(tavi.WorldX, 12000f);
            for (int i = 1; i < fired.Count; i++)
                Assert.GreaterOrEqual(fired[i].TriggerDistanceMeters, fired[i - 1].TriggerDistanceMeters);
            Assert.AreEqual(RegionId.BlackGlass, run.ActiveRegion);
            input.SetSimulatedInput(false, false, 0f);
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
            Assert.IsTrue(spawner.ActiveEntities.All(e => seen.Contains(e) || e.WorldX > tavi.WorldX + 164f), "Nothing pops up in view.");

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
