using System;
using UnityEngine;

namespace WormWake
{
    public enum MabelState
    {
        Stalking,
        Lunging,
        Arching,
        Riding,
        Diving,
        Recovering,
        Hunting,
        /// <summary>Boss fight only: one bite at Tavi's heels, high or low.</summary>
        Snapping
    }

    /// <summary>
    /// Pure C# simulation of Mabel's visits, proximity Wake zone and moving rideable arch spline.
    /// She trails out of sight, then comes for a visit: rumble, chase, leap. Every visit ends in a leap to ride, bitten or not,
    /// and the next one waits for a stretch of quiet road that gets shorter with distance.
    /// She never jumps from place to place: every move on screen is a slide over a set time, measured from Tavi, so it looks alike at any speed.
    /// </summary>
    public class MabelSimulation : IMabelArchSurface
    {
        private const float DefaultArchWidth = 170f;
        private const float DefaultArchPeakHeight = 58f;
        /// <summary>The warning: she rears up behind Tavi, then burrows under the board to the spot she leaps from.</summary>
        private const float RearUpSeconds = 0.85f;
        private const float BurrowSeconds = 0.6f;
        private const float LeapSeconds = 0.72f;
        private const float ExitSeconds = 0.8f;
        private const float SurfaceSeconds = 0.35f;
        private const float BiteReachMeters = 12f;
        private const float DropBackSpeed = 250f;
        private const float LeapAheadMeters = 24f;
        private const float EasyLeapAheadMeters = 12f;
        /// <summary>From the sand she churns to the middle of her head.</summary>
        public const float BoilAheadMeters = 12f;
        /// <summary>Further back than this she is out of the picture.</summary>
        public const float SightMeters = 120f;
        private const float ArchWindowSeconds = 4f;
        private const float BossLungeSeconds = 6f;

        // Her own boss fight. Everything is a gap to Tavi over a set time, so it is the same fight at any speed.
        /// <summary>Close enough for all of her head to be in the picture.</summary>
        private const float FightGapMeters = 46f;
        private const float FightReturnSpeed = 170f;
        private const float FightPauseSeconds = 0.9f;
        private const float FirstSnapWarnSeconds = 0.85f;
        private const float NextSnapWarnSeconds = 0.6f;
        private const float SnapOutSeconds = 0.18f;
        private const float SnapHoldSeconds = 0.1f;
        private const float SnapBackSeconds = 0.5f;
        /// <summary>A low bite sweeps the sand up to here; a high bite takes everything from here up.</summary>
        public const float LowBiteTopMeters = 9f;
        public const float HighBiteBottomMeters = 17f;
        private const float FightClosingSpeed = 34f;
        private const float FightArchSeconds = 5.4f;
        private const float FightArchPeakHeight = 46f;
        private const float HopSeconds = 1.8f;
        /// <summary>Jumps off her back per leap that she waits for. After that she goes, and the chance with her.</summary>
        private const int HopsPerLeap = 2;
        /// <summary>Where the thorn sits along her back: a little ahead of where Tavi rides.</summary>
        private const float ThornAlongBack = 0.6f;
        /// <summary>A visit starts by closing in to here, just short of the Teeth: near enough to see her head.</summary>
        private const float HuntGapMeters = 80f;
        private const float ClosingSpeed = 35f;
        /// <summary>A visit takes about this many traveled meters, so none may start this near a boss.</summary>
        public const int VisitLengthMeters = 800;
        /// <summary>One visit alone never empties the three canteens a run starts with.</summary>
        public const int MaxBitesPerVisit = 2;
        private const float QuietAfterHoldMeters = 400f;

        public MabelState State { get; private set; } = MabelState.Stalking;
        public float HeadX { get; private set; }
        public float DistanceToTavi { get; private set; }
        public WakeZone CurrentWakeZone { get; private set; } = WakeZone.Safe;
        /// <summary>Only runs in her own boss fight.</summary>
        public float LungeCooldownTimer { get; private set; }
        public float NextVisitMeters { get; private set; }
        public float HuntTimer { get; private set; }
        public float LungeTimer { get; private set; }
        public float ArchTimer { get; private set; }

