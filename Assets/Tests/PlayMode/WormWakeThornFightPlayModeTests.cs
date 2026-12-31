using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    /// <summary>Mabel's fight in the real scene, through the real thumb input: won, lost, revived, left alone and fought again.</summary>
    public class WormWakeThornFightPlayModeTests
    {
        private const float Dt = 1f / 60f;
        private string _save;
        private GrayBoxRunController _run;
        private TaviController _tavi;
        private MabelController _mabel;
        private OneThumbInputHandler _input;
        private DuneTerrainSystem _terrain;
        private WormWakeProfileService _profile;

        private IEnumerator LoadFight(int seed)
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;
            _run = Object.FindAnyObjectByType<GrayBoxRunController>();
            _tavi = Object.FindAnyObjectByType<TaviController>();
            _mabel = Object.FindAnyObjectByType<MabelController>();
            _input = Object.FindAnyObjectByType<OneThumbInputHandler>();
            _terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            _profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            _save = Path.Combine(Application.temporaryCachePath, "wormwake_mabelfight.json");
            DeleteSave();
            _profile.ConfigureForTest(new SaveSystem(_save));
            _run.StartNewRun(seed);
            BringMabel();
        }

        /// <summary>Starts her fight in the running game and plays it to the end with quick thumbs.</summary>
        public static void WinFight(GrayBoxRunController run)
        {
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var mabel = Object.FindAnyObjectByType<MabelController>();
            var input = Object.FindAnyObjectByType<OneThumbInputHandler>();
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            var rider = new MabelFightRider(MabelFightRider.Style.Fights, 0.2f);
            run.StartMabelFight();
            for (int i = 0; i < 60 * 90 && run.MabelBoss.IsActive && tavi.IsAlive; i++)
            {
                var f = rider.Decide(tavi.Simulation, mabel.Simulation, terrain.Heightfield, GameStateManager.Instance.Tuning);
                input.SetSimulatedInput(true, f.IsHolding, f.SlideX, f.GustFlickTriggered);
                run.StepFixed(Dt);
            }
            input.SetSimulatedInput(false, false, 0f);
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
            if (_save == null) return;
            if (File.Exists(_save)) File.Delete(_save);
            if (File.Exists(_save + ".bak")) File.Delete(_save + ".bak");
        }

        /// <summary>The usual way in: she is next in the queue, a little down the road.</summary>
        private void BringMabel() => _run.Scheduler.Reset(new[]
        {
            new EncounterEvent { Type = EncounterType.Boss, Boss = BossType.Mabel, TriggerDistanceMeters = WorldScale.TraveledMeters(_tavi.WorldX) + 60 }
        });

        private void Ride(MabelFightRider rider, float seconds, System.Func<bool> until)
        {
            var tuning = GameStateManager.Instance.Tuning;
            for (float t = 0f; t < seconds && !until(); t += Dt)
            {
                var f = rider.Decide(_tavi.Simulation, _mabel.Simulation, _terrain.Heightfield, tuning);
                _input.SetSimulatedInput(true, f.IsHolding, f.SlideX, f.GustFlickTriggered);
                _run.StepFixed(Dt);
            }
            Assert.IsTrue(until(), $"nothing after {seconds} s: {_mabel.Simulation.State}, thorns {_run.MabelBoss.ThornsPulled}, canteens {_tavi.Simulation.Canteens}");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator GoodRider_WinsGetsItsReward_AndCanFightHerAgain()
        {
            yield return LoadFight(41);
            for (int fight = 1; fight <= 2; fight++)
            {
                var rider = new MabelFightRider(MabelFightRider.Style.Fights, 0.25f);
                Ride(rider, 20f, () => _run.MabelBoss.IsActive);
                Assert.AreEqual(3, _run.MabelBoss.ThornsRemaining);
                Assert.AreEqual(3, _mabel.ThornsLeft);
                Assert.IsFalse(_mabel.IsFriendMood);

                Ride(rider, 90f, () => _run.MabelBoss.ThornsPulled == 1 || !_tavi.IsAlive);
                Assert.AreEqual(2, _mabel.ThornsLeft, "one fewer on her head");
                Ride(rider, 90f, () => !_run.MabelBoss.IsActive || !_tavi.IsAlive);

                Assert.AreEqual(MabelBossPhase.Befriended, _run.MabelBoss.Phase, "fight " + fight);
                Assert.IsTrue(_run.MabelBefriendedThisRun);
                Assert.IsTrue(_mabel.IsFriendMood);
                Assert.IsFalse(_mabel.Simulation.IsBossLungeCadence);
                Assert.AreEqual(fight, _run.RegionLoopCount);
                Assert.IsTrue(_run.Scheduler.HasNext, "the desert loops");
                Assert.IsFalse(_run.Scheduler.IsRunning);
                Assert.IsTrue(_profile.Data.mabelBefriended);
                yield return null;
                BringMabel();
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator IdleRider_Dies_ReviveKeepsTheFight_AndARestartIsClean()
        {
            yield return LoadFight(42);
            var idle = new MabelFightRider(MabelFightRider.Style.Idle);
            Ride(idle, 30f, () => _run.MabelBoss.IsActive);
            int full = _tavi.Simulation.Canteens;
            Ride(idle, 60f, () => _tavi.Simulation.Canteens < full);
            Assert.IsTrue(_run.MabelBoss.IsActive);
            Ride(idle, 60f, () => !_tavi.IsAlive);
            Assert.AreEqual("BITE", _tavi.Simulation.LastDamageSource);
            Assert.AreEqual(0, _run.MabelBoss.ThornsPulled);

            if (_run.AwaitingTickleDecision)
            {
                _run.AcceptTickleRevive();
                yield return new WaitUntil(() => !_run.AwaitingTickleDecision);
                Assert.IsTrue(_tavi.IsAlive);
                Assert.IsTrue(_run.MabelBoss.IsActive, "the fight goes on");
                Ride(idle, 60f, () => !_tavi.IsAlive);
            }
            Assert.AreEqual(GameState.Results, GameStateManager.Instance.CurrentState);
            Assert.AreEqual("BITE", _run.LastRunSummary.DeathCause);
            Assert.IsFalse(_run.MabelBefriendedThisRun);

            _run.StartNewRun(43);
            Assert.IsFalse(_run.MabelBoss.IsActive);
            Assert.IsFalse(_mabel.Simulation.IsBossLungeCadence);
            Assert.AreEqual(3, _mabel.ThornsLeft);
            Assert.AreEqual(3, _tavi.Simulation.Canteens);
            _input.SetSimulatedInput(true, false, 0f);
            for (int i = 0; i < 120; i++) _run.StepFixed(Dt);
            Assert.IsTrue(_tavi.IsAlive);
            Assert.AreNotEqual(MabelState.Snapping, _mabel.Simulation.State);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator DodgingOnly_SheLeavesWithoutAReward_AndTheRoadGoesOn()
        {
            yield return LoadFight(44);
            var dodger = new MabelFightRider(MabelFightRider.Style.DodgesOnly, 0.2f);
            Ride(dodger, 30f, () => _run.MabelBoss.IsActive);
            int before = 3;
            Ride(dodger, 90f, () =>
            {
                if (_run.MabelBoss.IsActive) before = _tavi.Simulation.Canteens;
                return !_run.MabelBoss.IsActive || !_tavi.IsAlive;
            });
            Assert.IsTrue(_tavi.IsAlive);
            Assert.AreEqual(MabelBossPhase.Inactive, _run.MabelBoss.Phase);
            Assert.IsFalse(_run.MabelBefriendedThisRun);
            Assert.AreEqual(before, _tavi.Simulation.Canteens, "no canteen for a draw");
            Assert.IsTrue(_run.Scheduler.HasNext);
            Assert.IsFalse(_run.Scheduler.IsRunning);
            Assert.AreEqual(1, _run.RegionLoopCount);
            _input.SetSimulatedInput(true, false, 0f);
            for (int i = 0; i < 180; i++) _run.StepFixed(Dt);
            Assert.AreNotEqual(MabelState.Snapping, _mabel.Simulation.State);
        }
    }
}
