using System;
using UnityEngine;

namespace WormWake
{
    public enum TaviRideMode
    {
        GroundedDune,
        Airborne,
        FacePlantStuck,
        WormRide
    }

    /// <summary>
    /// Pure C# deterministic surfing physics for Tavi. Runs strictly in meters
    /// (1 m = 1 virtual px on 216x384). Testable directly in EditMode and wrapped by TaviController.
    /// </summary>
    public class TaviSurfSimulation
    {
        private const float MinimumWormRideLatchSeconds = 0.18f;
        private const float FirstRideHoldSeconds = 0.5f;

        public float X { get; private set; }
        public float Y { get; private set; }
        public float Vx { get; private set; }
        public float Vy { get; private set; }
        public float Speed { get; private set; }
        public TaviRideMode Mode { get; private set; }
        public int BoardTiltIndex { get; private set; } = 2;
        public int GustsRemaining { get; private set; }
        public int GustsUsedThisFlight { get; private set; }
        public int SlamChainCount { get; private set; }
        public int Canteens { get; private set; }
        public int MaxCanteens { get; private set; }
        public string LastDamageSource { get; private set; } = "PRICKLER";
        public float FacePlantTimer { get; private set; }
        public float InvulnerabilityTimer { get; private set; }
        public float WormRideElapsed { get; private set; }
        /// <summary>First ride only: a player who has not held yet stays on, with time to read "HOLD TO RIDE!".</summary>
        public bool KeepOnMabelUntilHeld { get; set; }

        public int CleanLandingCount { get; private set; }
        public int CurrentConsecutiveCleanLandings { get; private set; }
        public int MaxConsecutiveCleanLandings { get; private set; }
        public int PlainLandingCount { get; private set; }
        public int FacePlantCount { get; private set; }
        public int SlamCount { get; private set; }
        public int MaxSlamChain { get; private set; }
        public int GustSaveCount { get; private set; }
        public int TakeoffDuneIndex { get; private set; } = -1;
        public int LastLandingDuneIndex { get; private set; } = -1;
        public bool IsSlickSaltSurface { get; set; }
        public bool IsOnUpperRooftop { get; set; }
        public bool IsDualRoadRegion { get; set; }
        public float SinkerHoldTimer { get; private set; }
        public bool IsTrappedInSinker => SinkerHoldTimer > 0f;

        public bool IsAlive => Canteens > 0;

        public event Action<LandingOutcome> OnLandingResolved;
        public event Action<int> OnSlam;
        public event Action OnGustTriggered;
        public event Action<int, int> OnCanteensChanged;
        /// <summary>Raised only by real damage, never by a refill or revive.</summary>
        public event Action OnDamaged;
        public event Action OnWormRideStarted;
        public event Action<bool> OnWormRideExited;
        public event Action OnExpressDuneCleared;
        public event Action OnCrackedRoofBroken;

        public void Reset(
            float startX,
            float startY,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            X = startX;
            Y = startY;
            float baseSpeed = tuning != null ? tuning.minSpeed + 22f : 92f;
            Speed = baseSpeed;
            Vx = baseSpeed;
            Vy = 0f;
            Mode = TaviRideMode.GroundedDune;
            BoardTiltIndex = 2;
            GustsRemaining = kiteMods.MaxGustsPerFlight;
            GustsUsedThisFlight = 0;
            SlamChainCount = 0;

            int maxCanteens = Mathf.Max(1, (progMods.MaxCanteens > 0 ? progMods.MaxCanteens : 3) + kiteMods.CanteenDelta);
            MaxCanteens = maxCanteens;
            Canteens = maxCanteens;
            LastDamageSource = "PRICKLER";

            FacePlantTimer = 0f;
            InvulnerabilityTimer = 0f;
            WormRideElapsed = 0f;

            CleanLandingCount = 0;
            CurrentConsecutiveCleanLandings = 0;
            MaxConsecutiveCleanLandings = 0;
            PlainLandingCount = 0;
            FacePlantCount = 0;
            SlamCount = 0;
            MaxSlamChain = 0;
            GustSaveCount = 0;
            TakeoffDuneIndex = -1;
            LastLandingDuneIndex = -1;
            IsSlickSaltSurface = false;
            IsOnUpperRooftop = false;
            IsDualRoadRegion = false;
            SinkerHoldTimer = 0f;
        }

