using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pure C# rules for WormWake's 4 regions:
    /// - 4-step discrete palette transition (~2.0 s, zero alpha blending, Art Bible p. 8).
    /// - 400 m blended difficulty curve offset from region borders (GDD p. 10).
    /// - Region traversal rules (slick salt, dual roads, thermal vents).
    /// </summary>
    public static class RegionProgressionRules
    {
        public const int TransitionStepCount = 4;
        public const float TransitionDurationSeconds = 2.0f;

        public static int GetDiscreteTransitionStep(float elapsedSeconds)
        {
            float t = Mathf.Clamp01(elapsedSeconds / TransitionDurationSeconds);
            return Mathf.Clamp(Mathf.FloorToInt(t * TransitionStepCount), 0, TransitionStepCount);
        }

        private static readonly Color32[] ScratchFrom = new Color32[6];
        private static readonly Color32[] ScratchTo = new Color32[6];

        /// <summary>
        /// Discrete 4-step band swap (never smooth linear blending per Art Bible rule 3).
        /// Zero heap allocations.
        /// </summary>
        public static void ComputeDiscreteSandBands(
            RegionConfig fromRegion,
            RegionConfig toRegion,
            int step,
            Color32[] outBands)
        {
            if (outBands == null || outBands.Length < 6) return;
            ExtractBandsNonAlloc(fromRegion, ScratchFrom);
            ExtractBandsNonAlloc(toRegion, ScratchTo);

            int clampedStep = Mathf.Clamp(step, 0, TransitionStepCount);
            // Reveal bottom deep bands -> top edge cleanly across 4 discrete steps.
            for (int i = 0; i < 6; i++)
            {
                bool useTarget;
                switch (clampedStep)
                {
                    case 0: useTarget = false; break;
                    case 1: useTarget = i >= 4; break;
                    case 2: useTarget = i >= 2; break;
                    case 3: useTarget = i >= 1; break;
                    default: useTarget = true; break;
                }
                outBands[i] = useTarget ? ScratchTo[i] : ScratchFrom[i];
            }
        }

        public static void ExtractBandsNonAlloc(RegionConfig region, Color32[] bands)
        {
            if (bands == null || bands.Length < 6) return;
            if (region != null && region.sandLayers != null && region.sandLayers.Length >= 5)
            {
                for (int i = 0; i < 5; i++)
                    bands[i] = MiragePalette.GetColor32(region.sandLayers[i]);
                bands[5] = region.regionId == RegionId.GoldsandSea
                    ? MiragePalette.GetColor32(MirageColor.S0)
                    : bands[4];
            }
            else
            {
                bands[0] = MiragePalette.GetColor32(MirageColor.S5);
                bands[1] = MiragePalette.GetColor32(MirageColor.S4);
                bands[2] = MiragePalette.GetColor32(MirageColor.S3);
                bands[3] = MiragePalette.GetColor32(MirageColor.S2);
                bands[4] = MiragePalette.GetColor32(MirageColor.S1);
                bands[5] = MiragePalette.GetColor32(MirageColor.S0);
            }
        }

        public static Color32[] ExtractBands(RegionConfig region)
        {
            var bands = new Color32[6];
            ExtractBandsNonAlloc(region, bands);
            return bands;
        }

        /// <summary>
        /// GDD p. 10: Difficulty changes blend smoothly over ~400 m and never spike at region borders.
        /// </summary>
        public static float ComputePricklerChance(float distanceMeters, int loopCount = 0)
        {
            float baseProgress = Mathf.Clamp01(Mathf.Max(0f, distanceMeters) / 9000f);
            float loopBoost = Mathf.Min(0.18f, Mathf.Max(0, loopCount) * 0.08f);
            return Mathf.Clamp(Mathf.Lerp(0.07f, 0.45f, baseProgress) + loopBoost, 0.07f, 0.62f);
        }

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
