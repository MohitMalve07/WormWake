using System;

namespace WormWake
{
    /// <summary>
    /// Deterministic RNG abstraction so Daily Routes produce identical dune layouts and spawns
    /// across sessions and devices while standard runs use UnityEngine.Random.
    /// </summary>
    public interface IGeneratorRng
    {
        float Value();
        int Range(int minInclusive, int maxExclusive);
        float Range(float minInclusive, float maxInclusive);
    }

    public sealed class UnityGeneratorRng : IGeneratorRng
    {
        public static readonly UnityGeneratorRng Shared = new UnityGeneratorRng();

        public float Value() => UnityEngine.Random.value;
        public int Range(int minInclusive, int maxExclusive) => UnityEngine.Random.Range(minInclusive, maxExclusive);
        public float Range(float minInclusive, float maxInclusive) => UnityEngine.Random.Range(minInclusive, maxInclusive);
    }

    public sealed class SeededGeneratorRng : IGeneratorRng
    {
        private readonly System.Random _rng;
        public int Seed { get; }

        public SeededGeneratorRng(int seed)
        {
            Seed = seed;
            _rng = new System.Random(seed);
        }

        public float Value() => (float)_rng.NextDouble();

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return _rng.Next(minInclusive, maxExclusive);
        }

        public float Range(float minInclusive, float maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return minInclusive + (float)_rng.NextDouble() * (maxInclusive - minInclusive);
        }

        /// <summary>
        /// Platform-independent FNV-1a 32-bit hash so a date key like "20261230" always maps
        /// to the exact same integer seed on Windows, Android, iOS, and IL2CPP builds.
        /// </summary>
        public static int HashDateKey(string dateKey, string salt = "WORMWAKE_DAILY")
        {
            unchecked
            {
                uint hash = 2166136261u;
                string input = (salt ?? string.Empty) + ":" + (dateKey ?? "20260101");
                for (int i = 0; i < input.Length; i++)
                {
                    hash ^= input[i];
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7FFFFFFFu);
            }
        }
    }
}
