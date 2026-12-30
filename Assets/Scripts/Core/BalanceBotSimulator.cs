using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    public enum BotPolicy
    {
        NoInput,
        AlwaysHold,
        FixedRhythm,
        LookAheadSkilled
    }

    public struct BotRunResult
    {
        public int Seed;
        public int DistanceMeters;
        public float DurationSeconds;
        public int RunDew;
        public int CleanLandings;
        public int PlainLandings;
        public int FacePlants;
        public int WormRidesStarted;
        public int WormRidesSafe;
        public float SecondsInSafe;
        public float SecondsInRumble;
        public float SecondsInTeeth;
        public string DeathCause;
        public bool ReachedFirstOasis;
        public bool ReachedTollCrab;
    }

    public struct BotBatchReport
    {
        public BotPolicy Policy;
        public int RunCount;
        public float AvgDistanceMeters;
        public int MaxDistanceMeters;
        public float FirstOasisRate;
        public float TollCrabRate;
        public float AvgDew;
        public float AvgCleanPerMinute;
        public float WormRideSafeRate;
        public int BiteDeaths;
        public int PricklerDeaths;
        public int DiveDeaths;
        public int TimeLimitEnds;
    }

    /// <summary>
    /// Deterministic pure-C# headless simulation bot suite validating GDD anti-spam rules
    /// (NoInput / AlwaysHold / FixedRhythm must fail to reach Toll Crab at 5,000 m),
    /// look-ahead skill differentiation, and Teeth vs. Safe Dew/min economy balance.
    /// </summary>
    public static class BalanceBotSimulator
    {
        private struct SimHazard
        {
            public float X;
            public float Y;
            public bool Triggered;
        }

        private const float FixedDt = 1f / 60f;
        private const float TaviPricklerHitRadius = 23f; // 10 m Tavi + 13 m Prickler (matches GrayBoxEntitySpawner)

        public static BotRunResult SimulateRun(
            BotPolicy policy,
            int seed,
            GameTuningConfig tuning,
            DuneChunkConfig[] chunks,
            float maxSeconds = 180f)
        {
            if (tuning == null || chunks == null || chunks.Length == 0)
            {
                return default;
            }

            var rng = new SeededGeneratorRng(seed);
            var terrain = new DuneHeightfield();
            var hazards = new List<SimHazard>(64);
            terrain.OnDuneAdded += seg =>
            {
                if (seg.isOpeningRunway || seg.index < 2) return;
                float chance = RegionProgressionRules.ComputePricklerChance(seg.crestX);
                if (rng.Value() < chance)
                {
                    float fallWidth = seg.endX - seg.crestX;
                    float px = seg.crestX + fallWidth * rng.Range(0.45f, 0.72f);
                    hazards.Add(new SimHazard { X = px, Y = terrain.GetHeight(px), Triggered = false });
                }
            };
            terrain.Initialize(chunks, rng, 800f);

            var prog = RunProgressionModifiers.Compute(tuning, null, null);
            var kites = RunKiteModifiers.Build(Array.Empty<KiteType>());

            var tavi = new TaviSurfSimulation();
            var mabel = new MabelSimulation();
            var rewards = new FlowAndRewardSimulation();

            int wormRidesStarted = 0;
            int wormRidesSafe = 0;

            tavi.OnLandingResolved += outcome =>
            {
                if (outcome == LandingOutcome.Clean) rewards.RegisterCleanMove(tuning);
                else if (outcome == LandingOutcome.Plain) rewards.HandlePlainLanding();
                else if (outcome == LandingOutcome.FacePlant) rewards.HandleFacePlant(tuning, kites);
            };
            tavi.OnWormRideStarted += () =>
            {
                wormRidesStarted++;
                rewards.BeginWormRide();
            };
            tavi.OnWormRideExited += safe =>
            {
                if (safe)
                {
                    wormRidesSafe++;
                    rewards.CompleteWormRideSafe(mabel.RideTimeRemaining, tuning, kites);
                }
                else
                {
                    rewards.FailWormRideDive();
                }
            };
            tavi.OnCanteensChanged += (cur, max) =>
            {
                if (cur < max) rewards.HandleHit(tuning);
            };

            const float startX = 12f;
            tavi.Reset(startX, terrain.GetHeight(startX), tuning, prog, kites);
            mabel.Reset(startX, tuning, prog, kites);
            rewards.Reset(tuning);

            float elapsed = 0f;
            float secSafe = 0f;
            float secRumble = 0f;
            float secTeeth = 0f;
            int maxSteps = Mathf.CeilToInt(maxSeconds / FixedDt);
            int oasisDist = tuning.oasisIntervalMeters > 0 ? tuning.oasisIntervalMeters : 1500;
            int nextOasis = oasisDist;
            string deathCause = "TIME_LIMIT";

            for (int step = 0; step < maxSteps && tavi.IsAlive; step++)
            {
                elapsed += FixedDt;
                terrain.EnsureGeneratedAhead(tavi.X, 520f);
                terrain.PruneBehind(tavi.X - 320f);

                InputFrame input = EvaluatePolicy(policy, elapsed, tavi, mabel, terrain, hazards, tuning);
                tavi.Step(FixedDt, input, terrain, mabel, tuning, prog, kites);
                mabel.Step(FixedDt, tavi.X, tavi.Speed, terrain, tuning, prog, kites);

                if (mabel.CanBiteTavi(tavi.X))
                {
                    if (tavi.ApplyMabelBite(tuning))
                    {
                        mabel.NotifyBiteCompleted(tavi.X, tuning, kites);
                    }
                }

                // Prickler collision check (matches GrayBoxEntitySpawner)
                float tx = tavi.X;
                float ty = tavi.Y + 10f;
                for (int i = hazards.Count - 1; i >= 0; i--)
                {
                    var h = hazards[i];
                    if (h.X < tx - 220f)
                    {
                        hazards.RemoveAt(i);
                        continue;
                    }
                    if (h.Triggered) continue;
                    float dx = tx - h.X;
                    float dy = ty - h.Y;
                    if (dx * dx + dy * dy <= TaviPricklerHitRadius * TaviPricklerHitRadius)
                    {
                        h.Triggered = true;
                        hazards[i] = h;
                        tavi.ApplyDamage(1, tuning, "PRICKLER");
                    }
                }

                // Oasis heal milestone
                if (tavi.X >= nextOasis)
                {
                    rewards.TryOasisHeal(tavi, tuning);
                    nextOasis += oasisDist;
                }

                WakeZone zone = mabel.CurrentWakeZone;
                if (zone == WakeZone.Teeth) secTeeth += FixedDt;
                else if (zone == WakeZone.Rumble) secRumble += FixedDt;
                else secSafe += FixedDt;

                rewards.StepWake(FixedDt, zone, tuning, kites);
                if (tavi.Mode == TaviRideMode.WormRide) rewards.StepWormRideRelics(FixedDt, tuning);
                rewards.StepGoldenHour(FixedDt, tuning);

                if (!tavi.IsAlive)
                {
                    deathCause = string.IsNullOrEmpty(tavi.LastDamageSource) ? "PRICKLER" : tavi.LastDamageSource;
                    break;
                }
            }

            int distM = Mathf.Max(0, Mathf.RoundToInt(tavi.X));
            return new BotRunResult
            {
                Seed = seed,
                DistanceMeters = distM,
                DurationSeconds = elapsed,
                RunDew = rewards.RunDew,
                CleanLandings = tavi.CleanLandingCount,
                PlainLandings = tavi.PlainLandingCount,
                FacePlants = tavi.FacePlantCount,
                WormRidesStarted = wormRidesStarted,
                WormRidesSafe = wormRidesSafe,
                SecondsInSafe = secSafe,
                SecondsInRumble = secRumble,
                SecondsInTeeth = secTeeth,
                DeathCause = deathCause,
                ReachedFirstOasis = distM >= 1500,
                ReachedTollCrab = distM >= (tuning.tollCrabDistance > 0 ? tuning.tollCrabDistance : 5000)
            };
        }

        private static InputFrame EvaluatePolicy(
            BotPolicy policy,
            float elapsed,
            TaviSurfSimulation tavi,
            MabelSimulation mabel,
            DuneHeightfield terrain,
            List<SimHazard> hazards,
            GameTuningConfig tuning)
        {
            switch (policy)
            {
                case BotPolicy.NoInput:
                    return default;

                case BotPolicy.AlwaysHold:
                    return new InputFrame { IsHolding = true };

                case BotPolicy.FixedRhythm:
                    return new InputFrame { IsHolding = (((int)(elapsed / 0.8f)) % 2) == 0 };

                case BotPolicy.LookAheadSkilled:
                    return EvaluateLookAhead(tavi, mabel, terrain, hazards, tuning);

                default:
                    return default;
            }
        }

        private struct PredictedLanding
        {
            public bool TouchedDown;
            public int Steps;
            public float LandSlopeDeg;
            public float AngleErr;
            public bool IsFacePlant;
            public bool IsClean;
            public bool HitsHazard;
        }

        private static PredictedLanding PredictAirborneOutcome(
            TaviSurfSimulation tavi,
            DuneHeightfield terrain,
            List<SimHazard> hazards,
            GameTuningConfig tuning,
            bool hold,
            float slideX)
        {
            const float stepDt = 1f / 30f;
            float x = tavi.X;
            float y = tavi.Y;
            float vx = tavi.Vx;
            float vy = tavi.Vy;

            float baseG = hold ? tuning.heavyGravity : tuning.lightGravity;
            for (int step = 1; step <= 36; step++)
            {
                float g = baseG;
                if (hold)
                {
                    if (Mathf.Abs(slideX) > 0.1f)
                    {
                        float targetVx = Mathf.Lerp(tuning.minSpeed * 0.72f, tuning.maxSpeed, (slideX + 1f) * 0.5f);
                        vx = Mathf.MoveTowards(vx, targetVx, 240f * stepDt);
                    }
                    if (slideX < -0.15f)
                        g *= Mathf.Lerp(1f, 1.25f, Mathf.InverseLerp(-0.15f, -1f, slideX));
                    else if (slideX > 0.15f)
                        g *= Mathf.Lerp(1f, 0.78f, Mathf.InverseLerp(0.15f, 1f, slideX));
                }

                vy -= g * stepDt;
                x += vx * stepDt;
                y += vy * stepDt;

                float groundY = terrain.GetHeight(x);
                if (y <= groundY)
                {
                    float landSlopeDeg = terrain.GetSlopeAngleDeg(x);
                    float landVelDeg = Mathf.Atan2(vy, Mathf.Max(1f, vx)) * Mathf.Rad2Deg;
                    float angleErr = Mathf.Abs(landVelDeg - landSlopeDeg);
                    bool isFacePlant = (hold && landSlopeDeg > 6f) || (landSlopeDeg > 10f && landVelDeg < -20f);
                    bool isClean = hold && !isFacePlant && landSlopeDeg < -4f && angleErr <= tuning.cleanLandingAngleDeg;
                    bool hitsHazard = false;
                    for (int i = 0; i < hazards.Count; i++)
                    {
                        if (!hazards[i].Triggered && Mathf.Abs(hazards[i].X - x) <= 26f)
                        {
                            hitsHazard = true;
                            break;
                        }
                    }

                    return new PredictedLanding
                    {
                        TouchedDown = true,
                        Steps = step,
                        LandSlopeDeg = landSlopeDeg,
                        AngleErr = angleErr,
                        IsFacePlant = isFacePlant,
                        IsClean = isClean,
                        HitsHazard = hitsHazard
                    };
                }
            }

            return new PredictedLanding { TouchedDown = false, Steps = 37, LandSlopeDeg = terrain.GetSlopeAngleDeg(x), AngleErr = 90f };
        }

        private static InputFrame EvaluateLookAhead(
            TaviSurfSimulation tavi,
            MabelSimulation mabel,
            DuneHeightfield terrain,
            List<SimHazard> hazards,
            GameTuningConfig tuning)
        {
            if (tavi.Mode == TaviRideMode.WormRide)
            {
                return new InputFrame { IsHolding = mabel.RideTimeRemaining > 1.2f };
            }

            float slopeNow = terrain.GetSlope(tavi.X);

            if (tavi.Mode == TaviRideMode.GroundedDune)
            {
                // Hold on downhills for heavyGravity acceleration; release on uphills to preserve speed and launch off crests.
                return new InputFrame { IsHolding = slopeNow < -0.02f };
            }

            if (tavi.Mode == TaviRideMode.Airborne)
            {
                // Aim gently for Mabel's rideable arch when descending above it.
                if (mabel.IsArchRideable && tavi.Vy <= 15f && mabel.TrySampleArch(tavi.X, out float archY, out _) && tavi.Y >= archY - 4f)
                {
                    return new InputFrame { IsHolding = true, SlideX = 0f };
                }

                // Simulate the 4 real player actions: float, stretched dive, neutral dive, steep drop.
                bool[] holds = { false, true, true, true };
                float[] slides = { 0f, 1.0f, 0.0f, -0.8f };
                var preds = new PredictedLanding[4];

                int bestCleanIdx = -1;
                float bestCleanErr = float.MaxValue;
                int bestSafeIdx = -1;
                float bestSafeSlope = float.MaxValue;
                bool imminentThreat = false;

                for (int i = 0; i < 4; i++)
                {
                    var p = PredictAirborneOutcome(tavi, terrain, hazards, tuning, holds[i], slides[i]);
                    preds[i] = p;
                    if (p.TouchedDown && p.Steps <= 14 && (p.HitsHazard || p.IsFacePlant))
                    {
                        imminentThreat = true;
                    }
                    if (!p.HitsHazard && p.IsClean && p.AngleErr < bestCleanErr)
                    {
                        bestCleanErr = p.AngleErr;
                        bestCleanIdx = i;
                    }
                    if (!p.HitsHazard && !p.IsFacePlant && p.LandSlopeDeg < bestSafeSlope)
                    {
                        bestSafeSlope = p.LandSlopeDeg;
                        bestSafeIdx = i;
                    }
                }

                if (bestCleanIdx >= 0)
                {
                    return new InputFrame { IsHolding = holds[bestCleanIdx], SlideX = slides[bestCleanIdx] };
                }

                if (imminentThreat && tavi.GustsRemaining > 0 && tavi.Vy < 40f)
                {
                    return new InputFrame { IsHolding = false, GustFlickTriggered = true };
                }

                if (bestSafeIdx >= 0)
                {
                    return new InputFrame { IsHolding = holds[bestSafeIdx], SlideX = slides[bestSafeIdx] };
                }

                return new InputFrame { IsHolding = false, SlideX = 0f };
            }

            return default;
        }

        public static BotBatchReport SimulateBatch(
            BotPolicy policy,
            int runCount,
            int baseSeed,
            GameTuningConfig tuning,
            DuneChunkConfig[] chunks,
            float maxSeconds = 180f)
        {
            int count = Mathf.Max(1, runCount);
            float totalDist = 0f;
            int maxDist = 0;
            int oasisCount = 0;
            int tollCount = 0;
            float totalDew = 0f;
            float totalCleanPerMin = 0f;
            int totalRidesStarted = 0;
            int totalRidesSafe = 0;
            int biteDeaths = 0;
            int pricklerDeaths = 0;
            int diveDeaths = 0;
            int timeEnds = 0;

            for (int i = 0; i < count; i++)
            {
                var r = SimulateRun(policy, baseSeed + i * 37, tuning, chunks, maxSeconds);
                totalDist += r.DistanceMeters;
                if (r.DistanceMeters > maxDist) maxDist = r.DistanceMeters;
                if (r.ReachedFirstOasis) oasisCount++;
                if (r.ReachedTollCrab) tollCount++;
                totalDew += r.RunDew;
                float mins = Mathf.Max(0.05f, r.DurationSeconds / 60f);
                totalCleanPerMin += r.CleanLandings / mins;
                totalRidesStarted += r.WormRidesStarted;
                totalRidesSafe += r.WormRidesSafe;

                if (r.DeathCause == "BITE") biteDeaths++;
                else if (r.DeathCause == "PRICKLER") pricklerDeaths++;
                else if (r.DeathCause == "DIVE") diveDeaths++;
                else timeEnds++;
            }

            return new BotBatchReport
            {
                Policy = policy,
                RunCount = count,
                AvgDistanceMeters = totalDist / count,
                MaxDistanceMeters = maxDist,
                FirstOasisRate = oasisCount / (float)count,
                TollCrabRate = tollCount / (float)count,
                AvgDew = totalDew / count,
                AvgCleanPerMinute = totalCleanPerMin / count,
                WormRideSafeRate = totalRidesStarted > 0 ? totalRidesSafe / (float)totalRidesStarted : 0f,
                BiteDeaths = biteDeaths,
                PricklerDeaths = pricklerDeaths,
                DiveDeaths = diveDeaths,
                TimeLimitEnds = timeEnds
            };
        }

        public static void CompareTeethVsSafeDewPerMinute(
            GameTuningConfig tuning,
            out float safeDewPerMin,
            out float teethDewPerMin)
        {
            safeDewPerMin = RunZoneDewBaseline(WakeZone.Safe, tuning);
            teethDewPerMin = RunZoneDewBaseline(WakeZone.Teeth, tuning);
        }

        private static float RunZoneDewBaseline(WakeZone zone, GameTuningConfig tuning)
        {
            var sim = new FlowAndRewardSimulation();
            var kites = RunKiteModifiers.Build(Array.Empty<KiteType>());
            sim.Reset(tuning);

            const int totalSteps = 60 * 60; // 60 s at 60 Hz
            for (int step = 0; step < totalSteps; step++)
            {
                if (step % 360 == 0) sim.RegisterCleanMove(tuning); // 10 clean landings/min
                sim.StepWake(FixedDt, zone, tuning, kites);
            }
            return sim.RunDew;
        }
    }
}
