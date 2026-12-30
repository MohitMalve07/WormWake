using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace WormWake.Tests
{
    public class WormWakePhase10EditModeTests
    {
        private static void LoadTuningAndChunks(out GameTuningConfig tuning, out DuneChunkConfig[] chunks)
        {
            tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            Assert.IsNotNull(tuning);
            string[] guids = AssetDatabase.FindAssets("t:DuneChunkConfig", new[] { "Assets/Data/Chunks" });
            chunks = new DuneChunkConfig[guids.Length];
            for (int i = 0; i < guids.Length; i++)
            {
                chunks[i] = AssetDatabase.LoadAssetAtPath<DuneChunkConfig>(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
            Assert.GreaterOrEqual(chunks.Length, 8);
        }

        [Test]
        public void AntiSpamBots_ZeroPercentReachTollCrab()
        {
            LoadTuningAndChunks(out var tuning, out var chunks);

            var noInput = BalanceBotSimulator.SimulateBatch(BotPolicy.NoInput, 10, 1000, tuning, chunks);
            var alwaysHold = BalanceBotSimulator.SimulateBatch(BotPolicy.AlwaysHold, 10, 2000, tuning, chunks);
            var fixedRhythm = BalanceBotSimulator.SimulateBatch(BotPolicy.FixedRhythm, 10, 3000, tuning, chunks);

            Debug.Log(
                $"[Phase10Bots] NoInput={noInput.AvgDistanceMeters:F0}m (TC {noInput.TollCrabRate:P0}), " +
                $"AlwaysHold={alwaysHold.AvgDistanceMeters:F0}m (TC {alwaysHold.TollCrabRate:P0}), " +
                $"FixedRhythm={fixedRhythm.AvgDistanceMeters:F0}m (TC {fixedRhythm.TollCrabRate:P0})");

            Assert.AreEqual(0f, noInput.TollCrabRate, "NoInput bot must never reach Toll Crab.");
            Assert.AreEqual(0f, alwaysHold.TollCrabRate, "AlwaysHold bot must never reach Toll Crab.");
            Assert.AreEqual(0f, fixedRhythm.TollCrabRate, "FixedRhythm bot must never reach Toll Crab.");
            foreach (var mash in new[] { BotPolicy.TapMash, BotPolicy.SwipeMash, BotPolicy.MixedMash })
                Assert.AreEqual(0f, BalanceBotSimulator.SimulateBatch(mash, 40, 4000, tuning, chunks).TollCrabRate, $"{mash} must never reach Toll Crab.");
        }

        [Test]
        public void SkilledLookAheadBot_OutperformsSpamBotsAndEarnsHealthyCleanRate()
        {
            LoadTuningAndChunks(out var tuning, out var chunks);

            var noInput = BalanceBotSimulator.SimulateBatch(BotPolicy.NoInput, 10, 1000, tuning, chunks);
            var alwaysHold = BalanceBotSimulator.SimulateBatch(BotPolicy.AlwaysHold, 10, 2000, tuning, chunks);
            var skilled = BalanceBotSimulator.SimulateBatch(BotPolicy.LookAheadSkilled, 10, 4000, tuning, chunks);

            Debug.Log(
                $"[Phase10Bots] Skilled={skilled.AvgDistanceMeters:F0}m (max {skilled.MaxDistanceMeters}m, " +
                $"TC {skilled.TollCrabRate:P0}, dew {skilled.AvgDew:F0}, clean/min {skilled.AvgCleanPerMinute:F1}, " +
                $"rideSafe {skilled.WormRideSafeRate:P0})");

            Assert.Greater(skilled.AvgDistanceMeters, noInput.AvgDistanceMeters);
            Assert.Greater(skilled.AvgDistanceMeters, alwaysHold.AvgDistanceMeters);
            Assert.GreaterOrEqual(skilled.AvgCleanPerMinute, 5f, "Skilled bot should land >= 5 Clean landings/min.");
        }

        [Test]
        public void TeethRiding_EarnsMoreDewPerMinuteThanSafeRiding()
        {
            LoadTuningAndChunks(out var tuning, out _);
            BalanceBotSimulator.CompareTeethVsSafeDewPerMinute(tuning, out float safeDew, out float teethDew);
            Debug.Log($"[Phase10Economy] Safe={safeDew:F0} dew/min vs Teeth={teethDew:F0} dew/min");
            Assert.Greater(teethDew, safeDew * 1.5f, "Teeth riding must earn substantially more Dew/min than Safe.");
        }

        [Test]
        public void RunTelemetryRecord_ComputesAllFourGddMetricsAndFlagsLowCleanRate()
        {
            var low = RunTelemetryService.BuildRecord(
                800, 60f, 40, RegionId.GoldsandSea, false, "BITE",
                cleanLandings: 3, plainLandings: 8, facePlants: 2,
                secondsInSafe: 30f, secondsInRumble: 20f, secondsInTeeth: 10f,
                mabelLungesTriggered: 4, wormRidesStarted: 1, wormRidesExitedSafely: 1, wormRidesFailedDive: 0);

            Assert.AreEqual(3f, low.cleanLandingsPerMinute, 0.001f);
            Assert.IsTrue(low.lowCleanRateFlag);
            Assert.AreEqual(0.25f, low.lungeConversionRate, 0.001f);

            var healthy = RunTelemetryService.BuildRecord(
                1800, 60f, 110, RegionId.GoldsandSea, false, "PRICKLER",
                cleanLandings: 8, plainLandings: 4, facePlants: 0,
                secondsInSafe: 10f, secondsInRumble: 20f, secondsInTeeth: 30f,
                mabelLungesTriggered: 2, wormRidesStarted: 2, wormRidesExitedSafely: 2, wormRidesFailedDive: 0);

            Assert.IsFalse(healthy.lowCleanRateFlag);
            Assert.AreEqual(1f, healthy.lungeConversionRate, 0.001f);

            string tempPath = Path.Combine(Application.temporaryCachePath, "wormwake_p10_telemetry.jsonl");
            if (File.Exists(tempPath)) File.Delete(tempPath);

            Assert.IsFalse(RunTelemetryService.TryWriteLocalLog(in healthy, telemetryEnabled: false, tempPath));
            Assert.IsFalse(File.Exists(tempPath), "Opted-out telemetry must write nothing.");

            Assert.IsTrue(RunTelemetryService.TryWriteLocalLog(in healthy, telemetryEnabled: true, tempPath));
            Assert.IsTrue(File.Exists(tempPath));
            string line = File.ReadAllText(tempPath).Trim();
            var parsed = JsonUtility.FromJson<RunTelemetryRecord>(line);
            Assert.AreEqual(1800, parsed.distanceMeters);
            Assert.AreEqual("PRICKLER", parsed.deathCause);

            File.Delete(tempPath);
        }

        [Test]
        public void ReleaseMetadataAndCompliance_ValidBundleIdBuildScenesCreditsAndZeroFranchiseOverlap()
        {
            const string productName = "WormWake";
            const string companyName = "WormWakeStudio";
            const string versionString = "1.0.0";
            const string bundleId = "com.wormwakestudio.wormwake";
            const string reportPath = "RELEASE_READINESS_REPORT.md";

            Assert.AreEqual(productName, PlayerSettings.productName);
            Assert.AreEqual(companyName, PlayerSettings.companyName);
            Assert.AreEqual(versionString, PlayerSettings.bundleVersion);
            Assert.AreEqual(bundleId, PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
            Assert.AreEqual(bundleId, PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS));

            bool wormWakeEnabled = false;
            bool sampleEnabled = false;
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s.path == "Assets/Scenes/WormWake.unity") wormWakeEnabled = s.enabled;
                if (s.path == "Assets/Scenes/SampleScene.unity") sampleEnabled = s.enabled;
            }
            Assert.IsTrue(wormWakeEnabled, "WormWake.unity must be enabled.");
            Assert.IsFalse(sampleEnabled, "SampleScene.unity must remain disabled.");

            string[] forbidden = { "Dune Rider", "Arrakis", "Shai-Hulud", "Muad", "Frank Herbert", "Sandworm of" };
            foreach (string term in forbidden)
            {
                Assert.Less(PlayerSettings.productName.IndexOf(term, System.StringComparison.OrdinalIgnoreCase), 0, term);
                Assert.Less(PlayerSettings.companyName.IndexOf(term, System.StringComparison.OrdinalIgnoreCase), 0, term);
            }
            foreach (string file in Directory.GetFiles("Assets/Scripts/UI", "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                foreach (string term in forbidden)
                {
                    Assert.Less(text.IndexOf(term, System.StringComparison.OrdinalIgnoreCase), 0, $"{file} contains '{term}'");
                }
            }

            Assert.IsTrue(File.Exists("Assets/Audio/AUDIO_CREDITS.md"));
            Assert.IsTrue(File.Exists("Assets/Audio/audio_manifest.json"));
            Assert.IsTrue(File.Exists(reportPath));
        }
    }
}
