using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    public struct PlannedSpawn
    {
        public EnemyType Type;
        public float X;
        /// <summary>Meters above the sand.</summary>
        public float Height;
    }

    /// <summary>
    /// Decides which enemies stand on each new dune. Enemies come in small authored groups, each asking one question
    /// (GDD p. 9), with empty sand in between that is always wider than the screen, so two groups never share a view.
    /// Groups grow and rests shrink with distance; loops after Mabel drop the lone enemies. Depends only on the dunes and the dice, never on the player.
    /// </summary>
    public class EncounterPlanner
    {
        /// <summary>Traveled meters over which the desert goes from its easiest to its hardest.</summary>
        public const float FullDifficultyMeters = 9000f;
        private const float FirstGroupMeters = 420f;
        private const float SnatcherFromMeters = 450f;
        private const float CrestSpreadMeters = 8f;
        private const int RegionBlendMeters = 400;

        private readonly struct Slot
        {
            public readonly EnemyType Type;
            public readonly int Dune;

            public Slot(EnemyType type, int dune)
            {
                Type = type;
                Dune = dune;
            }
        }

        private class Group
        {
            /// <summary>Difficulty (0 = start, 1 = 9,000 m) between which this group may appear.</summary>
            public readonly float From;
            public readonly float Until;
            public readonly Slot[] Slots;
            public readonly int DuneCount;

            public Group(float from, float until, params Slot[] slots)
            {
                From = from;
                Until = until;
                Slots = slots;
                foreach (var slot in slots) DuneCount = Mathf.Max(DuneCount, slot.Dune + 1);
            }
        }

        private static Slot At(int dune, EnemyType type) => new Slot(type, dune);

        /// <summary>Taught in this order. Lone enemies retire once their mixes take over.</summary>
        private static readonly Group[] Everywhere =
        {
            new Group(0f, 0.3f, At(0, EnemyType.Scuttle)),
            new Group(0f, 0.6f, At(0, EnemyType.Scuttle), At(1, EnemyType.Scuttle)),
            new Group(0f, 0.7f, At(0, EnemyType.Scuttle), At(1, EnemyType.Scuttle), At(2, EnemyType.Scuttle)),
            new Group(0.08f, 0.5f, At(0, EnemyType.Prickler)),
            new Group(SnatcherFromMeters / FullDifficultyMeters, 0.6f, At(0, EnemyType.Snatcher)),
            // Bounce up to the thief.
            new Group(0.1f, 0.7f, At(0, EnemyType.Scuttle), At(1, EnemyType.Snatcher)),
            // Slam, then mind where the bounce comes down.
            new Group(0.15f, 0.8f, At(0, EnemyType.Scuttle), At(1, EnemyType.Prickler)),
            // Get past the spikes to reach the slam.
            new Group(0.25f, 0.8f, At(0, EnemyType.Prickler), At(1, EnemyType.Scuttle)),
            // The thief flies over spikes: is the chase worth it?
            new Group(0.35f, 9f, At(0, EnemyType.Snatcher), At(0, EnemyType.Prickler)),
            new Group(0.45f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Scuttle), At(2, EnemyType.Prickler)),
            new Group(0.55f, 0.9f, At(0, EnemyType.Prickler), At(1, EnemyType.Prickler)),
            // From here on a group is a whole line to ride.
            new Group(0.6f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Prickler), At(2, EnemyType.Scuttle), At(3, EnemyType.Scuttle)),
            new Group(0.7f, 9f, At(0, EnemyType.Prickler), At(1, EnemyType.Scuttle), At(2, EnemyType.Prickler)),
            new Group(0.8f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Snatcher), At(2, EnemyType.Prickler), At(3, EnemyType.Scuttle)),
            new Group(0.9f, 9f, At(0, EnemyType.Prickler), At(1, EnemyType.Scuttle), At(2, EnemyType.Prickler), At(3, EnemyType.Scuttle)),
        };

        /// <summary>Each region's first group shows its new enemy alone.</summary>
        private static readonly Dictionary<RegionId, Group[]> ByRegion = new Dictionary<RegionId, Group[]>
        {
            [RegionId.SaltMirror] = new[]
            {
                new Group(0f, 1f, At(0, EnemyType.Tumbler)),
                new Group(0f, 1f, At(0, EnemyType.Finback)),
                new Group(0.4f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Tumbler)),
                new Group(0.45f, 9f, At(0, EnemyType.Finback), At(1, EnemyType.Prickler)),
            },
            [RegionId.SunkenCity] = new[]
            {
                new Group(0f, 0.8f, At(0, EnemyType.Potshot)),
                new Group(0f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Potshot)),
                new Group(0.75f, 9f, At(0, EnemyType.Snatcher), At(1, EnemyType.Potshot)),
                new Group(0.8f, 9f, At(0, EnemyType.Prickler), At(1, EnemyType.Potshot)),
                new Group(0.8f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Scuttle), At(2, EnemyType.Potshot)),
            },
            [RegionId.BlackGlass] = new[]
            {
                new Group(0f, 0f, At(0, EnemyType.Sinker)),
                new Group(0f, 9f, At(0, EnemyType.Prickler), At(1, EnemyType.Scuttle), At(2, EnemyType.Sinker)),
                new Group(0f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Sinker), At(2, EnemyType.Prickler), At(3, EnemyType.Scuttle)),
                new Group(0f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Tumbler), At(2, EnemyType.Sinker)),
                new Group(0f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Prickler), At(2, EnemyType.Sinker)),
                new Group(0f, 9f, At(0, EnemyType.Scuttle), At(1, EnemyType.Scuttle), At(2, EnemyType.Sinker), At(3, EnemyType.Scuttle)),
            },
        };

        private readonly List<Group> _choices = new List<Group>(16);
        private Group _group;
        private Group _last;
        private int _groupDune;
        private float _restUntilX;
        private float _difficultyStart;
        private RegionId _introducedRegion;

        public void Reset(float startX = 0f)
        {
            _group = null;
            _last = null;
            _groupDune = 0;
            _difficultyStart = WorldScale.ToTraveled(startX);
            _restUntilX = startX + FirstGroupMeters;
            _introducedRegion = RegionId.GoldsandSea;
        }

        /// <summary>0 at the start, 1 from 9,000 m, 1.1 on every loop after Mabel.</summary>
        public float DifficultyAt(float traveledMeters, int loopCount = 0) =>
            Mathf.Clamp01((traveledMeters - _difficultyStart) / FullDifficultyMeters) + (loopCount > 0 ? 0.1f : 0f);

        /// <summary>Call once for every dune, in order, even when its enemies will not be used.</summary>
        public void PlanDune(in DuneSegment dune, RegionId region, float regionStart, int loopCount, GameTuningConfig tuning, IGeneratorRng rng, List<PlannedSpawn> into)
        {
            into.Clear();
            float traveled = WorldScale.ToTraveled(dune.crestX);
            float difficulty = DifficultyAt(traveled, loopCount);
            if (_group == null)
            {
                if (dune.crestX - CrestSpreadMeters < _restUntilX) return;
                _group = PickGroup(difficulty, region, RegionProgressionRules.ComputeRegionEnemyBlend(traveled, Mathf.RoundToInt(regionStart), RegionBlendMeters), rng);
                _groupDune = 0;
            }

            foreach (var slot in _group.Slots)
            {
                if (slot.Dune != _groupDune) continue;
                var spawn = Place(slot.Type, dune, rng);
                into.Add(spawn);
                _restUntilX = Mathf.Max(_restUntilX, spawn.X);
            }

            if (++_groupDune < _group.DuneCount) return;
            _last = _group;
            _group = null;
            _restUntilX += Mathf.Lerp(tuning.restMetersEarly, tuning.restMetersLate, difficulty) * rng.Range(1f, 1.2f);
        }

        private Group PickGroup(float difficulty, RegionId region, float regionBlend, IGeneratorRng rng)
        {
            if (_last == null) return Everywhere[0]; // A run always opens with one enemy to slam.
            float regionRoll = rng.Value();
            if (ByRegion.TryGetValue(region, out var regional) && regionBlend > 0f)
            {
                if (_introducedRegion != region)
                {
                    _introducedRegion = region;
                    return regional[0];
                }
                if (regionRoll < 0.6f * regionBlend) return PickFrom(regional, difficulty, rng);
            }
            return PickFrom(Everywhere, difficulty, rng);
        }

        private Group PickFrom(Group[] groups, float difficulty, IGeneratorRng rng)
        {
            _choices.Clear();
            foreach (var group in groups)
                if (group != _last && difficulty >= group.From && difficulty <= group.Until) _choices.Add(group);
            return _choices[rng.Range(0, _choices.Count)];
        }

        private static PlannedSpawn Place(EnemyType type, in DuneSegment dune, IGeneratorRng rng)
        {
            float x, height = 0f;
            switch (type)
            {
                case EnemyType.Prickler:
                    x = dune.crestX + (dune.endX - dune.crestX) * rng.Range(0.45f, 0.72f);
                    break;
                case EnemyType.Snatcher:
                    x = dune.crestX + rng.Range(10f, 36f);
                    height = rng.Range(38f, 62f);
                    break;
                case EnemyType.Tumbler:
                    x = dune.crestX + 20f;
                    height = 8f;
                    break;
                case EnemyType.Finback:
                    x = dune.endX - 10f;
                    height = -6f;
                    break;
                case EnemyType.Potshot:
                    x = dune.crestX + 18f;
                    break;
                case EnemyType.Sinker:
                    x = dune.endX - 6f;
                    height = -2f;
                    break;
                default:
                    x = dune.crestX + rng.Range(-CrestSpreadMeters, 10f);
                    break;
            }
            return new PlannedSpawn { Type = type, X = x, Height = height };
        }
    }
}