        public float ArchStartX { get; private set; }
        public float ArchWidth { get; private set; } = DefaultArchWidth;
        public float ArchEndX => ArchStartX + ArchWidth;
        public float ArchBaseY { get; private set; }
        public float ArchPeakHeight { get; private set; } = DefaultArchPeakHeight;
        public float ArchPeakY => ArchBaseY + ArchPeakHeight;

        /// <summary>0 = under the sand, 1 = her head is all the way up.</summary>
        public float Surface { get; private set; }
        /// <summary>0..1..0 while she rears up before a leap.</summary>
        public float RearUp => State == MabelState.Lunging && LungeTimer > BurrowSeconds
            ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((LungeTimer - BurrowSeconds) / RearUpSeconds)) : 0f;
        public bool IsBurrowing => State == MabelState.Lunging && LungeTimer <= BurrowSeconds;
        /// <summary>0..1: how much of her body has come out of the sand.</summary>
        public float Leap { get; private set; }
        /// <summary>0..1: how much of it has gone back in at the far end.</summary>
        public float Exit { get; private set; }
        public bool IsBodyOut => IsArchRideable || (IsLeaving && _leavesByArch);
        private bool IsLeaving => State == MabelState.Diving || State == MabelState.Recovering;

        public float RideElapsed { get; private set; }
        public float RideDuration { get; private set; } = 6f;
        public float RideTimeRemaining => Mathf.Max(0f, RideDuration - RideElapsed);
        public bool HasDiveTimerExpired { get; private set; }
        public bool IsArchRideable => State == MabelState.Arching || State == MabelState.Riding;
        public bool IsGoldenHourWatching { get; set; }
        public bool IsDormantForOnboarding { get; set; }
        public float DailySpeedBonus { get; set; }
        /// <summary>Traveled meters. Her speed ramp counts from here, so a run that begins after the tutorial begins gently.</summary>
        public float RampStartMeters { get; set; }
        public bool IsBossLungeCadence { get; private set; }
        /// <summary>Set before the first Worm Ride, so her own lunges never beat the scripted easy one.</summary>
        public bool HoldLunges { get; set; }
        /// <summary>Another boss is on, or about to be: one big event at a time.</summary>
        public bool HoldVisits { get; set; }
        /// <summary>From the first rumble until she dives away.</summary>
        public bool IsVisiting => State != MabelState.Stalking && !IsLeaving;
        private bool _isEasyArch;
        private bool _leavesByArch;
        private bool _leaveStarted;
        private bool _dropsBack;
        private bool _summonHeld, _summonEasy;
        private float _burrowFrom;
        private float _dropTo;
        private float _archSpeed;
        private int _bitesThisVisit;
        public bool ScoopsUpTavi => _isEasyArch && IsArchRideable;

        /// <summary>Bites before each leap; the fight raises it.</summary>
        public int SnapsPerRound { get; set; } = 1;
        public bool IsHighSnap { get; private set; }
        /// <summary>Seconds until this bite lands; below zero it has.</summary>
        public float SnapIn { get; private set; }
        /// <summary>A thorn stands on her back, for this leap only.</summary>
        public bool IsThornUp { get; private set; }
        public float ThornX => ArchStartX + ArchWidth * ThornAlongBack;
        public float ThornY => ArchBaseY + ArchPeakHeight * Mathf.Sin(Mathf.PI * ThornAlongBack);
        private int _snapsLeft;
        private int _snapCount;
        private float _snapWarn;
        private float _snapFrom;
        private bool _snapSpent;
        private bool _hopping;
        private int _hops;
        private float _lastTaviX;

