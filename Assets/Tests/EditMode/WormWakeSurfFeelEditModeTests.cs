using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    /// <summary>The ride must answer the same way every time: no cliffs, no hops nobody asked for, no lost inputs.</summary>
    public class WormWakeSurfFeelEditModeTests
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

        private DuneHeightfield Terrain(int seed, float length = 800f)
        {
            var hf = new DuneHeightfield();
            hf.Initialize(_chunks, new SeededGeneratorRng(seed), length);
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

        private static float SteepestUphill(DuneHeightfield hf)
        {
            float best = 4500f; // Early dunes are too gentle for a face plant.
            for (float x = 4500f; x < 5700f; x += 1f)
                if (hf.GetSlope(x) > hf.GetSlope(best)) best = x;
            return best;
        }

        [TestCase(0f)]
        [TestCase(5000f)]
        [TestCase(9000f)]
        public void NoTinyHops_AtAnySpeedOnAnyDunes(float distance)
        {
            float from = 12f + WorldScale.TraveledToWorldX(distance);
            for (int seed = 0; seed < 8; seed++)
            {
                var hf = Terrain(seed, from + 800f);
                var tavi = Rider(hf);
                tavi.Reset(from, hf.GetHeight(from), _tuning, _prog, _kites);
                int air = 0;
                for (int i = 0; i < 60 * 60; i++)
                {
                    hf.EnsureGeneratedAhead(tavi.X, 520f);
                    // Every ten seconds a push, so slow and fast crests both come up.
                    if (i % 600 == 599 && tavi.Mode == TaviRideMode.GroundedDune)
                        tavi.PlaceForTest(tavi.X, tavi.Y, 60f + i / 30f, 0f, TaviRideMode.GroundedDune);
                    Step(tavi, hf);
                    if (tavi.Mode == TaviRideMode.Airborne) air++;
                    else
                    {
                        Assert.IsTrue(air == 0 || air * Dt >= 0.2f, $"seed {seed}: a hop of {air} frames at {i * Dt:0.0} s");
                        air = 0;
                    }
                }
            }
        }

        [Test]
        public void TapMashing_EarnsNoCleanLandings()
        {
            var hf = Terrain(4);
            var tavi = Rider(hf);
            for (int i = 0; i < 60 * 40; i++)
            {
                hf.EnsureGeneratedAhead(tavi.X, 520f);
                Step(tavi, hf, hold: i % 10 < 5);
            }
            Assert.LessOrEqual(tavi.CleanLandingCount, 3);
        }

        [Test]
        public void LandingSpeed_ChangesLittleWhenTheAngleChangesLittle()
        {
            float SpeedAfter(float degreesOff, out LandingOutcome outcome)
            {
                var hf = Terrain(5);
                var tavi = Rider(hf);
                float x = hf.ActiveSegments[1].crestX + 45f;
                float angle = (Mathf.Atan(hf.GetSlope(x)) * Mathf.Rad2Deg - degreesOff) * Mathf.Deg2Rad;
                var got = LandingOutcome.Plain;
                tavi.OnLandingResolved += o => got = o;
                tavi.PlaceForTest(x, hf.GetHeight(x) + 0.05f, 100f * Mathf.Cos(angle), 100f * Mathf.Sin(angle) - 2f, TaviRideMode.Airborne);
                for (int i = 0; i < 20; i++) Step(tavi, hf, hold: true);
                outcome = got;
                return tavi.Speed;
            }
            float before = SpeedAfter(0f, out LandingOutcome first);
            Assert.AreEqual(LandingOutcome.Clean, first);
            float best = before;
            for (float off = 2f; off <= 60f; off += 2f)
            {
                float now = SpeedAfter(off, out LandingOutcome outcome);
                Assert.AreNotEqual(LandingOutcome.FacePlant, outcome, "Never on a downhill.");
                Assert.Less(Mathf.Abs(now - before), 7f, $"{off} degrees off");
                before = now;
            }
            Assert.Greater(best, before + 8f, "A good fit must pay, even for a last-moment tap.");
        }

        [Test]
        public void NewPlayer_SeldomLosesABigChunkOfSpeed()
        {
            // Taps a while after noticing that Tavi flies or slides down, and never reads the slope.
            const int Runs = 20;
            const float Seconds = 60f;
            int bigLosses = 0;
            for (int seed = 100; seed < 100 + Runs; seed++)
            {
                var random = new System.Random(seed);
                var hf = Terrain(seed);
                var tavi = Rider(hf);
                bool landed = false, wasAir = false, wasDown = false;
                tavi.OnLandingResolved += _ => landed = true;
                float tapAt = -1f, landingPace = 0f, sum = 0f;
                int count = -1;
                for (float t = 0f; t < Seconds; t += Dt)
                {
                    hf.EnsureGeneratedAhead(tavi.X, 520f);
                    bool air = tavi.Mode == TaviRideMode.Airborne;
                    bool down = !air && hf.GetSlope(tavi.X) < -0.15f;
                    if (air && !wasAir) tapAt = t + 0.2f + (float)random.NextDouble() * 0.7f;
                    if (down && !wasDown) tapAt = t + (float)random.NextDouble() * 0.4f;
                    wasAir = air;
                    wasDown = down;
                    float pace = tavi.Vx;
                    Step(tavi, hf, hold: tapAt >= 0f && t >= tapAt && t < tapAt + 0.1f);
                    if (landed) { landed = false; landingPace = pace; sum = 0f; count = 0; }
                    if (count < 0) continue;
                    sum += tavi.Vx;
                    if (++count < 24) continue;
                    if (sum / count < landingPace * 0.8f) bigLosses++;
                    count = -1;
                }
            }
            Assert.Less(bigLosses / (Runs * Seconds / 60f), 4.2f, "Losses of a fifth of the speed, per minute. It was 5.4.");
        }

        [TestCase(115f)]
        [TestCase(135f)]
        [TestCase(150f)]
        public void TapOneFrameLater_ChangesTheRideOnlyALittle(float speed)
        {
            var hf = Terrain(5, 4000f);
            var jumps = new System.Collections.Generic.List<float>();
            var rewards = new System.Collections.Generic.List<float>();
            for (int dune = 2; dune < 18; dune++)
            {
                var seg = hf.ActiveSegments[dune];
                float x = (seg.startX + seg.crestX) * 0.5f;
                float angle = Mathf.Atan(hf.GetSlope(x)), last = -1f, worst = 0f, best = 0f, least = float.MaxValue;
                for (int tapAt = 0; tapAt < 90; tapAt++)
                {
                    var tavi = Rider(hf);
                    tavi.PlaceForTest(x, hf.GetHeight(x), speed * Mathf.Cos(angle), speed * Mathf.Sin(angle), TaviRideMode.GroundedDune);
                    for (int i = 0; i < 60 && tavi.Mode != TaviRideMode.Airborne; i++) Step(tavi, hf);
                    float from = tavi.X;
                    bool flew = true;
                    for (int i = 0; i < 120; i++)
                    {
                        if (i == tapAt) flew = tavi.Mode == TaviRideMode.Airborne;
                        Step(tavi, hf, hold: i == tapAt);
                    }
                    if (!flew) break;
                    float pace = (tavi.X - from) / 2f;
                    if (last >= 0f) worst = Mathf.Max(worst, Mathf.Abs(pace - last));
                    last = pace;
                    best = Mathf.Max(best, pace);
                    least = Mathf.Min(least, pace);
                }
                jumps.Add(worst);
                rewards.Add(best - least);
            }
            jumps.Sort();
            Assert.Less(jumps[jumps.Count / 2], 14f, "m/s over the next two seconds, on the usual dune");
            rewards.Sort();
            Assert.Greater(rewards[rewards.Count / 2], 15f, "Good timing must still pay.");
        }

        [Test]
        public void DragInADive_MovesTheLandingSteadily()
        {
            foreach (float speed in new[] { 70f, 100f, 130f })
            {
                float last = float.NegativeInfinity, shortest = 0f;
                for (int step = -4; step <= 4; step++)
                {
                    var hf = Terrain(5);
                    var tavi = Rider(hf);
                    float x = hf.ActiveSegments[1].crestX;
                    tavi.PlaceForTest(x, hf.GetHeight(x) + 45f, speed, 20f, TaviRideMode.Airborne);
                    while (tavi.Mode == TaviRideMode.Airborne) Step(tavi, hf, hold: true, lean: step / 4f);
                    if (step == -4) shortest = tavi.X;
                    // Equal only where top speed is reached already.
                    Assert.GreaterOrEqual(tavi.X, last, $"speed {speed}, drag {step / 4f}");
                    last = tavi.X;
                }
                Assert.Greater(last - shortest, 12f, "Drag must be worth using.");
            }
        }

        [Test]
        public void SwipeUp_NeverSlowsARise()
        {
            var hf = Terrain(5);
            var tavi = Rider(hf);
            for (int i = 0; i < 6; i++)
            {
                // Tired out, while already shooting up.
                tavi.PlaceForTest(200f, 200f, 100f, 180f, TaviRideMode.Airborne);
                Step(tavi, hf, swipe: true);
                Assert.GreaterOrEqual(tavi.Vy, 180f - _tuning.lightGravity * Dt);
            }
        }

        [Test]
        public void SwipeUp_FreesAStuckRiderAtOnce()
        {
            var hf = Terrain(7, 6000f);
            var tavi = Rider(hf);
            float x = SteepestUphill(hf);
            tavi.PlaceForTest(x - 60f, hf.GetHeight(x) + 45f, 120f, -20f, TaviRideMode.Airborne);
            while (tavi.Mode == TaviRideMode.Airborne) Step(tavi, hf, hold: true);
            Assert.AreEqual(TaviRideMode.FacePlantStuck, tavi.Mode);
            Step(tavi, hf);
            Step(tavi, hf, swipe: true);
            Assert.AreEqual(TaviRideMode.Airborne, tavi.Mode);
            Assert.Greater(tavi.Vy, 0f);
        }

        [Test]
        public void Dunes_StartLowAndGrowWithDistanceTheSameForEveryone()
        {
            for (float d = 0f; d < 12000f; d += 250f)
                Assert.GreaterOrEqual(DuneHeightfield.HeightScaleAt(d + 250f), DuneHeightfield.HeightScaleAt(d));
            Assert.Less(DuneHeightfield.HeightScaleAt(0f), 0.85f);
            Assert.AreEqual(1f, DuneHeightfield.HeightScaleAt(2500f), 0.001f);

            var once = Terrain(11, 9000f);
            var again = Terrain(11, 400f);
            for (float x = 0f; x < 8000f; x += 300f) again.EnsureGeneratedAhead(x, 900f);
            for (float x = 0f; x < 8000f; x += 37f) Assert.AreEqual(once.GetHeight(x), again.GetHeight(x), 0.01f);
        }

        [TestCase(30f)]
        [TestCase(60f)]
        [TestCase(90f)]
        [TestCase(120f)]
        public void FramePacing_KeepsTimeAndNeverStutters(float fps)
        {
            var rng = new System.Random(3);
            float owed = 0f, time = 0f;
            int steps = 0;
            for (int i = 0; i < fps * 20f; i++)
            {
                // A real phone's frames wander by up to a millisecond.
                float frame = 1f / fps + ((float)rng.NextDouble() - 0.5f) * 0.002f;
                int run = GrayBoxRunController.StepsForFrame(frame, Dt, ref owed);
                time += frame;
                steps += run;
                if (fps == 60f) Assert.AreEqual(1, run);
                if (fps == 30f) Assert.AreEqual(2, run);
                if (fps > 60f) Assert.LessOrEqual(run, 1);
            }
            Assert.AreEqual(time / Dt, steps, time / Dt * 0.02f);
        }

        [Test]
        public void Momentum_GrowsWithCleanSlidesAndNotWithMashing()
        {
            float skilled = 0f, mashed = 0f;
            for (int seed = 0; seed < 6; seed++)
            {
                var hf = Terrain(seed, 9000f);
                var good = Rider(hf);
                var masher = Rider(hf);
                for (int i = 0; i < 60 * 50; i++)
                {
                    bool hold = good.Mode == TaviRideMode.Airborne
                        ? good.PredictDiveLanding(hf, _tuning, _prog, 0f, out _, out LandingOutcome landing) && landing == LandingOutcome.Clean
                        : hf.GetSlope(good.X) < -0.1f;
                    Step(good, hf, hold);
                    Step(masher, hf, i % 8 < 4);
                    skilled = Mathf.Max(skilled, good.Momentum);
                    mashed = Mathf.Max(mashed, masher.Momentum);
                    Assert.LessOrEqual(good.Speed, good.TopSpeed(_tuning) + 0.01f);
                }
            }
            Assert.Greater(skilled, 0.6f);
            Assert.AreEqual(0f, mashed, 0.001f);
        }

        [Test]
        public void Momentum_FadesSlowlyAndHalvesOnAHit()
        {
            var hf = Terrain(3);
            var tavi = Rider(hf);
            tavi.PlaceForTest(200f, 3000f, 100f, 0f, TaviRideMode.Airborne, 1, 1f);
            for (int i = 0; i < 60; i++)
            {
                float before = tavi.Momentum;
                Step(tavi, hf);
                Assert.Less(before - tavi.Momentum, 0.002f);
            }
            Assert.AreEqual(1f - 1f / _tuning.momentumFadeSeconds, tavi.Momentum, 0.01f);

            float kept = tavi.Momentum * _tuning.momentumHitKeep;
            tavi.ApplyDamage(1, _tuning);
            Assert.AreEqual(kept, tavi.Momentum, 0.001f);
        }

        [Test]
        public void Momentum_CarriesTheBoardOverAClimb()
        {
            var hf = Terrain(3, 6000f);
            float x = SteepestUphill(hf) - 15f;
            float EndSpeed(float momentum)
            {
                var tavi = Rider(hf);
                tavi.PlaceForTest(x, hf.GetHeight(x), 120f, 120f * hf.GetSlope(x), TaviRideMode.GroundedDune, 1, momentum);
                for (int i = 0; i < 15; i++) Step(tavi, hf);
                return tavi.Speed;
            }
            Assert.Greater(EndSpeed(1f), EndSpeed(0f) + 2f);
        }

        [Test]
        public void FramePacing_DropsALongHitchInsteadOfLeaping()
        {
            float owed = 0f;
            Assert.LessOrEqual(GrayBoxRunController.StepsForFrame(0.3f, Dt, ref owed), 4);
            Assert.AreEqual(1, GrayBoxRunController.StepsForFrame(Dt, Dt, ref owed));
        }
    }
}
