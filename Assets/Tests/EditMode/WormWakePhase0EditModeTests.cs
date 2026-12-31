using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    public class WormWakePhase0EditModeTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "WormWakeTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        [Test]
        public void MiragePalette_HasExact32UniqueLockedColors()
        {
            Assert.AreEqual(32, MiragePalette.Count);

            var uniqueHex = new HashSet<string>();
            for (int i = 0; i < MiragePalette.Count; i++)
            {
                var c = (MirageColor)i;
                string hex = MiragePalette.GetHex(c);
                Assert.IsTrue(hex.StartsWith("#") && hex.Length == 7, $"Invalid hex for {c}: {hex}");
                Assert.IsTrue(uniqueHex.Add(hex.ToUpperInvariant()), $"Duplicate hex in Mirage palette: {hex}");
                Assert.AreEqual(255, MiragePalette.GetColor32(c).a, $"Color {c} must be opaque.");
            }

            Assert.AreEqual("#1A1026", MiragePalette.GetHex(MirageColor.I0));
            Assert.AreEqual("#43E6EA", MiragePalette.GetHex(MirageColor.W2));
            Assert.AreEqual("#FF2F7C", MiragePalette.GetHex(MirageColor.D2));
            Assert.AreEqual("#643CA0", MiragePalette.GetHex(MirageColor.V1));
            Assert.AreEqual("#FFFAEE", MiragePalette.GetHex(MirageColor.N2));
        }

        [Test]
        public void SaveSystem_AtomicRoundTripAndBackupRecovery()
        {
            string savePath = Path.Combine(_tempDir, "wormwake_save.json");
            var saveSystem = new SaveSystem(savePath);

            saveSystem.Data.totalDew = 250;
            saveSystem.Data.bestDistanceMeters = 3200;
            saveSystem.Data.SetUpgradeLevel(UpgradeType.DewMagnet, 2);
            saveSystem.Data.collectedRelicIds.Add("relic_teapot");
            Assert.IsTrue(saveSystem.TryRollDailyDate(20261230));
            saveSystem.Data.dailyAttemptsUsed = 2;
            saveSystem.Save();

            // Write second valid save so .bak holds first snapshot.
            saveSystem.Data.totalDew = 400;
            saveSystem.Save();
            Assert.IsTrue(File.Exists(saveSystem.BackupPath), "Backup file must exist after overwrite.");

            // Reload normally.
            var reloaded = new SaveSystem(savePath);
            reloaded.Load();
            Assert.AreEqual(400, reloaded.Data.totalDew);
            Assert.AreEqual(3200, reloaded.Data.bestDistanceMeters);
            Assert.AreEqual(2, reloaded.Data.GetUpgradeLevel(UpgradeType.DewMagnet));
            Assert.Contains("relic_teapot", reloaded.Data.collectedRelicIds);

            // Monotonic daily guard rejects clock rollback and same-day calls.
            Assert.IsFalse(reloaded.TryRollDailyDate(20261229));
            Assert.IsFalse(reloaded.TryRollDailyDate(20261230));
            Assert.AreEqual(2, reloaded.Data.dailyAttemptsUsed);

            // Forward date rolls over cleanly.
            Assert.IsTrue(reloaded.TryRollDailyDate(20261231));
            Assert.AreEqual(0, reloaded.Data.dailyAttemptsUsed);

            // Corrupt primary file and verify backup recovery.
            File.WriteAllText(savePath, "{ corrupted json !!!");
            var recovered = new SaveSystem(savePath);
            recovered.Load();
            Assert.AreEqual(250, recovered.Data.totalDew);
            Assert.AreEqual(3200, recovered.Data.bestDistanceMeters);
        }

        [Test]
        public void GeneratorRng_Fnv1aDateHashIsDeterministic()
        {
            int seedA = SeededGeneratorRng.HashDateKey("20261230", "WORMWAKE_DAILY");
            int seedB = SeededGeneratorRng.HashDateKey("20261230", "WORMWAKE_DAILY");
            int seedOther = SeededGeneratorRng.HashDateKey("20261231", "WORMWAKE_DAILY");

            Assert.AreEqual(seedA, seedB);
            Assert.AreNotEqual(seedA, seedOther);

            var rng1 = new SeededGeneratorRng(seedA);
            var rng2 = new SeededGeneratorRng(seedB);
            for (int i = 0; i < 16; i++)
            {
                Assert.AreEqual(rng1.Range(100, 176), rng2.Range(100, 176));
            }
        }

        [Test]
        public void EncounterScheduler_OrdersMilestonesAndEnforcesGapWithoutSkipping()
        {
            var scheduler = new EncounterScheduler();
            scheduler.Reset(new[]
            {
                new EncounterEvent { Type = EncounterType.Boss, TriggerDistanceMeters = 5000, Boss = BossType.TollCrab },
                new EncounterEvent { Type = EncounterType.Oasis, TriggerDistanceMeters = 3000 },
                new EncounterEvent { Type = EncounterType.RegionTransition, TriggerDistanceMeters = 3000, Region = RegionId.SaltMirror },
                new EncounterEvent { Type = EncounterType.KiteOasis, TriggerDistanceMeters = 1500 }
            }, minGapMeters: 300);

            Assert.IsFalse(scheduler.IsDue(1499));
            Assert.IsTrue(scheduler.IsDue(1500));

            var first = scheduler.Begin();
            Assert.AreEqual(EncounterType.KiteOasis, first.Type);
            Assert.IsTrue(scheduler.IsRunning);
            Assert.IsFalse(scheduler.IsDue(5000));

            scheduler.End(2900);
            Assert.AreEqual(3200, scheduler.NextDueDistance);
            Assert.IsFalse(scheduler.IsDue(3199));
            Assert.IsTrue(scheduler.IsDue(3200));

            // RegionTransition takes priority over Oasis on distance tie.
            var second = scheduler.Begin();
            Assert.AreEqual(EncounterType.RegionTransition, second.Type);
            Assert.AreEqual(RegionId.SaltMirror, second.Region);
            scheduler.End(3200);

            var third = scheduler.Begin();
            Assert.AreEqual(EncounterType.Oasis, third.Type);
            scheduler.End(3500);

            var fourth = scheduler.Begin();
            Assert.AreEqual(EncounterType.Boss, fourth.Type);
            Assert.AreEqual(BossType.TollCrab, fourth.Boss);
            scheduler.End(5000);

            Assert.IsFalse(scheduler.HasNext);
        }

        [Test]
        public void DewAccumulator_PreservesFractionalMultipliers()
        {
            var acc = default(DewAccumulator);
            int total = 0;
            // 10 ticks of 0.35 dew = 3.5 total -> must yield 3 whole dew and keep 0.5 remainder.
            for (int i = 0; i < 10; i++)
            {
                total += acc.Add(0.25f, 1.4f);
            }

            Assert.AreEqual(3, total);
            Assert.AreEqual(0.5f, acc.PendingFraction, 0.001f);

            total += acc.Add(0.5f, 1f);
            Assert.AreEqual(4, total);
            Assert.AreEqual(0f, acc.PendingFraction, 0.001f);
        }

        [Test]
        public void RunModifiers_DetectsAllThreeKitePairCombos()
        {
            var wormTaxi = RunKiteModifiers.Build(new[] { KiteType.SnakeCharmer, KiteType.SweetTooth });
            Assert.IsTrue(wormTaxi.HasWormTaxi);
            Assert.IsFalse(wormTaxi.HasMeteor);
            Assert.IsFalse(wormTaxi.HasCometPip);
            Assert.AreEqual(3f, wormTaxi.WormRideExtraSeconds, 0.001f);
            Assert.AreEqual(0.5f, wormTaxi.LungeIntervalMultiplier, 0.001f);

            var meteor = RunKiteModifiers.Build(new[] { KiteType.Tailwind, KiteType.HeavyHeart });
            Assert.IsTrue(meteor.HasMeteor);
            Assert.AreEqual(2, meteor.MaxGustsPerFlight);
            Assert.AreEqual(40f, meteor.SlamAoERadiusMeters, 0.001f);

            var cometPip = RunKiteModifiers.Build(new[] { KiteType.HotSand, KiteType.FoxFire });
            Assert.IsTrue(cometPip.HasCometPip);
            Assert.IsFalse(cometPip.HasWormTaxi);
            Assert.IsFalse(cometPip.HasMeteor);
        }

        [Test]
        public void GameTuningConfig_MatchesGddStartingNumbers()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            Assert.IsNotNull(tuning, "GameTuningConfig.asset must exist.");

            Assert.AreEqual(216, tuning.refResolutionX);
            Assert.AreEqual(384, tuning.refResolutionY);
            Assert.AreEqual(16, tuning.pixelsPerUnit);
            Assert.AreEqual(56f, tuning.minSpeed);
            Assert.AreEqual(152f, tuning.maxSpeed);
            Assert.AreEqual(134f, tuning.lightGravity);
            Assert.AreEqual(410f, tuning.heavyGravity);
            Assert.AreEqual(45f, tuning.cleanLandingAngleDeg);
            Assert.AreEqual(13f, tuning.cleanLandingSpeedBoost); // The GDD's +14 m/s, for a perfect landing.
            Assert.AreEqual(140f, tuning.slamBounceUp);
            Assert.AreEqual(13f, tuning.slamBounceForward);
            Assert.AreEqual(96f, tuning.gustUpSpeed);
            Assert.AreEqual(90f, tuning.mabelStartSpeed);
            Assert.AreEqual(168f, tuning.mabelMaxSpeed);
            Assert.AreEqual(870f, tuning.mabelVisitGapEarly);
            Assert.AreEqual(660f, tuning.mabelVisitGapLate);
            Assert.AreEqual(200f, tuning.mabelMaxLagMeters);
            Assert.AreEqual(130f, tuning.wakeRumbleDistance);
            Assert.AreEqual(70f, tuning.wakeTeethDistance);
            Assert.AreEqual(3f, tuning.wakeRumbleDewPerSec);
            Assert.AreEqual(16f, tuning.wakeTeethDewPerSec);
            Assert.AreEqual(1500, tuning.oasisIntervalMeters);
            Assert.AreEqual(5000, tuning.tollCrabDistance);
            Assert.AreEqual(8500, tuning.kiteBaronDistance);
            Assert.AreEqual(12000, tuning.mabelBossDistance);

            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_01_GoldsandSea.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_02_SaltMirror.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_03_SunkenCity.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<RegionConfig>("Assets/Data/Regions/Region_04_BlackGlass.asset"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Data/Palette/mirage32.png"));
        }
    }
}