        public void ApplyThermalVentLaunch(float upSpeed = 205f)
        {
            Mode = TaviRideMode.Airborne;
            Vy = Mathf.Max(Vy, upSpeed);
            SinkerHoldTimer = 0f;
            UpdateBoardTiltFromVelocity();
        }

        public void TriggerSinkerTrap(float durationSeconds = 0.65f)
        {
            SinkerHoldTimer = Mathf.Max(SinkerHoldTimer, durationSeconds);
            Speed *= 0.55f;
        }

        public void SetTakeoffDuneIndex(int index)
        {
            TakeoffDuneIndex = index;
        }

        public void RefillCanteen(int amount)
        {
            if (amount <= 0) return;
            int prev = Canteens;
            Canteens = Mathf.Min(MaxCanteens, Canteens + amount);
            if (Canteens != prev)
            {
                OnCanteensChanged?.Invoke(Canteens, MaxCanteens);
            }
        }

        public void RegisterGustSave()
        {
            GustSaveCount++;
        }

        public void ReviveWithTickle(GameTuningConfig tuning)
        {
            int prev = Canteens;
            Canteens = 1;
            Mode = TaviRideMode.Airborne;
            Vy = 135f;
            Vx = Mathf.Max(Vx, (tuning != null ? tuning.minSpeed : 70f) + 45f);
            float minSpd = tuning != null ? tuning.minSpeed : 70f;
            float maxSpd = tuning != null ? tuning.maxSpeed : 190f;
            Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), minSpd, maxSpd);
            InvulnerabilityTimer = tuning != null ? tuning.invulnerabilitySeconds : 1.6f;
            UpdateBoardTiltFromVelocity();
            if (Canteens != prev)
            {
                OnCanteensChanged?.Invoke(Canteens, MaxCanteens);
            }
        }

        public void ApplyFreeSneeze(GameTuningConfig tuning)
        {
            Mode = TaviRideMode.Airborne;
            Vy = 120f;
            Vx = Mathf.Max(Vx, (tuning != null ? tuning.minSpeed : 70f) + 40f);
            Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, tuning.maxSpeed);
            InvulnerabilityTimer = tuning != null ? tuning.invulnerabilitySeconds : 1.6f;
            UpdateBoardTiltFromVelocity();
        }

        public void PlaceForTest(
            float x,
            float y,
            float vx,
            float vy,
            TaviRideMode mode,
            int maxGusts = 1)
        {
            X = x;
            Y = y;
            Vx = vx;
            Vy = vy;
            Speed = Mathf.Max(1f, Mathf.Sqrt(vx * vx + vy * vy));
            Mode = mode;
            GustsRemaining = maxGusts;
            FacePlantTimer = 0f;
            WormRideElapsed = 0f;
        }

        public void Step(
            float dt,
            InputFrame input,
            DuneHeightfield terrain,
            IMabelArchSurface mabelArch,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            if (tuning == null || terrain == null || !IsAlive) return;

            if (InvulnerabilityTimer > 0f)
            {
                InvulnerabilityTimer = Mathf.Max(0f, InvulnerabilityTimer - dt);
            }

            float gravScale = progMods.GravityScale > 0f ? progMods.GravityScale : 1f;
            float accelScale = progMods.SpeedAccelScale > 0f ? progMods.SpeedAccelScale : 1f;

            switch (Mode)
            {
                case TaviRideMode.FacePlantStuck:
                    StepFacePlant(dt, terrain, tuning);
                    break;
                case TaviRideMode.GroundedDune:
                    StepGrounded(dt, input, terrain, tuning, gravScale, accelScale, kiteMods);
                    break;
                case TaviRideMode.Airborne:
                    StepAirborne(dt, input, terrain, mabelArch, tuning, progMods, kiteMods, gravScale);
                    break;
                case TaviRideMode.WormRide:
                    StepWormRide(dt, input, mabelArch, tuning);
                    break;
            }

            // Riders who stay on the sand would otherwise slide under her arch and never get their first ride.
            if (Mode != TaviRideMode.WormRide && mabelArch != null && mabelArch.ScoopsUpTavi
                && mabelArch.TrySampleArch(X, out float archY, out _) && Y <= archY + 2f)
            {
                StartWormRide(archY, mabelArch, kiteMods);
            }
        }

        private void StartWormRide(float archY, IMabelArchSurface mabelArch, RunKiteModifiers kiteMods)
        {
            Y = archY;
            Vy = 0f;
            Mode = TaviRideMode.WormRide;
            WormRideElapsed = 0f;
            GustsRemaining = kiteMods.MaxGustsPerFlight;
            SlamChainCount = 0;
            mabelArch.NotifyTaviLandedOnArch();
            OnWormRideStarted?.Invoke();
        }

        public int ApplySlamBounce(GameTuningConfig tuning, RunKiteModifiers kiteMods, float slamPowerScale = 1f)
        {
            Mode = TaviRideMode.Airborne;
            SlamChainCount++;
            SlamCount++;
            if (SlamChainCount > MaxSlamChain) MaxSlamChain = SlamChainCount;
            float bounceScale = Mathf.Lerp(1f, Mathf.Clamp(slamPowerScale > 0f ? slamPowerScale : 1f, 0.5f, 1.8f), 0.45f);
            Vy = tuning.slamBounceUp * bounceScale;
            Vx = Mathf.Min(tuning.maxSpeed, Mathf.Max(Vx, tuning.minSpeed) + tuning.slamBounceForward);
            Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, tuning.maxSpeed);
            GustsRemaining = kiteMods.MaxGustsPerFlight;
            UpdateBoardTiltFromVelocity();
            OnSlam?.Invoke(SlamChainCount);
            return SlamChainCount;
        }

        public bool ApplyDamage(int canteensLost, GameTuningConfig tuning, string source = "PRICKLER")
        {
            if (canteensLost <= 0 || InvulnerabilityTimer > 0f || !IsAlive) return false;

            LastDamageSource = string.IsNullOrEmpty(source) ? "PRICKLER" : source;
            Canteens = Mathf.Max(0, Canteens - canteensLost);
            InvulnerabilityTimer = tuning.invulnerabilitySeconds;
            OnCanteensChanged?.Invoke(Canteens, MaxCanteens);
            OnDamaged?.Invoke();
            return true;
        }

        public bool ApplyMabelBite(GameTuningConfig tuning)
        {
            bool damaged = ApplyDamage(1, tuning, "BITE");
            if (!damaged) return false;

            if (IsAlive)
            {
                Mode = TaviRideMode.Airborne;
                Vy = 115f;
                Vx = Mathf.Max(Vx, tuning.minSpeed + 35f);
                Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, tuning.maxSpeed);
                UpdateBoardTiltFromVelocity();
            }
            return true;
        }

        private void StepFacePlant(float dt, DuneHeightfield terrain, GameTuningConfig tuning)
        {
            FacePlantTimer -= dt;
            Y = terrain.GetHeight(X);
            Vx = 0f;
            Vy = 0f;
            BoardTiltIndex = 4;

            if (FacePlantTimer <= 0f)
            {
                FacePlantTimer = 0f;
                Mode = TaviRideMode.GroundedDune;
                Speed = tuning.minSpeed;
                Vx = Speed;
            }
        }

        private void StepGrounded(
            float dt,
            InputFrame input,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            float gravScale,
            float accelScale,
            RunKiteModifiers kiteMods)
        {
            float slope = terrain.GetSlope(X);
            float theta = Mathf.Atan(slope);
            float g = (input.IsHolding ? tuning.heavyGravity : tuning.lightGravity) * gravScale;

            // Downhill (negative slope) accelerates; uphill decelerates.
            float slopeAccel = -g * Mathf.Sin(theta) * accelScale;
            Speed += slopeAccel * dt;

            // Deliberate braking when holding and sliding back on sand so player can invite Mabel closer.
            // Salt Mirror is slick: brakes barely work (25% effectiveness) and surface drag is much lower.
            if (SinkerHoldTimer > 0f)
            {
                if (input.GustFlickTriggered && GustsRemaining > 0)
                {
                    SinkerHoldTimer = 0f;
                    Mode = TaviRideMode.Airborne;
                    Vy = Mathf.Max(Vy, tuning.gustUpSpeed);
                    GustsRemaining--;
                    GustsUsedThisFlight++;
                    UpdateBoardTiltFromVelocity();
                    OnGustTriggered?.Invoke();
                    return;
                }
                SinkerHoldTimer = Mathf.Max(0f, SinkerHoldTimer - dt);
                Speed = Mathf.Max(tuning.minSpeed * 0.5f, Speed - 120f * dt);
            }
            else if (input.IsHolding && input.SlideX < -0.25f)
            {
                float brakeStrength = Mathf.InverseLerp(-0.25f, -1f, input.SlideX);
                float brakeMult = IsSlickSaltSurface ? 0.25f : 1f;
                Speed -= 190f * brakeStrength * brakeMult * dt;
            }
            else if (Speed < tuning.minSpeed + 14f)
            {
                // Gentle baseline push keeps endless surfing lively even on gentle rises.
                Speed += 18f * dt;
            }

            // Light surface drag at extreme top speeds (much lower on slick Salt Mirror).
            float dragRate = IsSlickSaltSurface ? 0.015f : 0.06f;
            Speed -= Speed * dragRate * dt;
            Speed = Mathf.Clamp(Speed, tuning.minSpeed, tuning.maxSpeed);

            float vx = Speed * Mathf.Cos(theta);
            float vy = Speed * Mathf.Sin(theta);
            float nextX = X + vx * dt;
            float groundNextY = terrain.GetHeight(nextX);

            if (!input.IsHolding)
            {
                float ballisticY = Y + vy * dt - 0.5f * g * dt * dt;
                // 0.001 m epsilon prevents flat/floating-point noise while matching exact centripetal launch (v^2*|y''| > g) at 60 Hz.
                if (ballisticY > groundNextY + 0.001f)
                {
                    TakeoffDuneIndex = terrain.TryGetSegmentAt(X, out var seg) ? seg.index : -1;
                    X = nextX;
                    Y = ballisticY;
                    Vx = vx;
                    Vy = vy - g * dt;
                    Mode = TaviRideMode.Airborne;
                    GustsRemaining = kiteMods.MaxGustsPerFlight;
                    GustsUsedThisFlight = 0;
                    SlamChainCount = 0;
                    UpdateBoardTiltFromVelocity();
                    return;
                }
            }

            X = nextX;
            Y = groundNextY;
            Vx = vx;
            Vy = vy;
            BoardTiltIndex = AngleToTiltIndex(theta * Mathf.Rad2Deg);
        }

        private void StepAirborne(
            float dt,
            InputFrame input,
            DuneHeightfield terrain,
            IMabelArchSurface mabelArch,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods,
            float gravScale)
        {
            if (input.GustFlickTriggered && GustsRemaining > 0)
            {
                if (Vy < -10f) GustSaveCount++;
                float gustLift = progMods.GustLiftMultiplier > 0f ? progMods.GustLiftMultiplier : 1f;
                Vy = Mathf.Max(Vy, tuning.gustUpSpeed * gustLift);
                GustsRemaining--;
                GustsUsedThisFlight++;
                OnGustTriggered?.Invoke();
            }

            float g = (input.IsHolding ? tuning.heavyGravity : tuning.lightGravity) * gravScale;

            // Steerable dive: slide forward to stretch dive across crests, back to drop sharply.
            if (input.IsHolding)
            {
                if (Mathf.Abs(input.SlideX) > 0.1f)
                {
                    float targetVx = Mathf.Lerp(tuning.minSpeed * 0.72f, tuning.maxSpeed, (input.SlideX + 1f) * 0.5f);
                    Vx = Mathf.MoveTowards(Vx, targetVx, 240f * dt);
                }

                if (input.SlideX < -0.15f)
                {
                    float steepFactor = Mathf.Lerp(1f, 1.25f, Mathf.InverseLerp(-0.15f, -1f, input.SlideX));
                    g *= steepFactor;
                }
                else if (input.SlideX > 0.15f)
                {
                    float stretchFactor = Mathf.Lerp(1f, 0.78f, Mathf.InverseLerp(0.15f, 1f, input.SlideX));
                    g *= stretchFactor;
                }
            }

            float prevY = Y;
            Vy -= g * dt;
            X += Vx * dt;
            Y += Vy * dt;
            Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, tuning.maxSpeed);
            UpdateBoardTiltFromVelocity();

            // Check Mabel moving arch attachment before dune terrain.
            if (mabelArch != null && mabelArch.IsArchRideable && Vy <= 25f)
            {
                if (mabelArch.TrySampleArch(X, out float archY, out _)
                    && prevY >= archY - 8f
                    && Y <= archY + 2f)
                {
                    StartWormRide(archY, mabelArch, kiteMods);
                    return;
                }
            }

            float groundY = terrain.GetHeight(X);
            if (IsDualRoadRegion && !IsOnUpperRooftop && Y > groundY + 42f)
            {
                IsOnUpperRooftop = true;
            }
            if (Y <= groundY)
            {
                Y = groundY;
                ResolveLanding(input.IsHolding, terrain, tuning, progMods, kiteMods);
            }
        }

        private void ResolveLanding(
            bool isHolding,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            float velAngleDeg = Mathf.Atan2(Vy, Mathf.Max(1f, Vx)) * Mathf.Rad2Deg;
            float slopeAngleDeg = terrain.GetSlopeAngleDeg(X);
            float angleDiff = Mathf.Abs(velAngleDeg - slopeAngleDeg);
            float cleanTolerance = tuning.cleanLandingAngleDeg + progMods.CleanLandingAngleBonusDeg;
            float cleanBonusMult = progMods.CleanLandingBonusMultiplier > 0f ? progMods.CleanLandingBonusMultiplier : 1f;

            GustsRemaining = kiteMods.MaxGustsPerFlight;
            GustsUsedThisFlight = 0;
            SlamChainCount = 0;

            int landingIndex = terrain.TryGetSegmentAt(X, out var landSeg) ? landSeg.index : -1;
            LastLandingDuneIndex = landingIndex;
            bool clearedWholeDune = TakeoffDuneIndex >= 0 && landingIndex - TakeoffDuneIndex >= 2;
            TakeoffDuneIndex = -1;

            if ((isHolding && slopeAngleDeg > 6f) || (slopeAngleDeg > 10f && velAngleDeg < -20f))
            {
                Mode = TaviRideMode.FacePlantStuck;
                FacePlantTimer = tuning.facePlantStuckSeconds;
                Speed = tuning.minSpeed;
                Vx = 0f;
                Vy = 0f;
                BoardTiltIndex = 4;
                FacePlantCount++;
                CurrentConsecutiveCleanLandings = 0;
                OnLandingResolved?.Invoke(LandingOutcome.FacePlant);
                return;
            }

            if (clearedWholeDune)
            {
                OnExpressDuneCleared?.Invoke();
            }

            if (isHolding && slopeAngleDeg < -4f && angleDiff <= cleanTolerance)
            {
                // Sunken City Dive Use #5: diving onto a cracked rooftop breaks through to the rich lower street!
                if (IsOnUpperRooftop && landSeg.isCrackedRoofEligible && Vy < -55f)
                {
                    IsOnUpperRooftop = false;
                    OnCrackedRoofBroken?.Invoke();
                }

                Mode = TaviRideMode.GroundedDune;
                Speed = Mathf.Clamp(Speed + tuning.cleanLandingSpeedBoost * cleanBonusMult, tuning.minSpeed, tuning.maxSpeed);
                float slopeRad = slopeAngleDeg * Mathf.Deg2Rad;
                Vx = Speed * Mathf.Cos(slopeRad);
                Vy = Speed * Mathf.Sin(slopeRad);
                BoardTiltIndex = AngleToTiltIndex(slopeAngleDeg);
                CleanLandingCount++;
                CurrentConsecutiveCleanLandings++;
                if (CurrentConsecutiveCleanLandings > MaxConsecutiveCleanLandings)
                    MaxConsecutiveCleanLandings = CurrentConsecutiveCleanLandings;
                OnLandingResolved?.Invoke(LandingOutcome.Clean);
                return;
            }

            Mode = TaviRideMode.GroundedDune;
            Speed = Mathf.Clamp(Speed * 0.94f, tuning.minSpeed, tuning.maxSpeed);
            float plainRad = slopeAngleDeg * Mathf.Deg2Rad;
            Vx = Speed * Mathf.Cos(plainRad);
            Vy = Speed * Mathf.Sin(plainRad);
            BoardTiltIndex = AngleToTiltIndex(slopeAngleDeg);
            PlainLandingCount++;
            CurrentConsecutiveCleanLandings = 0;
            OnLandingResolved?.Invoke(LandingOutcome.Plain);
        }

        private void StepWormRide(
            float dt,
            InputFrame input,
            IMabelArchSurface mabelArch,
            GameTuningConfig tuning)
        {
            if (mabelArch == null || !mabelArch.IsArchRideable)
            {
                Mode = TaviRideMode.Airborne;
                Vy = Mathf.Max(Vy, 80f);
                return;
            }

            if (mabelArch.HasDiveTimerExpired)
            {
                Mode = TaviRideMode.Airborne;
                Vy = 95f;
                Vx = Mathf.Max(Vx, tuning.minSpeed + 20f);
                ApplyDamage(1, tuning, "DIVE");
                mabelArch.NotifyTaviFailedDive();
                OnWormRideExited?.Invoke(false);
                return;
            }

            WormRideElapsed += dt;
            // The hold that dived onto her does not count, only one kept up on her back.
            if (input.IsHolding && WormRideElapsed >= FirstRideHoldSeconds) KeepOnMabelUntilHeld = false;
            Speed = Mathf.Clamp(Speed + 18f * dt, tuning.minSpeed + 25f, tuning.maxSpeed);
            X += Speed * dt;

            bool stillOnArch = mabelArch.TrySampleArch(X, out float archY, out float archSlope);
            if (!stillOnArch || (!input.IsHolding && !KeepOnMabelUntilHeld && WormRideElapsed >= MinimumWormRideLatchSeconds))
            {
                Mode = TaviRideMode.Airborne;
                Vx = Speed;
                Vy = Mathf.Max(110f, archSlope * Speed + 85f);
                mabelArch.NotifyTaviExitedSafely();
                UpdateBoardTiltFromVelocity();
                OnWormRideExited?.Invoke(true);
                return;
            }

            Y = archY;
            Vx = Speed;
            Vy = archSlope * Speed;
            BoardTiltIndex = AngleToTiltIndex(Mathf.Atan(archSlope) * Mathf.Rad2Deg);
        }

        private void UpdateBoardTiltFromVelocity()
        {
            float angleDeg = Mathf.Atan2(Vy, Mathf.Max(1f, Vx)) * Mathf.Rad2Deg;
            BoardTiltIndex = AngleToTiltIndex(angleDeg);
        }

        private static int AngleToTiltIndex(float angleDeg)
        {
            if (angleDeg >= 20f) return 0;
            if (angleDeg >= 6f) return 1;
            if (angleDeg > -6f) return 2;
            if (angleDeg > -20f) return 3;
            return 4;
        }
    }
}
