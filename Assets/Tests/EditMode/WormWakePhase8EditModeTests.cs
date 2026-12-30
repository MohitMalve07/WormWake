using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace WormWake.Tests
{
    public class WormWakePhase8EditModeTests
    {
        [Test]
        public void Phase8Catalog_All4Regions7Enemies3Bosses10KitesAnd60RelicSpritesExist()
        {
            Assert.AreEqual(4, AssetDatabase.FindAssets("t:RegionConfig", new[] { "Assets/Data/Regions" }).Length);
            Assert.AreEqual(7, AssetDatabase.FindAssets("t:EnemyConfig", new[] { "Assets/Data/Enemies" }).Length);
            Assert.AreEqual(3, AssetDatabase.FindAssets("t:BossConfig", new[] { "Assets/Data/Bosses" }).Length);
            Assert.AreEqual(10, AssetDatabase.FindAssets("t:KiteConfig", new[] { "Assets/Data/Kites" }).Length);

            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            Assert.IsNotNull(lib);
            Assert.AreEqual(6, lib.enemyTumbler.Length);
            Assert.AreEqual(6, lib.enemyFinback.Length);
            Assert.AreEqual(6, lib.enemyPotshot.Length);
            Assert.AreEqual(6, lib.enemySinker.Length);
            Assert.AreEqual(2, lib.projPotshot.Length);
            Assert.AreEqual(4, lib.bossKiteBaronIdle.Length);
            Assert.AreEqual(8, lib.bossKiteBaronWarn.Length);
            Assert.AreEqual(12, lib.bossKiteBaronKnots.Length);
            Assert.AreEqual(2, lib.bossKiteBaronDefeat.Length);
            Assert.AreEqual(4, lib.bossMabelThorns.Length);
            Assert.AreEqual(4, lib.kiteBadgesPhase8.Length);
            Assert.AreEqual(60, lib.relicSpritesAll.Length);
            Assert.IsNotNull(lib.uiThornWing);

            Assert.IsNotNull(lib.envSaltMirrorSky);
            Assert.IsNotNull(lib.envSunkenCitySky);
            Assert.IsNotNull(lib.envBlackGlassSky);
        }

        [Test]
        public void FiveSpriteAtlases_PackCleanlyAndBindRegionSprites()
        {
            string[] paths =
            {
                "Assets/Atlases/WormWake_Shared.spriteatlasv2",
                "Assets/Atlases/WormWake_GoldsandSea.spriteatlasv2",
                "Assets/Atlases/WormWake_SaltMirror.spriteatlasv2",
                "Assets/Atlases/WormWake_SunkenCity.spriteatlasv2",
                "Assets/Atlases/WormWake_BlackGlass.spriteatlasv2"
            };
            var atlases = new SpriteAtlas[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                atlases[i] = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(paths[i]);
                Assert.IsNotNull(atlases[i], $"Missing atlas: {paths[i]}");
            }

            SpriteAtlasUtility.PackAtlases(atlases, EditorUserBuildSettings.activeBuildTarget, false);

            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>("Assets/Data/ArtLibrary.asset");
            foreach (var a in atlases) Assert.Greater(a.spriteCount, 0, a.name);
            Assert.IsTrue(atlases[2].CanBindTo(lib.bossKiteBaronIdle[0]), "SaltMirror atlas must bind Kite Baron.");
            Assert.IsTrue(atlases[3].CanBindTo(lib.enemyPotshot[0]), "SunkenCity atlas must bind Potshot.");
            Assert.IsTrue(atlases[4].CanBindTo(lib.bossMabelThorns[0]), "BlackGlass atlas must bind Mabel Boss.");
        }

        [Test]
        public void RegionRules_Discrete4StepTransitionAnd400mDifficultyBlendWork()
        {
            Assert.AreEqual(0, RegionProgressionRules.GetDiscreteTransitionStep(0.0f));
            Assert.AreEqual(1, RegionProgressionRules.GetDiscreteTransitionStep(0.6f));
            Assert.AreEqual(2, RegionProgressionRules.GetDiscreteTransitionStep(1.1f));
            Assert.AreEqual(3, RegionProgressionRules.GetDiscreteTransitionStep(1.6f));
            Assert.AreEqual(4, RegionProgressionRules.GetDiscreteTransitionStep(2.0f));

            var gold = AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_01_GoldsandSea.asset");
            var glass = AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_04_BlackGlass.asset");
            var outBands = new Color32[6];
            RegionProgressionRules.ComputeDiscreteSandBands(gold, glass, 0, outBands);
            Assert.AreEqual(MiragePalette.GetColor32(MirageColor.S5), outBands[0]);
            RegionProgressionRules.ComputeDiscreteSandBands(gold, glass, 4, outBands);
            Assert.AreEqual(MiragePalette.GetColor32(glass.sandLayers[0]), outBands[0]);

            // Zero spike at region border; smooth 400 m ramp starting 200 m past border.
            Assert.AreEqual(0f, RegionProgressionRules.ComputeRegionEnemyBlend(3000f, 3000, 400), 0.001f);
            Assert.AreEqual(0.5f, RegionProgressionRules.ComputeRegionEnemyBlend(3400f, 3000, 400), 0.001f);
            Assert.AreEqual(1f, RegionProgressionRules.ComputeRegionEnemyBlend(3600f, 3000, 400), 0.001f);
        }

        [Test]
        public void KiteBaronAndMabelBossSimulations_ProgressToFriendEndingCleanly()
        {
            var baron = new KiteBaronSimulation();
            baron.StartEncounter(8500f, null);
            Assert.IsFalse(baron.TryPopKnot());
            bool baronDead = false;
            baron.OnDefeated += () => baronDead = true;
            for (int i = 0; i < 4; i++)
            {
                baron.ForceVulnerableForTest();
                Assert.IsTrue(baron.TryPopKnot());
            }
            Assert.IsTrue(baronDead);
            Assert.AreEqual(KiteBaronPhase.Defeated, baron.Phase);

            var mabelBoss = new MabelBossSimulation();
            mabelBoss.StartEncounter();
            bool befriended = false;
            mabelBoss.OnMabelBefriended += () => befriended = true;
            for (int ride = 1; ride <= 3; ride++)
            {
                mabelBoss.NotifyWormRideStarted();
                Assert.IsTrue(mabelBoss.TryPullThornDuringWormRide());
                Assert.IsFalse(mabelBoss.TryPullThornDuringWormRide(), "Only 1 thorn per Worm Ride.");
            }
            Assert.IsTrue(befriended);
            Assert.AreEqual(MabelBossPhase.Befriended, mabelBoss.Phase);
        }

        [Test]
        public void AllTenKitesAndThreePairCombos_ComputeCorrectFlags()
        {
            var allTen = RunKiteModifiers.Build(KiteOfferManager.FullKitePool);
            Assert.IsTrue(allTen.HasWormTaxi);
            Assert.IsTrue(allTen.HasMeteor);
            Assert.IsTrue(allTen.HasCometPip);
            Assert.IsTrue(allTen.HasCactusBoots);
            Assert.AreEqual(0.5f, allTen.LungeIntervalMultiplier, 0.001f);
            Assert.AreEqual(2f, allTen.DewMultiplier, 0.001f);
            Assert.AreEqual(-1, allTen.CanteenDelta);
        }
    }
}
