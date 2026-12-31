using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakeStage2PlayModeTests
    {
        private const float Dt = 1f / 60f;

        private GrayBoxRunController _run;
        private TaviController _tavi;
        private DuneTerrainSystem _terrain;
        private GrayBoxEntitySpawner _spawner;
        private OneThumbInputHandler _input;
        private HudPresenter _hud;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;
            _run = Object.FindAnyObjectByType<GrayBoxRunController>();
            _tavi = Object.FindAnyObjectByType<TaviController>();
            _terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            _spawner = Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            _input = Object.FindAnyObjectByType<OneThumbInputHandler>();
            _hud = Object.FindAnyObjectByType<HudPresenter>(FindObjectsInactive.Include);
        }

        [TearDown]
        public void TearDown() => _input.SetSimulatedInput(false, false, 0f);

        /// <summary>Skilled: dive on downhills. Unskilled: never touch the screen.</summary>
        private void Steer(bool skilled)
        {
            bool hold = skilled && _terrain.Heightfield.GetSlope(_tavi.WorldX + _tavi.Simulation.Vx * 0.1f) < -0.12f;
            _input.SetSimulatedInput(true, hold, 0f);
        }

        private int _tapIn;

        /// <summary>Does only what the sign shows, and taps a quarter second after seeing a cyan arrow, like a person.</summary>
        private void FollowSign(LandingMarker marker)
        {
            var tavi = _tavi.Simulation;
            var hint = _hud.ActiveGestureHint;
            bool sand = tavi.Mode == TaviRideMode.GroundedDune;
            bool wantDive = hint == GestureHint.Tap || hint == GestureHint.DragSideways;
            bool swipe = hint == GestureHint.SwipeUp && (sand || tavi.Mode == TaviRideMode.WormRide);
            if (wantDive && sand) swipe = _terrain.Heightfield.GetSlope(tavi.X) > 0.1f;
            if (_tapIn > 0) _tapIn--;
            else if (wantDive && !tavi.IsDiving && marker != null && marker.IsVisible && marker.Shown == LandingOutcome.Clean) _tapIn = 15;
            _input.SetSimulatedInput(true, _tapIn == 1, 0f, swipe);
        }

        private sealed class RouteLog
        {
            public readonly List<float> Crests = new List<float>();
            public readonly Dictionary<float, string> Spawns = new Dictionary<float, string>();
            public readonly List<string> Kites = new List<string>();
        }

        private RouteLog RideDaily(DailyRouteSpec spec, bool skilled, float untilMeters)
        {
            var log = new RouteLog();
            var crab = Object.FindAnyObjectByType<TollCrabController>(FindObjectsInactive.Include);
            var baron = Object.FindAnyObjectByType<KiteBaronController>(FindObjectsInactive.Include);
            int known = 0;
            void OnDune(DuneSegment seg)
            {
                log.Crests.Add(seg.crestX);
                // Golden Hour and boss fights run on time, not distance, so their dunes may differ between players.
                if (!_spawner.IsGoldenHourActive && !_spawner.BossOnStage)
                    log.Spawns[seg.crestX] = string.Join(",", _spawner.ActiveEntities.Skip(known).Select(e => $"{e.Type}@{e.WorldX:F2}"));
                known = _spawner.ActiveEntities.Count;
            }

            _terrain.OnDuneAdded += OnDune;
            _run.StartDailyRouteRun(spec);
            for (int i = 0; i < 60 * 400 && _tavi.WorldX < untilMeters; i++)
            {
                Steer(skilled);
                known = _spawner.ActiveEntities.Count;
                int remaining = _run.Scheduler.RemainingCount;
                bool kiteNext = _run.Scheduler.HasNext && _run.Scheduler.Next.Type == EncounterType.KiteOasis;
                _run.StepFixed(Dt);
                _tavi.Simulation.RefillCanteen(5);
                // Win every boss as soon as it opens up, so the dunes after a fight are compared too.
                crab.Simulation.TryRegisterClawSlam();
                baron.Simulation.TryPopKnot();
                if (kiteNext && _run.Scheduler.RemainingCount < remaining)
                    log.Kites.Add(string.Join(",", _run.KiteOffers.ActiveOffers.Select(k => k.Type)));
            }
            _terrain.OnDuneAdded -= OnDune;
            Assert.GreaterOrEqual(_tavi.WorldX, untilMeters);
            return log;
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator DailyRoute_IsTheSameForVeryDifferentPlayers()
        {
            foreach (int date in new[] { 20261230, 20261231, 20270101 })
            {
                var spec = DailyRouteService.BuildDailyRouteSpec(date);
                var a = RideDaily(spec, skilled: true, WorldScale.TraveledToWorldX(11900f));
                yield return null;
                var b = RideDaily(spec, skilled: false, WorldScale.TraveledToWorldX(11900f));
                yield return null;

                int dunes = Mathf.Min(a.Crests.Count, b.Crests.Count);
                Assert.Greater(dunes, 60);
                CollectionAssert.AreEqual(a.Crests.Take(dunes), b.Crests.Take(dunes), $"{date}: dunes differ.");

                var shared = a.Spawns.Keys.Where(b.Spawns.ContainsKey).ToList();
                Assert.Greater(shared.Count, 40);
                TestContext.WriteLine($"{date}: compared {shared.Count} dunes, {shared.Count(x => WorldScale.ToTraveled(x) > 9000f)} in Black Glass");
                foreach (float x in shared) Assert.AreEqual(a.Spawns[x], b.Spawns[x], $"{date}: spawns differ at {x:F0} m.");
                Assert.IsTrue(shared.Any(x => a.Spawns[x].Contains("Sinker")), "Compared dunes should reach Black Glass.");

                Assert.GreaterOrEqual(a.Kites.Count, 3);
                Assert.GreaterOrEqual(b.Kites.Count, 3);
                // An unbeaten boss holds the queue for 60 s, so one rider may have met one more oasis by now.
                int oases = Mathf.Min(a.Kites.Count, b.Kites.Count);
                CollectionAssert.AreEqual(a.Kites.Take(oases), b.Kites.Take(oases), $"{date}: kite offers differ.");
            }
        }

        public enum Rider { NeverTouches, AlwaysHolds, Skilled, TapsAtRandom, FollowsTheSigns }

        /// <summary>Random terrain is what real first runs get, so every kind of player rides many seeds.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator FirstRun_KeepsItsScriptForEveryKindOfPlayer([Values] Rider rider)
        {
            var director = _run.FirstRunDirector;
            var beats = new List<OnboardingBeatKind>();
            int kitesAtOasis = 0;
            void OnBeat(OnboardingBeatKind kind, string _)
            {
                beats.Add(kind);
                if (kind == OnboardingBeatKind.TriggerOasis) kitesAtOasis = _run.KiteOffers.ActiveOffers.Count;
            }
            director.OnBeatTriggered += OnBeat;

            LandingMarker marker = null;
            int lessonsDone = 0, arrowsSeen = 0;
            int worstLunges = 0;
            float worstSeconds = 0f;
            for (int seed = 900; seed < 920; seed++)
            {
                string who = $"{rider}, seed {seed}";
                var taps = new System.Random(seed);
                bool tapHold = false;
                float lessonSeconds = 0f;
                bool sawArrow = false;
                float tapTimer = 0f;
                float seconds = 0f;
                int relicsFromFirstRide = 0;
                beats.Clear();
                kitesAtOasis = 0;
                _run.StartNewRun(seed, enableFirstRunOnboarding: true);
                int scheduled = _run.Scheduler.RemainingCount;

                while (seconds < 180f && director.IsActive)
                {
                    if (rider == Rider.TapsAtRandom)
                    {
                        tapTimer -= Dt;
                        if (tapTimer <= 0f)
                        {
                            tapHold = !tapHold;
                            tapTimer = 0.15f + (float)taps.NextDouble() * 0.9f;
                        }
                        _input.SetSimulatedInput(true, tapHold, 0f);
                    }
                    else if (rider == Rider.FollowsTheSigns) FollowSign(marker ??= Object.FindAnyObjectByType<LandingMarker>());
                    else if (rider == Rider.AlwaysHolds) _input.SetSimulatedInput(true, true, 0f);
                    else Steer(rider == Rider.Skilled);

                    Assert.AreEqual(scheduled, _run.Scheduler.RemainingCount, $"{who}: no distance event may start during the tutorial.");
                    bool hadRide = director.HasCompletedFirstWormRide;
                    if (!hadRide) Assert.IsTrue(_tavi.IsAlive, $"{who}: the first run cannot end before the first Worm Ride.");
                    else _tavi.Simulation.RefillCanteen(3); // After the ride a run may end; this test only follows the script.
                    _run.StepFixed(Dt);
                    seconds += Dt;
                    if (director.CurrentTask == OnboardingTask.CleanLanding)
                    {
                        lessonSeconds += Dt;
                        sawArrow |= marker != null && marker.IsVisible && marker.Shown == LandingOutcome.Clean;
                    }
                    if (!hadRide && director.HasCompletedFirstWormRide) relicsFromFirstRide = _run.Rewards.SavedRunRelics.Count;
                }

                if (sawArrow) arrowsSeen++;
                if (lessonSeconds < 7.5f) lessonsDone++;
                int lunges = beats.Count(b => b == OnboardingBeatKind.TriggerEasyWormRide);
                Assert.IsFalse(director.IsActive, $"{who}: tutorial stuck; rode Mabel {director.HasCompletedFirstWormRide}, lunges {lunges}.");
                worstLunges = Mathf.Max(worstLunges, lunges);
                worstSeconds = Mathf.Max(worstSeconds, seconds);

                Assert.AreEqual(3, kitesAtOasis, who);
                Assert.GreaterOrEqual(relicsFromFirstRide, 1, $"{who}: a touch is not a ride.");
                CollectionAssert.AreEqual(new[]
                {
                    OnboardingBeatKind.Prompt, OnboardingBeatKind.SpawnSingleScuttle, OnboardingBeatKind.SpawnDoubleScuttleWithDew,
                    OnboardingBeatKind.WakeMabel, OnboardingBeatKind.TriggerOasis, OnboardingBeatKind.TriggerEasyWormRide,
                    OnboardingBeatKind.SpawnFirstPrickler, OnboardingBeatKind.CompleteTutorial
                }, beats.Distinct().ToList(), who);
                Assert.AreEqual(WorldScale.TraveledMeters(_tavi.WorldX) + 1500f, _run.Scheduler.Next.TriggerDistanceMeters, 5f, who);
                yield return null;
            }

            director.OnBeatTriggered -= OnBeat;
            Debug.Log($"[Stage2] {rider}: worst lunges {worstLunges}, slowest tutorial {worstSeconds:F0} s, arrow seen {arrowsSeen}/20, dive lesson done {lessonsDone}/20");
            if (rider == Rider.FollowsTheSigns)
            {
                Assert.AreEqual(20, arrowsSeen, "The cyan arrow lesson must show a cyan arrow.");
                Assert.GreaterOrEqual(lessonsDone, 15, "A slow thumb should learn it before the lesson gives up.");
            }
            Assert.LessOrEqual(worstLunges, 3, "The easy lunge should be hard to miss.");
            Assert.LessOrEqual(worstSeconds, rider == Rider.FollowsTheSigns ? 75f : 115f, "The tutorial must stay short.");
        }
    }
}
