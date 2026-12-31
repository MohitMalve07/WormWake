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

        /// <summary>Every enemy of one run, split into its groups.</summary>
        private List<List<PlannedSpawn>> Plan(int seed, float untilMeters, float startMeters = 0f, int loops = 0)
        {
            var rng = new SeededGeneratorRng(seed);
            var terrain = new DuneHeightfield();
            var planner = new EncounterPlanner();
            planner.Reset(startMeters);
            var groups = new List<List<PlannedSpawn>>();
            var spawns = new List<PlannedSpawn>();
            bool resting = true;
            terrain.OnDuneAdded += dune =>
            {
                if (dune.isOpeningRunway || dune.crestX < startMeters) return;
                RegionId region = startMeters > 0f ? RegionId.GoldsandSea : RegionProgressionRules.GetRegionForDistance(Mathf.FloorToInt(dune.crestX), _tuning);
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
            for (float x = 0f; x < untilMeters; x += 200f) terrain.EnsureGeneratedAhead(x, 520f);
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
                var inBand = runs.SelectMany(r => r).SelectMany(g => g).Where(s => s.X >= bands[b] && s.X < bands[b + 1]).ToList();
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
                    Assert.Greater(first[0].X, from + 200f, $"seed {seed}: {type} may not wait on the border.");
                }
            }
        }

        [Test]
        public void SameDiceGiveTheSamePlan_AndTheTutorialDoesNotSkipTheEasyPart()
        {
            CollectionAssert.AreEqual(Plan(7, 9000f).SelectMany(g => g).Select(s => s.X), Plan(7, 9000f).SelectMany(g => g).Select(s => s.X));

            for (int seed = 0; seed < Seeds; seed++)
            {
                var afterTutorial = Plan(seed, 7000f, 6000f).SelectMany(g => g).Where(s => s.X < 6700f).ToList();
                Assert.IsTrue(afterTutorial.All(s => s.Type != EnemyType.Prickler), $"seed {seed}: Pricklers wait 700 m, as in any new run.");
            }

            var mabel = new MabelSimulation();
            var prog = RunProgressionModifiers.Compute(_tuning, null, null);
            var kites = RunKiteModifiers.Build(null);
            mabel.Reset(6000f, _tuning, prog, kites);
            mabel.RampStartMeters = 6000f;
            float head = mabel.HeadX;
            mabel.Step(1f / 60f, 6000f, 100f, null, _tuning, prog, kites);
            Assert.AreEqual(_tuning.mabelStartSpeed, (mabel.HeadX - head) * 60f, 1f);
        }
    }
}
