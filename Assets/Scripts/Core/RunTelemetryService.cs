using System;
using System.IO;
using UnityEngine;

namespace WormWake
{
    [Serializable]
    public struct RunTelemetryRecord
    {
        public int distanceMeters;
        public float runDurationSeconds;
        public int runDew;
        public string regionReached;
        public bool isDailyRoute;
        public string deathCause;

        // Metric 1: Landing outcome distribution
        public int cleanLandings;
        public int plainLandings;
        public int facePlants;
        public float cleanLandingsPerMinute;
        public bool lowCleanRateFlag;

        // Metric 2: Wake zone dwell times
        public float secondsInSafe;
        public float secondsInRumble;
        public float secondsInTeeth;

        // Metric 3: Worm Ride conversion funnel
        public int mabelLungesTriggered;
        public int wormRidesStarted;
        public int wormRidesExitedSafely;
        public int wormRidesFailedDive;
        public float lungeConversionRate;
    }

    /// <summary>
    /// Opt-in, privacy-compliant local telemetry recorder capturing the 4 GDD p. 14 first-test metrics.
    /// Zero network calls, zero PII, disabled by default (save.telemetryEnabled == false).
    /// </summary>
    public static class RunTelemetryService
    {
        public const float LowCleanPerMinuteThreshold = 5.0f;

        public static RunTelemetryRecord BuildRecord(
            int distanceMeters,
            float runDurationSeconds,
            int runDew,
            RegionId regionReached,
            bool isDailyRoute,
            string deathCause,
            int cleanLandings,
            int plainLandings,
            int facePlants,
            float secondsInSafe,
            float secondsInRumble,
            float secondsInTeeth,
            int mabelLungesTriggered,
            int wormRidesStarted,
            int wormRidesExitedSafely,
            int wormRidesFailedDive)
        {
            float minutes = runDurationSeconds > 0.01f ? runDurationSeconds / 60f : 0f;
            float cleanPerMin = minutes > 0f ? cleanLandings / minutes : 0f;
            bool lowClean = runDurationSeconds >= 20f && cleanPerMin < LowCleanPerMinuteThreshold;
            float conv = mabelLungesTriggered > 0 ? wormRidesStarted / (float)mabelLungesTriggered : 0f;

            return new RunTelemetryRecord
            {
                distanceMeters = Mathf.Max(0, distanceMeters),
                runDurationSeconds = Mathf.Max(0f, runDurationSeconds),
                runDew = Mathf.Max(0, runDew),
                regionReached = regionReached.ToString(),
                isDailyRoute = isDailyRoute,
                deathCause = string.IsNullOrEmpty(deathCause) ? "UNKNOWN" : deathCause,
                cleanLandings = Mathf.Max(0, cleanLandings),
                plainLandings = Mathf.Max(0, plainLandings),
                facePlants = Mathf.Max(0, facePlants),
                cleanLandingsPerMinute = cleanPerMin,
                lowCleanRateFlag = lowClean,
                secondsInSafe = Mathf.Max(0f, secondsInSafe),
                secondsInRumble = Mathf.Max(0f, secondsInRumble),
                secondsInTeeth = Mathf.Max(0f, secondsInTeeth),
                mabelLungesTriggered = Mathf.Max(0, mabelLungesTriggered),
                wormRidesStarted = Mathf.Max(0, wormRidesStarted),
                wormRidesExitedSafely = Mathf.Max(0, wormRidesExitedSafely),
                wormRidesFailedDive = Mathf.Max(0, wormRidesFailedDive),
                lungeConversionRate = Mathf.Clamp01(conv)
            };
        }

        public static bool TryWriteLocalLog(in RunTelemetryRecord record, bool telemetryEnabled, string customPath = null)
        {
            if (!telemetryEnabled) return false;
            try
            {
                string path = string.IsNullOrEmpty(customPath)
                    ? Path.Combine(Application.persistentDataPath, "wormwake_telemetry.jsonl")
                    : customPath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string line = JsonUtility.ToJson(record) + "\n";
                File.AppendAllText(path, line);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
