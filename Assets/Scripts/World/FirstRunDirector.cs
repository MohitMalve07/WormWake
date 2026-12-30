using System;

namespace WormWake
{
    public enum OnboardingBeatKind
    {
        Prompt,
        SpawnSingleScuttle,
        SpawnDoubleScuttleWithDew,
        WakeMabel,
        TriggerOasis,
        TriggerEasyWormRide,
        SpawnFirstPrickler,
        CompleteTutorial
    }

    /// <summary>
    /// Deterministic 0-60s First-Run onboarding schedule (GDD pp. 10-11).
    /// Protects new players from ending a run before completing their first Worm Ride.
    /// </summary>
    public class FirstRunDirector
    {
        private readonly struct OnboardingBeat
        {
            public readonly float TimeSeconds;
            public readonly OnboardingBeatKind Kind;
            public readonly string Message;

            public OnboardingBeat(float timeSeconds, OnboardingBeatKind kind, string message)
            {
                TimeSeconds = timeSeconds;
                Kind = kind;
                Message = message;
            }
        }

        private static readonly OnboardingBeat[] Schedule =
        {
            new OnboardingBeat(0.0f,  OnboardingBeatKind.Prompt,                   "HOLD!"),
            new OnboardingBeat(3.0f,  OnboardingBeatKind.Prompt,                   "LET GO!"),
            new OnboardingBeat(6.0f,  OnboardingBeatKind.Prompt,                   "HOLD ON DOWNHILL!"),
            new OnboardingBeat(10.0f, OnboardingBeatKind.SpawnSingleScuttle,       "DIVE TO SLAM!"),
            new OnboardingBeat(15.0f, OnboardingBeatKind.SpawnDoubleScuttleWithDew,"SLIDE TO STEER DIVE!"),
            new OnboardingBeat(22.0f, OnboardingBeatKind.WakeMabel,                "MABEL IS COMING!"),
            new OnboardingBeat(28.0f, OnboardingBeatKind.TriggerOasis,             "OASIS AHEAD!"),
            new OnboardingBeat(36.0f, OnboardingBeatKind.Prompt,                   "STAY CLOSE FOR DEW!"),
            new OnboardingBeat(45.0f, OnboardingBeatKind.TriggerEasyWormRide,      "LAND ON MABEL'S BACK!"),
            new OnboardingBeat(58.0f, OnboardingBeatKind.SpawnFirstPrickler,       "DODGE MAGENTA SPIKES!"),
            new OnboardingBeat(62.0f, OnboardingBeatKind.CompleteTutorial,         string.Empty)
        };

        /// <summary>A missed easy lunge comes back this often until the first ride happens.</summary>
        private const float EasyLungeRetrySeconds = 8f;

        private int _nextBeatIndex;
        private float _easyLungeRetryTimer;

        public bool IsActive { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public bool HasCompletedFirstWormRide { get; private set; }
        public bool IsFirstRunProtected => IsActive && !HasCompletedFirstWormRide;

        public event Action<OnboardingBeatKind, string> OnBeatTriggered;

        public void Reset(bool enableOnboarding)
        {
            IsActive = enableOnboarding;
            ElapsedSeconds = 0f;
            HasCompletedFirstWormRide = false;
            _nextBeatIndex = 0;
            _easyLungeRetryTimer = 0f;

            if (IsActive)
            {
                Step(0f);
            }
        }

        public void NotifyFirstWormRideCompleted()
        {
            HasCompletedFirstWormRide = true;
        }

        public void Step(float dt)
        {
            if (!IsActive) return;

            ElapsedSeconds += dt;
            while (_nextBeatIndex < Schedule.Length && ElapsedSeconds >= Schedule[_nextBeatIndex].TimeSeconds)
            {
                var beat = Schedule[_nextBeatIndex];
                // The first Prickler, and the end of protection, wait for the first Worm Ride.
                if (beat.Kind == OnboardingBeatKind.SpawnFirstPrickler && !HasCompletedFirstWormRide)
                {
                    ElapsedSeconds = beat.TimeSeconds;
                    break;
                }

                _nextBeatIndex++;
                if (beat.Kind == OnboardingBeatKind.TriggerEasyWormRide) _easyLungeRetryTimer = EasyLungeRetrySeconds;
                OnBeatTriggered?.Invoke(beat.Kind, beat.Message);
                if (beat.Kind == OnboardingBeatKind.CompleteTutorial)
                {
                    IsActive = false;
                    break;
                }
            }

            if (_easyLungeRetryTimer > 0f && !HasCompletedFirstWormRide)
            {
                _easyLungeRetryTimer -= dt;
                if (_easyLungeRetryTimer <= 0f)
                {
                    _easyLungeRetryTimer = EasyLungeRetrySeconds;
                    OnBeatTriggered?.Invoke(OnboardingBeatKind.TriggerEasyWormRide, "LAND ON MABEL'S BACK!");
                }
            }
        }
    }
}