        /// <summary>0..1: how far she has drawn back for the bite that comes.</summary>
        public float SnapWindUp => State == MabelState.Snapping && SnapIn > SnapOutSeconds
            ? Mathf.SmoothStep(0f, 1f, 2f * (1f - (SnapIn - SnapOutSeconds) / Mathf.Max(0.01f, _snapWarn))) : 0f;
        public bool IsSnapOut => State == MabelState.Snapping && SnapIn <= SnapOutSeconds && SnapIn > -SnapHoldSeconds;
        /// <summary>This bite has already caught him.</summary>
        public bool IsSnapSpent => _snapSpent;
        public bool IsSnapLanding => State == MabelState.Snapping && SnapIn <= 0f && SnapIn > -SnapHoldSeconds;
        /// <summary>Meters her head rises for a high bite, or ducks for a low one.</summary>
        public float SnapLift => State != MabelState.Snapping ? 0f
            : (IsHighSnap ? 36f : -9f) * (SnapIn > SnapOutSeconds ? SnapWindUp : IsSnapOut ? 1f : 1f - SnapPulledBack);
        private float SnapPulledBack => Mathf.SmoothStep(0f, 1f, (-SnapIn - SnapHoldSeconds) / SnapBackSeconds);
        /// <summary>He jumped off her back and she waits under him for the dive.</summary>
        public bool IsHopping => _hopping;
        /// <summary>How fast the thorn slides along under Tavi, in m/s.</summary>
        public float ThornDrift => _hopping ? 0f : -FightClosingSpeed;

        public void SetBossLungeCadence(bool active)
        {
            IsBossLungeCadence = active;
            IsThornUp = _hopping = false;
            _snapCount = 0;
            SnapsPerRound = 1;
            if (active)
            {
                LungeCooldownTimer = Mathf.Min(LungeCooldownTimer, 2f);
            }
        }

        /// <summary>The fight is over, won or not: she goes under and the normal visits start again.</summary>
        public void EndFight(float taviX, GameTuningConfig tuning)
        {
            SetBossLungeCadence(false);
            if (!IsLeaving) Leave(taviX, tuning);
        }

        /// <summary>The thorn is out. She flinches and dives away.</summary>
        public void PullThorn()
        {
            IsThornUp = _hopping = false;
            ArchBaseY -= 8f;
            State = MabelState.Recovering;
            _leavesByArch = true;
            HasDiveTimerExpired = false;
        }

        public event Action<WakeZone> OnWakeZoneChanged;

        public void Reset(float taviStartX, GameTuningConfig tuning, RunProgressionModifiers progMods)
        {
            State = MabelState.Stalking;
            _bitesThisVisit = 0;
            HeadX = taviStartX - 145f;
            DistanceToTavi = taviStartX - HeadX;
            Surface = Leap = Exit = 0f;
            _isEasyArch = _leavesByArch = _leaveStarted = _dropsBack = _summonHeld = false;
            IsGoldenHourWatching = false;
            IsDormantForOnboarding = false;
            DailySpeedBonus = 0f;
            RampStartMeters = 0f;
            SetBossLungeCadence(false);
            _lastTaviX = taviStartX;
            CurrentWakeZone = EvaluateWakeZone(DistanceToTavi, tuning, progMods);

            HoldVisits = false;
            LungeCooldownTimer = BossLungeSeconds;
            HuntTimer = 0f;
            NextVisitMeters = WorldScale.ToTraveled(taviStartX) + VisitGap(0f, tuning);
            LungeTimer = 0f;
            ArchTimer = 0f;
            RideElapsed = 0f;
            RideDuration = (tuning != null ? tuning.wormRideDuration : 6f)
                + progMods.WormRideExtraSeconds;
            HasDiveTimerExpired = false;
        }

        public void ForceTriggerLunge(float taviX, DuneHeightfield terrain, GameTuningConfig tuning, RunProgressionModifiers progMods)
        {
            RideDuration = (tuning != null ? tuning.wormRideDuration : 6f)
                + progMods.WormRideExtraSeconds;
            _isEasyArch = false;
            EnterArching(taviX, terrain);
        }

        /// <summary>Called up on the spot: no wind-up, but she still has to burrow to where she leaps.</summary>
        public void SummonLunge(float taviX, bool easy = false)
        {
            if (IsArchRideable || State == MabelState.Lunging) return;
            IsDormantForOnboarding = false;
            // Mid-exit she finishes going under first, then answers the call.
            if (IsBodyOut) { _summonHeld = true; _summonEasy = easy; }
            else StartBurrow(taviX, easy);
        }

        public void ForceEasyOnboardingLunge(float taviX, DuneHeightfield terrain, GameTuningConfig tuning, RunProgressionModifiers progMods)
        {
            IsDormantForOnboarding = false;
            RideDuration = (tuning != null ? tuning.wormRideDuration : 6f)
                + progMods.WormRideExtraSeconds;
            _isEasyArch = true;
            EnterArching(taviX, terrain);
        }

