using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    /// <summary>Start, all three bosses, death, results, start again. And the rules that replaced the kites.</summary>
    public class WormWakeWholeLoopPlayModeTests
    {
        private const float Dt = 1f / 60f;
        private string _save;
        private GrayBoxRunController _run;
        private TaviController _tavi;
        private OneThumbInputHandler _input;
        private GrayBoxEntitySpawner _spawner;
        private WormWakeProfileService _profile;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;
            _run = Object.FindAnyObjectByType<GrayBoxRunController>();
            _tavi = Object.FindAnyObjectByType<TaviController>();
            _input = Object.FindAnyObjectByType<OneThumbInputHandler>();
            _spawner = Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            _profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            _save = Path.Combine(Application.temporaryCachePath, "wormwake_wholeloop.json");
            DeleteSave();
            _profile.ConfigureForTest(new SaveSystem(_save));
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_input != null) _input.SetSimulatedInput(false, false, 0f);
            DeleteSave();
        }

        private void DeleteSave()
        {
            if (File.Exists(_save)) File.Delete(_save);
            if (File.Exists(_save + ".bak")) File.Delete(_save + ".bak");
        }

        private void Coast(float seconds, System.Func<bool> until, bool keepAlive)
        {
            _input.SetSimulatedInput(true, false, 0f);
            for (float t = 0f; t < seconds && !until(); t += Dt)
            {
                if (keepAlive) _tavi.Simulation.RefillCanteen(3);
                _run.StepFixed(Dt);
            }
            Assert.IsTrue(until(), $"nothing after {seconds} s at {_tavi.WorldX:F0} m");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator MeetsAllThreeBosses_ThenDeath_Results_AndAFreshStart()
        {
            _run.StartNewRun(77);
            _run.Scheduler.Reset(new[]
            {
                new EncounterEvent { Type = EncounterType.Boss, Boss = BossType.TollCrab, TriggerDistanceMeters = 100 },
                new EncounterEvent { Type = EncounterType.Boss, Boss = BossType.KiteBaron, TriggerDistanceMeters = 200 }
            }, 200);
            var crab = Object.FindAnyObjectByType<TollCrabController>(FindObjectsInactive.Include);
            Coast(40f, () => crab.Simulation.IsActive, true);
            Coast(80f, () => !crab.Simulation.IsActive, true);
            yield return null;
            Coast(80f, () => _run.KiteBaron.Simulation.IsActive, true);
            Coast(80f, () => !_run.KiteBaron.Simulation.IsActive, true);
            yield return null;
            Coast(80f, () => !Object.FindAnyObjectByType<MabelController>().Simulation.IsVisiting, true);
            WormWakeThornFightPlayModeTests.WinFight(_run);
            Assert.IsTrue(_run.MabelBefriendedThisRun);
            int dew = _run.Rewards.RunDew;
            Assert.Greater(dew, 0);

            Coast(240f, () => _run.AwaitingTickleDecision || !_tavi.IsAlive, false);
            if (_run.AwaitingTickleDecision) _run.DeclineTickleRevive();
            Assert.AreEqual(GameState.Results, GameStateManager.Instance.CurrentState);
            Assert.IsTrue(_run.LastRunSummary.BefriendedMabel);
            Assert.AreEqual("YOU TAMED MABEL!", ResultsHeadlineSelector.Pick(_run.LastRunSummary, 99999));
            Assert.GreaterOrEqual(_profile.Data.totalDew, dew);
            Assert.AreEqual(3, _profile.Data.unlockedThornIds.Count);

            _run.StartNewRun(78);
            Assert.AreEqual(GameState.Playing, GameStateManager.Instance.CurrentState);
            Assert.AreEqual(0, _run.Rewards.RunDew);
            Assert.AreEqual(0, _run.RegionLoopCount);
            Assert.IsFalse(_run.MabelBefriendedThisRun);
            Assert.AreEqual(0f, _tavi.Simulation.Momentum);
            Assert.AreEqual(RegionId.GoldsandSea, _run.ActiveRegion);
            for (int i = 0; i < 300; i++) _run.StepFixed(Dt);
            Assert.IsTrue(_tavi.IsAlive);
        }

        private static int DangerArrows()
        {
            int n = 0;
            foreach (var sign in Object.FindObjectsByType<DangerLaneSign>(FindObjectsInactive.Include))
                foreach (var arrow in sign.GetComponentsInChildren<SpriteRenderer>()) if (arrow.enabled) n++;
            return n;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RestartInTheMiddleOfAWarning_LeavesNoArrowsOrBossBehind()
        {
            foreach (var boss in new[] { BossType.Mabel, BossType.KiteBaron })
            {
                _run.StartNewRun(91);
                _run.Scheduler.Reset(new[] { new EncounterEvent { Type = EncounterType.Boss, Boss = boss, TriggerDistanceMeters = 30 } });
                Coast(60f, () => DangerArrows() > 0, true);
                _run.StartNewRun(92);
                _run.StepFixed(Dt);
                yield return null;
                Assert.AreEqual(0, DangerArrows(), boss.ToString());
                Assert.IsFalse(_run.MabelBoss.IsActive);
                Assert.IsFalse(_run.KiteBaron.Simulation.IsActive);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator SleepingPlayer_NeverBeatsTheCrabOrTheBaron()
        {
            foreach (var boss in new[] { BossType.TollCrab, BossType.KiteBaron })
            {
                _run.StartNewRun(94);
                _run.Scheduler.Reset(new[] { new EncounterEvent { Type = EncounterType.Boss, Boss = boss, TriggerDistanceMeters = 30 } });
                bool Active() => _run.TollCrab.Simulation.IsActive || _run.KiteBaron.Simulation.IsActive;
                Coast(60f, Active, true);
                int hits = 0;
                _tavi.Simulation.OnDamaged += () => hits++;
                Coast(80f, () => !Active(), true);
                Assert.AreEqual(0, _run.TollCrab.Simulation.HitsTaken + _run.KiteBaron.Simulation.KnotsPopped, boss.ToString());
                Assert.GreaterOrEqual(hits, 3, boss + " would have killed a sleeping player");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator KiteBaron_SwoopHurtsAFlyingRider_AndSparesAGroundedOne()
        {
            var tuning = GameStateManager.Instance.Tuning;
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>().Heightfield;
            foreach (float height in new[] { 30f, 0f })
            {
                _run.StartNewRun(93);
                float x = _tavi.WorldX + 60f, y = terrain.GetHeight(x) + height;
                _run.KiteBaron.StartEncounter(x, terrain);
                int swoops = 0;
                var last = KiteBaronPhase.Inactive;
                for (int i = 0; i < 60 * 12 && swoops == 0; i++)
                {
                    _tavi.Simulation.PlaceForTest(x, y, 100f, 0f, height > 0f ? TaviRideMode.Airborne : TaviRideMode.GroundedDune, 1);
                    _run.KiteBaron.StepBoss(Dt, _tavi, terrain, tuning, null, _run.Vfx, null);
                    var phase = _run.KiteBaron.Simulation.Phase;
                    if (last == KiteBaronPhase.Swooping && phase != last) swoops++;
                    last = phase;
                }
                Assert.AreEqual(1, swoops);
                Assert.AreEqual(height > 0f ? 2 : 3, _tavi.Simulation.Canteens);
                if (height > 0f) Assert.AreEqual("BOSS", _tavi.Simulation.LastDamageSource);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Oasis_PaysCleanRiding_WithWaterOrWithSpeed()
        {
            var tuning = GameStateManager.Instance.Tuning;
            foreach (var (clean, canteens, wantCanteens, wantMomentum) in new[] { (2, 2, 2, 0f), (5, 2, 3, 0f), (5, 3, 3, FlowAndRewardSimulation.OasisMomentum) })
            {
                _run.StartNewRun(81);
                if (canteens < 3) _tavi.Simulation.ApplyDamage(1, tuning);
                for (int i = 0; i < clean; i++) _run.Rewards.RegisterCleanMove(tuning);
                _run.Scheduler.Reset(new[] { new EncounterEvent { Type = EncounterType.Oasis, TriggerDistanceMeters = 0 } });
                _run.StepFixed(Dt);
                Assert.AreEqual(wantCanteens, _tavi.Simulation.Canteens, $"{clean} clean, {canteens} canteens");
                Assert.AreEqual(wantMomentum, _tavi.Simulation.Momentum, 0.01f);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Pip_ShootsHunters_AndLeavesBouncePadsAlone()
        {
            foreach (var type in new[] { EnemyType.Scuttle, EnemyType.Finback, EnemyType.Prickler, EnemyType.Snatcher })
            {
                _run.StartNewRun(82);
                _spawner.SuppressProceduralSpawns = true;
                _spawner.ClearRoad(_tavi.WorldX);
                _run.PipCombat.ResetSystem();
                _spawner.SpawnDirect(type, _tavi.WorldX + 100f, _tavi.WorldY + 30f);
                bool shot = false;
                for (int i = 0; i < 60; i++)
                {
                    _run.PipCombat.Step(Dt, _tavi, _spawner);
                    shot |= _run.PipCombat.ActiveShotCount > 0;
                }
                Assert.AreEqual(type == EnemyType.Snatcher, shot, type.ToString());
            }
            yield return null;
        }

        private bool HasLive(EnemyType type)
        {
            foreach (var e in _spawner.ActiveEntities) if (e != null && !e.IsConsumed && e.Type == type) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator DailyTwists_AreRulesOfTheRide()
        {
            var tuning = GameStateManager.Instance.Tuning;
            var spec = DailyRouteService.BuildDailyRouteSpec(20260801);
            spec.Twist = DailyTwistType.TailwindAllDay;
            _run.StartDailyRouteRun(spec);
            Assert.AreEqual(2, _tavi.Simulation.GustsRemaining);

            foreach (var twist in new[] { DailyTwistType.HeavySlamParty, DailyTwistType.TailwindAllDay })
            {
                spec.Twist = twist;
                _run.StartDailyRouteRun(spec);
                _spawner.ClearRoad(_tavi.WorldX);
                _spawner.SpawnDirect(EnemyType.Scuttle, _tavi.WorldX + 35f, _tavi.WorldY);
                _tavi.Simulation.ApplySlamBounce(tuning);
                Assert.AreEqual(twist != DailyTwistType.HeavySlamParty, HasLive(EnemyType.Scuttle), twist.ToString());
            }
            _run.StartNewRun(83);
            Assert.AreEqual(1, _tavi.Simulation.GustsRemaining);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasNoHolesWhereTheKitesWere()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    foreach (var c in t.GetComponents<Component>())
                        Assert.IsNotNull(c, "missing script on " + t.name);
            yield return null;
        }
    }
}
