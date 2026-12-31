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
        Recovering
    }

    /// <summary>
    /// Pure C# simulation of Mabel's chase pacing, proximity Wake zone, periodic lunges,
    /// and moving rideable arch spline.
    /// </summary>
    public class MabelSimulation : IMabelArchSurface
    {
        private const float DefaultArchWidth = 170f;
        private const float DefaultArchPeakHeight = 58f;
        private const float LungeWindupSeconds = 0.85f;
        private const float ArchWindowSeconds = 4f;

        public MabelState State { get; private set; } = MabelState.Stalking;
        public float HeadX { get; private set; }
        public float DistanceToTavi { get; private set; }
        public WakeZone CurrentWakeZone { get; private set; } = WakeZone.Safe;
        public float LungeCooldownTimer { get; private set; }
        public float LungeTimer { get; private set; }
        public float ArchTimer { get; private set; }

        public float ArchStartX { get; private set; }
        public float ArchWidth { get; private set; } = DefaultArchWidth;
        public float ArchEndX => ArchStartX + ArchWidth;
        public float ArchBaseY { get; private set; }
        public float ArchPeakHeight { get; private set; } = DefaultArchPeakHeight;
        public float ArchPeakY => ArchBaseY + ArchPeakHeight;

        public float RideElapsed { get; private set; }
        public float RideDuration { get; private set; } = 6f;
        public float RideTimeRemaining => Mathf.Max(0f, RideDuration - RideElapsed);
        public bool HasDiveTimerExpired { get; private set; }
        public bool IsArchRideable => State == MabelState.Arching || State == MabelState.Riding;
        public bool IsGoldenHourWatching { get; set; }
        public bool IsDormantForOnboarding { get; set; }
        public float DailySpeedBonus { get; set; }
        /// <summary>Her speed ramp counts from here, so a run that begins after the tutorial begins gently.</summary>
        public float RampStartMeters { get; set; }
        public bool IsBossLungeCadence { get; private set; }
        /// <summary>Set before the first Worm Ride, so her own lunges never beat the scripted easy one.</summary>
        public bool HoldLunges { get; set; }
        private bool _isEasyArch;
        public bool ScoopsUpTavi => _isEasyArch && IsArchRideable;

        public void SetBossLungeCadence(bool active)
        {
            IsBossLungeCadence = active;
            if (active)
            {
                LungeCooldownTimer = Mathf.Min(LungeCooldownTimer, 3.5f);
            }
        }

        public event Action<WakeZone> OnWakeZoneChanged;

        public void Reset(float taviStartX, GameTuningConfig tuning, RunProgressionModifiers progMods, RunKiteModifiers kiteMods)
        {
            State = MabelState.Stalking;
            HeadX = taviStartX - 145f;
            DistanceToTavi = taviStartX - HeadX;
            IsGoldenHourWatching = false;
            IsDormantForOnboarding = false;
            DailySpeedBonus = 0f;
            RampStartMeters = 0f;
            IsBossLungeCadence = false;
            CurrentWakeZone = EvaluateWakeZone(DistanceToTavi, tuning, progMods);

            float lungeInterval = tuning != null ? tuning.mabelLungeInterval : 18f;
            LungeCooldownTimer = lungeInterval * kiteMods.LungeIntervalMultiplier;
            LungeTimer = 0f;
            ArchTimer = 0f;
            RideElapsed = 0f;
            RideDuration = (tuning != null ? tuning.wormRideDuration : 6f)
                + progMods.WormRideExtraSeconds
                + kiteMods.WormRideExtraSeconds;
            HasDiveTimerExpired = false;
        }

        public void ForceTriggerLunge(float taviX, DuneHeightfield terrain, GameTuningConfig tuning, RunProgressionModifiers progMods, RunKiteModifiers kiteMods)
        {
            RideDuration = (tuning != null ? tuning.wormRideDuration : 6f)
                + progMods.WormRideExtraSeconds
                + kiteMods.WormRideExtraSeconds;
            HasDiveTimerExpired = false;
            RideElapsed = 0f;
            EnterArching(taviX, terrain);
        }

        public void ForceEasyOnboardingLunge(float taviX, DuneHeightfield terrain, GameTuningConfig tuning, RunProgressionModifiers progMods, RunKiteModifiers kiteMods)
        {
            IsDormantForOnboarding = false;
            RideDuration = (tuning != null ? tuning.wormRideDuration : 6f)
                + progMods.WormRideExtraSeconds
                + kiteMods.WormRideExtraSeconds;
            HasDiveTimerExpired = false;
            RideElapsed = 0f;
            State = MabelState.Arching;
            ArchStartX = taviX + 12f;
            ArchWidth = 210f;
            ArchPeakHeight = 52f;
            ArchBaseY = terrain != null ? terrain.GetHeight(ArchStartX + ArchWidth * 0.5f) - 10f : -10f;
            ArchTimer = 5.6f;
            _isEasyArch = true;
            HeadX = ArchEndX;
        }

        public void ApplyDailyHeadOffset(float closerMeters)
        {
            HeadX += closerMeters;
        }

        public void NotifyFreeSneezeCompleted(float taviX, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            ReturnToStalking(taviX - 135f, tuning, kiteMods);
        }

        public void Step(
            float dt,
            float taviX,
            float taviSpeed,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            if (tuning == null) return;

            if (IsDormantForOnboarding)
            {
                State = MabelState.Stalking;
                HeadX = taviX - 280f;
                DistanceToTavi = taviX - HeadX;
                CurrentWakeZone = WakeZone.Safe;
                return;
            }

            float rampT = Mathf.Clamp01(Mathf.Max(0f, taviX - RampStartMeters) / Mathf.Max(1f, tuning.mabelSpeedRampDistance));
            float baseSpeed = Mathf.Lerp(tuning.mabelStartSpeed, tuning.mabelMaxSpeed, rampT) + DailySpeedBonus;
            RideDuration = tuning.wormRideDuration + progMods.WormRideExtraSeconds + kiteMods.WormRideExtraSeconds;

            switch (State)
            {
                case MabelState.Stalking:
                    float stalkSpeed = IsGoldenHourWatching ? baseSpeed * 0.55f : baseSpeed;
                    HeadX += stalkSpeed * dt;
                    HeadX = Mathf.Max(HeadX, taviX - tuning.mabelMaxLagMeters);
                    if (!IsGoldenHourWatching && !HoldLunges)
                    {
                        LungeCooldownTimer -= dt;
                        if (LungeCooldownTimer <= 0f)
                        {
                            State = MabelState.Lunging;
                            LungeTimer = LungeWindupSeconds;
                        }
                    }
                    break;

                case MabelState.Lunging:
                    HeadX += (baseSpeed + tuning.mabelLungeSpeedBonus) * dt;
                    LungeTimer -= dt;
                    if (LungeTimer <= 0f)
                    {
                        EnterArching(taviX, terrain);
                    }
                    break;

                case MabelState.Arching:
                    // Her back always drifts slower than Tavi, or nobody could land on it. The scripted first one is slowest.
                    float archDrift = _isEasyArch ? taviSpeed * 0.72f : Mathf.Clamp(baseSpeed, taviSpeed * 0.72f, taviSpeed * 0.8f);
                    ArchStartX += archDrift * dt;
                    if (terrain != null)
                    {
                        ArchBaseY = Mathf.Lerp(ArchBaseY, terrain.GetHeight(ArchStartX + ArchWidth * 0.5f) - 10f, 3f * dt);
                    }
                    HeadX = ArchEndX;
                    ArchTimer -= dt;
                    if (ArchTimer <= 0f)
                    {
                        ReturnToStalking(taviX - 110f, tuning, kiteMods);
                    }
                    break;

                case MabelState.Riding:
                    RideElapsed += dt;
                    // Keep Mabel's moving arch gliding beneath Tavi while riding.
                    float targetCenter = taviX;
                    float currentCenter = ArchStartX + ArchWidth * 0.5f;
                    ArchStartX += (targetCenter - currentCenter) * Mathf.Min(1f, 5f * dt);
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
                    ReturnToStalking(taviX - 125f, tuning, kiteMods);
                    break;
            }

            DistanceToTavi = taviX - HeadX;
            WakeZone newZone = IsArchRideable
                ? WakeZone.Teeth
                : EvaluateWakeZone(DistanceToTavi, tuning, progMods);

            if (newZone != CurrentWakeZone)
            {
                CurrentWakeZone = newZone;
                OnWakeZoneChanged?.Invoke(newZone);
            }
        }

        public bool CanBiteTavi(float taviX)
        {
            return (State == MabelState.Stalking || State == MabelState.Lunging) && HeadX >= taviX - 12f;
        }

        public void NotifyBiteCompleted(float taviX, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            ReturnToStalking(taviX - 125f, tuning, kiteMods);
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
                RideElapsed = 0f;
                HasDiveTimerExpired = false;
            }
        }

        public void NotifyTaviExitedSafely()
        {
            State = MabelState.Recovering;
            HasDiveTimerExpired = false;
        }

        public void NotifyTaviFailedDive()
        {
            State = MabelState.Diving;
            HasDiveTimerExpired = false;
        }

        private void EnterArching(float taviX, DuneHeightfield terrain)
        {
            State = MabelState.Arching;
            ArchStartX = taviX + 24f;
            ArchWidth = DefaultArchWidth;
            ArchPeakHeight = DefaultArchPeakHeight;
            ArchBaseY = terrain != null ? terrain.GetHeight(ArchStartX + ArchWidth * 0.5f) - 10f : -10f;
            ArchTimer = ArchWindowSeconds;
            _isEasyArch = false;
            RideElapsed = 0f;
            HasDiveTimerExpired = false;
            HeadX = ArchEndX;
        }

        private void ReturnToStalking(float resetHeadX, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            State = MabelState.Stalking;
            HeadX = resetHeadX;
            HasDiveTimerExpired = false;
            RideElapsed = 0f;
            float interval = tuning != null ? tuning.mabelLungeInterval : 18f;
            if (IsBossLungeCadence) interval = Mathf.Min(interval, 6f);
            LungeCooldownTimer = interval * kiteMods.LungeIntervalMultiplier;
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
