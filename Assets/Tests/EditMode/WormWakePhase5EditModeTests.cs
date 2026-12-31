using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake.Tests
{
    public class WormWakePhase5EditModeTests
    {
        [Test]
        public void ResponsiveCanvasScaler_UsesTheSameWholeZoomAsTheCamera()
        {
            var go = new GameObject("TestScaler");
            var scaler = go.AddComponent<CanvasScaler>();
            var responsive = go.AddComponent<ResponsiveCanvasScaler>();

            responsive.ApplyForResolution(1080, 1920); // 9:16
            Assert.AreEqual(2.5f, scaler.scaleFactor, 0.001f); // camera zoom 5, 2 units per art pixel

            responsive.ApplyForResolution(720, 1600); // small 9:20
            Assert.AreEqual(1.5f, scaler.scaleFactor, 0.001f);

            responsive.ApplyForResolution(1536, 2048); // 3:4 tablet
            Assert.AreEqual(2.5f, scaler.scaleFactor, 0.001f);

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

        [TestCase(1080, 2340, true)]
        [TestCase(720, 1600, true)]
        [TestCase(1220, 2712, true)]
        [TestCase(1290, 2796, true)]
        [TestCase(1440, 3200, true)]
        [TestCase(1536, 2048, false)]
        public void PhonesFillTheScreen_TabletsKeepSideBars(int width, int height, bool fills)
        {
            Assert.AreEqual(fills, SurfCameraController.CropFor(width, height) == UnityEngine.Rendering.Universal.PixelPerfectCamera.CropFrame.None);
        }

        [Test]
        public void ParallaxTileCenters_AlwaysCoverViewportWithZeroGaps()
        {
            const float tileW = 216f;
            const float halfView = WorldScale.MaxViewWidthMeters * 0.5f;
            float[] factors = { 0f, 0.08f, 0.20f, 0.60f };

            foreach (float factor in factors)
            {
                for (int i = 0; i <= 2000; i++)
                {
                    float camX = i * 7f;
                    float middle = ParallaxBackdropController.ComputeMiddleTileX(camX, factor, tileW);
                    Assert.LessOrEqual(middle - tileW * 1.5f, camX - halfView, $"Left viewport edge uncovered at camX={camX}, factor={factor}");
                    Assert.GreaterOrEqual(middle + tileW * 1.5f, camX + halfView, $"Right viewport edge uncovered at camX={camX}, factor={factor}");
                }
            }
        }
    }
}
