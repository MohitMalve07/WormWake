using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase8PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator SaltMirror_SwitchesArtAndReducesBrakingEffectiveness()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var parallax = Object.FindAnyObjectByType<ParallaxBackdropController>();

            run.StartNewRun(801);
            run.TransitionToRegion(RegionId.SaltMirror, immediate: true);
            yield return null;

            Assert.AreEqual(RegionId.SaltMirror, run.ActiveRegion);
            Assert.AreEqual(RegionId.SaltMirror, parallax.ActiveRegion);
            Assert.IsTrue(tavi.Simulation.IsSlickSaltSurface);
        }

        [UnityTest]
        public IEnumerator SunkenCityAndBlackGlass_DualRoadBreakAndThermalVentWork()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();

            run.StartNewRun(802);
            run.TransitionToRegion(RegionId.SunkenCity, immediate: true);
            Assert.IsTrue(tavi.Simulation.IsOnUpperRooftop);

            run.TransitionToRegion(RegionId.BlackGlass, immediate: true);
            tavi.Simulation.ApplyThermalVentLaunch(168f);
            Assert.AreEqual(TaviRideMode.Airborne, tavi.Mode);
            Assert.GreaterOrEqual(tavi.Simulation.Vy, 160f);

            // Cactus Boots allows slamming Prickler & Tumbler safely!
            run.SelectKite(KiteType.CactusBoots);
            var spawner = Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            spawner.ResetSpawner(new SeededGeneratorRng(802));
            spawner.SpawnDirect(EnemyType.Prickler, 250f, terrain.Heightfield.GetHeight(250f));
            int beforeCanteens = tavi.Simulation.Canteens;
            tavi.Simulation.PlaceForTest(250f, terrain.Heightfield.GetHeight(250f) + 6f, 100f, -40f, TaviRideMode.Airborne, 1);
            spawner.CheckInteractions(tavi, GameStateManager.Instance.Tuning, run.KiteMods);
            Assert.AreEqual(beforeCanteens, tavi.Simulation.Canteens, "Cactus Boots must protect against Prickler slam.");
        }

        [UnityTest]
        public IEnumerator KiteBaron_FourKnotPopsDefeatBossAndRefillCanteen()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(803);
            tavi.Simulation.ApplyDamage(1, gm.Tuning);
            Assert.AreEqual(2, tavi.Simulation.Canteens);

            run.KiteBaron.StartEncounter(tavi.WorldX, terrain.Heightfield);
            for (int hit = 1; hit <= 4; hit++)
            {
                run.KiteBaron.Simulation.ForceVulnerableForTest();
                tavi.Simulation.PlaceForTest(run.KiteBaron.Simulation.WorldX, run.KiteBaron.Simulation.WorldY - 12f, 100f, -20f, TaviRideMode.Airborne, 1);
                run.KiteBaron.StepBoss(1f / 60f, tavi, terrain.Heightfield, gm.Tuning, run.KiteMods, null, run.Vfx, null);
                Assert.AreEqual(hit, run.KiteBaron.Simulation.KnotsPopped);
            }

            Assert.AreEqual(KiteBaronPhase.Defeated, run.KiteBaron.Simulation.Phase);
            Assert.AreEqual(3, tavi.Simulation.Canteens);
        }

        [UnityTest]
        public IEnumerator MabelBoss_ThreeThornRidesTriggerSunriseFriendEndingAndThornWing()
        {
            yield return LoadScene();

            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var mabel = Object.FindAnyObjectByType<MabelController>();
            var parallax = Object.FindAnyObjectByType<ParallaxBackdropController>();

            string tp = Path.Combine(Application.temporaryCachePath, "wormwake_p8_friend.json");
            if (File.Exists(tp)) File.Delete(tp);
            profile.ConfigureForTest(new SaveSystem(tp));

            run.StartNewRun(804);
            run.TransitionToRegion(RegionId.BlackGlass, immediate: true);
            run.MabelBoss.StartEncounter();

            for (int r = 1; r <= 3; r++)
            {
                run.MabelBoss.NotifyWormRideStarted();
                Assert.IsTrue(run.MabelBoss.TryPullThornDuringWormRide());
            }

            Assert.IsTrue(run.MabelBefriendedThisRun);
            Assert.IsTrue(mabel.IsFriendMood);
            Assert.IsTrue(parallax.IsSunriseMode);
            Assert.IsTrue(profile.Data.mabelBefriended);
            Assert.AreEqual(3, profile.Data.unlockedThornIds.Count);
            Assert.GreaterOrEqual(run.RegionLoopCount, 1);

            if (File.Exists(tp)) File.Delete(tp);
            if (File.Exists(tp + ".bak")) File.Delete(tp + ".bak");
        }
    }
}
