using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pure C# rules for WormWake's 4 regions:
    /// - Timing of the blend from one region's look to the next.
    /// - 400 m blended difficulty curve offset from region borders (GDD p. 10).
    /// - Region traversal rules (slick salt, dual roads, thermal vents).
    /// </summary>
    public static class RegionProgressionRules
    {
        /// <summary>Long enough to feel like riding into a new place, and over before the next event may start.</summary>
        public const float TransitionDurationSeconds = 4.5f;
        public const float SkyBlendStart = 0f, FarBlendStart = 0.13f, NearBlendStart = 0.26f, GroundBlendStart = 0.4f;

        /// <summary>How far one layer has changed when the whole transition is at t. Layers follow each other, back to front.</summary>
        public static float LayerBlend(float t, float start) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - start) / 0.6f));

        /// <summary>
        /// Returns 0..1 blend weight for introducing a region's signature enemies starting 200 m
        /// past the region border over a 400 m ramp (so transitions never feel abrupt).
        /// </summary>
        public static float ComputeRegionEnemyBlend(float distanceMeters, int regionStartMeters, int blendMeters = 400)
        {
            float offsetStart = regionStartMeters + 200f;
            return Mathf.Clamp01((distanceMeters - offsetStart) / Mathf.Max(1f, blendMeters));
        }

        public static RegionId GetRegionForDistance(int distanceMeters, GameTuningConfig tuning)
        {
            int salt = tuning != null ? tuning.saltMirrorDistance : 3000;
            int city = tuning != null ? tuning.sunkenCityDistance : 6000;
            int glass = tuning != null ? tuning.blackGlassDistance : 9000;

            if (distanceMeters >= glass) return RegionId.BlackGlass;
            if (distanceMeters >= city) return RegionId.SunkenCity;
            if (distanceMeters >= salt) return RegionId.SaltMirror;
            return RegionId.GoldsandSea;
        }

        public static int GetRegionStartMeters(RegionId region, GameTuningConfig tuning)
        {
            switch (region)
            {
                case RegionId.SaltMirror: return tuning.saltMirrorDistance;
                case RegionId.SunkenCity: return tuning.sunkenCityDistance;
                case RegionId.BlackGlass: return tuning.blackGlassDistance;
                default: return 0;
            }
        }
    }
}
