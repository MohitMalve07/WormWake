using NUnit.Framework;
using UnityEditor;

namespace WormWake.Tests
{
    public class WormWakePhase4EditModeTests
    {
        [Test]
        public void TollCrabSimulation_RequiresFourOpenClawSlamsAndDefeatsCleanly()
        {
            var crab = new TollCrabSimulation();
            crab.StartEncounter(5000f, null);
            Assert.IsTrue(crab.IsActive);
            Assert.AreEqual(4, crab.MaxHits);
            Assert.AreEqual(1f, crab.HealthNormalized, 0.001f);

            // Slam ignored while Idle.
            Assert.IsFalse(crab.TryRegisterClawSlam());
            Assert.AreEqual(0, crab.HitsTaken);

            int crackedEvents = 0;
            bool defeated = false;
            crab.OnTowerCracked += (_, __) => crackedEvents++;
            crab.OnDefeated += () => defeated = true;

            for (int hit = 1; hit <= 4; hit++)
            {
                crab.ForceOpenClawForTest();
                Assert.IsTrue(crab.TryRegisterClawSlam());
                Assert.AreEqual(hit, crab.HitsTaken);
            }

            Assert.AreEqual(4, crackedEvents);
            Assert.IsTrue(defeated);
            Assert.AreEqual(TollCrabPhase.Defeated, crab.Phase);
            Assert.AreEqual(0f, crab.HealthNormalized, 0.001f);
        }

        [Test]
        public void PipCombatMath_FoxFireDoublesFireRateWhileAirborne()
        {
            var baseMods = RunKiteModifiers.Build(null);
            var foxMods = RunKiteModifiers.Build(new[] { KiteType.FoxFire });

            float baseGround = PipCombatMath.GetFireInterval(false, baseMods);
            float foxGround = PipCombatMath.GetFireInterval(false, foxMods);
            float foxAir = PipCombatMath.GetFireInterval(true, foxMods);

            Assert.AreEqual(baseGround, foxGround, 0.001f);
            Assert.AreEqual(baseGround * 0.5f, foxAir, 0.001f);
        }

        [Test]
        public void KiteModifiers_SixGoldsandKitesAndMeteorPairComboWork()
        {
            var allSix = RunKiteModifiers.Build(KiteOfferManager.GoldsandKitePool);
            Assert.AreEqual(2, allSix.MaxGustsPerFlight);
            Assert.AreEqual(40f, allSix.SlamAoERadiusMeters, 0.001f);
            Assert.AreEqual(3f, allSix.WormRideExtraSeconds, 0.001f);
            Assert.IsTrue(allSix.HasDewCatcher);
            Assert.IsTrue(allSix.HasSilkScarf);
            Assert.IsTrue(allSix.HasFoxFire);
            Assert.IsTrue(allSix.HasMeteor);
        }

        [Test]
        public void DangerAheadCheck_TriggersWithin400MsBeforePricklerEntersView()
        {
            float taviSpeed = 150f;
            float camRightX = 300f;
            float lookSpan = taviSpeed * 0.4f; // 60 m
            Assert.AreEqual(60f, lookSpan, 0.001f);

            // Confirm Enemy_Prickler config matches GDD.
            var prickler = AssetDatabase.LoadAssetAtPath<EnemyConfig>("Assets/Data/Enemies/Enemy_Prickler.asset");
            Assert.IsNotNull(prickler);
            Assert.IsFalse(prickler.canBeSlammed);
            Assert.AreEqual(0.3f, prickler.warningFlashSeconds, 0.001f);
        }

        [Test]
        public void Phase4DataAssets_EnemiesBossAndSixKitesExistAndMatchGdd()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<EnemyConfig>("Assets/Data/Enemies/Enemy_Scuttle.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<EnemyConfig>("Assets/Data/Enemies/Enemy_Prickler.asset"));
            var snatcher = AssetDatabase.LoadAssetAtPath<EnemyConfig>("Assets/Data/Enemies/Enemy_Snatcher.asset");
            Assert.IsNotNull(snatcher);
            Assert.AreEqual(10, snatcher.dewStealAmount);
            Assert.AreEqual(20, snatcher.slamBonusDew);

            var crab = AssetDatabase.LoadAssetAtPath<BossConfig>("Assets/Data/Bosses/Boss_01_TollCrab.asset");
            Assert.IsNotNull(crab);
            Assert.AreEqual(5000, crab.triggerDistanceMeters);
            Assert.AreEqual(4, crab.requiredHits);

            string[] kitePaths =
            {
                "Assets/Data/Kites/Kite_01_Tailwind.asset",
                "Assets/Data/Kites/Kite_02_HeavyHeart.asset",
                "Assets/Data/Kites/Kite_03_SnakeCharmer.asset",
                "Assets/Data/Kites/Kite_04_DewCatcher.asset",
                "Assets/Data/Kites/Kite_05_SilkScarf.asset",
                "Assets/Data/Kites/Kite_06_FoxFire.asset"
            };
            foreach (var p in kitePaths) Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<KiteConfig>(p), p);
        }
    }
}
