using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WormWake.Editor
{
    /// <summary>
    /// Idempotent Editor builder for Phase 0: project settings, Mirage 32 palette exports,
    /// baseline ScriptableObjects, and Assets/Scenes/WormWake.unity.
    /// </summary>
    public static class WormWakeProjectBuilder
    {
        private const string ScenePath = "Assets/Scenes/WormWake.unity";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string DataRoot = "Assets/Data";
        private const string PaletteDir = "Assets/Data/Palette";
        private const string RegionsDir = "Assets/Data/Regions";
        private const string TuningPath = "Assets/Data/GameTuningConfig.asset";
        private const string ArtLibraryPath = "Assets/Data/ArtLibrary.asset";
        private const string AudioLibraryPath = "Assets/Data/AudioLibrary.asset";
        private const string UrpAssetPath = "Assets/Settings/UniversalRP.asset";

        [MenuItem("WormWake/Build Phase 0 Foundation")]
        public static void BuildPhase0Foundation()
        {
            EnsureDirectories();
            ConfigureProjectSettings();
            GenerateMiragePaletteAssets();

            var tuning = CreateOrUpdateTuningAsset();
            CreateAssetIfMissing<ArtLibrary>(ArtLibraryPath);
            CreateAssetIfMissing<AudioLibrary>(AudioLibraryPath);
            CreateOrUpdateRegionAssets();

            BuildWormWakeScene(tuning);
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WormWake] Phase 0 foundation built. spritePackerMode={EditorSettings.spritePackerMode}, fixedDeltaTime={Time.fixedDeltaTime}");
        }

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(DataRoot);
            Directory.CreateDirectory(PaletteDir);
            Directory.CreateDirectory(RegionsDir);
            Directory.CreateDirectory("Assets/Scenes");
        }

        private static void ConfigureProjectSettings()
        {
            // Fixed timestep: 1/60s (GDD / Pixel-Perfect physics contract).
            Time.fixedDeltaTime = 1f / 60f;
            var timeManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (timeManagerAssets != null && timeManagerAssets.Length > 0)
            {
                var so = new SerializedObject(timeManagerAssets[0]);
                var fixedProp = so.FindProperty("Fixed Timestep") ?? so.FindProperty("m_FixedTimestep");
                if (fixedProp != null)
                {
                    fixedProp.floatValue = 1f / 60f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(timeManagerAssets[0]);
                }
            }

            // Portrait orientation and mobile-ratio default window.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.defaultScreenWidth = 432;
            PlayerSettings.defaultScreenHeight = 768;

            // Disable anti-aliasing and anisotropic filtering across every quality level.
            var qualityAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qualityAssets != null && qualityAssets.Length > 0)
            {
                var so = new SerializedObject(qualityAssets[0]);
                var levelsProp = so.FindProperty("m_QualitySettings");
                if (levelsProp != null && levelsProp.isArray)
                {
                    for (int i = 0; i < levelsProp.arraySize; i++)
                    {
                        var level = levelsProp.GetArrayElementAtIndex(i);
                        var aaProp = level.FindPropertyRelative("antiAliasing");
                        if (aaProp != null) aaProp.intValue = 0;
                        var anisoProp = level.FindPropertyRelative("anisotropicTextures");
                        if (anisoProp != null) anisoProp.intValue = 0;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            QualitySettings.antiAliasing = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;

            // Disable HDR and MSAA on UniversalRP asset for crisp integer pixel art.
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset != null)
            {
                urpAsset.supportsHDR = false;
                urpAsset.msaaSampleCount = 1;
                EditorUtility.SetDirty(urpAsset);
            }
            else
            {
                Debug.LogWarning($"[WormWake] URP asset not found at {UrpAssetPath}");
            }

            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
        }

        private static void GenerateMiragePaletteAssets()
        {
            var gpl = new StringBuilder();
            gpl.AppendLine("GIMP Palette");
            gpl.AppendLine("Name: Mirage 32");
            gpl.AppendLine("Columns: 8");
            gpl.AppendLine("#");

            var hex = new StringBuilder();
            var tex = new Texture2D(MiragePalette.Count, 1, TextureFormat.RGBA32, false);

            for (int i = 0; i < MiragePalette.Count; i++)
            {
                var mc = (MirageColor)i;
                var c = MiragePalette.GetColor32(mc);
                string code = MiragePalette.GetCode(mc);
                string name = MiragePalette.GetName(mc);
                string hexStr = MiragePalette.GetHex(mc).TrimStart('#').ToLowerInvariant();

                gpl.AppendLine($"{c.r,3} {c.g,3} {c.b,3}\t{code} {name}");
                hex.AppendLine(hexStr);
                tex.SetPixel(i, 0, c);
            }

            tex.Apply(false, false);

            string gplPath = Path.Combine(PaletteDir, "mirage32.gpl").Replace('\\', '/');
            string hexPath = Path.Combine(PaletteDir, "mirage32.hex").Replace('\\', '/');
            string pngPath = Path.Combine(PaletteDir, "mirage32.png").Replace('\\', '/');

            File.WriteAllText(gplPath, gpl.ToString());
            File.WriteAllText(hexPath, hex.ToString());
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(pngPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        private static GameTuningConfig CreateOrUpdateTuningAsset()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>(TuningPath);
            if (tuning == null)
            {
                tuning = ScriptableObject.CreateInstance<GameTuningConfig>();
                AssetDatabase.CreateAsset(tuning, TuningPath);
            }
            EditorUtility.SetDirty(tuning);
            return tuning;
        }

        private static T CreateAssetIfMissing<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static void CreateOrUpdateRegionAssets()
        {
            // Art Bible p. 8 region palettes and GDD p. 10 rules.
            UpsertRegion(
                $"{RegionsDir}/Region_01_GoldsandSea.asset",
                RegionId.GoldsandSea,
                "Goldsand Sea",
                0,
                new[] { MirageColor.K0, MirageColor.K1, MirageColor.K2, MirageColor.K3 },
                new[] { MirageColor.S5, MirageColor.S4, MirageColor.S3, MirageColor.S2, MirageColor.S1 },
                MirageColor.F2,
                MirageColor.F1,
                MirageColor.S4,
                isSlickSalt: false,
                hasDualRoads: false,
                hasThermalVents: false,
                new[] { EnemyType.Scuttle, EnemyType.Prickler, EnemyType.Snatcher });

            UpsertRegion(
                $"{RegionsDir}/Region_02_SaltMirror.asset",
                RegionId.SaltMirror,
                "Salt Mirror",
                3000,
                new[] { MirageColor.K1, MirageColor.K2, MirageColor.K3, MirageColor.S5 },
                new[] { MirageColor.N2, MirageColor.N1, MirageColor.F2, MirageColor.F1, MirageColor.F0 },
                MirageColor.K2,
                MirageColor.K1,
                MirageColor.N2,
                isSlickSalt: true,
                hasDualRoads: false,
                hasThermalVents: false,
                new[] { EnemyType.Tumbler, EnemyType.Finback });

            UpsertRegion(
                $"{RegionsDir}/Region_03_SunkenCity.asset",
                RegionId.SunkenCity,
                "Sunken City",
                6000,
                new[] { MirageColor.F0, MirageColor.F1, MirageColor.F2, MirageColor.S4 },
                new[] { MirageColor.S4, MirageColor.S3, MirageColor.S2, MirageColor.S1, MirageColor.S0 },
                MirageColor.F0,
                MirageColor.I1,
                MirageColor.G2,
                isSlickSalt: false,
                hasDualRoads: true,
                hasThermalVents: false,
                new[] { EnemyType.Potshot, EnemyType.Snatcher });

            UpsertRegion(
                $"{RegionsDir}/Region_04_BlackGlass.asset",
                RegionId.BlackGlass,
                "Black Glass",
                9000,
                new[] { MirageColor.I0, MirageColor.I1, MirageColor.V0, MirageColor.V1 },
                new[] { MirageColor.F2, MirageColor.F1, MirageColor.K0, MirageColor.V0, MirageColor.I0 },
                MirageColor.V0,
                MirageColor.V1,
                MirageColor.S3,
                isSlickSalt: false,
                hasDualRoads: false,
                hasThermalVents: true,
                new[] { EnemyType.Sinker, EnemyType.Tumbler, EnemyType.Prickler });
        }

        private static void UpsertRegion(
            string path,
            RegionId id,
            string displayName,
            int startDistanceMeters,
            MirageColor[] skyBands,
            MirageColor[] sandLayers,
            MirageColor farMesa,
            MirageColor nearMesa,
            MirageColor speck,
            bool isSlickSalt,
            bool hasDualRoads,
            bool hasThermalVents,
            EnemyType[] enemies)
        {
            var region = CreateAssetIfMissing<RegionConfig>(path);
            region.regionId = id;
            region.displayName = displayName;
            region.startDistanceMeters = startDistanceMeters;
            region.skyBands = skyBands;
            region.sandLayers = sandLayers;
            region.farMesaColor = farMesa;
            region.nearMesaColor = nearMesa;
            region.driftingSpeckColor = speck;
            region.isSlickSalt = isSlickSalt;
            region.hasDualRoads = hasDualRoads;
            region.hasThermalVents = hasThermalVents;
            region.featuredEnemies = enemies;
            EditorUtility.SetDirty(region);
        }

        private static void BuildWormWakeScene(GameTuningConfig tuning)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Camera with URP PixelPerfectCamera at 216x384, 16 PPU.
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);

            var cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = (tuning.refResolutionY / 2f) / tuning.pixelsPerUnit;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.allowDynamicResolution = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = MiragePalette.HighBlue;

            cameraGo.AddComponent<AudioListener>();

            var pp = cameraGo.AddComponent<PixelPerfectCamera>();
            pp.assetsPPU = tuning.pixelsPerUnit;
            pp.refResolutionX = tuning.refResolutionX;
            pp.refResolutionY = tuning.refResolutionY;
            pp.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            pp.cropFrame = PixelPerfectCamera.CropFrame.Pillarbox;

            // Single EventSystem using New Input System UI module.
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            // Core systems root.
            var systemsGo = new GameObject("Systems");
            var stateManager = systemsGo.AddComponent<GameStateManager>();
            stateManager.SetTuning(tuning);
            EditorUtility.SetDirty(stateManager);

            systemsGo.AddComponent<PoolManager>();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void UpdateBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            if (File.Exists(SampleScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(SampleScenePath, false));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
