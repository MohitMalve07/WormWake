using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake.Tests
{
    public class WormWakePhase5EditModeTests
    {
        [Test]
        public void ResponsiveCanvasScaler_MatchesWidthOnPortraitAndHeightOnTablet()
        {
            var go = new GameObject("TestScaler");
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(432f, 768f);
            var responsive = go.AddComponent<ResponsiveCanvasScaler>();

            responsive.ApplyForResolution(1080, 1920); // 9:16
            Assert.AreEqual(0f, responsive.CurrentMatch, 0.001f);

            responsive.ApplyForResolution(1080, 2400); // 9:20
            Assert.AreEqual(0f, responsive.CurrentMatch, 0.001f);

            responsive.ApplyForResolution(1536, 2048); // 3:4 tablet
            Assert.AreEqual(1f, responsive.CurrentMatch, 0.001f);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void SafeAreaFitter_AppliesNormalizedAnchorsAndRespectsEdgeToggles()
        {
            var go = new GameObject("TestSafeArea", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            var fitter = go.AddComponent<SafeAreaFitter>();

            fitter.ApplyCustomSafeArea(new Rect(0f, 40f, 1080f, 2240f), 1080, 2340);
            Assert.AreEqual(40f / 2340f, rt.anchorMin.y, 0.001f);
            Assert.AreEqual(2280f / 2340f, rt.anchorMax.y, 0.001f);

            fitter.SetEdgeToggles(top: true, bottom: false, left: true, right: true);
            fitter.ApplyCustomSafeArea(new Rect(0f, 40f, 1080f, 2240f), 1080, 2340);
            Assert.AreEqual(0f, rt.anchorMin.y, 0.001f);
            Assert.AreEqual(2280f / 2340f, rt.anchorMax.y, 0.001f);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void ResultsHeadlineAndNextGoal_SelectExpectedMessages()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            Assert.IsNotNull(tuning);

            var crabSummary = new RunSummaryData { DefeatedTollCrab = true, DistanceMeters = 5200 };
            Assert.AreEqual("TOWER CRACKED!", ResultsHeadlineSelector.Pick(in crabSummary, 6000));

            var closeSummary = new RunSummaryData { DistanceMeters = 2900, DeathCause = "BITE" };
            Assert.AreEqual("SO CLOSE!", ResultsHeadlineSelector.Pick(in closeSummary, 3000));

            var mabelSummary = new RunSummaryData { DistanceMeters = 1200, SecondsInTeeth = 18f, DeathCause = "BITE" };
            Assert.AreEqual("MABEL LOVED THAT!", ResultsHeadlineSelector.Pick(in mabelSummary, 3000));

            var spikedSummary = new RunSummaryData { DistanceMeters = 800, DeathCause = "PRICKLER" };
            Assert.AreEqual("SPIKED!", ResultsHeadlineSelector.Pick(in spikedSummary, 3000));

            var save = new WormWakeSaveData { bestDistanceMeters = 2800, totalDew = 40 };
            Assert.AreEqual("200M TO SALT MIRROR", NextGoalEvaluator.Evaluate(save, null, tuning));

            var shelf = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>("Assets/Data/Shelves/Shelf_01_Shipwreck.asset");
            var shelfSave = new WormWakeSaveData { bestDistanceMeters = 500, totalDew = 20 };
            shelfSave.collectedRelicIds.Add("relic_anchor");
            shelfSave.collectedRelicIds.Add("relic_compass");
            shelfSave.collectedRelicIds.Add("relic_spyglass");
            shelfSave.collectedRelicIds.Add("relic_helm");
            Assert.AreEqual("2 RELICS TO FINISH SHIPWRECK", NextGoalEvaluator.Evaluate(shelfSave, new[] { shelf }, tuning));
        }

        [Test]
        public void MobileHaptics_MatchesGddDurationsAndRespectsEnabledToggle()
        {
            MobileHaptics.Enabled = true;
            MobileHaptics.ResetMetricsForTest();

            MobileHaptics.CleanLanding();
            Assert.AreEqual(12, MobileHaptics.LastTriggeredMs);
            MobileHaptics.RelicSaved();
            Assert.AreEqual(14, MobileHaptics.LastTriggeredMs);
            MobileHaptics.FacePlant();
            Assert.AreEqual(20, MobileHaptics.LastTriggeredMs);
            MobileHaptics.Slam();
            Assert.AreEqual(26, MobileHaptics.LastTriggeredMs);
            MobileHaptics.WormRide();
            Assert.AreEqual(26, MobileHaptics.LastTriggeredMs);
            MobileHaptics.Bite();
            Assert.AreEqual(48, MobileHaptics.LastTriggeredMs);

            int beforeDisabled = MobileHaptics.TriggerCount;
            MobileHaptics.Enabled = false;
            MobileHaptics.Bite();
            Assert.AreEqual(beforeDisabled, MobileHaptics.TriggerCount);
            MobileHaptics.Enabled = true;
        }

        [Test]
        public void Phase5RelicAndShelfAssets_TwelveRelicsMatchTwoCompleteShelves()
        {
            var s1 = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>("Assets/Data/Shelves/Shelf_01_Shipwreck.asset");
            var s2 = AssetDatabase.LoadAssetAtPath<MuseumShelfConfig>("Assets/Data/Shelves/Shelf_02_Kitchen.asset");
            Assert.IsNotNull(s1);
            Assert.IsNotNull(s2);
            Assert.AreEqual(6, s1.relics.Length);
            Assert.AreEqual(6, s2.relics.Length);

            foreach (var r in s1.relics)
            {
                Assert.IsNotNull(r);
                Assert.IsFalse(string.IsNullOrEmpty(r.relicId));
                Assert.IsFalse(string.IsNullOrEmpty(r.oneLineJoke));
            }
            foreach (var r in s2.relics)
            {
                Assert.IsNotNull(r);
                Assert.IsFalse(string.IsNullOrEmpty(r.relicId));
                Assert.IsFalse(string.IsNullOrEmpty(r.oneLineJoke));
            }
        }

        [Test]
        public void ParallaxTileCenters_AlwaysCoverViewportWithZeroGaps()
        {
            const float tileW = 216f;
            const float half = tileW * 0.5f;
            float[] factors = { 0.08f, 0.20f, 0.60f };

            foreach (float factor in factors)
            {
                for (int i = 0; i <= 100; i++)
                {
                    float camX = i * 100f;
                    ParallaxBackdropController.ComputeTileCenters(camX, factor, tileW, out float x0, out float x1);
                    Assert.AreEqual(tileW, x1 - x0, 0.001f, $"Tiles must abut seamlessly at camX={camX}, factor={factor}");
                    Assert.LessOrEqual(x0 - half, camX - half + 0.001f, $"Left viewport edge uncovered at camX={camX}, factor={factor}");
                    Assert.GreaterOrEqual(x1 + half, camX + half - 0.001f, $"Right viewport edge uncovered at camX={camX}, factor={factor}");
                }
            }
        }
    }
}
