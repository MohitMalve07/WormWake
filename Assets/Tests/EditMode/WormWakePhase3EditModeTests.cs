using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace WormWake.Tests
{
    public class WormWakePhase3EditModeTests
    {
        [System.Serializable]
        private class ManifestDoc
        {
            public ManifestEntry[] assets;
        }

        [System.Serializable]
        private class ManifestEntry
        {
            public string id;
            public string relPath;
            public string status;
        }

        [Test]
        public void AssetManifest_AllFirstBatchPngsExistAndPassedValidation()
        {
            const string manifestPath = "Assets/Art/asset_manifest.json";
            Assert.IsTrue(File.Exists(manifestPath), "Assets/Art/asset_manifest.json must exist.");

            var doc = JsonUtility.FromJson<ManifestDoc>(File.ReadAllText(manifestPath));
            Assert.IsNotNull(doc?.assets);
            Assert.GreaterOrEqual(doc.assets.Length, 60);

            foreach (var entry in doc.assets)
            {
                Assert.IsTrue(File.Exists(entry.relPath), $"Missing PNG: {entry.relPath}");
                Assert.AreEqual("validated", entry.status, $"Asset failed validation: {entry.id}");
            }
        }

        [Test]
        public void ArtLibrary_AllGoldsandSeaFirstBatchSpritesPopulated()
        {
            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            Assert.IsNotNull(lib);

            // Tavi 16f, Pip 6f, Board 5f
            Assert.AreEqual(4, lib.taviRiding.Length);
            Assert.AreEqual(2, lib.taviDiving.Length);
            Assert.AreEqual(4, lib.taviCheering.Length);
            Assert.AreEqual(2, lib.taviHurt.Length);
            Assert.AreEqual(4, lib.taviStuck.Length);
            Assert.AreEqual(2, lib.pipIdle.Length);
            Assert.AreEqual(2, lib.pipShooting.Length);
            Assert.AreEqual(2, lib.pipScared.Length);
            Assert.AreEqual(25, lib.boardTilts.Length);

            // Mabel
            Assert.AreEqual(12, lib.mabelHeadFrames.Length);
            Assert.AreEqual(8, lib.mabelRingAngles.Length);
            Assert.IsNotNull(lib.mabelTail);
            Assert.AreEqual(2, lib.mabelThorns.Length);

            // Enemies & Toll Crab
            Assert.AreEqual(6, lib.enemyScuttle.Length);
            Assert.AreEqual(6, lib.enemyPrickler.Length);
            Assert.AreEqual(6, lib.enemySnatcher.Length);
            Assert.AreEqual(4, lib.bossTollCrabIdle.Length);
            Assert.AreEqual(8, lib.bossTollCrabClaw.Length);
            Assert.AreEqual(12, lib.bossTollCrabCracks.Length);
            Assert.AreEqual(2, lib.bossTollCrabDefeat.Length);

            // Pickups, Kites & 12 Relics
            Assert.IsNotNull(lib.dewSprite);
            Assert.IsNotNull(lib.canteenFull);
            Assert.IsNotNull(lib.canteenEmpty);
            Assert.AreEqual(2, lib.kiteSprites.Length);
            Assert.AreEqual(6, lib.kiteBadges.Length);
            Assert.AreEqual(12, lib.relicSprites.Length);
            foreach (var r in lib.relicSprites) Assert.IsNotNull(r);

            // 7 VFX strips
            Assert.AreEqual(5, lib.fxClean.Length);
            Assert.AreEqual(6, lib.fxSlam.Length);
            Assert.AreEqual(5, lib.fxWormRide.Length);
            Assert.AreEqual(5, lib.fxBite.Length);
            Assert.AreEqual(5, lib.fxDew.Length);
            Assert.AreEqual(5, lib.fxFacePlant.Length);
            Assert.AreEqual(4, lib.fxMabelWake.Length);

            // Environment, Oasis, UI & Last Well
            Assert.IsNotNull(lib.envGoldsandSky);
            Assert.IsNotNull(lib.envGoldsandSun);
            Assert.IsNotNull(lib.envGoldsandMesaFar);
            Assert.IsNotNull(lib.envGoldsandMesaNear);
            Assert.IsNotNull(lib.envGoldsandDust);
            Assert.AreEqual(2, lib.envOasisPool.Length);
            Assert.AreEqual(2, lib.envOasisPalm.Length);
            Assert.IsNotNull(lib.envOasisTent);
            Assert.AreEqual(43, lib.uiFont5x7.Length);
            Assert.IsNotNull(lib.uiPanelDark);
            Assert.AreEqual(3, lib.uiButtonCyan.Length);
            Assert.AreEqual(3, lib.uiButtonViolet.Length);
            Assert.IsNotNull(lib.uiBarFrame);
            Assert.AreEqual(3, lib.uiBarFill.Length);
            Assert.IsNotNull(lib.dangerEdgeMark);
            Assert.AreEqual(3, lib.uiMabelPips.Length);
            Assert.IsNotNull(lib.uiLogoWormWake);
            Assert.IsNotNull(lib.uiLastWellMenuBg);
        }

        [Test]
        public void ArtTextures_EnforcePointFilterUncompressedNoMipmaps16Ppu()
        {
            var doc = JsonUtility.FromJson<ManifestDoc>(File.ReadAllText("Assets/Art/asset_manifest.json"));
            foreach (var entry in doc.assets)
            {
                var importer = AssetImporter.GetAtPath(entry.relPath) as TextureImporter;
                Assert.IsNotNull(importer, $"TextureImporter missing for {entry.relPath}");
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, entry.relPath);
                Assert.AreEqual(FilterMode.Point, importer.filterMode, entry.relPath);
                Assert.IsFalse(importer.mipmapEnabled, entry.relPath);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, entry.relPath);
                Assert.AreEqual(16f, importer.spritePixelsPerUnit, 0.01f, entry.relPath);
            }
        }

        [Test]
        public void SpriteAtlases_SharedAndGoldsandSeaPackCleanlyWithValidSpriteCounts()
        {
            Assert.AreEqual(SpritePackerMode.SpriteAtlasV2, EditorSettings.spritePackerMode);

            var shared = AssetDatabase.LoadAssetAtPath<SpriteAtlas>("Assets/Atlases/WormWake_Shared.spriteatlasv2");
            var goldsand = AssetDatabase.LoadAssetAtPath<SpriteAtlas>("Assets/Atlases/WormWake_GoldsandSea.spriteatlasv2");
            Assert.IsNotNull(shared);
            Assert.IsNotNull(goldsand);

            SpriteAtlasUtility.PackAtlases(new[] { shared, goldsand }, EditorUserBuildSettings.activeBuildTarget, false);

            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            Assert.Greater(shared.spriteCount, 0, "Shared atlas must pack sprites.");
            Assert.Greater(goldsand.spriteCount, 0, "GoldsandSea atlas must pack sprites.");
            Assert.IsTrue(shared.CanBindTo(lib.taviRiding[0]), "Shared atlas must bind Tavi sprite.");
            Assert.IsTrue(goldsand.CanBindTo(lib.bossTollCrabIdle[0]), "GoldsandSea atlas must bind Toll Crab sprite.");
        }
    }
}
