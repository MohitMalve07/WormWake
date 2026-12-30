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

    /// <summary>What the player must do before the tutorial moves on.</summary>
    public enum OnboardingTask { None, SwipeUp, Dive, CleanLanding }

    /// <summary>
    /// First-Run onboarding (GDD pp. 10-11): about 60 s, but the three basic moves wait for the player to do them.
    /// Protects new players from ending a run before completing their first Worm Ride.
    /// </summary>
    public class FirstRunDirector
    {
        private readonly struct OnboardingBeat
        {
            public readonly float TimeSeconds;
            public readonly OnboardingBeatKind Kind;
            public readonly string Message;
            public readonly GestureHint Hint;
            public readonly OnboardingTask Task;

            public OnboardingBeat(float timeSeconds, OnboardingBeatKind kind, string message,
                GestureHint hint = GestureHint.None, OnboardingTask task = OnboardingTask.None)
            {
                TimeSeconds = timeSeconds;
                Kind = kind;
                Message = message;
                Hint = hint;
                Task = task;
            }
        }

        private static readonly OnboardingBeat[] Schedule =
        {
            new OnboardingBeat(0.0f,  OnboardingBeatKind.Prompt,                   "SWIPE UP TO JUMP!", GestureHint.SwipeUp, OnboardingTask.SwipeUp),
            new OnboardingBeat(3.0f,  OnboardingBeatKind.Prompt,                   "NOW TAP IN THE AIR TO DIVE!", GestureHint.Tap, OnboardingTask.Dive),
            new OnboardingBeat(6.0f,  OnboardingBeatKind.Prompt,                   "DIVE AT THE CYAN ARROW!", GestureHint.Tap, OnboardingTask.CleanLanding),
            new OnboardingBeat(10.0f, OnboardingBeatKind.SpawnSingleScuttle,       "DIVE TO SLAM!"),
            new OnboardingBeat(15.0f, OnboardingBeatKind.SpawnDoubleScuttleWithDew,"DRAG TO STEER A DIVE!", GestureHint.DragSideways),
            new OnboardingBeat(22.0f, OnboardingBeatKind.WakeMabel,                "MABEL IS COMING!"),
            new OnboardingBeat(28.0f, OnboardingBeatKind.TriggerOasis,             "OASIS AHEAD!"),
            new OnboardingBeat(36.0f, OnboardingBeatKind.Prompt,                   "STAY CLOSE FOR DEW!"),
            new OnboardingBeat(40.0f, OnboardingBeatKind.Prompt,                   "DRAG BACK TO BRAKE!", GestureHint.DragBack),
            new OnboardingBeat(45.0f, OnboardingBeatKind.TriggerEasyWormRide,      "LAND ON MABEL'S BACK!"),
            new OnboardingBeat(58.0f, OnboardingBeatKind.SpawnFirstPrickler,       "DODGE MAGENTA SPIKES!"),
            new OnboardingBeat(62.0f, OnboardingBeatKind.CompleteTutorial,         string.Empty)
        };

        /// <summary>A missed easy lunge comes back this often until the first ride happens.</summary>
        private const float EasyLungeRetrySeconds = 8f;

        /// <summary>Stop waiting after this long, so nobody can get stuck on a lesson.</summary>
        private const float TaskPatienceSeconds = 8f;

        private float _taskWait;
        private int _nextBeatIndex;
        private float _easyLungeRetryTimer;

        public bool IsActive { get; private set; }
        public OnboardingTask CurrentTask { get; private set; }
        /// <summary>The move the current sign asks for, so the HUD can act it out.</summary>
        public GestureHint CurrentHint { get; private set; }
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
            _taskWait = 0f;
            CurrentTask = OnboardingTask.None;
            CurrentHint = GestureHint.None;

            if (IsActive)
            {
                Step(0f);
            }
        }

        public void NotifyFirstWormRideCompleted()
        {
            HasCompletedFirstWormRide = true;
        }

        /// <summary>Returns true when this was the move being taught.</summary>
        public bool NotifyDid(OnboardingTask task)
        {
            if (!IsActive || task != CurrentTask || task == OnboardingTask.None) return false;
            CurrentTask = OnboardingTask.None;
            return true;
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

                // Hold the clock until the move being taught is done, or the player clearly will not do it.
                if (CurrentTask != OnboardingTask.None && _taskWait < TaskPatienceSeconds)
                {
                    _taskWait += dt;
                    ElapsedSeconds = beat.TimeSeconds;
                    break;
                }

                _taskWait = 0f;
                CurrentTask = beat.Task;
                CurrentHint = beat.Hint;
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
                    CurrentHint = GestureHint.None;
                    OnBeatTriggered?.Invoke(OnboardingBeatKind.TriggerEasyWormRide, "LAND ON MABEL'S BACK!");
                }
            }
        }
    }
}
