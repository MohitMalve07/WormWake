using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    /// <summary>Enemies come in groups with real rests between them, and the desert only gets harder gradually.</summary>
    public class WormWakePacingEditModeTests
    {
        private const float ScreenMeters = 216f;
        private const int Seeds = 60;

        private GameTuningConfig _tuning;
        private DuneChunkConfig[] _chunks;

        [SetUp]
        public void SetUp()
        {
            _tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            _chunks = AssetDatabase.FindAssets("t:DuneChunkConfig", new[] { "Assets/Data/Chunks" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<DuneChunkConfig>)
                .ToArray();
        }

        /// <summary>Every enemy of one run, split into its groups. Distances are traveled meters.</summary>
        private List<List<PlannedSpawn>> Plan(int seed, float untilMeters, float startMeters = 0f, int loops = 0)
        {
            float startX = WorldScale.TraveledToWorldX(startMeters);
            var rng = new SeededGeneratorRng(seed);
            var terrain = new DuneHeightfield();
            var planner = new EncounterPlanner();
            planner.Reset(startX);
            var groups = new List<List<PlannedSpawn>>();
            var spawns = new List<PlannedSpawn>();
            bool resting = true;
            terrain.OnDuneAdded += dune =>
            {
                if (dune.isOpeningRunway || dune.crestX < startX) return;
                RegionId region = startMeters > 0f ? RegionId.GoldsandSea : RegionProgressionRules.GetRegionForDistance(WorldScale.TraveledMeters(dune.crestX), _tuning);
                planner.PlanDune(dune, region, RegionProgressionRules.GetRegionStartMeters(region, _tuning), loops, _tuning, rng, spawns);
                if (spawns.Count == 0)
                {
                    resting = true;
                    return;
                }
                if (resting) groups.Add(new List<PlannedSpawn>());
                resting = false;
                groups[groups.Count - 1].AddRange(spawns);
            };
            terrain.Initialize(_chunks, rng, 800f);
            for (float x = 0f; x < WorldScale.TraveledToWorldX(untilMeters); x += 200f) terrain.EnsureGeneratedAhead(x, 520f);
            return groups;
        }

        [TestCase(0)]
        [TestCase(3)]
        public void TwoGroupsNeverShareAScreen_AndAScreenNeverHoldsMoreThanThree(int loops)
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var groups = Plan(seed, 14000f, 0f, loops);
                for (int i = 1; i < groups.Count; i++)
                    Assert.Greater(groups[i].Min(s => s.X) - groups[i - 1].Max(s => s.X), ScreenMeters, $"seed {seed}, group {i}");
                var xs = groups.SelectMany(g => g).Select(s => s.X).OrderBy(x => x).ToList();
                foreach (float x in xs) Assert.LessOrEqual(xs.Count(o => o >= x && o < x + ScreenMeters), 3, $"seed {seed} at {x:F0} m");
            }
        }

        [Test]
        public void EnemiesGrowDenserAndMoreVariedWithDistance()
        {
            var bands = new[] { 0f, 3000f, 6000f, 9000f, 12000f };
            var enemies = new float[4];
            var pricklers = new float[4];
            var kinds = new HashSet<EnemyType>[4];
            var runs = Enumerable.Range(0, Seeds).Select(s => Plan(s, 12500f)).ToList();
            for (int b = 0; b < 4; b++)
            {
                var inBand = runs.SelectMany(r => r).SelectMany(g => g).Where(s => WorldScale.ToTraveled(s.X) >= bands[b] && WorldScale.ToTraveled(s.X) < bands[b + 1]).ToList();
                enemies[b] = inBand.Count / (float)Seeds;
                pricklers[b] = inBand.Count(s => s.Type == EnemyType.Prickler) / (float)Seeds;
                kinds[b] = new HashSet<EnemyType>(inBand.Select(s => s.Type));
            }
            string table = string.Join(" | ", Enumerable.Range(0, 4).Select(b => $"{bands[b]:F0} m: {enemies[b]:F1} enemies, {pricklers[b]:F1} Pricklers, {kinds[b].Count} kinds"));
            Debug.Log("[Pacing] " + table);
            for (int b = 1; b < 4; b++)
            {
                Assert.Greater(enemies[b], enemies[b - 1], table);
                Assert.Greater(pricklers[b], pricklers[b - 1], table);
                Assert.Greater(kinds[b].Count, kinds[0].Count, table);
            }
        }

        [Test]
        public void EveryRegionShowsItsNewEnemyAloneFirst()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var groups = Plan(seed, 11500f);
                Assert.IsTrue(groups.First()[0].Type == EnemyType.Scuttle, $"seed {seed}: the first enemy is one to slam.");
                foreach (var (type, from) in new[] { (EnemyType.Tumbler, 3000f), (EnemyType.Potshot, 6000f), (EnemyType.Sinker, 9000f) })
                {
                    var first = groups.First(g => g.Any(s => s.Type == type));
                    Assert.AreEqual(1, first.Count, $"seed {seed}: {type}");
                    Assert.Greater(WorldScale.ToTraveled(first[0].X), from + 200f, $"seed {seed}: {type} may not wait on the border.");
                }
            }
        }

        [Test]
        public void SameDiceGiveTheSamePlan_AndTheTutorialDoesNotSkipTheEasyPart()
        {
            CollectionAssert.AreEqual(Plan(7, 9000f).SelectMany(g => g).Select(s => s.X), Plan(7, 9000f).SelectMany(g => g).Select(s => s.X));

            for (int seed = 0; seed < Seeds; seed++)
            {
                var afterTutorial = Plan(seed, 7000f, 6000f).SelectMany(g => g).Where(s => WorldScale.ToTraveled(s.X) < 6700f).ToList();
                Assert.IsTrue(afterTutorial.All(s => s.Type != EnemyType.Prickler), $"seed {seed}: Pricklers wait 700 m, as in any new run.");
            }

            var mabel = new MabelSimulation();
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            var kites = RunKiteModifiers.Build(null);
            float x = WorldScale.TraveledToWorldX(6000f);
            mabel.Reset(x, _tuning, prog, kites);
            mabel.RampStartMeters = 6000f;
            mabel.NotifyFreeSneezeCompleted(x, _tuning, kites);
            Assert.AreEqual(6000f + _tuning.mabelVisitGapEarly, mabel.NextVisitMeters, 1f);
        }

        /// <summary>Rides at a steady pace and notes where each visit began and ended, and how it went.</summary>
        private List<(float from, float to, int bites, bool leapt)> Visits(float speed, float untilMeters, float startMeters = 0f)
        {
            const float dt = 1f / 60f;
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            var kites = RunKiteModifiers.Build(null);
            var mabel = new MabelSimulation();
            float x = WorldScale.TraveledToWorldX(startMeters);
            mabel.Reset(x, _tuning, prog, kites);
            var visits = new List<(float, float, int, bool)>();
            float from = 0f;
            int bites = 0;
            bool was = false, leapt = false;
            for (; WorldScale.ToTraveled(x) < untilMeters; x += speed * dt)
            {
                mabel.Step(dt, x, speed, null, _tuning, prog, kites);
                if (mabel.CanBiteTavi(x))
                {
                    bites++;
                    mabel.NotifyBiteCompleted(x, _tuning, kites);
                }
                leapt |= mabel.State == MabelState.Arching;
                if (mabel.IsVisiting && !was)
                {
                    from = WorldScale.ToTraveled(x);
                    bites = 0;
                    leapt = false;
                }
                if (!mabel.IsVisiting && was) visits.Add((from, WorldScale.ToTraveled(x), bites, leapt));
                was = mabel.IsVisiting;
            }
            return visits;
        }

        [Test]
        public void MabelVisitsAreApart_ComeSoonerWithDistance_AndAlwaysEndInALeap()
        {
            var visits = Visits(105f, 14000f);
            Assert.Greater(visits.Count, 5);
            float lastGap = float.MaxValue;
            for (int i = 0; i < visits.Count; i++)
            {
                Assert.IsTrue(visits[i].leapt, $"visit {i} must offer a ride, bitten {visits[i].bites}x or not.");
                Assert.LessOrEqual(visits[i].bites, MabelSimulation.MaxBitesPerVisit, $"visit {i}");
                Assert.LessOrEqual(visits[i].to - visits[i].from, MabelSimulation.VisitLengthMeters * 1.25f);
                if (i == 0) continue;
                float gap = visits[i].from - visits[i - 1].to;
                Assert.GreaterOrEqual(gap, _tuning.mabelVisitGapLate - 2f);
                Assert.LessOrEqual(gap, lastGap + 1f, "Quiet road only gets shorter.");
                lastGap = gap;
            }
            Assert.AreEqual(0, visits[0].bites, "The first visit is a warning for anyone who surfs.");
        }

        [Test]
        public void GoldenHourEndsAChaseThatHasBegun()
        {
            const float dt = 1f / 60f;
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            var kites = RunKiteModifiers.Build(null);
            var mabel = new MabelSimulation();
            mabel.Reset(0f, _tuning, prog, kites);
            float x = 0f;
            for (; mabel.State != MabelState.Hunting; x += 105f * dt) mabel.Step(dt, x, 105f, null, _tuning, prog, kites);
            mabel.IsGoldenHourWatching = true;
            mabel.Step(dt, x, 105f, null, _tuning, prog, kites);
            Assert.IsFalse(mabel.IsVisiting);
            Assert.AreEqual(WakeZone.Safe, mabel.CurrentWakeZone);
        }

        [Test]
        public void SchedulerKnowsTheNextBossBehindOtherEvents()
        {
            var queue = new EncounterScheduler();
            queue.ResetFromDefaultSchedule(_tuning);
            Assert.AreNotEqual(EncounterType.Boss, queue.Next.Type);
            Assert.AreEqual(_tuning.tollCrabDistance, queue.NextBossDistance);
        }

        [Test]
        public void MabelStaysAwayFromOtherBosses_AndLeavesQuietAfterThem()
        {
            const float dt = 1f / 60f;
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            var kites = RunKiteModifiers.Build(null);
            var mabel = new MabelSimulation();
            mabel.Reset(0f, _tuning, prog, kites);
            mabel.HoldVisits = true;
            float x = 0f;
            for (; WorldScale.ToTraveled(x) < 4000f; x += 105f * dt)
            {
                mabel.Step(dt, x, 105f, null, _tuning, prog, kites);
                Assert.IsFalse(mabel.IsVisiting);
            }
            mabel.HoldVisits = false;
            for (; !mabel.IsVisiting; x += 105f * dt) mabel.Step(dt, x, 105f, null, _tuning, prog, kites);
            Assert.GreaterOrEqual(WorldScale.ToTraveled(x), 4390f);
        }
    }
}
