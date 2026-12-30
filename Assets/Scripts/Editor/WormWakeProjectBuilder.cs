using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
        private const string ChunksDir = "Assets/Data/Chunks";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string TuningPath = "Assets/Data/GameTuningConfig.asset";
        private const string ArtLibraryPath = "Assets/Data/ArtLibrary.asset";
        private const string AudioLibraryPath = "Assets/Data/AudioLibrary.asset";
        private const string GoldsandRegionPath = "Assets/Data/Regions/Region_01_GoldsandSea.asset";
        private const string ScuttlePrefabPath = "Assets/Prefabs/GrayBox_Scuttle.prefab";
        private const string PricklerPrefabPath = "Assets/Prefabs/GrayBox_Prickler.prefab";
        private const string SnatcherPrefabPath = "Assets/Prefabs/GrayBox_Snatcher.prefab";
        private const string DewPrefabPath = "Assets/Prefabs/GrayBox_Dew.prefab";
        private const string VfxPrefabPath = "Assets/Prefabs/VFX_OneShot.prefab";
        private const string PipShotPrefabPath = "Assets/Prefabs/Pip_Shot.prefab";
        private const string KiteOfferPrefabPath = "Assets/Prefabs/Kite_Offer.prefab";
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

        [MenuItem("WormWake/Build Phase 1 Gray Box")]
        public static void BuildPhase1GrayBox()
        {
            EnsureDirectories();
            ConfigureProjectSettings();
            GenerateMiragePaletteAssets();

            var tuning = CreateOrUpdateTuningAsset();
            CreateAssetIfMissing<ArtLibrary>(ArtLibraryPath);
            CreateAssetIfMissing<AudioLibrary>(AudioLibraryPath);
            CreateOrUpdateRegionAssets();

            var chunks = CreateOrUpdateDuneChunks();
            var goldsand = AssetDatabase.LoadAssetAtPath<RegionConfig>(GoldsandRegionPath);
            var scuttlePrefab = CreateOrUpdateEnemyPrefab(ScuttlePrefabPath, EnemyType.Scuttle, 12f);
            var pricklerPrefab = CreateOrUpdateEnemyPrefab(PricklerPrefabPath, EnemyType.Prickler, 13f);

            BuildPhase1GrayBoxScene(tuning, goldsand, chunks, scuttlePrefab, pricklerPrefab);
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WormWake] Phase 1 gray box built. chunks={chunks.Length}, spritePackerMode={EditorSettings.spritePackerMode}, fixedDeltaTime={Time.fixedDeltaTime}");
        }

        [MenuItem("WormWake/Build Phase 2 Core Rewards")]
        public static void BuildPhase2CoreRewards()
        {
            EnsureDirectories();
            ConfigureProjectSettings();
            GenerateMiragePaletteAssets();

            var tuning = CreateOrUpdateTuningAsset();
            CreateAssetIfMissing<ArtLibrary>(ArtLibraryPath);
            CreateAssetIfMissing<AudioLibrary>(AudioLibraryPath);
            CreateOrUpdateRegionAssets();

            var chunks = CreateOrUpdateDuneChunks();
            var goldsand = AssetDatabase.LoadAssetAtPath<RegionConfig>(GoldsandRegionPath);
            var scuttlePrefab = CreateOrUpdateEnemyPrefab(ScuttlePrefabPath, EnemyType.Scuttle, 12f);
            var pricklerPrefab = CreateOrUpdateEnemyPrefab(PricklerPrefabPath, EnemyType.Prickler, 13f);
            var dewPrefab = CreateOrUpdateDewPrefab(DewPrefabPath);

            BuildPhase2Scene(tuning, goldsand, chunks, scuttlePrefab, pricklerPrefab, dewPrefab);
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WormWake] Phase 2 core rewards built. chunks={chunks.Length}, spritePackerMode={EditorSettings.spritePackerMode}, fixedDeltaTime={Time.fixedDeltaTime}");
        }

        [MenuItem("WormWake/Import Phase 3 Art & Build Atlases")]
        public static void ImportPhase3ArtAndAtlases()
        {
            WormWakeAssetImporter.ConfigureAllAssetsAndBuildArtLibrary();
            WormWakeSpriteAtlasPrebuild.GenerateAllAtlases();
            Debug.Log($"[WormWake] Phase 3 art & atlases complete. spritePackerMode={EditorSettings.spritePackerMode}");
        }

        [MenuItem("WormWake/Build Phase 4 Goldsand Sea")]
        public static void BuildPhase4GoldsandSea()
        {
            EnsureDirectories();
            Directory.CreateDirectory("Assets/Data/Enemies");
            Directory.CreateDirectory("Assets/Data/Bosses");
            Directory.CreateDirectory("Assets/Data/Kites");
            ConfigureProjectSettings();
            GenerateMiragePaletteAssets();

            var tuning = CreateOrUpdateTuningAsset();
            var art = WormWakeAssetImporter.ConfigureAllAssetsAndBuildArtLibrary();
            WormWakeSpriteAtlasPrebuild.GenerateAllAtlases();
            CreateAssetIfMissing<AudioLibrary>(AudioLibraryPath);
            CreateOrUpdateRegionAssets();
            CreateOrUpdatePhase4DataAssets();

            var chunks = CreateOrUpdateDuneChunks();
            var goldsand = AssetDatabase.LoadAssetAtPath<RegionConfig>(GoldsandRegionPath);
            var scuttlePrefab = CreateOrUpdateEnemyPrefab(ScuttlePrefabPath, EnemyType.Scuttle, 12f);
            var pricklerPrefab = CreateOrUpdateEnemyPrefab(PricklerPrefabPath, EnemyType.Prickler, 13f);
            var snatcherPrefab = CreateOrUpdateEnemyPrefab(SnatcherPrefabPath, EnemyType.Snatcher, 15f);
            var dewPrefab = CreateOrUpdateDewPrefab(DewPrefabPath);
            var vfxPrefab = CreateOrUpdateSimplePrefab<VfxOneShot>(VfxPrefabPath, withAnimator: true);
            var pipShotPrefab = CreateOrUpdateSimplePrefab<PipShot>(PipShotPrefabPath, withAnimator: false);
            var kitePrefab = CreateOrUpdateSimplePrefab<KiteOfferItem>(KiteOfferPrefabPath, withAnimator: true);

            BuildPhase4Scene(tuning, art, goldsand, chunks, scuttlePrefab, pricklerPrefab, snatcherPrefab, dewPrefab, vfxPrefab, pipShotPrefab, kitePrefab);
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WormWake] Phase 4 Goldsand Sea built. spritePackerMode={EditorSettings.spritePackerMode}");
        }

        [MenuItem("WormWake/Build Phase 5 UI & Menus")]
        public static void BuildPhase5UiAndMenus()
        {
            BuildPhase4GoldsandSea();
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>(TuningPath);
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>(ArtLibraryPath);
            WormWakePhase5Builder.BuildPhase5AssetsAndScene(tuning, art);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WormWake] Phase 5 UI & Menus built. spritePackerMode={EditorSettings.spritePackerMode}");
        }

        [MenuItem("WormWake/Build Phase 6 Audio")]
        public static void BuildPhase6Audio()
        {
            BuildPhase5UiAndMenus();
            var audioLib = WormWakeAudioImporter.ConfigureAllAudioAndBuildLibrary();

            var systems = GameObject.Find("Systems") ?? new GameObject("Systems");
            var audioMgr = systems.GetComponent<AudioManager>() ?? systems.AddComponent<AudioManager>();
            audioMgr.SetLibrary(audioLib);
            WormWakeAudioImporter.TryRouteAudioManagerToExistingMixer(audioMgr);
            EditorUtility.SetDirty(audioMgr);

            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WormWake] Phase 6 Audio built. sfxEntries={audioLib.sfxEntries?.Length ?? 0}");
        }

        [MenuItem("WormWake/Build Phase 7 Economy & Retention")]
        public static void BuildPhase7EconomyAndRetention()
        {
            BuildPhase6Audio();
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>(TuningPath);
            var art = AssetDatabase.LoadAssetAtPath<ArtLibrary>(ArtLibraryPath);
            WormWakePhase7Builder.BuildPhase7AssetsAndScene(tuning, art);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WormWake] Phase 7 Economy, Boards, Museum, Daily Route & Rewarded Ads built.");
        }

        [MenuItem("WormWake/Build Phase 8 Full Expansion")]
        public static void BuildPhase8FullExpansion()
        {
            BuildPhase7EconomyAndRetention();
            var art = WormWakeAssetImporter.ConfigureAllAssetsAndBuildArtLibrary();
            WormWakeSpriteAtlasPrebuild.GenerateAllAtlases();
            WormWakePhase8Builder.BuildPhase8AssetsAndScene(art);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WormWake] Phase 8 Full Expansion built (4 regions, 7 enemies, 3 bosses, 10 kites, 60 relics, 5 atlases).");
        }

        [MenuItem("WormWake/Build Phase 9 Mobile Optimization")]
        public static void BuildPhase9MobileOptimization()
        {
            BuildPhase8FullExpansion();
            WormWakePhase9Builder.ConfigureMobileBuildAndVerify();
        }

        [MenuItem("WormWake/Build Phase 10 Release Prep")]
        public static void BuildPhase10ReleasePrep()
        {
            BuildPhase9MobileOptimization();
            WormWakePhase10Builder.BuildAndAuditReleaseCandidate();
        }

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(DataRoot);
            Directory.CreateDirectory(PaletteDir);
            Directory.CreateDirectory(RegionsDir);
            Directory.CreateDirectory(ChunksDir);
            Directory.CreateDirectory(PrefabsDir);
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

        private static DuneChunkConfig[] CreateOrUpdateDuneChunks()
        {
            // 8 hand-authored non-mirrored chunks: 3-5 dunes each, widths 100-175 m,
            // heights 20-44 m, no two adjacent dunes sharing the same width (GDD pp. 3-4, 10).
            var specs = new[]
            {
                ("Chunk_01", new[] { D(128, 30, 0), D(154, 38, 4, true), D(112, 26, -2) }),
                ("Chunk_02", new[] { D(116, 28, 2), D(168, 42, -4, true), D(134, 32, 0), D(108, 24, 2) }),
                ("Chunk_03", new[] { D(148, 36, -2, true), D(104, 22, 4), D(162, 44, -4) }),
                ("Chunk_04", new[] { D(120, 26, 0), D(138, 34, 6, true), D(114, 28, 0), D(172, 42, -6, true), D(126, 30, 0) }),
                ("Chunk_05", new[] { D(164, 40, -4, true), D(122, 30, 2), D(146, 36, 0), D(106, 22, -2) }),
                ("Chunk_06", new[] { D(102, 24, 2), D(130, 32, 6, true), D(158, 44, 0) }),
                ("Chunk_07", new[] { D(140, 34, -2), D(174, 40, -6, true), D(118, 26, 2), D(150, 38, 0) }),
                ("Chunk_08", new[] { D(110, 28, 0), D(144, 34, 4, true), D(126, 24, -2), D(166, 42, -4, true), D(132, 32, 0) })
            };

            var result = new DuneChunkConfig[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string path = $"{ChunksDir}/{specs[i].Item1}.asset";
                var chunk = CreateAssetIfMissing<DuneChunkConfig>(path);
                chunk.chunkId = specs[i].Item1;
                chunk.dunes = specs[i].Item2;
                EditorUtility.SetDirty(chunk);
                result[i] = chunk;
            }
            return result;
        }

        private static DuneSpec D(float width, float height, float valleyOffset, bool cracked = false)
        {
            return new DuneSpec
            {
                widthMeters = width,
                heightMeters = height,
                valleyOffsetMeters = valleyOffset,
                isCrackedRoofEligible = cracked
            };
        }

        private static GameObject CreateOrUpdateEnemyPrefab(string prefabPath, EnemyType type, float radius)
        {
            var tempGo = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var sr = tempGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = type == EnemyType.Scuttle ? 12 : 11;
            var entity = tempGo.AddComponent<GrayBoxEntity>();
            entity.Configure(type, 0f, 0f, radius);

            var prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempGo);
            return prefab;
        }

        private static void BuildPhase1GrayBoxScene(
            GameTuningConfig tuning,
            RegionConfig goldsand,
            DuneChunkConfig[] chunks,
            GameObject scuttlePrefab,
            GameObject pricklerPrefab)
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

            var surfCam = cameraGo.AddComponent<SurfCameraController>();

            // Single EventSystem using New Input System UI module.
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            // Core systems root.
            var systemsGo = new GameObject("Systems");
            var stateManager = systemsGo.AddComponent<GameStateManager>();
            stateManager.SetTuning(tuning);
            EditorUtility.SetDirty(stateManager);

            var poolManager = systemsGo.AddComponent<PoolManager>();

            // Flat Goldsand Sea sky backdrop (no outlines).
            var skyGo = new GameObject("SkyBackdrop");
            var skySr = skyGo.AddComponent<SpriteRenderer>();
            skySr.sortingOrder = -50;
            skySr.sprite = PixelSpriteFactory.GetSkyBackdropSprite();

            // Procedural C1 dune terrain + 5-band Mirage 32 sand mesh.
            var terrainGo = new GameObject("DuneTerrain");
            var terrainSys = terrainGo.AddComponent<DuneTerrainSystem>();
            terrainSys.SetChunks(chunks);
            terrainGo.AddComponent<MeshFilter>();
            terrainGo.AddComponent<MeshRenderer>();
            var sandRenderer = terrainGo.AddComponent<DuneSandRenderer>();
            sandRenderer.Configure(terrainSys, goldsand, cam);

            // Tavi & one-thumb input.
            var taviGo = new GameObject("Tavi");
            var inputHandler = taviGo.AddComponent<OneThumbInputHandler>();
            inputHandler.SetTuning(tuning);
            taviGo.AddComponent<SpriteRenderer>();
            var tavi = taviGo.AddComponent<TaviController>();
            tavi.SetInputHandler(inputHandler);

            // Mabel chase & rideable moving arch.
            var mabelGo = new GameObject("Mabel");
            var mabel = mabelGo.AddComponent<MabelController>();

            // Pooled Scuttle & Prickler spawner.
            var spawnerGo = new GameObject("EntitySpawner");
            var spawner = spawnerGo.AddComponent<GrayBoxEntitySpawner>();
            spawner.Configure(terrainSys, poolManager, scuttlePrefab, pricklerPrefab);

            surfCam.Configure(tavi, mabel, tuning, skyGo.transform);

            // Minimal top-strip Screen Space - Overlay gray-box HUD (bottom quarter kept clear).
            var canvasGo = new GameObject("GrayBoxHudCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(tuning.refResolutionX * 2f, tuning.refResolutionY * 2f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var topTextGo = new GameObject("HudTopText");
            topTextGo.transform.SetParent(canvasGo.transform, false);
            var topText = topTextGo.AddComponent<TextMeshProUGUI>();
            topText.fontSize = 18;
            topText.color = MiragePalette.BoneWhite;
            topText.alignment = TextAlignmentOptions.TopLeft;
            topText.raycastTarget = false;
            var topRt = topText.rectTransform;
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -14f);
            topRt.sizeDelta = new Vector2(-28f, 70f);

            var bannerGo = new GameObject("HudBannerText");
            bannerGo.transform.SetParent(canvasGo.transform, false);
            var bannerText = bannerGo.AddComponent<TextMeshProUGUI>();
            bannerText.fontSize = 24;
            bannerText.color = MiragePalette.HotTip;
            bannerText.alignment = TextAlignmentOptions.Center;
            bannerText.raycastTarget = false;
            bannerText.text = string.Empty;
            var bannerRt = bannerText.rectTransform;
            bannerRt.anchorMin = new Vector2(0.5f, 0.5f);
            bannerRt.anchorMax = new Vector2(0.5f, 0.5f);
            bannerRt.pivot = new Vector2(0.5f, 0.5f);
            bannerRt.anchoredPosition = new Vector2(0f, 40f);
            bannerRt.sizeDelta = new Vector2(360f, 120f);

            // Run coordinator.
            var runGo = new GameObject("RunController");
            var runController = runGo.AddComponent<GrayBoxRunController>();
            runController.Configure(stateManager, terrainSys, sandRenderer, tavi, mabel, spawner, surfCam, topText, bannerText);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static GameObject CreateOrUpdateDewPrefab(string prefabPath)
        {
            var tempGo = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var sr = tempGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 15;
            var dew = tempGo.AddComponent<DewPickup>();
            dew.Configure(0f, 0f, 0f, 0f, false, 1);

            var prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempGo);
            return prefab;
        }

        private static void BuildPhase2Scene(
            GameTuningConfig tuning,
            RegionConfig goldsand,
            DuneChunkConfig[] chunks,
            GameObject scuttlePrefab,
            GameObject pricklerPrefab,
            GameObject dewPrefab)
        {
            BuildPhase1GrayBoxScene(tuning, goldsand, chunks, scuttlePrefab, pricklerPrefab);

            var stateManager = UnityEngine.Object.FindAnyObjectByType<GameStateManager>();
            var poolManager = UnityEngine.Object.FindAnyObjectByType<PoolManager>();
            var tavi = UnityEngine.Object.FindAnyObjectByType<TaviController>();
            var skyGo = GameObject.Find("SkyBackdrop");
            var runController = UnityEngine.Object.FindAnyObjectByType<GrayBoxRunController>();
            var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();

            // Code-drawn Flow scarf lives at world origin so local mesh vertices align with world positions.
            var scarfGo = new GameObject("FlowScarf");
            scarfGo.transform.position = Vector3.zero;
            scarfGo.AddComponent<MeshFilter>();
            scarfGo.AddComponent<MeshRenderer>();
            var scarf = scarfGo.AddComponent<FlowScarfRenderer>();
            scarf.Configure(tavi);

            // Pooled Dew field manager.
            var dewGo = new GameObject("DewFieldManager");
            var dewField = dewGo.AddComponent<DewFieldManager>();
            dewField.Configure(poolManager, dewPrefab);

            // Golden Hour sun flare (child of SkyBackdrop, hidden until active).
            SpriteRenderer flareSr = null;
            if (skyGo != null)
            {
                var flareGo = new GameObject("GoldenHourFlare");
                flareGo.transform.SetParent(skyGo.transform, false);
                flareGo.transform.localPosition = WorldScale.MetersToWorld(54f, 44f, -0.5f);
                flareSr = flareGo.AddComponent<SpriteRenderer>();
                flareSr.sprite = PixelSpriteFactory.GetGoldenHourSunFlareSprite();
                flareSr.sortingOrder = -45;
                flareSr.enabled = false;
            }

            // Reusable background Oasis prop (no Night Ink outline).
            var oasisGo = new GameObject("OasisMarker");
            var oasisSr = oasisGo.AddComponent<SpriteRenderer>();
            oasisSr.sprite = PixelSpriteFactory.GetOasisSprite();
            oasisSr.sortingOrder = -10;
            oasisSr.enabled = false;

            // Teeth shadow overlay on left edge + Worm Ride countdown bar + callout text (top half only).
            GameObject teethShadow = null;
            GameObject rideBarRoot = null;
            Image rideBarFill = null;
            TextMeshProUGUI callout = null;
            if (canvas != null)
            {
                teethShadow = new GameObject("TeethShadowOverlay");
                teethShadow.transform.SetParent(canvas.transform, false);
                teethShadow.transform.SetAsFirstSibling();
                var shadowImg = teethShadow.AddComponent<Image>();
                shadowImg.color = MiragePalette.NightInk;
                shadowImg.raycastTarget = false;
                var shadowRt = shadowImg.rectTransform;
                shadowRt.anchorMin = new Vector2(0f, 0.25f);
                shadowRt.anchorMax = new Vector2(0.08f, 1f);
                shadowRt.offsetMin = Vector2.zero;
                shadowRt.offsetMax = Vector2.zero;
                teethShadow.SetActive(false);

                rideBarRoot = new GameObject("WormRideBar");
                rideBarRoot.transform.SetParent(canvas.transform, false);
                var barBg = rideBarRoot.AddComponent<Image>();
                barBg.color = MiragePalette.ThornShadow;
                barBg.raycastTarget = false;
                var barRt = barBg.rectTransform;
                barRt.anchorMin = new Vector2(0.2f, 1f);
                barRt.anchorMax = new Vector2(0.8f, 1f);
                barRt.pivot = new Vector2(0.5f, 1f);
                barRt.anchoredPosition = new Vector2(0f, -86f);
                barRt.sizeDelta = new Vector2(0f, 12f);

                var fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(rideBarRoot.transform, false);
                rideBarFill = fillGo.AddComponent<Image>();
                rideBarFill.color = MiragePalette.DewCyan;
                rideBarFill.type = Image.Type.Filled;
                rideBarFill.fillMethod = Image.FillMethod.Horizontal;
                rideBarFill.fillAmount = 1f;
                rideBarFill.raycastTarget = false;
                var fillRt = rideBarFill.rectTransform;
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = Vector2.one;
                fillRt.offsetMin = new Vector2(2f, 2f);
                fillRt.offsetMax = new Vector2(-2f, -2f);
                rideBarRoot.SetActive(false);

                var calloutGo = new GameObject("CalloutText");
                calloutGo.transform.SetParent(canvas.transform, false);
                callout = calloutGo.AddComponent<TextMeshProUGUI>();
                callout.fontSize = 22;
                callout.color = MiragePalette.DewGlint;
                callout.alignment = TextAlignmentOptions.Center;
                callout.raycastTarget = false;
                callout.text = string.Empty;
                var callRt = callout.rectTransform;
                callRt.anchorMin = new Vector2(0.5f, 0.72f);
                callRt.anchorMax = new Vector2(0.5f, 0.72f);
                callRt.pivot = new Vector2(0.5f, 0.5f);
                callRt.sizeDelta = new Vector2(380f, 48f);
            }

            runController.ConfigurePhase2(scarf, dewField, oasisSr, flareSr, teethShadow, rideBarRoot, rideBarFill, callout);
            EditorUtility.SetDirty(runController);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        }

        private static void CreateOrUpdatePhase4DataAssets()
        {
            UpsertEnemy("Assets/Data/Enemies/Enemy_Scuttle.asset", EnemyType.Scuttle, "Scuttle", new Vector2Int(23, 17), true, 0, 2);
            UpsertEnemy("Assets/Data/Enemies/Enemy_Prickler.asset", EnemyType.Prickler, "Prickler", new Vector2Int(32, 29), false, 0, 0);
            UpsertEnemy("Assets/Data/Enemies/Enemy_Snatcher.asset", EnemyType.Snatcher, "Snatcher", new Vector2Int(36, 22), true, 10, 20);

            var crab = CreateAssetIfMissing<BossConfig>("Assets/Data/Bosses/Boss_01_TollCrab.asset");
            crab.bossType = BossType.TollCrab;
            crab.displayName = "The Toll Crab";
            crab.triggerDistanceMeters = 5000;
            crab.requiredHits = 4;
            crab.warningFlashSeconds = 0.5f;
            crab.hitSquashRatio = 0.05f;
            crab.pixelSize = new Vector2Int(120, 112);
            EditorUtility.SetDirty(crab);

            UpsertKite("Assets/Data/Kites/Kite_01_Tailwind.asset", KiteType.Tailwind, "Tailwind", "Two Gusts per flight");
            UpsertKite("Assets/Data/Kites/Kite_02_HeavyHeart.asset", KiteType.HeavyHeart, "Heavy Heart", "Slams hit everything within 40 m");
            UpsertKite("Assets/Data/Kites/Kite_03_SnakeCharmer.asset", KiteType.SnakeCharmer, "Snake Charmer", "Worm Rides last 3 seconds longer");
            UpsertKite("Assets/Data/Kites/Kite_04_DewCatcher.asset", KiteType.DewCatcher, "Dew Catcher", "Rumble pays as much as half of Teeth");
            UpsertKite("Assets/Data/Kites/Kite_05_SilkScarf.asset", KiteType.SilkScarf, "Silk Scarf", "A face plant halves Flow instead of ending it");
            UpsertKite("Assets/Data/Kites/Kite_06_FoxFire.asset", KiteType.FoxFire, "Fox Fire", "Pip shoots twice as fast while airborne");
        }

        private static void UpsertEnemy(string path, EnemyType type, string name, Vector2Int size, bool slammable, int steal, int bonus)
        {
            var e = CreateAssetIfMissing<EnemyConfig>(path);
            e.enemyType = type;
            e.displayName = name;
            e.pixelSize = size;
            e.canBeSlammed = slammable;
            e.warningFlashSeconds = 0.3f;
            e.hitSquashRatio = 0.25f;
            e.dewStealAmount = steal;
            e.slamBonusDew = bonus;
            e.damageCanteens = 1;
            EditorUtility.SetDirty(e);
        }

        private static void UpsertKite(string path, KiteType type, string name, string desc)
        {
            var k = CreateAssetIfMissing<KiteConfig>(path);
            k.kiteType = type;
            k.displayName = name;
            k.description = desc;
            EditorUtility.SetDirty(k);
        }

        private static GameObject CreateOrUpdateSimplePrefab<T>(string prefabPath, bool withAnimator) where T : Component
        {
            var tempGo = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            tempGo.AddComponent<SpriteRenderer>();
            if (withAnimator) tempGo.AddComponent<PixelSpriteAnimator>();
            tempGo.AddComponent<T>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempGo);
            return prefab;
        }

        private static void BuildPhase4Scene(
            GameTuningConfig tuning,
            ArtLibrary art,
            RegionConfig goldsand,
            DuneChunkConfig[] chunks,
            GameObject scuttlePrefab,
            GameObject pricklerPrefab,
            GameObject snatcherPrefab,
            GameObject dewPrefab,
            GameObject vfxPrefab,
            GameObject pipShotPrefab,
            GameObject kitePrefab)
        {
            BuildPhase2Scene(tuning, goldsand, chunks, scuttlePrefab, pricklerPrefab, dewPrefab);

            var cam = Camera.main;
            var poolManager = UnityEngine.Object.FindAnyObjectByType<PoolManager>();
            var terrainSys = UnityEngine.Object.FindAnyObjectByType<DuneTerrainSystem>();
            var tavi = UnityEngine.Object.FindAnyObjectByType<TaviController>();
            var mabel = UnityEngine.Object.FindAnyObjectByType<MabelController>();
            var spawner = UnityEngine.Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            var dewField = UnityEngine.Object.FindAnyObjectByType<DewFieldManager>();
            var runController = UnityEngine.Object.FindAnyObjectByType<GrayBoxRunController>();
            var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            var surfCam = cam != null ? cam.GetComponent<SurfCameraController>() : null;

            // Replace flat gray-box sky sprite with 4-layer Goldsand Sea ParallaxBackdropController.
            var oldSky = GameObject.Find("SkyBackdrop");
            if (oldSky != null) UnityEngine.Object.DestroyImmediate(oldSky);

            var parallaxGo = new GameObject("ParallaxBackdrop");
            var parallax = parallaxGo.AddComponent<ParallaxBackdropController>();
            parallax.Configure(cam, art);
            if (surfCam != null) surfCam.Configure(tavi, mabel, tuning, null);

            // Wire final ArtLibrary onto Tavi, Mabel, Spawner, and DewField.
            tavi.SetArtLibrary(art);
            mabel.SetArtLibrary(art);
            spawner.Configure(terrainSys, poolManager, scuttlePrefab, pricklerPrefab, snatcherPrefab, art);
            dewField.Configure(poolManager, dewPrefab, art);

            // 14 fps pooled VFX manager.
            var vfxGo = new GameObject("VfxManager");
            var vfx = vfxGo.AddComponent<VfxManager>();
            vfx.Configure(poolManager, art, vfxPrefab);

            // Pip auto-combat.
            var pipGo = new GameObject("PipCombatSystem");
            var pip = pipGo.AddComponent<PipCombatSystem>();
            pip.Configure(poolManager, pipShotPrefab);

            // Zero-pause 3-height Kite offers.
            var kiteGo = new GameObject("KiteOfferManager");
            var kites = kiteGo.AddComponent<KiteOfferManager>();
            kites.Configure(poolManager, art, kitePrefab);

            // Boss 1: The Toll Crab.
            var bossGo = new GameObject("Boss_TollCrab");
            bossGo.AddComponent<SpriteRenderer>();
            var boss = bossGo.AddComponent<TollCrabController>();
            boss.SetArtLibrary(art);

            // 3-piece Oasis set-piece (pool + palm + tent, zero outlines).
            var oasisRoot = new GameObject("OasisSetPiece");
            var poolSr = new GameObject("Pool").AddComponent<SpriteRenderer>();
            poolSr.transform.SetParent(oasisRoot.transform, false);
            poolSr.sprite = art.envOasisPool?.Length > 0 ? art.envOasisPool[0] : null;
            poolSr.sortingOrder = -10;
            var palmSr = new GameObject("Palm").AddComponent<SpriteRenderer>();
            palmSr.transform.SetParent(oasisRoot.transform, false);
            palmSr.transform.localPosition = WorldScale.MetersToWorld(-26f, 2f, 0f);
            palmSr.sprite = art.envOasisPalm?.Length > 0 ? art.envOasisPalm[0] : null;
            palmSr.sortingOrder = -9;
            var tentSr = new GameObject("Tent").AddComponent<SpriteRenderer>();
            tentSr.transform.SetParent(oasisRoot.transform, false);
            tentSr.transform.localPosition = WorldScale.MetersToWorld(28f, 2f, 0f);
            tentSr.sprite = art.envOasisTent;
            tentSr.sortingOrder = -9;
            oasisRoot.SetActive(false);

            // Boss bar, Danger right-edge mark, 1-frame Magenta hit border (bottom quarter clear).
            GameObject bBarRoot = null;
            Image bBarFill = null;
            TextMeshProUGUI bNameText = null;
            Image dangerImg = null;
            GameObject hitBorder = null;

            if (canvas != null)
            {
                bBarRoot = new GameObject("BossBar");
                bBarRoot.transform.SetParent(canvas.transform, false);
                var bg = bBarRoot.AddComponent<Image>();
                bg.sprite = art.uiBarFrame;
                bg.type = Image.Type.Sliced;
                bg.raycastTarget = false;
                var brt = bg.rectTransform;
                brt.anchorMin = new Vector2(0.12f, 1f);
                brt.anchorMax = new Vector2(0.88f, 1f);
                brt.pivot = new Vector2(0.5f, 1f);
                brt.anchoredPosition = new Vector2(0f, -108f);
                brt.sizeDelta = new Vector2(0f, 18f);

                var fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(bBarRoot.transform, false);
                bBarFill = fillGo.AddComponent<Image>();
                bBarFill.color = MiragePalette.HotMagenta;
                bBarFill.type = Image.Type.Filled;
                bBarFill.fillMethod = Image.FillMethod.Horizontal;
                bBarFill.fillAmount = 1f;
                bBarFill.raycastTarget = false;
                var frt = bBarFill.rectTransform;
                frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
                frt.offsetMin = new Vector2(3f, 3f); frt.offsetMax = new Vector2(-3f, -3f);

                var nameGo = new GameObject("Name");
                nameGo.transform.SetParent(bBarRoot.transform, false);
                bNameText = nameGo.AddComponent<TextMeshProUGUI>();
                bNameText.fontSize = 14;
                bNameText.color = MiragePalette.BoneWhite;
                bNameText.alignment = TextAlignmentOptions.Center;
                bNameText.raycastTarget = false;
                var nrt = bNameText.rectTransform;
                nrt.anchorMin = new Vector2(0f, 1f); nrt.anchorMax = new Vector2(1f, 1f);
                nrt.pivot = new Vector2(0.5f, 0f);
                nrt.anchoredPosition = new Vector2(0f, 2f);
                nrt.sizeDelta = new Vector2(0f, 20f);
                bBarRoot.SetActive(false);

                var dangerGo = new GameObject("DangerEdgeMark");
                dangerGo.transform.SetParent(canvas.transform, false);
                dangerImg = dangerGo.AddComponent<Image>();
                dangerImg.sprite = art.dangerEdgeMark;
                dangerImg.raycastTarget = false;
                dangerImg.enabled = false;
                var drt = dangerImg.rectTransform;
                drt.anchorMin = new Vector2(1f, 0.48f); drt.anchorMax = new Vector2(1f, 0.48f);
                drt.pivot = new Vector2(1f, 0.5f);
                drt.anchoredPosition = new Vector2(-8f, 0f);
                drt.sizeDelta = new Vector2(24f, 32f);

                // 1-frame magenta hit border (four thin edge strips, zero full-screen wash).
                hitBorder = new GameObject("HitFlashBorder");
                hitBorder.transform.SetParent(canvas.transform, false);
                var hrt = hitBorder.AddComponent<RectTransform>();
                hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
                hrt.offsetMin = Vector2.zero; hrt.offsetMax = Vector2.zero;
                CreateEdgeStrip(hitBorder.transform, "Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -8), Vector2.zero);
                CreateEdgeStrip(hitBorder.transform, "Bottom", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 8));
                CreateEdgeStrip(hitBorder.transform, "Left", new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(8, 0));
                CreateEdgeStrip(hitBorder.transform, "Right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-8, 0), Vector2.zero);
                hitBorder.SetActive(false);
            }

            // Re-wire GoldenHourFlare on Phase 4 parallax controller.
            var existingRideBar = GameObject.Find("WormRideBar");
            var existingRideFill = existingRideBar != null ? existingRideBar.transform.Find("Fill")?.GetComponent<Image>() : null;
            var existingCallout = GameObject.Find("CalloutText")?.GetComponent<TextMeshProUGUI>();
            var existingShadow = GameObject.Find("TeethShadowOverlay");
            var existingOasisSr = GameObject.Find("OasisMarker")?.GetComponent<SpriteRenderer>();
            var existingScarf = UnityEngine.Object.FindAnyObjectByType<FlowScarfRenderer>();

            runController.ConfigurePhase2(existingScarf, dewField, existingOasisSr, parallax.GoldenHourFlare, existingShadow, existingRideBar, existingRideFill, existingCallout);
            runController.ConfigurePhase4(art, vfx, pip, kites, boss, oasisRoot, bBarRoot, bBarFill, bNameText, dangerImg, hitBorder);
            EditorUtility.SetDirty(runController);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        }

        private static void CreateEdgeStrip(Transform parent, string name, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = MiragePalette.HotMagenta;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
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