        public void ApplyDailyHeadOffset(float closerMeters)
        {
            HeadX += closerMeters;
        }

        public void NotifyFreeSneezeCompleted(float taviX, GameTuningConfig tuning)
        {
            Leave(taviX, tuning, 135f);
        }

        public void Step(
            float dt,
            float taviX,
            float taviSpeed,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods)
        {
            if (tuning == null) return;

            if (IsDormantForOnboarding)
            {
                State = MabelState.Stalking;
                HeadX = taviX - 280f;
                Surface = 0f;
                DistanceToTavi = taviX - HeadX;
                CurrentWakeZone = WakeZone.Safe;
                return;
            }

            // Along the ground only: a steep dive must not make her run away.
            float taviVx = (taviX - _lastTaviX) / Mathf.Max(0.0001f, dt);
            _lastTaviX = taviX;
            float traveled = WorldScale.ToTraveled(taviX);
            float rampT = Mathf.Clamp01(Mathf.Max(0f, traveled - RampStartMeters) / Mathf.Max(1f, tuning.mabelSpeedRampDistance));
            float baseSpeed = Mathf.Lerp(tuning.mabelStartSpeed, tuning.mabelMaxSpeed, rampT) + DailySpeedBonus;
            RideDuration = tuning.wormRideDuration + progMods.WormRideExtraSeconds;

            // Golden Hour is a truce, also for a chase that has begun.
            if (IsGoldenHourWatching && (State == MabelState.Hunting || State == MabelState.Lunging)) Leave(taviX, tuning);

            switch (State)
            {
                case MabelState.Stalking when IsBossLungeCadence:
                    float gap = DistanceToTavi;
                    float off = Mathf.Abs(gap - FightGapMeters);
                    HeadX = taviX - Mathf.MoveTowards(gap, FightGapMeters, Mathf.Clamp(off * 5f, 12f, FightReturnSpeed) * dt);
                    if (off > 1f) break;
                    LungeCooldownTimer -= dt;
                    if (LungeCooldownTimer > 0f) break;
                    _snapsLeft = SnapsPerRound;
                    StartSnap(FirstSnapWarnSeconds, taviX);
                    break;

                case MabelState.Snapping:
                    StepSnap(dt, taviX);
                    break;

                case MabelState.Stalking:
                    // Riders leave her behind; braking lets her near for the Wake, and doing nothing gets eaten.
                    HeadX += (tuning.mabelTrailSpeed + DailySpeedBonus) * (IsGoldenHourWatching ? 0.55f : 1f) * dt;
                    HeadX = Mathf.Max(HeadX, taviX - tuning.mabelMaxLagMeters);
                    if (IsGoldenHourWatching || HoldLunges || HoldVisits)
                    {
                        NextVisitMeters = Mathf.Max(NextVisitMeters, traveled + QuietAfterHoldMeters);
                    }
                    else if (traveled >= NextVisitMeters)
                    {
                        State = MabelState.Hunting;
                        HuntTimer = Mathf.Lerp(tuning.mabelHuntSecondsEarly, tuning.mabelHuntSecondsLate, rampT);
                    }
                    break;

                case MabelState.Hunting:
                    float behind = taviX - HeadX;
                    if (_dropsBack)
                    {
                        HeadX += (taviSpeed - DropBackSpeed) * dt;
                        _dropsBack = behind < HuntGapMeters;
                    }
                    // She slows down as she closes in, instead of stopping dead behind him.
                    else if (behind > HuntGapMeters)
                        HeadX += (taviSpeed + Mathf.Clamp((behind - HuntGapMeters) * 10f, Mathf.Clamp(baseSpeed - taviSpeed, 2f, ClosingSpeed), ClosingSpeed)) * dt;
                    else HeadX = Mathf.Max(HeadX + baseSpeed * dt, taviX - HuntGapMeters);
                    HuntTimer -= dt;
                    if (HuntTimer <= 0f) StartLunge();
                    break;

                case MabelState.Lunging:
                    LungeTimer -= dt;
                    if (LungeTimer > BurrowSeconds)
                    {
                        HeadX += (baseSpeed + tuning.mabelLungeSpeedBonus) * dt;
                        _burrowFrom = HeadX - taviX;
                    }
                    else
                    {
                        // Ends exactly where her body comes out.
                        float burrowTo = (_isEasyArch ? EasyLeapAheadMeters : LeapAheadMeters) - BoilAheadMeters;
                        HeadX = taviX + Mathf.Lerp(Mathf.Max(_burrowFrom, -1.25f * SightMeters), burrowTo, Mathf.SmoothStep(0f, 1f, 1f - LungeTimer / BurrowSeconds));
                    }
                    if (LungeTimer <= 0f)
                    {
                        EnterArching(taviX, terrain);
                    }
                    break;

                case MabelState.Arching:
                    // Her back always drifts slower than Tavi, or nobody could land on it. The scripted first one is slowest.
                    float archDrift = _isEasyArch ? taviSpeed * 0.72f : Mathf.Clamp(baseSpeed, taviSpeed * 0.72f, taviSpeed * 0.8f);
                    if (IsBossLungeCadence)
                    {
                        // Tavi passes over the thorn at the same pace at any speed. Once he hops off her back she stays under him.
                        archDrift = _hopping ? taviVx + (taviX - ThornX) * 4f : taviVx - FightClosingSpeed;
                    }
                    _archSpeed = _hopping ? taviVx : archDrift;
                    ArchStartX += archDrift * dt;
                    if (terrain != null)
                    {
                        ArchBaseY = Mathf.Lerp(ArchBaseY, terrain.GetHeight(ArchStartX + ArchWidth * 0.5f) - 10f, 3f * dt);
                    }
                    HeadX = ArchEndX;
                    ArchTimer -= dt;
                    if (ArchTimer <= 0f)
                    {
                        Leave(taviX, tuning);
                    }
                    break;

                case MabelState.Riding:
                    RideElapsed += dt;
                    // Keep Mabel's moving arch gliding beneath Tavi while riding.
                    float targetCenter = taviX;
                    float currentCenter = ArchStartX + ArchWidth * 0.5f;
                    // Along with him from the first moment, then gently under him.
                    _archSpeed = taviSpeed;
                    ArchStartX += taviSpeed * dt + (targetCenter - currentCenter) * Mathf.Min(1f, 5f * Mathf.Clamp01(RideElapsed * 2f) * dt);
                    if (terrain != null)
                    {
                        ArchBaseY = Mathf.Lerp(ArchBaseY, terrain.GetHeight(taviX) - 6f, 4f * dt);
                    }
                    HeadX = ArchEndX;
                    if (RideElapsed >= RideDuration)
                    {
                        HasDiveTimerExpired = true;
                    }
                    break;

                case MabelState.Diving:
                case MabelState.Recovering:
                    if (!_leaveStarted) StartLeaving(taviX, tuning, tuning.mabelMaxLagMeters);
                    LungeCooldownTimer -= dt;
                    if (_leavesByArch)
                    {
                        Exit = Mathf.Min(1f, Exit + dt / ExitSeconds);
                        ArchStartX += _archSpeed * dt;
                        HeadX = ArchEndX;
                        if (Exit < 1f) break;
                        ReturnToStalking(taviX - _dropTo);
                        if (_summonHeld) StartBurrow(taviX, _summonEasy);
                        _summonHeld = false;
                    }
                    else
                    {
                        HeadX += (taviSpeed - DropBackSpeed) * dt;
                        if (HeadX <= taviX - _dropTo) ReturnToStalking(taviX - _dropTo);
                    }
                    break;
            }

            // Never past Tavi: while he blinks after a hit she cannot bite, only wait at his heels.
            if (IsHeadUp) HeadX = Mathf.Min(HeadX, taviX - BiteReachMeters + 1f);

            if (IsArchRideable) Leap = Mathf.Min(1f, Leap + dt / LeapSeconds);
            bool headUp = taviX - HeadX < SightMeters && IsHeadUp;
            Surface = Mathf.MoveTowards(Surface, headUp ? 1f : 0f, dt / SurfaceSeconds);

            DistanceToTavi = taviX - HeadX;
            WakeZone newZone = IsArchRideable
                ? WakeZone.Teeth
                : IsLeaving ? WakeZone.Safe
                : EvaluateWakeZone(DistanceToTavi, tuning, progMods);

            if (newZone != CurrentWakeZone)
            {
                CurrentWakeZone = newZone;
                OnWakeZoneChanged?.Invoke(newZone);
            }
        }

