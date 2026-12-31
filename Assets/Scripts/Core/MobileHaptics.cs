using System.Runtime.InteropServices;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Decoupled cross-platform mobile haptics matching GDD p. 13 durations and intensities.
    /// Uses Android VibrationEffect API (SDK >= 26) and native iOS UIImpactFeedbackGenerator.
    /// Respects Enabled toggle and records last triggered duration for deterministic testing.
    /// </summary>
    public static class MobileHaptics
    {
        public static bool Enabled { get; set; } = true;
        public static long LastTriggeredMs { get; private set; }
        public static int LastIosStyle { get; private set; }
        public static int TriggerCount { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool _androidInitAttempted;
        private static AndroidJavaObject _vibrator;
        private static AndroidJavaClass _vibrationEffectClass;
        private static int _sdkInt;
#endif

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void _WormWakeImpactHaptic(int style);
#endif

        public static void ResetMetricsForTest()
        {
            LastTriggeredMs = 0;
            LastIosStyle = -1;
            TriggerCount = 0;
        }

        // GDD p. 13 table
        public static void CleanLanding() => Trigger(12, 65, 0);
        public static void RelicSaved() => Trigger(14, 75, 0);
        /// <summary>Barely there for a soft touch-down, still weaker than a clean landing for a hard one.</summary>
        public static void Landing(float impact01) => Trigger(8, (int)Mathf.Lerp(20f, 55f, impact01), 0);
        public static void FacePlant() => Trigger(20, 135, 1);
        public static void Slam() => Trigger(26, 155, 1);
        public static void WormRide() => Trigger(26, 155, 1);
        public static void Bite() => Trigger(48, 230, 2);
        public static void TeethPulse() => Trigger(10, 45, 0);

        // Tactile UI cues
        public static void UiTap() => Trigger(10, 55, 0);
        public static void UiDenied() => Trigger(18, 120, 1);

        private static void Trigger(long milliseconds, int amplitude, int iosStyle)
        {
            if (!Enabled) return;

            LastTriggeredMs = milliseconds;
            LastIosStyle = iosStyle;
            TriggerCount++;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!_androidInitAttempted)
                {
                    _androidInitAttempted = true;
                    using var versionClass = new AndroidJavaClass("android.os.Build$VERSION");
                    _sdkInt = versionClass.GetStatic<int>("SDK_INT");
                    using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    if (activity != null)
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    if (_sdkInt >= 26)
                        _vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }

                if (_vibrator == null) return;
                if (_sdkInt >= 26 && _vibrationEffectClass != null)
                {
                    using var effect = _vibrationEffectClass.CallStatic<AndroidJavaObject>(
                        "createOneShot", milliseconds, Mathf.Clamp(amplitude, 1, 255));
                    _vibrator.Call("vibrate", effect);
                }
                else
                {
                    _vibrator.Call("vibrate", milliseconds);
                }
            }
            catch
            {
                // Silently ignore missing VIBRATE permission or unsupported hardware.
            }
#elif UNITY_IOS && !UNITY_EDITOR
            try
            {
                _WormWakeImpactHaptic(iosStyle);
            }
            catch
            {
                if (milliseconds >= 36) Handheld.Vibrate();
            }
#endif
        }
    }
}
