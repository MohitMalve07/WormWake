using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace WormWake.Tests
{
    public class WormWakePhase9EditModeTests
    {
        [Test]
        public void KiteBaronSimulation_IsDeterministicWithoutUnityTime()
        {
            var a = new KiteBaronSimulation();
            var b = new KiteBaronSimulation();
            a.StartEncounter(8500f, null);
            b.StartEncounter(8500f, null);

            for (int i = 0; i < 120; i++)
            {
                a.Step(1f / 60f, 8500f + i * 1.2f, null, out _);
                b.Step(1f / 60f, 8500f + i * 1.2f, null, out _);
                Assert.AreEqual(a.WorldX, b.WorldX, 0.0001f);
                Assert.AreEqual(a.WorldY, b.WorldY, 0.0001f);
            }
        }

        [Test]
        public void EncounterScheduler_ScheduleNextLoop_ReschedulesOasesRegionsAndBossesAfter12000m()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            Assert.IsNotNull(tuning);

            var sched = new EncounterScheduler();
            sched.ResetFromDefaultSchedule(tuning);

            // Drain loop 1
            int guard = 0;
            while (sched.HasNext && guard++ < 200)
            {
                sched.Begin();
                sched.End(tuning.mabelBossDistance);
            }
            Assert.IsFalse(sched.HasNext);

            // Schedule loop 2 starting at 12,000 m
            sched.ScheduleNextLoop(12000, tuning);
            Assert.IsTrue(sched.HasNext, "Loop 2 must have scheduled events.");

            bool sawGoldsandReturn = false;
            bool sawSaltMirror = false;
            bool sawSunkenCity = false;
            bool sawBlackGlass = false;
            bool sawTollCrab = false;
            bool sawKiteBaron = false;
            bool sawMabelBoss = false;
            int oasisCount = 0;

            while (sched.HasNext)
            {
                var ev = sched.Begin();
                sched.End(ev.TriggerDistanceMeters);
                Assert.Greater(ev.TriggerDistanceMeters, 12000);
                if (ev.Type == EncounterType.Oasis || ev.Type == EncounterType.KiteOasis) oasisCount++;
                if (ev.Type == EncounterType.RegionTransition && ev.Region == RegionId.GoldsandSea) sawGoldsandReturn = true;
                if (ev.Type == EncounterType.RegionTransition && ev.Region == RegionId.SaltMirror) sawSaltMirror = true;
                if (ev.Type == EncounterType.RegionTransition && ev.Region == RegionId.SunkenCity) sawSunkenCity = true;
                if (ev.Type == EncounterType.RegionTransition && ev.Region == RegionId.BlackGlass) sawBlackGlass = true;
                if (ev.Type == EncounterType.Boss && ev.Boss == BossType.TollCrab) sawTollCrab = true;
                if (ev.Type == EncounterType.Boss && ev.Boss == BossType.KiteBaron) sawKiteBaron = true;
                if (ev.Type == EncounterType.Boss && ev.Boss == BossType.Mabel) sawMabelBoss = true;
            }

            Assert.IsTrue(sawGoldsandReturn);
            Assert.IsTrue(sawSaltMirror);
            Assert.IsTrue(sawSunkenCity);
            Assert.IsTrue(sawBlackGlass);
            Assert.IsTrue(sawTollCrab);
            Assert.IsTrue(sawKiteBaron);
            Assert.IsTrue(sawMabelBoss);
            Assert.Greater(oasisCount, 0);
        }

        [Test]
        public void SunkenCityDualRoad_ChunksHaveCrackedRoofsAndHighJumpReentersRooftop()
        {
            string[] chunkGuids = AssetDatabase.FindAssets("t:DuneChunkConfig", new[] { "Assets/Data/Chunks" });
            Assert.AreEqual(8, chunkGuids.Length);

            int crackedCount = 0;
            foreach (string guid in chunkGuids)
            {
                var chunk = AssetDatabase.LoadAssetAtPath<DuneChunkConfig>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(chunk?.dunes);
                foreach (var d in chunk.dunes)
                {
                    if (d.isCrackedRoofEligible) crackedCount++;
                }
            }
            Assert.GreaterOrEqual(crackedCount, 8, "Every authored chunk should include at least one cracked roof dune.");

            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            var firstChunk = AssetDatabase.LoadAssetAtPath<DuneChunkConfig>("Assets/Data/Chunks/Chunk_01.asset");
            var terrain = new DuneHeightfield();
            terrain.Initialize(new[] { firstChunk }, new SeededGeneratorRng(7), 300f);

            var sim = new TaviSurfSimulation();
            sim.Reset(20f, terrain.GetHeight(20f), tuning, default, RunKiteModifiers.Build(System.Array.Empty<KiteType>()));
            sim.IsDualRoadRegion = true;
            sim.IsOnUpperRooftop = false;

            float groundY = terrain.GetHeight(40f);
            sim.PlaceForTest(40f, groundY + 55f, 95f, 10f, TaviRideMode.Airborne, 1);
            sim.Step(1f / 60f, default, terrain, null, tuning, default, RunKiteModifiers.Build(System.Array.Empty<KiteType>()));
            Assert.IsTrue(sim.IsOnUpperRooftop, "Jumping high in Sunken City should re-enter upper rooftop road.");
        }

        [Test]
        public void MabelSimulation_BossLungeCadence_IsSixSecondsOrLess()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            var kiteMods = RunKiteModifiers.Build(System.Array.Empty<KiteType>());
            var sim = new MabelSimulation();
            sim.Reset(12f, tuning, default, kiteMods);
            Assert.IsFalse(sim.IsBossLungeCadence);
            Assert.Greater(sim.LungeCooldownTimer, 6f);

            sim.SetBossLungeCadence(true);
            Assert.IsTrue(sim.IsBossLungeCadence);
            Assert.LessOrEqual(sim.LungeCooldownTimer, 3.5f);

            sim.NotifyBiteCompleted(20f, tuning, kiteMods);
            Assert.LessOrEqual(sim.LungeCooldownTimer, 6f);
        }

        [Test]
        public void ProfileService_RecordMabelBefriended_SavesUnlocksThornsAndRaisesEvent()
        {
            var go = new GameObject("ProfileTest");
            try
            {
                var svc = go.AddComponent<WormWakeProfileService>();
                string path = Path.Combine(Application.temporaryCachePath, "wormwake_p9_mabel_evt.json");
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");

                svc.ConfigureForTest(new SaveSystem(path));
                int events = 0;
                svc.OnProfileChanged += () => events++;

                svc.RecordMabelBefriended(2);
                Assert.AreEqual(1, events);
                Assert.IsTrue(svc.Data.mabelBefriended);
                Assert.AreEqual(2, svc.Data.bestRegionLoop);
                Assert.AreEqual(3, svc.Data.unlockedThornIds.Count);

                var reloaded = new SaveSystem(path);
                reloaded.Load();
                Assert.IsTrue(reloaded.Data.mabelBefriended);
                Assert.AreEqual(2, reloaded.Data.bestRegionLoop);

                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LinkXml_ExistsAndPreservesWormWakeRuntime()
        {
            string linkPath = Path.Combine(Application.dataPath, "link.xml");
            Assert.IsTrue(File.Exists(linkPath), "Assets/link.xml is required for IL2CPP High stripping.");
            string xml = File.ReadAllText(linkPath);
            Assert.IsTrue(xml.Contains("WormWake.Runtime"));
            Assert.IsTrue(xml.Contains("preserve=\"all\""));
        }

        [Test]
        public void MobileProjectAndUrpSettings_MatchPhase9Contract()
        {
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android));
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
            Assert.AreEqual(ManagedStrippingLevel.High, PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android));
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.iOS));
            Assert.AreEqual(ManagedStrippingLevel.High, PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.iOS));
            Assert.IsTrue(PlayerSettings.stripEngineCode);

            Assert.AreEqual(UIOrientation.Portrait, PlayerSettings.defaultInterfaceOrientation);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToPortrait);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortraitUpsideDown);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToLandscapeLeft);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToLandscapeRight);

            Assert.AreEqual(SpritePackerMode.SpriteAtlasV2, EditorSettings.spritePackerMode);
            Assert.AreEqual(5, AssetDatabase.FindAssets("t:SpriteAtlas", new[] { "Assets/Atlases" }).Length);

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
            Assert.IsNotNull(urp);
            Assert.IsFalse(urp.supportsHDR);
            Assert.AreEqual(1, urp.msaaSampleCount);
            Assert.IsTrue(urp.useSRPBatcher);

            var shortSfx = AssetImporter.GetAtPath("Assets/Audio/SFX/Surf/SFX_Surf_CleanLanding.wav") as AudioImporter;
            Assert.IsNotNull(shortSfx);
            var androidSfx = shortSfx.GetOverrideSampleSettings("Android");
            Assert.AreEqual(AudioCompressionFormat.ADPCM, androidSfx.compressionFormat);
            Assert.AreEqual(22050u, androidSfx.sampleRateOverride);

            var music = AssetImporter.GetAtPath("Assets/Audio/Music/MUS_Stem_Safe.ogg") as AudioImporter;
            Assert.IsNotNull(music);
            Assert.AreEqual(AudioClipLoadType.Streaming, music.defaultSampleSettings.loadType);
            Assert.AreEqual(AudioCompressionFormat.Vorbis, music.defaultSampleSettings.compressionFormat);
        }

        [Test]
        public void RegionProgressionRules_ComputeDiscreteSandBands_IsZeroAllocation()
        {
            var gold = AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_01_GoldsandSea.asset");
            var glass = AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_04_BlackGlass.asset");
            var buffer = new Color32[6];

            // Warm up
            RegionProgressionRules.ComputeDiscreteSandBands(gold, glass, 2, buffer);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                RegionProgressionRules.ComputeDiscreteSandBands(gold, glass, i % 5, buffer);
            }
            long delta = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, delta, "ComputeDiscreteSandBands must allocate 0 bytes.");
        }

        [Test]
        public void ResponsiveUiAndSafeArea_FitAllTargetMobileAndTabletAspects()
        {
            var canvasGo = new GameObject("ResponsiveCanvasTest");
            var safeGo = new GameObject("SafeAreaTest", typeof(RectTransform));
            try
            {
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                var responsive = canvasGo.AddComponent<ResponsiveCanvasScaler>();
                var safe = safeGo.AddComponent<SafeAreaFitter>();
                var rt = safeGo.GetComponent<RectTransform>();

                // The 432 x 768 layout fits on every phone and tablet, at a whole number of screen pixels per art pixel.
                foreach (var size in new[] { new Vector2Int(720, 1280), new Vector2Int(720, 1600), new Vector2Int(1080, 1920),
                             new Vector2Int(1080, 2520), new Vector2Int(1170, 2532), new Vector2Int(1440, 3120), new Vector2Int(1536, 2048) })
                {
                    responsive.ApplyForResolution(size.x, size.y);
                    float zoom = scaler.scaleFactor * ResponsiveCanvasScaler.UnitsPerArtPixel;
                    Assert.AreEqual(Mathf.Round(zoom), zoom, 0.001f, size.ToString());
                    Assert.GreaterOrEqual(size.x / scaler.scaleFactor, 432f, size.ToString());
                    Assert.GreaterOrEqual(size.y / scaler.scaleFactor, 768f, size.ToString());
                }

                // Notched 9:19.5 safe area fits strictly inside bounds
                safe.ApplyCustomSafeArea(new Rect(0f, 102f, 1080f, 2100f), 1080, 2340);
                Assert.Greater(rt.anchorMin.y, 0f);
                Assert.Less(rt.anchorMax.y, 1f);

                // A notch of any height leaves the layout on whole art pixels, with a whole-pixel middle.
                safe.ApplyCustomSafeArea(new Rect(0f, 47f, 1170f, 2532f - 47f - 141f), 1170, 2532);
                float bottom = rt.anchorMin.y * 2532f / 5f, top = rt.anchorMax.y * 2532f / 5f;
                Assert.AreEqual(10f, bottom, 0.001f);
                Assert.AreEqual(478f, top, 0.001f);
                // Wider than the playfield: the layout keeps its 216 pixels, in the middle.
                Assert.AreEqual(9f, rt.anchorMin.x * 1170f / 5f, 0.001f);
                Assert.AreEqual(225f, rt.anchorMax.x * 1170f / 5f, 0.001f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(safeGo);
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
