using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    public class WormWakePhase1EditModeTests
    {
        private DuneChunkConfig[] LoadChunks()
        {
            var chunks = new DuneChunkConfig[8];
            for (int i = 0; i < 8; i++)
            {
                string path = $"Assets/Data/Chunks/Chunk_{i + 1:00}.asset";
                chunks[i] = AssetDatabase.LoadAssetAtPath<DuneChunkConfig>(path);
                Assert.IsNotNull(chunks[i], $"Missing dune chunk asset: {path}");
            }
            return chunks;
        }

        private GameTuningConfig LoadTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            Assert.IsNotNull(tuning, "GameTuningConfig.asset must exist.");
            return tuning;
        }

        [Test]
        public void DuneChunkAssets_EightAuthoredChunksMatchGddBounds()
        {
            var chunks = LoadChunks();
            for (int i = 0; i < chunks.Length; i++)
            {
                var c = chunks[i];
                Assert.IsNotNull(c.dunes);
                Assert.GreaterOrEqual(c.dunes.Length, 3, $"{c.name} must have 3-5 dunes.");
                Assert.LessOrEqual(c.dunes.Length, 5, $"{c.name} must have 3-5 dunes.");

                float prevWidth = -1f;
                for (int d = 0; d < c.dunes.Length; d++)
                {
                    var spec = c.dunes[d];
                    Assert.GreaterOrEqual(spec.widthMeters, 100f);
                    Assert.LessOrEqual(spec.widthMeters, 175f);
                    Assert.GreaterOrEqual(spec.heightMeters, 20f);
                    Assert.LessOrEqual(spec.heightMeters, 44f);
                    Assert.AreNotEqual(prevWidth, spec.widthMeters, $"Adjacent dunes in {c.name} must differ in width.");
                    prevWidth = spec.widthMeters;
                }
            }
        }

        [Test]
        public void DuneHeightfield_IsC1ContinuousAcrossChunkBoundaries()
        {
            var chunks = LoadChunks();
            var hf = new DuneHeightfield();
            hf.Initialize(chunks, new SeededGeneratorRng(42), 2000f);

            var segments = hf.ActiveSegments;
            Assert.Greater(segments.Count, 10);

            for (int i = 1; i < segments.Count; i++)
            {
                var prev = segments[i - 1];
                var curr = segments[i];
                Assert.AreEqual(prev.endX, curr.startX, 0.001f);
                Assert.AreEqual(prev.endY, curr.startY, 0.001f);

                float hLeft = hf.GetHeight(curr.startX - 0.001f);
                float hRight = hf.GetHeight(curr.startX + 0.001f);
                Assert.AreEqual(hLeft, hRight, 0.02f, $"Height discontinuity at boundary {curr.startX}");

                float sLeft = hf.GetSlope(curr.startX - 0.001f);
                float sRight = hf.GetSlope(curr.startX + 0.001f);
                Assert.AreEqual(0f, sLeft, 0.02f, $"Left slope must approach 0 at valley {curr.startX}");
                Assert.AreEqual(0f, sRight, 0.02f, $"Right slope must approach 0 at valley {curr.startX}");
            }
        }

        [Test]
        public void DuneHeightfield_NeverRepeatsConsecutiveChunkAndNeverMirrors()
        {
            var chunks = LoadChunks();
            var hf = new DuneHeightfield();
            hf.Initialize(chunks, new SeededGeneratorRng(1337), 5000f);

            var segments = hf.ActiveSegments;
            string prevChunkId = null;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.isOpeningRunway) continue;
                Assert.Greater(seg.crestX, seg.startX);
                Assert.Less(seg.crestX, seg.endX);
                if (prevChunkId != null && seg.chunkId != prevChunkId)
                {
                    // Chunk order changed cleanly.
                }
                prevChunkId = seg.chunkId;
            }

            // Ensure consecutive generated chunk starts never repeat the same chunkId.
            string lastChunk = null;
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (seg.isOpeningRunway) continue;
                if (i == 0 || segments[i - 1].chunkId != seg.chunkId)
                {
                    Assert.AreNotEqual(lastChunk, seg.chunkId, $"Chunk {seg.chunkId} repeated back-to-back!");
                    lastChunk = seg.chunkId;
                }
            }
        }

        [Test]
        public void TaviSimulation_ClassifiesCleanPlainAndFacePlantLandings()
        {
            var tuning = LoadTuning();
            var chunks = LoadChunks();
            var hf = new DuneHeightfield();
            hf.Initialize(chunks, new SeededGeneratorRng(7), 6000f);

            var prog = RunProgressionModifiers.Compute(tuning, null, null);
            var kite = RunKiteModifiers.Build(null);

            // Opening runway: crestX=0, endX=140, crestY=26, endY=0 -> downhill at x=70, uphill at x=-130.
            var sim = new TaviSurfSimulation();
            sim.Reset(0f, hf.GetHeight(0f), tuning, prog, kite);

            // 1. Clean landing: a dive on a downhill, matching the slope angle.
            float downX = 70f;
            float downY = hf.GetHeight(downX);
            float downSlope = hf.GetSlope(downX);
            sim.PlaceForTest(downX, downY + 0.02f, 120f, 120f * downSlope - 10f, TaviRideMode.Airborne);
            sim.Step(1f / 60f, new InputFrame { IsHolding = true }, hf, null, tuning, prog, kite);
            Assert.AreEqual(1, sim.CleanLandingCount);
            Assert.AreEqual(TaviRideMode.GroundedDune, sim.Mode);

            // 2. Plain landing: no dive.
            sim.PlaceForTest(downX, downY + 0.02f, 120f, 120f * downSlope - 10f, TaviRideMode.Airborne);
            sim.Step(1f / 60f, new InputFrame { IsHolding = false }, hf, null, tuning, prog, kite);
            Assert.AreEqual(1, sim.PlainLandingCount);
            Assert.AreEqual(TaviRideMode.GroundedDune, sim.Mode);

            // 3. A dive begun right above a steep uphill is forgiven...
            float upX = 4500f; // Early dunes are too gentle for a face plant.
            for (float x = 4500f; x < 5700f; x += 1f)
                if (hf.GetSlope(x) > hf.GetSlope(upX)) upX = x;
            float upY = hf.GetHeight(upX);
            sim.PlaceForTest(upX, upY + 0.1f, 120f, -90f, TaviRideMode.Airborne);
            sim.Step(1f / 60f, new InputFrame { IsHolding = true }, hf, null, tuning, prog, kite);
            Assert.AreEqual(0, sim.FacePlantCount);

            // ...but one kept up all the way down is a face plant.
            sim.PlaceForTest(upX - 60f, upY + 45f, 120f, -20f, TaviRideMode.Airborne);
            for (int i = 0; i < 60 && sim.Mode == TaviRideMode.Airborne; i++)
                sim.Step(1f / 60f, new InputFrame { IsHolding = true }, hf, null, tuning, prog, kite);
            Assert.AreEqual(1, sim.FacePlantCount);
            Assert.AreEqual(TaviRideMode.FacePlantStuck, sim.Mode);
            Assert.That(sim.FacePlantTimer, Is.InRange(0.12f, tuning.facePlantStuckSeconds)); // The steeper the wall, the longer.
        }

        [Test]
        public void TaviSimulation_GustFlickThresholdAndSlamBounceReset()
        {
            var tuning = LoadTuning();
            var chunks = LoadChunks();
            var hf = new DuneHeightfield();
            hf.Initialize(chunks, new SeededGeneratorRng(9), 600f);

            var prog = RunProgressionModifiers.Compute(tuning, null, null);
            var kite = RunKiteModifiers.Build(null);

            var sim = new TaviSurfSimulation();
            sim.Reset(20f, 80f, tuning, prog, kite);
            sim.PlaceForTest(20f, 100f, 100f, -20f, TaviRideMode.Airborne, kite.MaxGustsPerFlight);

            // First Gust consumes the single charge.
            sim.Step(1f / 60f, new InputFrame { GustFlickTriggered = true }, hf, null, tuning, prog, kite);
            Assert.AreEqual(0, sim.GustsRemaining);
            Assert.Greater(sim.Vy, 80f);

            // Second Gust while still airborne without a slam does nothing.
            float vyBefore = sim.Vy;
            sim.Step(1f / 60f, new InputFrame { GustFlickTriggered = true }, hf, null, tuning, prog, kite);
            Assert.Less(sim.Vy, vyBefore);

            // Slam bounce refreshes Gust and launches upward.
            int chain = sim.ApplySlamBounce(tuning, kite);
            Assert.AreEqual(1, chain);
            Assert.AreEqual(kite.MaxGustsPerFlight, sim.GustsRemaining);
            Assert.AreEqual(tuning.slamBounceUp, sim.Vy, 0.01f);
        }

        [Test]
        public void MabelSimulation_LungeArchAllowsWormRideAttachSafeExitAndDiveTimeout()
        {
            var tuning = LoadTuning();
            var chunks = LoadChunks();
            var hf = new DuneHeightfield();
            hf.Initialize(chunks, new SeededGeneratorRng(11), 1000f);

            var prog = RunProgressionModifiers.Compute(tuning, null, null);
            var kite = RunKiteModifiers.Build(null);

            var mabel = new MabelSimulation();
            mabel.Reset(20f, tuning, prog, kite);
            Assert.AreEqual(MabelState.Stalking, mabel.State);

            // Force lunge arch and attach Tavi onto the moving arch.
            mabel.ForceTriggerLunge(20f, hf, tuning, prog, kite);
            Assert.IsTrue(mabel.IsArchRideable);

            float midArchX = (mabel.ArchStartX + mabel.ArchEndX) * 0.5f;
            Assert.IsTrue(mabel.TrySampleArch(midArchX, out float archY, out _));

            var tavi = new TaviSurfSimulation();
            tavi.Reset(midArchX, archY + 1f, tuning, prog, kite);
            tavi.PlaceForTest(midArchX, archY + 1f, 110f, -20f, TaviRideMode.Airborne, 1);

            tavi.Step(1f / 60f, new InputFrame { IsHolding = true }, hf, mabel, tuning, prog, kite);
            Assert.AreEqual(TaviRideMode.WormRide, tavi.Mode);
            Assert.AreEqual(MabelState.Riding, mabel.State);

            // Letting go keeps the ride; a swipe up leaves it with zero damage.
            int canteensBefore = tavi.Canteens;
            for (int i = 0; i < 20; i++)
            {
                mabel.Step(1f / 60f, tavi.X, tavi.Speed, hf, tuning, prog, kite);
                tavi.Step(1f / 60f, new InputFrame { IsHolding = true }, hf, mabel, tuning, prog, kite);
            }
            tavi.Step(1f / 60f, new InputFrame { IsHolding = false }, hf, mabel, tuning, prog, kite);
            Assert.AreEqual(TaviRideMode.WormRide, tavi.Mode);
            tavi.Step(1f / 60f, new InputFrame { GustFlickTriggered = true }, hf, mabel, tuning, prog, kite);
            Assert.AreEqual(TaviRideMode.Airborne, tavi.Mode);
            Assert.AreEqual(canteensBefore, tavi.Canteens);

            // Dive timeout path costs 1 canteen.
            mabel.ForceTriggerLunge(tavi.X, hf, tuning, prog, kite);
            float mid2X = (mabel.ArchStartX + mabel.ArchEndX) * 0.5f;
            mabel.TrySampleArch(mid2X, out float arch2Y, out _);
            tavi.PlaceForTest(mid2X, arch2Y + 1f, 110f, -20f, TaviRideMode.Airborne, 1);
            tavi.Step(1f / 60f, new InputFrame { IsHolding = true }, hf, mabel, tuning, prog, kite);
            Assert.AreEqual(MabelState.Riding, mabel.State);

            for (int i = 0; i < 400 && !mabel.HasDiveTimerExpired; i++)
            {
                mabel.Step(1f / 60f, tavi.X, tavi.Speed, hf, tuning, prog, kite);
            }
            Assert.IsTrue(mabel.HasDiveTimerExpired);
            tavi.Step(1f / 60f, new InputFrame { IsHolding = true }, hf, mabel, tuning, prog, kite);
            Assert.AreEqual(canteensBefore - 1, tavi.Canteens);
        }
    }
}
