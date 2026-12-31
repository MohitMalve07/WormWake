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
        LookAheadSkilled,
        /// <summary>Dives at every downhill and never looks further.</summary>
        Beginner,
        /// <summary>Taps as fast as a thumb can, without looking.</summary>
        TapMash,
        /// <summary>Swipes up over and over, without looking.</summary>
        SwipeMash,
        /// <summary>Swipes and taps by turns, without looking.</summary>
        MixedMash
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
            float maxSeconds = 180f,
            float timingErrorSeconds = 0f)
        {
            if (tuning == null || chunks == null || chunks.Length == 0)
            {
                return default;
            }

            var rng = new SeededGeneratorRng(seed);
            var terrain = new DuneHeightfield();
            var hazards = new List<SimHazard>(64);
            var planner = new EncounterPlanner();
            var planned = new List<PlannedSpawn>(4);
            planner.Reset();
            terrain.OnDuneAdded += seg =>
            {
                if (seg.isOpeningRunway) return;
                RegionId region = RegionProgressionRules.GetRegionForDistance(WorldScale.TraveledMeters(seg.crestX), tuning);
                planner.PlanDune(seg, region, RegionProgressionRules.GetRegionStartMeters(region, tuning), 0, tuning, rng, planned);
                foreach (var spawn in planned)
                    if (spawn.Type == EnemyType.Prickler)
                        hazards.Add(new SimHazard { X = spawn.X, Y = terrain.GetHeight(spawn.X), Triggered = false });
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
            tavi.OnDamaged += () => rewards.HandleHit(tuning);

            const float startX = 12f;
            tavi.Reset(startX, terrain.GetHeight(startX), tuning, prog, kites);
            mabel.Reset(startX, tuning, prog, kites);
            rewards.Reset(tuning);

            float elapsed = 0f;
            var thumb = new LateThumb(seed, timingErrorSeconds);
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

                InputFrame input = thumb.Apply(EvaluatePolicy(policy, elapsed, tavi, mabel, terrain, hazards, tuning), elapsed);
                tavi.Step(FixedDt, input, terrain, mabel, tuning, prog, kites);
                int toCrab = tuning.tollCrabDistance - WorldScale.TraveledMeters(tavi.X);
                mabel.HoldVisits = toCrab > 0 && toCrab < MabelSimulation.VisitLengthMeters;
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
                if (WorldScale.ToTraveled(tavi.X) >= nextOasis)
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

            int distM = WorldScale.TraveledMeters(tavi.X);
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
                ReachedFirstOasis = distM >= oasisDist,
                ReachedTollCrab = distM >= (tuning.tollCrabDistance > 0 ? tuning.tollCrabDistance : 5000)
            };
        }

        /// <summary>Carries out every decision late by a random 0 to 2x the given error, like a real thumb.</summary>
        private sealed class LateThumb
        {
            private readonly System.Random _random;
            private readonly float _error;
            private bool _hold, _holdPending, _nextHold, _flickPending;
            private float _holdAt, _flickAt, _slide;

            public LateThumb(int seed, float error)
            {
                _random = new System.Random(seed * 7 + 1);
                _error = error;
            }

            public InputFrame Apply(InputFrame want, float now)
            {
                if (_error <= 0f) return want;
                if (!_holdPending && want.IsHolding != _hold)
                {
                    _holdPending = true;
                    _nextHold = want.IsHolding;
                    _holdAt = now + (float)_random.NextDouble() * 2f * _error;
                }
                if (want.GustFlickTriggered && !_flickPending)
                {
                    _flickPending = true;
                    _flickAt = now + (float)_random.NextDouble() * 2f * _error;
                }
                _slide += (want.SlideX - _slide) * Mathf.Min(1f, FixedDt / _error);

                bool flick = _flickPending && now >= _flickAt;
                if (flick) _flickPending = false;
                if (_holdPending && now >= _holdAt)
                {
                    _hold = _nextHold;
                    _holdPending = false;
                }
                return new InputFrame { IsHolding = _hold, SlideX = _hold ? _slide : 0f, GustFlickTriggered = flick };
            }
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

                case BotPolicy.TapMash:
                    return new InputFrame { IsHolding = Every(elapsed, 0.2f) };

                case BotPolicy.SwipeMash:
                    return new InputFrame { GustFlickTriggered = Every(elapsed, 0.4f) };

                case BotPolicy.MixedMash:
                    return new InputFrame { GustFlickTriggered = Every(elapsed, 0.8f), IsHolding = Every(elapsed + 0.4f, 0.8f) };

                case BotPolicy.Beginner:
                    return new InputFrame { IsHolding = terrain.GetSlope(tavi.X + tavi.Vx * 0.1f) < -0.12f };

                case BotPolicy.LookAheadSkilled:
                    return EvaluateLookAhead(tavi, mabel, terrain, hazards, tuning);

                default:
                    return default;
            }
        }

        /// <summary>True for one step each period.</summary>
        private static bool Every(float elapsed, float period) => (int)(elapsed / period) != (int)((elapsed - FixedDt) / period);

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

            for (int step = 1; step <= 36; step++)
            {
                TaviSurfSimulation.StepFlight(ref x, ref y, ref vx, ref vy, hold, slideX, 1f, stepDt, tuning);

                float groundY = terrain.GetHeight(x);
                if (y <= groundY)
                {
                    float landSlopeDeg = terrain.GetSlopeAngleDeg(x);
                    float landVelDeg = Mathf.Atan2(vy, Mathf.Max(1f, vx)) * Mathf.Rad2Deg;
                    float angleErr = Mathf.Abs(landVelDeg - landSlopeDeg);
                    // Momentum could carry a dive into a climb, but a good rider does not spend it on that.
                    var outcome = TaviSurfSimulation.ClassifyLanding(vx, vy, landSlopeDeg, hold, step * stepDt, tuning.cleanLandingAngleDeg, tuning.facePlantSlopeDeg);
                    bool isFacePlant = outcome == LandingOutcome.FacePlant;
                    bool isClean = outcome == LandingOutcome.Clean;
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
                return new InputFrame { GustFlickTriggered = mabel.RideTimeRemaining <= 1.2f };
            }

            float slopeNow = terrain.GetSlope(tavi.X);

            if (tavi.Mode == TaviRideMode.GroundedDune)
            {
                // Hop a Prickler that stands in the way; otherwise tap once per downhill to tuck.
                for (int i = 0; i < hazards.Count; i++)
                {
                    float ahead = hazards[i].X - tavi.X;
                    if (!hazards[i].Triggered && ahead > 25f && ahead < 60f) return new InputFrame { GustFlickTriggered = true };
                }
                return new InputFrame { IsHolding = slopeNow < -0.02f && !tavi.IsTucked };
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

                // A dive cannot be taken back, only steered or cancelled with a swipe up.
                for (int i = tavi.IsDiving ? 1 : 0; i < 4; i++)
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

                // Diving on the way up throws height away, so wait for the top.
                if (bestCleanIdx >= 0 && (tavi.IsDiving || tavi.Vy <= 15f))
                {
                    return new InputFrame { IsHolding = holds[bestCleanIdx], SlideX = slides[bestCleanIdx] };
                }

                if (imminentThreat && tavi.GustsRemaining > 0 && tavi.Vy < 40f)
                {
                    return new InputFrame { IsHolding = false, GustFlickTriggered = true };
                }

                // Nothing clean yet: keep floating and wait, unless floating itself ends on a Prickler.
                if (!tavi.IsDiving && !preds[0].HitsHazard) return default;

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
