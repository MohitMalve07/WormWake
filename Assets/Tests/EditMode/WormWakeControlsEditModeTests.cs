using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    public class WormWakeControlsEditModeTests
    {
        private const float Dt = 1f / 60f;

        private GameTuningConfig _tuning;
        private DuneChunkConfig[] _chunks;
        private RunProgressionModifiers _prog;
        private RunKiteModifiers _kites;

        [SetUp]
        public void SetUp()
        {
            _tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            string[] guids = AssetDatabase.FindAssets("t:DuneChunkConfig", new[] { "Assets/Data/Chunks" });
            _chunks = System.Array.ConvertAll(guids, g => AssetDatabase.LoadAssetAtPath<DuneChunkConfig>(AssetDatabase.GUIDToAssetPath(g)));
            _prog = RunProgressionModifiers.Compute(_tuning, null, null);
            _kites = RunKiteModifiers.Build(null);
        }

        // ---- The thumb, on real screens ----

        private static readonly object[] Screens =
        {
            new object[] { "small phone", 326f, 750, 1334 },
            new object[] { "tall phone", 420f, 1080, 2400 },
            new object[] { "tablet", 264f, 1668, 2224 },
            new object[] { "no dpi reported", 0f, 1080, 2400 },
        };

        private sealed class Thumb
        {
            public readonly ThumbGestureReader Reader = new ThumbGestureReader();
            public bool Pressed, Swiped;
            private readonly GameTuningConfig _t;
            private readonly float _ppm;
            private readonly int _fps;
            private Vector2 _mm;

            public Thumb(GameTuningConfig t, float dpi, int w, int h, int fps)
            {
                _t = t;
                _fps = fps;
                _ppm = ThumbGestureReader.PixelsPerMm(dpi, w, h);
                Reader.Begin(Vector2.zero);
            }

            /// <summary>Moves the thumb by this many millimetres, with a shake a real finger has.</summary>
            public Thumb Go(float xMm, float yMm, float seconds, float shakeMm = 0f)
            {
                Vector2 from = _mm;
                _mm += new Vector2(xMm, yMm);
                int frames = Mathf.Max(1, Mathf.RoundToInt(seconds * _fps));
                for (int i = 1; i <= frames; i++)
                {
                    Vector2 shake = i == frames ? Vector2.zero : new Vector2(Mathf.Sin(i * 2.1f), Mathf.Cos(i * 1.7f)) * shakeMm;
                    Reader.Move((Vector2.Lerp(from, _mm, i / (float)frames) + shake) * _ppm, 1f / _fps, _ppm, _t.swipeUpMm, _t.leanDeadMm, _t.leanFullMm);
                    Pressed |= Reader.TakePress();
                    Swiped |= Reader.TakeSwipeUp();
                }
                return this;
            }
        }

        [TestCaseSource(nameof(Screens))]
        public void Thumb_ReadsTheSameMoveOnEveryScreenAndFrameRate(string screen, float dpi, int w, int h)
        {
            foreach (int fps in new[] { 30, 60, 120 })
            {
                string where = $"{screen} at {fps} fps: ";
                Thumb New() => new Thumb(_tuning, dpi, w, h, fps);

                var tap = New().Go(0f, 0f, 0.1f, shakeMm: 0.8f);
                Assert.IsTrue(tap.Pressed && !tap.Swiped && tap.Reader.Lean == 0f, where + "a shaky tap is only a tap");

                Assert.IsTrue(New().Go(1.5f, 7f, 0.08f).Swiped, where + "a quick flick is a swipe");
                Assert.IsTrue(New().Go(-2f, 9f, 0.22f).Swiped, where + "a lazy swipe is a swipe");
                Assert.IsTrue(New().Go(0f, 0f, 1f, 0.4f).Go(0f, 7f, 0.1f).Swiped, where + "a resting thumb can still swipe");

                Assert.IsFalse(New().Go(0f, 9f, 1.5f).Swiped, where + "slow drift is no swipe");
                Assert.IsFalse(New().Go(11f, 4.5f, 0.15f).Swiped, where + "a sideways drag is no swipe");
                Assert.IsFalse(New().Go(0f, -9f, 0.1f).Swiped, where + "down is no swipe");

                Assert.Greater(New().Go(10f, 0f, 0.15f).Reader.Lean, 0.6f, where + "drag right leans forward");
                Assert.Less(New().Go(-10f, 1f, 0.15f).Reader.Lean, -0.6f, where + "drag left leans back");
                Assert.Less(New().Go(40f, 0f, 0.3f).Go(-15f, 0f, 0.15f).Reader.Lean, 0.1f, where + "turning back after a long drag answers at once");

                var twice = New().Go(0f, 7f, 0.08f);
                twice.Swiped = false;
                Assert.IsTrue(twice.Go(0f, -7f, 0.1f).Go(0f, 7f, 0.08f).Swiped, where + "swipe again without lifting");
            }
        }

        // ---- What the moves do ----

        private DuneHeightfield Terrain(int seed)
        {
            var hf = new DuneHeightfield();
            hf.Initialize(_chunks, new SeededGeneratorRng(seed), 800f);
            return hf;
        }

        private TaviSurfSimulation Rider(DuneHeightfield hf)
        {
            var tavi = new TaviSurfSimulation();
            tavi.Reset(12f, hf.GetHeight(12f), _tuning, _prog, _kites);
            return tavi;
        }

        private void Step(TaviSurfSimulation tavi, DuneHeightfield hf, bool hold = false, float lean = 0f, bool swipe = false) =>
            tavi.Step(Dt, new InputFrame { IsHolding = hold, SlideX = lean, GustFlickTriggered = swipe }, hf, null, _tuning, _prog, _kites);

        [Test]
        public void RestingThumb_NeverDivesTwiceAndNeverStopsTakeOff()
        {
            var hf = Terrain(5);
            var tavi = Rider(hf);
            int dives = 0;
            float air = 0f;
            tavi.OnDiveStarted += () => dives++;
            for (int i = 0; i < 60 * 40; i++)
            {
                hf.EnsureGeneratedAhead(tavi.X, 520f);
                Step(tavi, hf, hold: true);
                if (tavi.Mode == TaviRideMode.Airborne) air += Dt;
            }
            Assert.LessOrEqual(dives, 1);
            Assert.Greater(air, 2f);
        }

        [Test]
        public void SwipeUpOnSand_JumpsThenATapDives()
        {
            var hf = Terrain(5);
            var tavi = Rider(hf);
            Step(tavi, hf, hold: true);
            Step(tavi, hf, swipe: true);
            Assert.AreEqual(TaviRideMode.Airborne, tavi.Mode);
            Assert.IsFalse(tavi.IsDiving, "The swipe cancels the press it started with.");
            for (int i = 0; i < 15; i++) Step(tavi, hf);
            Step(tavi, hf, hold: true);
            Assert.IsTrue(tavi.IsDiving);
            Step(tavi, hf);
            Assert.IsTrue(tavi.IsDiving, "A dive goes on after the thumb lifts.");
        }

        [Test]
        public void TapJustBeforeTheCrest_DivesOnceInTheAir()
        {
            (DuneHeightfield, TaviSurfSimulation) New()
            {
                var hf = Terrain(5);
                var tavi = Rider(hf);
                float x = hf.ActiveSegments[2].crestX - 40f;
                tavi.PlaceForTest(x, hf.GetHeight(x), 180f, 0f, TaviRideMode.GroundedDune);
                return (hf, tavi);
            }
            var (land, probe) = New();
            int takeOff = 0;
            while (probe.Mode == TaviRideMode.GroundedDune && takeOff < 60) { Step(probe, land); takeOff++; }
            Assert.That(takeOff, Is.InRange(8, 59));

            var (sand, early) = New();
            bool dived = false;
            early.OnDiveStarted += () => dived = true;
            for (int i = 0; i < takeOff + 3; i++) Step(early, sand, hold: i == takeOff - 6);
            Assert.IsTrue(dived);
        }

        [Test]
        public void SwipeInTheAir_LosesNothingToThePressItStartedWith()
        {
            float VyAfter(int pressSteps)
            {
                var hf = Terrain(5);
                var tavi = Rider(hf);
                tavi.PlaceForTest(200f, 200f, 120f, 60f, TaviRideMode.Airborne);
                for (int i = 0; i < pressSteps; i++) Step(tavi, hf, hold: true);
                Step(tavi, hf, swipe: true);
                Assert.IsFalse(tavi.IsDiving);
                return tavi.Vy;
            }
            Assert.GreaterOrEqual(VyAfter(6), VyAfter(0) - 1f);
        }

        [Test]
        public void SwipesInARow_GetWeakerUntilARest()
        {
            var hf = Terrain(5);
            var tavi = Rider(hf);
            float Hop()
            {
                tavi.PlaceForTest(tavi.X, hf.GetHeight(tavi.X), 100f, 0f, TaviRideMode.GroundedDune);
                Step(tavi, hf, swipe: true);
                return tavi.Vy;
            }
            float first = Hop();
            Assert.AreEqual(_tuning.gustUpSpeed, first, 1f);

            float last = first;
            for (int i = 0; i < 5; i++)
            {
                while (tavi.Mode == TaviRideMode.Airborne) Step(tavi, hf);
                Step(tavi, hf, swipe: true);
                Assert.LessOrEqual(tavi.GustsRemaining, 0);
                last = tavi.Vy;
            }
            Assert.Less(last, first * 0.75f);
        }

        [Test]
        public void DragBackOnSand_BrakesButNotRightAfterASteeredDive()
        {
            var hf = Terrain(5);
            var tavi = Rider(hf);
            Step(tavi, hf, hold: true, lean: -1f);
            Assert.IsTrue(tavi.IsBraking);

            tavi.PlaceForTest(tavi.X, hf.GetHeight(tavi.X) + 30f, 120f, -20f, TaviRideMode.Airborne);
            for (int i = 0; i < 120 && tavi.Mode == TaviRideMode.Airborne; i++) Step(tavi, hf, hold: true, lean: -1f);
            Step(tavi, hf, hold: true, lean: -1f);
            Assert.IsFalse(tavi.IsBraking, "The drag that steered the dive must not brake at once.");
            bool braked = false;
            for (int i = 0; i < 90; i++)
            {
                Step(tavi, hf, hold: true, lean: -1f);
                braked |= tavi.IsBraking;
            }
            Assert.IsTrue(braked, "Kept up on the sand, it does.");
        }

        [Test]
        public void LandingMarker_AlwaysTellsTheTruth()
        {
            int checkedDives = 0;
            var seen = new System.Collections.Generic.HashSet<LandingOutcome>();
            for (int seed = 0; seed < 30; seed++)
            {
                var hf = Terrain(seed);
                var tavi = Rider(hf);
                LandingOutcome? actual = null;
                tavi.OnLandingResolved += o => actual = o;
                var rng = new System.Random(seed);
                for (int n = 0; n < 10; n++)
                {
                    float x = 60f + n * 55f;
                    tavi.PlaceForTest(x, hf.GetHeight(x) + 15f + (float)rng.NextDouble() * 45f, 80f + (float)rng.NextDouble() * 100f, -40f + (float)rng.NextDouble() * 120f, TaviRideMode.Airborne);
                    Assert.IsTrue(tavi.PredictDiveLanding(hf, _tuning, _prog, 0f, out float landX, out LandingOutcome said));
                    actual = null;
                    for (int i = 0; i < 200 && actual == null; i++) Step(tavi, hf, hold: true);
                    Assert.AreEqual(actual, said, $"seed {seed}, dive {n}");
                    Assert.AreEqual(landX, tavi.X, 0.01f);
                    seen.Add(said);
                    checkedDives++;
                }
            }
            Assert.AreEqual(300, checkedDives);
            Assert.AreEqual(3, seen.Count, "Good, plain and bad landings should all come up.");
        }

        [Test]
        public void OldSaves_AreTaughtTheNewControlsOnce()
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath, "controls_test_save.json");
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            var go = new GameObject("profile");
            try
            {
                var profile = go.AddComponent<WormWakeProfileService>();
                profile.ConfigureForTest(new SaveSystem(path));
                profile.Data.tutorialCompleted = true;
                profile.Data.controlsTaught = 0;
                Assert.IsTrue(profile.NeedsTutorial);
                profile.MarkTutorialCompleted();
                Assert.IsFalse(profile.NeedsTutorial);
            }
            finally
            {
                Object.DestroyImmediate(go);
                foreach (string f in new[] { path, path + ".bak" })
                    if (System.IO.File.Exists(f)) System.IO.File.Delete(f);
            }
        }

        // ---- Late thumbs ----

        [Test]
        public void LateThumbs_StillGetFarAndBetterTimingPaysMore()
        {
            float Average(BotPolicy p, float late)
            {
                float sum = 0f;
                for (int i = 0; i < 40; i++) sum += BalanceBotSimulator.SimulateRun(p, 5000 + i, _tuning, _chunks, 150f, late).DistanceMeters;
                return sum / 40f;
            }
            float quick = Average(BotPolicy.LookAheadSkilled, 0.05f);
            float usual = Average(BotPolicy.LookAheadSkilled, 0.15f);
            float slow = Average(BotPolicy.LookAheadSkilled, 0.25f);
            float mash = Average(BotPolicy.TapMash, 0f);
            Assert.Greater(quick, usual);
            Assert.Greater(usual, slow);
            Assert.Greater(slow, mash);
            Assert.Greater(usual, 4000f, "Even with a faster Mabel, beat the 3,900 m of the old controls.");
        }

        [Test]
        public void Mabel_LetsTheUsualThumbReachTheCrabABitMoreOftenThanTheGddSays()
        {
            int reached = 0;
            for (int i = 0; i < 200; i++)
                if (BalanceBotSimulator.SimulateRun(BotPolicy.LookAheadSkilled, 1000 + i, _tuning, _chunks, 150f, 0.10f).ReachedTollCrab) reached++;
            Assert.That(reached / 2f, Is.InRange(43f, 59f), "Aim: 51% for a thumb 0.10 s late. The GDD says 44%; eased on purpose so average riders keep up now that momentum exists.");
        }

        [TestCase(500f)]
        [TestCase(5000f)]
        [TestCase(11000f)]
        public void MabelsBack_IsSlowEnoughToLandOnAtAnyDistance(float distance)
        {
            const float taviSpeed = 120f;
            var mabel = new MabelSimulation();
            mabel.Reset(distance, _tuning, _prog, _kites);
            mabel.ForceTriggerLunge(distance, null, _tuning, _prog, _kites);
            float before = mabel.ArchStartX;
            for (int i = 0; i < 30; i++) mabel.Step(Dt, distance, taviSpeed, null, _tuning, _prog, _kites);
            Assert.IsTrue(mabel.IsArchRideable);
            Assert.LessOrEqual((mabel.ArchStartX - before) / (30 * Dt), taviSpeed * 0.81f);
        }
    }
}
