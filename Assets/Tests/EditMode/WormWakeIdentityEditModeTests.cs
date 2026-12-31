using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace WormWake.Tests
{
    /// <summary>What took the place of the kites: riding well pays, and bosses strike back.</summary>
    public class WormWakeIdentityEditModeTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void KiteBaron_SwoopsAfterEveryRound_AndOnlyHitsRidersInItsPath()
        {
            foreach (float height in new[] { 0f, 30f, 90f })
            {
                var baron = new KiteBaronSimulation();
                baron.StartEncounter(8500f, null);
                int swoops = 0, hits = 0;
                float warned = 0f;
                var last = baron.Phase;
                for (float t = 0f; t < 30f; t += Dt)
                {
                    baron.Step(Dt, 8500f + t * 120f, null, out _);
                    if (baron.Phase == KiteBaronPhase.SwoopWarning)
                    {
                        warned += Dt;
                        Assert.AreEqual(KiteBaronPhase.Vulnerable, last == KiteBaronPhase.SwoopWarning ? KiteBaronPhase.Vulnerable : last);
                    }
                    if (baron.Phase == KiteBaronPhase.Swooping && last != KiteBaronPhase.Swooping)
                    {
                        swoops++;
                        Assert.GreaterOrEqual(warned, 0.5f, "a boss always warns first");
                        warned = 0f;
                    }
                    if (baron.TrySwoopHit(height)) hits++;
                    last = baron.Phase;
                }
                Assert.GreaterOrEqual(swoops, 3);
                Assert.AreEqual(height == 30f ? swoops : 0, hits, $"at {height} m");
            }

            bool swooped = false;
            var beaten = new KiteBaronSimulation();
            beaten.StartEncounter(8500f, null);
            for (float t = 0f; t < 30f && beaten.IsActive; t += Dt)
            {
                beaten.Step(Dt, 8500f, null, out _);
                if (beaten.Phase == KiteBaronPhase.Swooping) swooped = true;
                if (beaten.Phase == KiteBaronPhase.Vulnerable) beaten.TryPopKnot();
            }
            Assert.IsTrue(swooped, "he strikes back at good riders too");
            Assert.AreEqual(KiteBaronPhase.Defeated, beaten.Phase);
        }

        [Test]
        public void BoardWax_MakesMomentumLast()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<GameTuningConfig>("Assets/Data/GameTuningConfig.asset");
            var save = new WormWakeSaveData();
            float Left(int level)
            {
                save.SetUpgradeLevel(UpgradeType.BoardWax, level);
                var prog = RunProgressionModifiers.Compute(tuning, null, save);
                var hf = new DuneHeightfield();
                var tavi = new TaviSurfSimulation();
                tavi.Reset(0f, 0f, tuning, prog);
                tavi.PlaceForTest(0f, 9000f, 100f, 0f, TaviRideMode.Airborne, 1, 1f);
                for (int i = 0; i < 60 * 5; i++) tavi.Step(Dt, default, hf, null, tuning, prog);
                return 1f - tavi.Momentum;
            }
            float plain = Left(0), waxed = Left(5);
            Assert.Greater(plain, 0.05f);
            Assert.AreEqual(plain / 1.5f, waxed, 0.01f);
        }

        [Test]
        public void SavesFromTheKiteDays_StillLoad_AndKeepWhatWasPaidFor()
        {
            string path = Path.Combine(Application.temporaryCachePath, "wormwake_old_kites.json");
            try
            {
                var old = new WormWakeSaveData { totalDew = 777 };
                old.SetUpgradeLevel((UpgradeType)1, 3); // Bought as Pip's Slingshot.
                string json = JsonUtility.ToJson(old);
                File.WriteAllText(path, "{\"unlockedKiteIds\":[\"kite_tailwind\",\"kite_sweet_tooth\"]," + json.Substring(1));
                var save = new SaveSystem(path).Load();
                Assert.AreEqual(777, save.totalDew);
                Assert.AreEqual(3, save.GetUpgradeLevel(UpgradeType.BoardWax));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
