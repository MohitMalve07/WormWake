using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace WormWake.Editor
{
    /// <summary>
    /// Idempotent importer reading Assets/Art/asset_manifest.json, enforcing Point/Uncompressed/
    /// No-Mipmap/16-PPU pixel settings, slicing spritesheets and 9-slice borders via
    /// ISpriteEditorDataProvider with mandatory ISpriteFrameEditCapability checks, and populating
    /// Assets/Data/ArtLibrary.asset.
    /// </summary>
    public static class WormWakeAssetImporter
    {
        public const string ManifestPath = "Assets/Art/asset_manifest.json";
        public const string ArtLibraryPath = "Assets/Data/ArtLibrary.asset";

        [Serializable]
        private class ManifestDoc
        {
            public ManifestEntry[] assets;
        }

        [Serializable]
        private class ManifestEntry
        {
            public string id;
            public string relPath;
            public string category;
            public string atlasGroup;
            public bool excludeFromAtlas;
            public int width;
            public int height;
            public int frameWidth;
            public int frameHeight;
            public int cols;
            public int rows;
            public int frameCount;
            public string tileable;
            public string pivot;
            public int[] border;
            public int ppu;
        }

        public static ArtLibrary ConfigureAllAssetsAndBuildArtLibrary()
        {
            if (!File.Exists(ManifestPath))
                throw new FileNotFoundException($"Missing asset manifest at {ManifestPath}");

            var doc = JsonUtility.FromJson<ManifestDoc>(File.ReadAllText(ManifestPath));
            if (doc?.assets == null || doc.assets.Length == 0)
                throw new InvalidOperationException("Manifest contains no assets.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var factory = new SpriteDataProviderFactories();
            factory.Init();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var entry in doc.assets)
                {
                    ConfigureTexture(entry, factory);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            if (!AssetDatabase.IsValidFolder("Assets/Data"))
                AssetDatabase.CreateFolder("Assets", "Data");

            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(ArtLibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(lib, ArtLibraryPath);
            }

            PopulateArtLibrary(lib);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[WormWakeAssetImporter] Imported {doc.assets.Length} PNG assets and updated {ArtLibraryPath}.");
            return lib;
        }

        private static void ConfigureTexture(ManifestEntry e, SpriteDataProviderFactories factory)
        {
            var importer = AssetImporter.GetAtPath(e.relPath) as TextureImporter;
            if (importer == null) return;

            bool isMulti = e.cols * e.rows > 1;
            bool hasBorder = e.border != null && e.border.Length == 4;
            bool isRepeat = e.tileable == "horizontal" || e.tileable == "vertical";
            int ppu = e.ppu > 0 ? e.ppu : 16;

            // The middle of an odd-sized frame is half a pixel off the grid, so put the pivot on a whole pixel.
            const SpriteAlignment alignment = SpriteAlignment.Custom;
            var pivot = new Vector2(
                (e.frameWidth / 2) / (float)e.frameWidth,
                e.pivot == "bottom" ? 0f : (e.frameHeight / 2) / (float)e.frameHeight);
            Vector4 borderVec = hasBorder
                ? new Vector4(e.border[0], e.border[1], e.border[2], e.border[3])
                : Vector4.zero;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = isMulti ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = ppu;
            importer.wrapMode = isRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteExtrude = 0;
            settings.spriteAlignment = (int)alignment;
            settings.spritePivot = pivot;
            if (hasBorder) settings.spriteBorder = borderVec;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();

            if (!isMulti && !hasBorder) return;

            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null) return;
            dataProvider.InitSpriteEditorDataProvider();

            var editCap = dataProvider.GetDataProvider<ISpriteFrameEditCapability>();
            if (editCap == null)
            {
                throw new InvalidOperationException($"ISpriteFrameEditCapability unsupported for {e.relPath}.");
            }
            var cap = editCap.GetEditCapability();

            if (isMulti)
            {
                if (!cap.HasCapability(EEditCapability.CreateAndDeleteSprite) ||
                    !cap.HasCapability(EEditCapability.EditSpriteRect) ||
                    !cap.HasCapability(EEditCapability.EditSpriteName) ||
                    !cap.HasCapability(EEditCapability.EditPivot))
                {
                    throw new InvalidOperationException($"Required Sprite Editor capabilities missing for {e.relPath}.");
                }

                var knownIds = new Dictionary<string, GUID>();
                foreach (var old in dataProvider.GetSpriteRects())
                    knownIds[old.name] = old.spriteID;

                bool canEditBorder = hasBorder && cap.HasCapability(EEditCapability.EditBorder);
                var rects = new List<SpriteRect>(e.frameCount);
                int idx = 0;
                for (int r = 0; r < e.rows; r++)
                {
                    for (int c = 0; c < e.cols; c++)
                    {
                        if (idx >= e.frameCount) break;
                        int y = e.height - (r + 1) * e.frameHeight;
                        int x = c * e.frameWidth;
                        string name = $"{e.id}_{idx + 1:00}";
                        var sr = new SpriteRect
                        {
                            name = name,
                            rect = new Rect(x, y, e.frameWidth, e.frameHeight),
                            alignment = alignment,
                            pivot = pivot,
                            spriteID = knownIds.TryGetValue(name, out GUID existing) ? existing : GUID.Generate()
                        };
                        if (canEditBorder) sr.border = borderVec;
                        rects.Add(sr);
                        idx++;
                    }
                }

                dataProvider.SetSpriteRects(rects.ToArray());
                dataProvider.Apply();
                importer.SaveAndReimport();
            }
            else if (hasBorder)
            {
                if (!cap.HasCapability(EEditCapability.EditBorder))
                {
                    throw new InvalidOperationException($"EditBorder capability missing for {e.relPath}.");
                }

                var rects = dataProvider.GetSpriteRects();
                if (rects != null && rects.Length > 0)
                {
                    rects[0].border = borderVec;
                    dataProvider.SetSpriteRects(rects);
                    dataProvider.Apply();
                    importer.SaveAndReimport();
                }
            }
        }

        private static Sprite LoadSingle(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj is Sprite sp) return sp;
            return null;
        }

        private static Sprite[] LoadSheet(string path)
        {
            var list = new List<Sprite>();
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj is Sprite sp) list.Add(sp);

            list.Sort((a, b) => ParseSuffixIndex(a.name).CompareTo(ParseSuffixIndex(b.name)));
            return list.ToArray();
        }

        private static int ParseSuffixIndex(string name)
        {
            int idx = name.LastIndexOf('_');
            if (idx >= 0 && int.TryParse(name.Substring(idx + 1), out int n)) return n;
            return 0;
        }

        private static void PopulateArtLibrary(ArtLibrary lib)
        {
            // Characters
            lib.taviRiding = LoadSheet("Assets/Art/Characters/tavi_riding.png");
            lib.taviDiving = LoadSheet("Assets/Art/Characters/tavi_diving.png");
            lib.taviCheering = LoadSheet("Assets/Art/Characters/tavi_cheering.png");
            lib.taviHurt = LoadSheet("Assets/Art/Characters/tavi_hurt.png");
            lib.taviStuck = LoadSheet("Assets/Art/Characters/tavi_stuck.png");
            lib.pipIdle = LoadSheet("Assets/Art/Characters/pip_idle.png");
            lib.pipShooting = LoadSheet("Assets/Art/Characters/pip_shooting.png");
            lib.pipScared = LoadSheet("Assets/Art/Characters/pip_scared.png");
            // Five tilts per board, in BoardType order.
            lib.boardTilts = new[] { "mabels_scale", "tea_tray", "church_door", "tuning_fork", "crocodile" }
                .SelectMany(b => LoadSheet($"Assets/Art/Characters/board_{b}.png")).ToArray();

            // Mabel
            lib.mabelHeadFrames = LoadSheet("Assets/Art/Mabel/mabel_head.png");
            lib.mabelRingAngles = LoadSheet("Assets/Art/Mabel/mabel_ring.png");
            lib.mabelTail = LoadSingle("Assets/Art/Mabel/mabel_tail.png");
            lib.mabelThorns = LoadSheet("Assets/Art/Mabel/mabel_thorn.png");

            // Enemies
            lib.enemyScuttle = LoadSheet("Assets/Art/Enemies/enemy_scuttle.png");
            lib.enemyPrickler = LoadSheet("Assets/Art/Enemies/enemy_prickler.png");
            lib.enemySnatcher = LoadSheet("Assets/Art/Enemies/enemy_snatcher.png");

            // Boss 1: The Toll Crab
            lib.bossTollCrabIdle = LoadSheet("Assets/Art/Bosses/boss_tollcrab_idle.png");
            lib.bossTollCrabClaw = LoadSheet("Assets/Art/Bosses/boss_tollcrab_claw.png");
            lib.bossTollCrabCracks = LoadSheet("Assets/Art/Bosses/boss_tollcrab_cracks.png");
            lib.bossTollCrabDefeat = LoadSheet("Assets/Art/Bosses/boss_tollcrab_defeat.png");

            // Pickups & Relics
            lib.dewFrames = LoadSheet("Assets/Art/Pickups/pickup_dew.png");
            lib.dewSprite = lib.dewFrames.Length > 0 ? lib.dewFrames[0] : null;
            var canteens = LoadSheet("Assets/Art/Pickups/pickup_canteen.png");
            lib.canteenFull = canteens.Length > 0 ? canteens[0] : null;
            lib.canteenEmpty = canteens.Length > 1 ? canteens[1] : null;
            lib.kiteSprites = LoadSheet("Assets/Art/Pickups/kite_base.png");
            lib.kiteBadges = LoadSheet("Assets/Art/Pickups/kite_badges.png");

            string[] relicIds =
            {
                "relic_anchor", "relic_compass", "relic_spyglass", "relic_helm", "relic_bottle", "relic_bell",
                "relic_teapot", "relic_kettle", "relic_ladle", "relic_mug", "relic_clock", "relic_spoon"
            };
            lib.relicSprites = new Sprite[relicIds.Length];
            for (int i = 0; i < relicIds.Length; i++)
                lib.relicSprites[i] = LoadSingle($"Assets/Art/Relics/{relicIds[i]}.png");

            // VFX
            lib.fxClean = LoadSheet("Assets/Art/VFX/fx_clean.png");
            lib.fxSlam = LoadSheet("Assets/Art/VFX/fx_slam.png");
            lib.fxWormRide = LoadSheet("Assets/Art/VFX/fx_worm_ride.png");
            lib.fxBite = LoadSheet("Assets/Art/VFX/fx_bite.png");
            lib.fxDew = LoadSheet("Assets/Art/VFX/fx_dew.png");
            lib.fxFacePlant = LoadSheet("Assets/Art/VFX/fx_face_plant.png");
            lib.fxMabelWake = LoadSheet("Assets/Art/VFX/fx_mabel_wake.png");

            // Goldsand Sea Environment & Oasis
            lib.envGoldsandSky = LoadSingle("Assets/Art/Environments/GoldsandSea/env_goldsand_sky.png");
            lib.envGoldsandSun = LoadSingle("Assets/Art/Environments/GoldsandSea/env_goldsand_sun.png");
            lib.envGoldsandMesaFar = LoadSingle("Assets/Art/Environments/GoldsandSea/env_goldsand_mesa_far.png");
            lib.envGoldsandMesaNear = LoadSingle("Assets/Art/Environments/GoldsandSea/env_goldsand_mesa_near.png");
            lib.envGoldsandDust = LoadSingle("Assets/Art/Environments/GoldsandSea/env_goldsand_dust.png");
            lib.envOasisPool = LoadSheet("Assets/Art/Environments/GoldsandSea/env_oasis_pool.png");
            lib.envOasisPalm = LoadSheet("Assets/Art/Environments/GoldsandSea/env_oasis_palm.png");
            lib.envOasisTent = LoadSingle("Assets/Art/Environments/GoldsandSea/env_oasis_tent.png");

            // UI, Font & Last Well
            lib.uiFont5x7 = LoadSheet("Assets/Art/UI/ui_font_5x7.png");
            lib.uiPanelDark = LoadSingle("Assets/Art/UI/ui_panel_dark.png");
            lib.uiButtonCyan = LoadSheet("Assets/Art/UI/ui_button_cyan.png");
            lib.uiButtonViolet = LoadSheet("Assets/Art/UI/ui_button_violet.png");
            lib.uiBarFrame = LoadSingle("Assets/Art/UI/ui_bar_frame.png");
            lib.uiBarFill = LoadSheet("Assets/Art/UI/ui_bar_fill.png");
            lib.uiIcons = LoadSheet("Assets/Art/UI/ui_icons.png");
            lib.uiRow = LoadSheet("Assets/Art/UI/ui_row.png");
            lib.uiNiche = LoadSheet("Assets/Art/UI/ui_niche.png");
            lib.uiToggle = LoadSheet("Assets/Art/UI/ui_toggle.png");
            lib.uiSilhouette = AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/UI/UiSilhouette.mat");
            lib.uiDangerMark = LoadSheet("Assets/Art/UI/ui_danger_mark.png");
            lib.dangerEdgeMark = lib.uiDangerMark.Length > 0 ? lib.uiDangerMark[0] : null;
            lib.uiMabelPips = LoadSheet("Assets/Art/UI/ui_mabel_pips.png");
            lib.uiLogoWormWake = LoadSingle("Assets/Art/UI/ui_logo_wormwake.png");
            lib.uiLastWellMenuBg = LoadSingle("Assets/Art/UI/ui_lastwell_menu_bg.png");

            // Phase 8 — Remaining 4 enemies + Potshot projectile
            lib.enemyTumbler = LoadSheet("Assets/Art/Enemies/enemy_tumbler.png");
            lib.enemyFinback = LoadSheet("Assets/Art/Enemies/enemy_finback.png");
            lib.enemyPotshot = LoadSheet("Assets/Art/Enemies/enemy_potshot.png");
            lib.enemySinker = LoadSheet("Assets/Art/Enemies/enemy_sinker.png");
            lib.projPotshot = LoadSheet("Assets/Art/Enemies/proj_potshot.png");

            // Phase 8 — Boss 2 (Kite Baron) & Boss 3 (Mabel 3-Thorn)
            lib.bossKiteBaronIdle = LoadSheet("Assets/Art/Bosses/boss_kitebaron_idle.png");
            lib.bossKiteBaronWarn = LoadSheet("Assets/Art/Bosses/boss_kitebaron_warn.png");
            lib.bossKiteBaronKnots = LoadSheet("Assets/Art/Bosses/boss_kitebaron_knots.png");
            lib.bossKiteBaronDefeat = LoadSheet("Assets/Art/Bosses/boss_kitebaron_defeat.png");
            lib.bossMabelThorns = LoadSheet("Assets/Art/Bosses/boss_mabel_thorns.png");

            // Phase 8 — Remaining 4 Kite badges & Museum Thorn Wing
            lib.kiteBadgesPhase8 = LoadSheet("Assets/Art/Pickups/kite_badges_p8.png");
            lib.uiThornWing = LoadSingle("Assets/Art/UI/ui_thorn_wing.png");

            // Phase 8 — Full 60 Relics (preserving relicSprites[12] for Phase 3 tests)
            var allRelicList = new List<Sprite>(60);
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Art/Relics" }))
            {
                var sp = LoadSingle(AssetDatabase.GUIDToAssetPath(guid));
                if (sp != null) allRelicList.Add(sp);
            }
            allRelicList.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            lib.relicSpritesAll = allRelicList.ToArray();

            // Phase 8 — 3 New Region Environments
            lib.envSaltMirrorSky = LoadSingle("Assets/Art/Environments/SaltMirror/env_salt_sky.png");
            lib.envSaltMirrorMesaFar = LoadSingle("Assets/Art/Environments/SaltMirror/env_salt_mesa_far.png");
            lib.envSaltMirrorMesaNear = LoadSingle("Assets/Art/Environments/SaltMirror/env_salt_mesa_near.png");
            lib.envSaltMirrorDust = LoadSingle("Assets/Art/Environments/SaltMirror/env_salt_dust.png");

            lib.envSunkenCitySky = LoadSingle("Assets/Art/Environments/SunkenCity/env_city_sky.png");
            lib.envSunkenCityMesaFar = LoadSingle("Assets/Art/Environments/SunkenCity/env_city_mesa_far.png");
            lib.envSunkenCityMesaNear = LoadSingle("Assets/Art/Environments/SunkenCity/env_city_mesa_near.png");
            lib.envSunkenCityDust = LoadSingle("Assets/Art/Environments/SunkenCity/env_city_dust.png");

            lib.envBlackGlassSky = LoadSingle("Assets/Art/Environments/BlackGlass/env_glass_sky.png");
            lib.envBlackGlassMesaFar = LoadSingle("Assets/Art/Environments/BlackGlass/env_glass_mesa_far.png");
            lib.envBlackGlassMesaNear = LoadSingle("Assets/Art/Environments/BlackGlass/env_glass_mesa_near.png");
            lib.envBlackGlassDust = LoadSingle("Assets/Art/Environments/BlackGlass/env_glass_dust.png");
        }
    }
}