        private bool IsHeadUp => State == MabelState.Stalking || State == MabelState.Hunting || State == MabelState.Snapping
            || (State == MabelState.Lunging && !IsBurrowing);

        private void StartSnap(float warnSeconds, float taviX)
        {
            State = MabelState.Snapping;
            IsHighSnap = (_snapCount++ & 1) == 1;
            _snapWarn = warnSeconds;
            SnapIn = warnSeconds + SnapOutSeconds;
            _snapFrom = taviX - HeadX;
            _snapSpent = false;
        }

        private void StepSnap(float dt, float taviX)
        {
            SnapIn -= dt;
            float reach = BiteReachMeters - 1f;
            float drawn = FightGapMeters + 6f;
            float gap = SnapIn > SnapOutSeconds ? Mathf.Lerp(_snapFrom, drawn, SnapWindUp)
                : SnapIn > 0f ? Mathf.Lerp(reach, drawn, SnapIn / SnapOutSeconds)
                : Mathf.Lerp(reach, FightGapMeters, SnapPulledBack);
            HeadX = taviX - gap;
            if (SnapIn > -SnapHoldSeconds - SnapBackSeconds) return;
            if (--_snapsLeft > 0) StartSnap(NextSnapWarnSeconds, taviX);
            else StartBurrow(taviX, false);
        }

