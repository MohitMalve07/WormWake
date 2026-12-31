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
        /// <summary>A tap or swipe made this long before it can act still counts.</summary>
        private const float InputBufferSeconds = 0.15f;
        /// <summary>A tap near the end of a climb waits this long for the slope to turn.</summary>
        private const float TuckBufferSeconds = 0.25f;
        /// <summary>Every swipe starts with a press. Within this time the dive that press began is undone.</summary>
        private const float SwipeUndoesDiveSeconds = 0.15f;
        /// <summary>A dive younger than this never face-plants, so a swipe up near the sand is safe to start.</summary>
        private const float FacePlantGraceSeconds = 0.18f;
        private const float FacePlantFullSeconds = 0.34f;
        /// <summary>Below this much of a face plant it is only a rough landing.</summary>
        private const float FacePlantFrom = 0.25f;
        private const float StumbleSeconds = 0.12f;
        /// <summary>A drag that steered the dive only turns into a brake if it is kept up this long on the sand.</summary>
        private const float BrakeAfterDiveSeconds = 0.35f;
        /// <summary>Leaving the sand for less than this over a bump is still riding, not a flight.</summary>
        private const float SkimSeconds = 0.10f;
        /// <summary>A dive needs this much air first to count as a landing, good or bad. Tapping blindly earns nothing.</summary>
        private const float ShortHopSeconds = 0.2f;
        /// <summary>Share of upward speed kept when a dive starts, so Tavi drops the moment you tap.</summary>
        private const float DiveKeepRise = 0.35f;
        /// <summary>Speed won or lost by a landing flows in at this rate, so the world never jerks under Tavi.</summary>
        private const float LandingSpeedFlow = 420f;
        /// <summary>The board keeps its tilt until the slope is this far past the next one, so it never flickers.</summary>
        private const float TiltHoldDeg = 3f;
        /// <summary>Landing within this angle of the slope costs nothing; from the second one on it costs the most.</summary>
        private const float SmoothLandingDeg = 20f;
        private const float RoughLandingDeg = 100f;
        /// <summary>A clean landing pays its momentum over this much crouched sliding. Land near the valley and most of it is lost.</summary>
        private const float SlidePaysSeconds = 0.25f;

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
        /// <summary>First ride only: Mabel's dive throws Tavi clear instead of costing relics and a canteen.</summary>
        public bool ThrowClearOnMabelDive { get; set; }
        /// <summary>Started by a tap in the air. Lasts until Tavi lands, slams, gets hit or swipes up.</summary>
        public bool IsDiving { get; private set; }
        /// <summary>Started by a clean dive or a tap on a downhill. Lasts until the valley.</summary>
        public bool IsTucked { get; private set; }
        public bool IsBraking { get; private set; }
        /// <summary>Lift of the next swipe up, 1 = full. The scarf shows it.</summary>
        public float SwipeStrength { get; private set; } = 1f;
        /// <summary>Learners may jump as often as they like.</summary>
        public bool NeverTires { get; set; }
        /// <summary>The dive has gone on too long to have been the start of a swipe up.</summary>
        public bool IsCommittedDive => IsDiving && _diveElapsed >= SwipeUndoesDiveSeconds;

        private bool _wasHolding;
        private float _brakeWait;
        private float _diveBuffer;
        private float _tuckBuffer;
        private float _upBuffer;
        private float _diveElapsed;
        private float _airTime;
        private float _vyBeforeDive;
        private float _sandRest;
        private float _speedOwed;
        private bool _hugsCrest;
        private float _speedAfterPlant;
        private float _plantSlide;
        private float _slideOwed;
        private float _momentumHold;

        /// <summary>0..1. Built by clean slides in a row, spent by mistakes and by time. It changes how the sand pulls, never the speed itself.</summary>
        public float Momentum { get; private set; }

        /// <summary>0 = the board met the sand head-on, 1 = exactly along the slope. Set by every landing.</summary>
        public float LandingFit { get; private set; }
        /// <summary>How hard the last landing hit, in m/s straight into the slope.</summary>
        public float LandingImpact { get; private set; }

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
        public event Action OnDiveStarted;
        /// <summary>The board left a crest by itself, without a swipe.</summary>
        public event Action OnTakeOff;
        public event Action OnTucked;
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
            float baseSpeed = tuning != null ? tuning.minSpeed + 18f : 74f;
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
            ThrowClearOnMabelDive = false;
            NeverTires = false;
            _wasHolding = false;
            SwipeStrength = 1f;
            _sandRest = 0f;
            LandingFit = 0f;
            LandingImpact = 0f;
            Momentum = 0f;
            _momentumHold = 0f;
            ClearMoves();
        }

        public float TopSpeed(GameTuningConfig tuning) => tuning.maxSpeed + tuning.momentumTopSpeed * Momentum;

        /// <summary>Fast boards plane: the more momentum, the steeper the climb Tavi may dive into.</summary>
        public float FacePlantSlope(GameTuningConfig tuning) => tuning.facePlantSlopeDeg + tuning.momentumPlaneDeg * Momentum;

        private void StepMomentum(float dt, GameTuningConfig tuning)
        {
            // Riding a slope or Mabel is no mistake, so the clock stands still.
            if (Mode == TaviRideMode.WormRide || (Mode == TaviRideMode.GroundedDune && IsTucked)) return;
            _momentumHold -= dt;
            if (_momentumHold < 0f) Momentum = Mathf.Max(0f, Momentum - dt / tuning.momentumFadeSeconds);
        }

        private void ClearMoves()
        {
            IsDiving = false;
            IsTucked = false;
            IsBraking = false;
            _brakeWait = 0f;
            _diveBuffer = 0f;
            _tuckBuffer = 0f;
            _upBuffer = 0f;
            _speedOwed = 0f;
            _slideOwed = 0f;
            _hugsCrest = false;
        }

        private void EnterAir()
        {
            _speedOwed = 0f;
            _slideOwed = 0f;
            _hugsCrest = false;
            Mode = TaviRideMode.Airborne;
            _airTime = 0f;
            IsDiving = false;
            IsTucked = false;
            IsBraking = false;
        }

        public void ApplyThermalVentLaunch(float upSpeed = 168f)
        {
            EnterAir();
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
            EnterAir();
            Vy = 108f;
            Vx = Mathf.Max(Vx, (tuning != null ? tuning.minSpeed : 56f) + 36f);
            float minSpd = tuning != null ? tuning.minSpeed : 56f;
            float maxSpd = tuning != null ? tuning.maxSpeed : 152f;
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
            EnterAir();
            Vy = 96f;
            Vx = Mathf.Max(Vx, (tuning != null ? tuning.minSpeed : 56f) + 32f);
            Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, tuning.maxSpeed);
            InvulnerabilityTimer = tuning != null ? tuning.invulnerabilitySeconds : 1.6f;
            UpdateBoardTiltFromVelocity();
        }

        /// <summary>A hit throws Tavi up and out of whatever hurt.</summary>
        public void KnockUp(float minY, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            EnterAir();
            Y = Mathf.Max(Y, minY);
            Vx = Mathf.Max(Vx, tuning.minSpeed);
            Vy = 84f;
            Speed = Mathf.Sqrt(Vx * Vx + Vy * Vy);
            GustsRemaining = kiteMods.MaxGustsPerFlight;
        }

        public void PlaceForTest(
            float x,
            float y,
            float vx,
            float vy,
            TaviRideMode mode,
            int maxGusts = 1,
            float momentum = 0f)
        {
            Momentum = momentum;
            _momentumHold = 0f;
            X = x;
            Y = y;
            Vx = vx;
            Vy = vy;
            Speed = Mathf.Max(1f, Mathf.Sqrt(vx * vx + vy * vy));
            Mode = mode;
            GustsRemaining = maxGusts;
            FacePlantTimer = 0f;
            _plantSlide = 0f;
            WormRideElapsed = 0f;
            _wasHolding = false;
            _airTime = ShortHopSeconds;
            SwipeStrength = 1f;
            ClearMoves();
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

            // Only a new press counts. Keeping the thumb down steers, but never dives again by itself.
            _diveBuffer = Mathf.Max(0f, _diveBuffer - dt);
            _tuckBuffer = Mathf.Max(0f, _tuckBuffer - dt);
            _upBuffer = Mathf.Max(0f, _upBuffer - dt);
            if (input.IsHolding && !_wasHolding)
            {
                _diveBuffer = InputBufferSeconds;
                _tuckBuffer = TuckBufferSeconds;
                _brakeWait = 0f;
            }
            _wasHolding = input.IsHolding;
            if (input.GustFlickTriggered)
            {
                _upBuffer = InputBufferSeconds;
                _diveBuffer = 0f;
                _tuckBuffer = 0f;
            }

            StepMomentum(dt, tuning);

            float gravScale = progMods.GravityScale > 0f ? progMods.GravityScale : 1f;
            float accelScale = progMods.SpeedAccelScale > 0f ? progMods.SpeedAccelScale : 1f;

            switch (Mode)
            {
                case TaviRideMode.FacePlantStuck:
                    StepFacePlant(dt, terrain, tuning, kiteMods);
                    break;
                case TaviRideMode.GroundedDune:
                    StepGrounded(dt, input, terrain, tuning, gravScale, accelScale, kiteMods);
                    break;
                case TaviRideMode.Airborne:
                    StepAirborne(dt, input, terrain, mabelArch, tuning, progMods, kiteMods, gravScale);
                    break;
                case TaviRideMode.WormRide:
                    StepWormRide(dt, mabelArch, tuning);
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
            SwipeStrength = 1f;
            ClearMoves();
            WormRideElapsed = 0f;
            GustsRemaining = kiteMods.MaxGustsPerFlight;
            SlamChainCount = 0;
            mabelArch.NotifyTaviLandedOnArch();
            OnWormRideStarted?.Invoke();
        }

        public int ApplySlamBounce(GameTuningConfig tuning, RunKiteModifiers kiteMods, float slamPowerScale = 1f)
        {
            EnterAir();
            SlamChainCount++;
            SlamCount++;
            SwipeStrength = 1f;
            if (SlamChainCount > MaxSlamChain) MaxSlamChain = SlamChainCount;
            float bounceScale = Mathf.Lerp(1f, Mathf.Clamp(slamPowerScale > 0f ? slamPowerScale : 1f, 0.5f, 1.8f), 0.45f);
            Vy = tuning.slamBounceUp * bounceScale;
            Vx = Mathf.Min(TopSpeed(tuning), Mathf.Max(Vx, tuning.minSpeed) + tuning.slamBounceForward);
            Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, TopSpeed(tuning));
            GustsRemaining = kiteMods.MaxGustsPerFlight;
            _momentumHold = tuning.momentumHoldSeconds;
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
            Momentum *= tuning.momentumHitKeep;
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
                EnterAir();
                Vy = 92f;
                Vx = Mathf.Max(Vx, tuning.minSpeed + 28f);
                Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, TopSpeed(tuning));
                UpdateBoardTiltFromVelocity();
            }
            return true;
        }

        private void StepFacePlant(float dt, DuneHeightfield terrain, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            FacePlantTimer -= dt;
            // The thumb gets a second chance: a swipe up pulls Tavi out at once.
            if (_upBuffer > 0f)
            {
                FacePlantTimer = 0f;
                Mode = TaviRideMode.GroundedDune;
                Speed = _speedAfterPlant;
                Vx = Speed;
                JumpOffSand(terrain, tuning, kiteMods);
                return;
            }
            // A mild one ploughs on through the sand; only a wall stops Tavi dead.
            Vx = _plantSlide;
            Vy = 0f;
            X += Vx * dt;
            Y = terrain.GetHeight(X);
            BoardTiltIndex = 4;

            if (FacePlantTimer <= 0f)
            {
                FacePlantTimer = 0f;
                Mode = TaviRideMode.GroundedDune;
                Speed = _speedAfterPlant;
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
            _sandRest += dt;
            if (_sandRest >= tuning.swipeUpRestSeconds) SwipeStrength = 1f;

            float slope = terrain.GetSlope(X);
            float theta = Mathf.Atan(slope);
            if (_upBuffer > 0f)
            {
                JumpOffSand(terrain, tuning, kiteMods);
                return;
            }

            float flow = Mathf.Clamp(_speedOwed, -LandingSpeedFlow * dt, LandingSpeedFlow * dt);
            _speedOwed -= flow;
            Speed += flow;

            if (slope >= 0f)
            {
                IsTucked = false;
            }
            else if ((_tuckBuffer > 0f || _hugsCrest) && slope < -0.02f)
            {
                if (!IsTucked) OnTucked?.Invoke();
                IsTucked = true;
                _hugsCrest = false;
                _tuckBuffer = 0f;
                _diveBuffer = 0f;
            }

            _brakeWait = input.SlideX > -0.25f ? 0f : _brakeWait - dt;
            IsBraking = SinkerHoldTimer <= 0f && _brakeWait <= 0f && input.SlideX < -0.25f;
            if (IsBraking) IsTucked = false;

            if (IsTucked)
            {
                float won = Mathf.Min(_slideOwed, tuning.momentumPerSlide / SlidePaysSeconds * dt);
                _slideOwed -= won;
                Momentum = Mathf.Min(1f, Momentum + won);
            }
            else _slideOwed = 0f;

            float g = (IsTucked ? tuning.tuckGravity : tuning.lightGravity) * gravScale;

            // Downhill (negative slope) accelerates; uphill decelerates.
            float slopeAccel = -g * Mathf.Sin(theta) * accelScale;
            if (slope > 0f) slopeAccel *= 1f - tuning.momentumClimbRelief * Momentum;
            Speed += slopeAccel * dt;

            // Deliberate braking by dragging back on sand so player can invite Mabel closer.
            // Salt Mirror is slick: brakes barely work (25% effectiveness) and surface drag is much lower.
            if (SinkerHoldTimer > 0f)
            {
                SinkerHoldTimer = Mathf.Max(0f, SinkerHoldTimer - dt);
                Speed = Mathf.Max(tuning.minSpeed * 0.5f, Speed - 77f * dt);
            }
            else if (IsBraking)
            {
                float brakeStrength = Mathf.InverseLerp(-0.25f, -1f, input.SlideX);
                float brakeMult = IsSlickSaltSurface ? 0.25f : 1f;
                Speed -= 122f * brakeStrength * brakeMult * dt;
            }
            else if (Speed < tuning.minSpeed + 11f)
            {
                // Gentle baseline push keeps endless surfing lively even on gentle rises.
                Speed += 11.5f * dt;
            }

            // Light surface drag at extreme top speeds (much lower on slick Salt Mirror).
            float dragRate = IsSlickSaltSurface ? 0.012f : 0.048f;
            Speed -= Speed * dragRate * dt;
            Speed = Mathf.Clamp(Speed, tuning.minSpeed, TopSpeed(tuning));

            float vx = Speed * Mathf.Cos(theta);
            float vy = Speed * Mathf.Sin(theta);
            float nextX = X + vx * dt;
            float groundNextY = terrain.GetHeight(nextX);

            if (!IsTucked && !_hugsCrest)
            {
                float ballisticY = Y + vy * dt - 0.5f * g * dt * dt;
                // 0.001 m epsilon prevents flat/floating-point noise while matching exact centripetal launch (v^2*|y''| > g) at 60 Hz.
                if (ballisticY > groundNextY + 0.001f && LastsInTheAir(terrain, vx, vy, g))
                {
                    TakeoffDuneIndex = terrain.TryGetSegmentAt(X, out var seg) ? seg.index : -1;
                    X = nextX;
                    Y = ballisticY;
                    Vx = vx;
                    Vy = vy - g * dt;
                    EnterAir();
                    GustsRemaining = kiteMods.MaxGustsPerFlight;
                    GustsUsedThisFlight = 0;
                    SlamChainCount = 0;
                    UpdateBoardTiltFromVelocity();
                    OnTakeOff?.Invoke();
                    return;
                }
            }

            X = nextX;
            Y = groundNextY;
            Vx = vx;
            Vy = vy;
            BoardTiltIndex = AngleToTiltIndex(theta * Mathf.Rad2Deg);
        }

        private void JumpOffSand(DuneHeightfield terrain, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            SinkerHoldTimer = 0f;
            TakeoffDuneIndex = terrain.TryGetSegmentAt(X, out var seg) ? seg.index : -1;
            GustsRemaining = kiteMods.MaxGustsPerFlight;
            GustsUsedThisFlight = 0;
            SlamChainCount = 0;
            EnterAir();
            SwipeUp(tuning, 1f);
        }

        /// <summary>The board hugs the sand over bumps too small to fly from, so a tap there still means "crouch".</summary>
        private bool LastsInTheAir(DuneHeightfield terrain, float vx, float vy, float g)
        {
            bool Clears(float t, float by) => Y + vy * t - 0.5f * g * t * t > terrain.GetHeight(X + vx * t) + by;
            return Clears(SkimSeconds, 0f) && Clears(2f * SkimSeconds, 0.5f);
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
            if (_upBuffer > 0f && GustsRemaining > 0)
            {
                if (Vy < -10f) GustSaveCount++;
                if (IsDiving && _diveElapsed < SwipeUndoesDiveSeconds) Vy = Mathf.Max(Vy, _vyBeforeDive);
                IsDiving = false;
                SwipeUp(tuning, progMods.GustLiftMultiplier > 0f ? progMods.GustLiftMultiplier : 1f);
            }
            else if (_diveBuffer > 0f && !IsDiving)
            {
                IsDiving = true;
                _diveElapsed = 0f;
                _diveBuffer = 0f;
                _tuckBuffer = 0f;
                _vyBeforeDive = Vy;
                Vy = DiveStartVy(Vy);
                OnDiveStarted?.Invoke();
            }

            float prevY = Y;
            _diveElapsed += dt;
            _airTime += dt;
            float x = X, y = Y, vx = Vx, vy = Vy;
            StepFlight(ref x, ref y, ref vx, ref vy, IsDiving, input.SlideX, gravScale, dt, tuning);
            X = x;
            Y = y;
            Vx = vx;
            Vy = vy;
            Speed = Mathf.Clamp(Mathf.Sqrt(Vx * Vx + Vy * Vy), tuning.minSpeed, TopSpeed(tuning));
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
                if (_airTime < (IsDiving ? ShortHopSeconds : SkimSeconds) && GustsUsedThisFlight == 0 && SlamChainCount == 0)
                {
                    // No landing here: it would cost speed and the clean streak for something nobody can see.
                    Mode = TaviRideMode.GroundedDune;
                    // A tap right at take-off means "stay down": hug the crest and crouch behind it.
                    _hugsCrest = IsDiving;
                    IsDiving = false;
                    float skimRad = Mathf.Atan(terrain.GetSlope(X));
                    Vx = Speed * Mathf.Cos(skimRad);
                    Vy = Speed * Mathf.Sin(skimRad);
                    return;
                }
                ResolveLanding(terrain, tuning, progMods, kiteMods);
            }
        }

        private void SwipeUp(GameTuningConfig tuning, float liftScale)
        {
            _upBuffer = 0f;
            // Rising already? Keep half of it, so a swipe near a crest pays more than one in a valley.
            // Swiping over and over gets weaker, so hopping past everything is no plan.
            float lift = tuning.gustUpSpeed * liftScale * SwipeStrength;
            // However weak, a swipe up never slows a rise.
            Vy = Mathf.Max(Mathf.Max(0f, Vy) * 0.5f + lift, Vy + lift * 0.25f);
            Vx *= tuning.swipeUpSpeedKeep;
            if (!NeverTires) SwipeStrength = Mathf.Max(tuning.swipeUpTireFloor, SwipeStrength - tuning.swipeUpTireStep);
            _sandRest = 0f;
            GustsRemaining--;
            GustsUsedThisFlight++;
            UpdateBoardTiltFromVelocity();
            OnGustTriggered?.Invoke();
        }

        private static float DiveStartVy(float vy) => vy > 0f ? vy * DiveKeepRise : vy;

        /// <summary>One step of flight. The landing marker and the balance bots use this too, so they never disagree with the ride.</summary>
        public static void StepFlight(
            ref float x, ref float y, ref float vx, ref float vy,
            bool diving, float slideX, float gravScale, float dt, GameTuningConfig tuning)
        {
            float g = (diving ? tuning.heavyGravity : tuning.lightGravity) * gravScale;

            // A drag pushes, and a longer drag pushes harder: forward is always further, back is always shorter.
            float push = slideX * (diving ? tuning.diveSteer : tuning.airSteer) * dt;
            if (push > 0f) vx = Mathf.Max(vx, Mathf.Min(vx + push, tuning.maxSpeed));
            else if (push < 0f) vx = Mathf.Min(vx, Mathf.Max(vx + push, tuning.minSpeed * 0.72f));

            if (diving)
            {
                if (slideX < -0.15f) g *= Mathf.Lerp(1f, 1.25f, Mathf.InverseLerp(-0.15f, -1f, slideX));
                else if (slideX > 0.15f) g *= Mathf.Lerp(1f, 0.78f, Mathf.InverseLerp(0.15f, 1f, slideX));
            }

            // The exact arc, the same one take-off is judged by. Anything rougher drops Tavi back on the crest.
            x += vx * dt;
            y += vy * dt - 0.5f * g * dt * dt;
            vy -= g * dt;
        }

        public static LandingOutcome ClassifyLanding(float vx, float vy, float slopeDeg, bool diving, float diveElapsed, float cleanToleranceDeg, float facePlantSlopeDeg)
        {
            if (!diving) return LandingOutcome.Plain;
            if (FacePlantAmount(slopeDeg, diveElapsed, facePlantSlopeDeg) >= FacePlantFrom) return LandingOutcome.FacePlant;
            return slopeDeg < -4f && LandingAngleDeg(vx, vy, slopeDeg) <= cleanToleranceDeg ? LandingOutcome.Clean : LandingOutcome.Plain;
        }

        /// <summary>
        /// 0 = no harm, 1 = nose first into a wall. Grows with the climb and with how long the dive has built up, so a tap
        /// one frame earlier or later always ends almost the same.
        /// </summary>
        public static float FacePlantAmount(float slopeDeg, float diveElapsed, float facePlantSlopeDeg) =>
            Mathf.InverseLerp(facePlantSlopeDeg - 4f, facePlantSlopeDeg + 8f, slopeDeg)
            * Mathf.InverseLerp(FacePlantGraceSeconds, FacePlantFullSeconds, diveElapsed);

        /// <summary>Angle between the flight and the slope it ends on. 0 = perfectly along the sand.</summary>
        public static float LandingAngleDeg(float vx, float vy, float slopeDeg) =>
            Mathf.Abs(Mathf.Atan2(vy, Mathf.Max(1f, vx)) * Mathf.Rad2Deg - slopeDeg);

        /// <summary>Where Tavi comes down if the player dives now (or keeps diving), and how that landing goes.</summary>
        public bool PredictDiveLanding(
            DuneHeightfield terrain, GameTuningConfig tuning, RunProgressionModifiers progMods, float slideX,
            out float landX, out LandingOutcome outcome, float dt = 1f / 60f)
        {
            float x = X, y = Y, vx = Vx, vy = IsDiving ? Vy : DiveStartVy(Vy);
            float elapsed = IsDiving ? _diveElapsed : 0f;
            float gravScale = progMods.GravityScale > 0f ? progMods.GravityScale : 1f;
            outcome = LandingOutcome.Plain;
            for (float t = 0f; t < 1.5f; t += dt)
            {
                StepFlight(ref x, ref y, ref vx, ref vy, true, slideX, gravScale, dt, tuning);
                elapsed += dt;
                if (y > terrain.GetHeight(x)) continue;
                // Momentum may carry the board through a steep landing, but it still costs momentum, so it is still a warning.
                outcome = ClassifyLanding(vx, vy, terrain.GetSlopeAngleDeg(x), true, elapsed, tuning.cleanLandingAngleDeg + progMods.CleanLandingAngleBonusDeg, tuning.facePlantSlopeDeg);
                landX = x;
                return true;
            }
            landX = x;
            return false;
        }

        private void ResolveLanding(
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            float slopeAngleDeg = terrain.GetSlopeAngleDeg(X);
            float cleanTolerance = tuning.cleanLandingAngleDeg + progMods.CleanLandingAngleBonusDeg;
            LandingOutcome outcome = ClassifyLanding(Vx, Vy, slopeAngleDeg, IsDiving, _diveElapsed, cleanTolerance, FacePlantSlope(tuning));
            float angle = LandingAngleDeg(Vx, Vy, slopeAngleDeg);
            float slopeRad = slopeAngleDeg * Mathf.Deg2Rad;
            LandingFit = 1f - Mathf.Clamp01(angle / cleanTolerance);
            LandingImpact = Mathf.Max(0f, Vx * Mathf.Sin(slopeRad) - Vy * Mathf.Cos(slopeRad));
            // One smooth curve, no steps: the worse the board meets the slope, the more speed it costs.
            // A dive only counts as one bit by bit: tapping in the last moment is still nearly a glide.
            float diveWorst = Mathf.Lerp(tuning.blindDiveSpeedKeep, tuning.steepDiveSpeedKeep, Mathf.InverseLerp(0f, FacePlantSlope(tuning), slopeAngleDeg));
            float worst = Mathf.Lerp(tuning.plainLandingSpeedKeep, diveWorst, IsDiving ? _diveElapsed / FacePlantGraceSeconds : 0f);
            float speedAfter = Speed * Mathf.Lerp(1f, worst, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SmoothLandingDeg, RoughLandingDeg, angle)));
            float plant = IsDiving ? FacePlantAmount(slopeAngleDeg, _diveElapsed, FacePlantSlope(tuning)) : 0f;
            speedAfter = Mathf.Lerp(speedAfter, Mathf.Min(speedAfter, Speed * tuning.facePlantSpeedKeep), plant);
            // What the board planes over is still a mistake, and momentum pays for it.
            if (IsDiving) Momentum *= Mathf.Lerp(1f, tuning.momentumHitKeep, FacePlantAmount(slopeAngleDeg, _diveElapsed, tuning.facePlantSlopeDeg));
            // Come out of a dive already crouched, so one tap both lands and rides the slope.
            IsTucked = IsDiving && slopeAngleDeg < 0f;
            IsDiving = false;
            _brakeWait = BrakeAfterDiveSeconds;
            float cleanBonusMult = progMods.CleanLandingBonusMultiplier > 0f ? progMods.CleanLandingBonusMultiplier : 1f;

            GustsRemaining = kiteMods.MaxGustsPerFlight;
            GustsUsedThisFlight = 0;
            SlamChainCount = 0;

            int landingIndex = terrain.TryGetSegmentAt(X, out var landSeg) ? landSeg.index : -1;
            LastLandingDuneIndex = landingIndex;
            bool clearedWholeDune = TakeoffDuneIndex >= 0 && landingIndex - TakeoffDuneIndex >= 2;
            TakeoffDuneIndex = -1;

            if (outcome == LandingOutcome.FacePlant)
            {
                Mode = TaviRideMode.FacePlantStuck;
                // A slope only just too steep is a stumble; a wall is the full stop.
                FacePlantTimer = Mathf.Lerp(StumbleSeconds, tuning.facePlantStuckSeconds, Mathf.InverseLerp(FacePlantFrom, 1f, plant));
                _speedAfterPlant = Mathf.Clamp(speedAfter, tuning.minSpeed, TopSpeed(tuning));
                _plantSlide = _speedAfterPlant * Mathf.Cos(slopeRad) * (1f - plant);
                Speed = tuning.minSpeed;
                Vx = _plantSlide;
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

            if (outcome == LandingOutcome.Clean)
            {
                // Sunken City Dive Use #5: diving onto a cracked rooftop breaks through to the rich lower street!
                if (IsOnUpperRooftop && landSeg.isCrackedRoofEligible && Vy < -44f)
                {
                    IsOnUpperRooftop = false;
                    OnCrackedRoofBroken?.Invoke();
                }

                // Nothing at the edge of the clean angle, all of it for a perfect match.
                RideOn(speedAfter + tuning.cleanLandingSpeedBoost * cleanBonusMult * LandingFit, slopeRad, tuning);
                // Angle and timing set the prize: a tap in the last moment is worth less than a dive that was meant.
                // Each clean landing in a row pays more, up to the fourth.
                _slideOwed = tuning.momentumPerSlide * Mathf.Lerp(0.4f, 1f, LandingFit) * Mathf.Clamp01(_diveElapsed / FacePlantGraceSeconds)
                    * Mathf.Min(1f, 0.5f + CurrentConsecutiveCleanLandings / 6f);
                _momentumHold = tuning.momentumHoldSeconds;
                CleanLandingCount++;
                SwipeStrength = 1f;
                CurrentConsecutiveCleanLandings++;
                if (CurrentConsecutiveCleanLandings > MaxConsecutiveCleanLandings)
                    MaxConsecutiveCleanLandings = CurrentConsecutiveCleanLandings;
                OnLandingResolved?.Invoke(LandingOutcome.Clean);
                return;
            }

            RideOn(speedAfter, slopeRad, tuning);
            Momentum = Mathf.Max(0f, Momentum - tuning.momentumMissLoss * (1f - LandingFit));
            PlainLandingCount++;
            CurrentConsecutiveCleanLandings = 0;
            OnLandingResolved?.Invoke(LandingOutcome.Plain);
        }

        /// <summary>Keeps the forward speed Tavi already has, and lets the rest of the new speed flow in.</summary>
        private void RideOn(float speedAfter, float slopeRad, GameTuningConfig tuning)
        {
            Mode = TaviRideMode.GroundedDune;
            speedAfter = Mathf.Clamp(speedAfter, tuning.minSpeed, TopSpeed(tuning));
            Speed = Mathf.Clamp(Vx / Mathf.Cos(slopeRad), tuning.minSpeed, TopSpeed(tuning));
            _speedOwed = speedAfter - Speed;
            Vx = Speed * Mathf.Cos(slopeRad);
            Vy = Speed * Mathf.Sin(slopeRad);
            BoardTiltIndex = AngleToTiltIndex(slopeRad * Mathf.Rad2Deg);
        }

        private void StepWormRide(
            float dt,
            IMabelArchSurface mabelArch,
            GameTuningConfig tuning)
        {
            if (mabelArch == null || !mabelArch.IsArchRideable)
            {
                EnterAir();
                Vy = Mathf.Max(Vy, 64f);
                return;
            }

            if (mabelArch.HasDiveTimerExpired)
            {
                EnterAir();
                Vy = 76f;
                Vx = Mathf.Max(Vx, tuning.minSpeed + 16f);
                if (ThrowClearOnMabelDive)
                {
                    mabelArch.NotifyTaviExitedSafely();
                    OnWormRideExited?.Invoke(true);
                    return;
                }
                ApplyDamage(1, tuning, "DIVE");
                mabelArch.NotifyTaviFailedDive();
                OnWormRideExited?.Invoke(false);
                return;
            }

            WormRideElapsed += dt;
            Speed = Mathf.Clamp(Speed + 11.5f * dt, tuning.minSpeed + 20f, TopSpeed(tuning));
            X += Speed * dt;

            bool stillOnArch = mabelArch.TrySampleArch(X, out float archY, out float archSlope);
            if (!stillOnArch || (_upBuffer > 0f && WormRideElapsed >= MinimumWormRideLatchSeconds))
            {
                ClearMoves();
                EnterAir();
                Vx = Speed;
                Vy = Mathf.Max(88f, archSlope * Speed + 68f);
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

        private int AngleToTiltIndex(float angleDeg)
        {
            int tilt = TiltFor(angleDeg);
            if (tilt > BoardTiltIndex) return Mathf.Max(BoardTiltIndex, TiltFor(angleDeg + TiltHoldDeg));
            if (tilt < BoardTiltIndex) return Mathf.Min(BoardTiltIndex, TiltFor(angleDeg - TiltHoldDeg));
            return tilt;
        }

        private static int TiltFor(float angleDeg)
        {
            if (angleDeg >= 20f) return 0;
            if (angleDeg >= 6f) return 1;
            if (angleDeg > -6f) return 2;
            if (angleDeg > -20f) return 3;
            return 4;
        }
    }
}
