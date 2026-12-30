// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:PREBUILD]
// Built-in SpriteAtlas V2 prebuild generator for WormWake (Option A: includeInBuild = true).
// Packs Shared and GoldsandSea sprites per Art Bible p. 11 while excluding repeating parallax
// layers and full-screen menu backdrops.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace WormWake.Editor
{
    public class WormWakeSpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        public const string SharedAtlasPath = "Assets/Atlases/WormWake_Shared.spriteatlasv2";
        public const string GoldsandSeaAtlasPath = "Assets/Atlases/WormWake_GoldsandSea.spriteatlasv2";
        public const string SaltMirrorAtlasPath = "Assets/Atlases/WormWake_SaltMirror.spriteatlasv2";
        public const string SunkenCityAtlasPath = "Assets/Atlases/WormWake_SunkenCity.spriteatlasv2";
        public const string BlackGlassAtlasPath = "Assets/Atlases/WormWake_BlackGlass.spriteatlasv2";

        [Serializable]
        private class ManifestDoc
        {
            public ManifestEntry[] assets;
        }

        [Serializable]
        private class ManifestEntry
        {
            public string relPath;
            public string atlasGroup;
            public bool excludeFromAtlas;
        }

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            GenerateAllAtlases();
        }

        public static void GenerateAllAtlases()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            if (!AssetDatabase.IsValidFolder("Assets/Atlases"))
                AssetDatabase.CreateFolder("Assets", "Atlases");

            if (!File.Exists(WormWakeAssetImporter.ManifestPath))
            {
                Debug.LogWarning($"[WormWakeSpriteAtlas] Manifest not found at {WormWakeAssetImporter.ManifestPath}");
                return;
            }

            var doc = JsonUtility.FromJson<ManifestDoc>(File.ReadAllText(WormWakeAssetImporter.ManifestPath));
            var sharedSprites = new List<UnityEngine.Object>();
            var goldsandSprites = new List<UnityEngine.Object>();
            var saltSprites = new List<UnityEngine.Object>();
            var citySprites = new List<UnityEngine.Object>();
            var glassSprites = new List<UnityEngine.Object>();

            if (doc?.assets != null)
            {
                foreach (var entry in doc.assets)
                {
                    if (entry.excludeFromAtlas) continue;
                    if (string.IsNullOrEmpty(entry.relPath) || !entry.relPath.StartsWith("Assets/")) continue;

                    List<UnityEngine.Object> target;
                    switch (entry.atlasGroup)
                    {
                        case "GoldsandSea": target = goldsandSprites; break;
                        case "SaltMirror": target = saltSprites; break;
                        case "SunkenCity": target = citySprites; break;
                        case "BlackGlass": target = glassSprites; break;
                        default: target = sharedSprites; break;
                    }
                    foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(entry.relPath))
                    {
                        if (obj is Sprite sp) target.Add(sp);
                    }
                }
            }

            BuildAtlas(SharedAtlasPath, sharedSprites.ToArray(), includeInBuild: true);
            BuildAtlas(GoldsandSeaAtlasPath, goldsandSprites.ToArray(), includeInBuild: true);
            BuildAtlas(SaltMirrorAtlasPath, saltSprites.ToArray(), includeInBuild: true);
            BuildAtlas(SunkenCityAtlasPath, citySprites.ToArray(), includeInBuild: true);
            BuildAtlas(BlackGlassAtlasPath, glassSprites.ToArray(), includeInBuild: true);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void BuildAtlas(string atlasPath, UnityEngine.Object[] sprites, bool includeInBuild)
        {
            if (sprites == null || sprites.Length == 0)
            {
                Debug.LogWarning($"[WormWakeSpriteAtlas] No packable sprites for {atlasPath}");
                return;
            }

            SpriteAtlasAsset atlasAsset;
            if (File.Exists(atlasPath))
            {
                atlasAsset = SpriteAtlasAsset.Load(atlasPath);
                var runtimeAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                if (runtimeAtlas != null)
                {
                    var old = runtimeAtlas.GetPackables();
                    if (old != null && old.Length > 0) atlasAsset.Remove(old);
                }
            }
            else
            {
                atlasAsset = new SpriteAtlasAsset();
                string dir = Path.GetDirectoryName(atlasPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
            }

            atlasAsset.Add(sprites);
            SpriteAtlasAsset.Save(atlasAsset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath);

            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer != null)
            {
                var tex = importer.textureSettings;
                tex.filterMode = FilterMode.Point;
                tex.generateMipMaps = false;
                tex.readable = false;
                tex.sRGB = true;
                tex.anisoLevel = 1;
                importer.textureSettings = tex;

                var pack = importer.packingSettings;
                pack.padding = 4;
                pack.enableTightPacking = false;
                pack.enableRotation = false;
                pack.enableAlphaDilation = false;
                importer.packingSettings = pack;

                SetPlatformSettings(importer, "Android", TextureImporterFormat.RGBA32);
                SetPlatformSettings(importer, "iPhone", TextureImporterFormat.RGBA32);
                SetPlatformSettings(importer, "Standalone", TextureImporterFormat.RGBA32);

                importer.includeInBuild = includeInBuild;
                importer.SaveAndReimport();
            }

            Debug.Log($"[WormWakeSpriteAtlas] Built {atlasPath} with {sprites.Length} sprites (includeInBuild={includeInBuild}).");
        }

        private static void SetPlatformSettings(SpriteAtlasImporter importer, string platformName, TextureImporterFormat format)
        {
            var settings = new TextureImporterPlatformSettings
            {
                name = platformName,
                overridden = true,
                maxTextureSize = 2048,
                format = format,
                textureCompression = TextureImporterCompression.Uncompressed
            };
            importer.SetPlatformSettings(settings);
        }
    }
}