        public bool IsInSnapLane(float height) => IsHighSnap ? height >= HighBiteBottomMeters : height <= LowBiteTopMeters;

        /// <param name="height">Meters between Tavi and the sand. Only her fight bites have a height to duck or jump.</param>
        public bool CanBiteTavi(float taviX, float height = 0f)
        {
            if (IsBossLungeCadence)
                return IsSnapLanding && !_snapSpent && IsInSnapLane(height);
            return IsHeadUp
                && !_dropsBack && _bitesThisVisit < MaxBitesPerVisit && HeadX >= taviX - BiteReachMeters;
        }

        public void NotifyBiteCompleted(float taviX, GameTuningConfig tuning)
        {
            if (IsBossLungeCadence)
            {
                _snapSpent = true; // The round goes on: a bite never costs the chance at the thorn.
                return;
            }
            if (State != MabelState.Hunting && State != MabelState.Lunging)
            {
                Leave(taviX, tuning);
                return;
            }
            // A bite costs a canteen, never the ride: the visit goes on to its leap, at once when she has had enough.
            if (++_bitesThisVisit >= MaxBitesPerVisit || State == MabelState.Lunging) StartBurrow(taviX, false);
            else _dropsBack = true;
        }

        private void StartLunge()
        {
            State = MabelState.Lunging;
            LungeTimer = RearUpSeconds + BurrowSeconds;
            _isEasyArch = _dropsBack = false;
        }

        private void StartBurrow(float taviX, bool easy)
        {
            _isEasyArch = easy;
            State = MabelState.Lunging;
            LungeTimer = BurrowSeconds;
            _burrowFrom = HeadX - taviX;
            _dropsBack = false;
        }

        /// <summary>The visit is over: down into the sand, out of sight, and quiet road until the next one.</summary>
        private void Leave(float taviX, GameTuningConfig tuning, float dropTo = 0f)
        {
            bool byArch = IsArchRideable;
            if (!IsLeaving) State = MabelState.Recovering;
            _leavesByArch = byArch;
            StartLeaving(taviX, tuning, dropTo > 0f ? dropTo : tuning != null ? tuning.mabelMaxLagMeters : 200f);
            // Nobody can see her back there, so there is nothing to act out.
            if (!byArch && HeadX <= taviX - _dropTo) ReturnToStalking(taviX - _dropTo);
        }

        private void StartLeaving(float taviX, GameTuningConfig tuning, float dropTo)
        {
            _leaveStarted = true;
            _dropTo = dropTo;
            _dropsBack = false;
            _bitesThisVisit = 0;
            Exit = 0f;
            HasDiveTimerExpired = false;
            RideElapsed = 0f;
            LungeCooldownTimer = IsBossLungeCadence ? FightPauseSeconds : BossLungeSeconds;
            IsThornUp = _hopping = false;
            float traveled = WorldScale.ToTraveled(taviX);
            NextVisitMeters = traveled + VisitGap(traveled, tuning);
        }

        private float VisitGap(float traveled, GameTuningConfig tuning)
        {
            if (tuning == null) return 1000f;
            float t = Mathf.Clamp01((traveled - RampStartMeters) / EncounterPlanner.FullDifficultyMeters);
            return Mathf.Lerp(tuning.mabelVisitGapEarly, tuning.mabelVisitGapLate, t);
        }

        public bool TrySampleArch(float worldX, out float archY, out float archSlope)
        {
            if (!IsArchRideable || worldX < ArchStartX || worldX > ArchEndX)
            {
                archY = 0f;
                archSlope = 0f;
                return false;
            }

            float u = Mathf.Clamp01((worldX - ArchStartX) / Mathf.Max(1f, ArchWidth));
            archY = ArchBaseY + ArchPeakHeight * Mathf.Sin(Mathf.PI * u);
            archSlope = (ArchPeakHeight * Mathf.PI / Mathf.Max(1f, ArchWidth)) * Mathf.Cos(Mathf.PI * u);
            return true;
        }

        public void NotifyTaviLandedOnArch()
        {
            if (State == MabelState.Arching)
            {
                State = MabelState.Riding;
                if (!_hopping) RideElapsed = 0f; // Hopping for the thorn is all one ride.
                _hopping = false;
                HasDiveTimerExpired = false;
            }
        }

        public void NotifyTaviExitedSafely()
        {
            if (IsThornUp && _hops++ < HopsPerLeap)
            {
                // Jumping off is how you get to dive on the thorn, so her back waits for him.
                State = MabelState.Arching;
                ArchTimer = HopSeconds;
                _hopping = true;
                return;
            }
            IsThornUp = false;
            State = MabelState.Recovering;
            _leavesByArch = true;
            HasDiveTimerExpired = false;
        }

        public void NotifyTaviFailedDive()
        {
            IsThornUp = false;
            State = MabelState.Diving;
            _leavesByArch = true;
            HasDiveTimerExpired = false;
        }

        private void EnterArching(float taviX, DuneHeightfield terrain)
        {
            State = MabelState.Arching;
            ArchStartX = taviX + (_isEasyArch ? EasyLeapAheadMeters : LeapAheadMeters);
            ArchWidth = _isEasyArch ? 210f : DefaultArchWidth;
            ArchPeakHeight = _isEasyArch ? 52f : DefaultArchPeakHeight;
            ArchBaseY = terrain != null ? terrain.GetHeight(ArchStartX + ArchWidth * 0.5f) - 10f : -10f;
            ArchTimer = _isEasyArch ? 5.6f : ArchWindowSeconds;
            _hopping = false;
            _hops = 0;
            IsThornUp = IsBossLungeCadence;
            if (IsThornUp)
            {
                ArchPeakHeight = FightArchPeakHeight;
                ArchTimer = FightArchSeconds;
            }
            Leap = Exit = 0f;
            _leaveStarted = _dropsBack = false;
            RideElapsed = 0f;
            HasDiveTimerExpired = false;
            HeadX = ArchEndX;
        }

        private void ReturnToStalking(float headX)
        {
            State = MabelState.Stalking;
            HeadX = headX;
            Leap = Exit = 0f;
            _leaveStarted = _leavesByArch = false;
        }

        private static WakeZone EvaluateWakeZone(float distance, GameTuningConfig tuning, RunProgressionModifiers progMods)
        {
            float rumble = tuning != null ? tuning.wakeRumbleDistance : 130f;
            float teeth = progMods.TeethDistanceMeters > 0f
                ? progMods.TeethDistanceMeters
                : (tuning != null ? tuning.wakeTeethDistance : 70f);

            if (distance < teeth) return WakeZone.Teeth;
            if (distance <= rumble) return WakeZone.Rumble;
            return WakeZone.Safe;
        }
    }
}
