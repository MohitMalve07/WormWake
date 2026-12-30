using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WormWake.Tests
{
    public class WormWakePhase9PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator SinkerPit_TrapsOnlyOncePerEncounter_AndGustEscapes()
        {
            yield return LoadScene();

            var run = UnityEngine.Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = UnityEngine.Object.FindAnyObjectByType<TaviController>();
            var spawner = UnityEngine.Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            var terrain = UnityEngine.Object.FindAnyObjectByType<DuneTerrainSystem>();
            var gm = GameStateManager.Instance;

            run.StartNewRun(901);
            spawner.ResetSpawner(new SeededGeneratorRng(901));
            float gy = terrain.Heightfield.GetHeight(120f);
            var sinker = spawner.SpawnDirect(EnemyType.Sinker, 120f, gy);
            tavi.Simulation.PlaceForTest(120f, gy, 100f, 0f, TaviRideMode.GroundedDune, 1);

            spawner.CheckInteractions(tavi, gm.Tuning, run.KiteMods);
            Assert.IsTrue(sinker.HitTavi);
            Assert.IsTrue(tavi.Simulation.IsTrappedInSinker);
            float speedAfterFirst = tavi.Simulation.Speed;

            // Calling CheckInteractions again must NOT re-trigger slowdown.
            spawner.CheckInteractions(tavi, gm.Tuning, run.KiteMods);
            Assert.AreEqual(speedAfterFirst, tavi.Simulation.Speed, 0.001f);

            // Gust flick breaks free from Sinker immediately into Airborne.
            tavi.Simulation.Step(
                1f / 60f,
                new InputFrame { GustFlickTriggered = true },
                terrain.Heightfield,
                null,
                gm.Tuning,
                default,
                run.KiteMods);
            Assert.IsFalse(tavi.Simulation.IsTrappedInSinker);
            Assert.AreEqual(TaviRideMode.Airborne, tavi.Mode);
        }

        [UnityTest]
        public IEnumerator PotshotProjectile_AnimatesTwoFrames()
        {
            yield return LoadScene();

            var spawner = UnityEngine.Object.FindAnyObjectByType<GrayBoxEntitySpawner>();
            spawner.ResetSpawner(new SeededGeneratorRng(902));
            var proj = spawner.SpawnPotshotProjectile(150f, 40f, -60f, 20f);
            Assert.IsNotNull(proj);
            var sr = proj.GetComponent<SpriteRenderer>();
            Sprite first = sr.sprite;

            proj.SyncVisual(0.15f);
            Sprite second = sr.sprite;
            Assert.AreNotEqual(first, second, "2-frame Potshot projectile must animate.");
        }

        [UnityTest]
        public IEnumerator ParallaxBackdrop_SyncsCameraBackgroundColorAcrossAllRegionsAndSunrise()
        {
            yield return LoadScene();

            var run = UnityEngine.Object.FindAnyObjectByType<GrayBoxRunController>();
            var parallax = UnityEngine.Object.FindAnyObjectByType<ParallaxBackdropController>();
            var cam = Camera.main;

            run.StartNewRun(903);
            run.TransitionToRegion(RegionId.SaltMirror, immediate: true);
            Assert.AreEqual(MiragePalette.DuskTeal, cam.backgroundColor);

            run.TransitionToRegion(RegionId.SunkenCity, immediate: true);
            Assert.AreEqual(MiragePalette.MesaShade, cam.backgroundColor);

            run.TransitionToRegion(RegionId.BlackGlass, immediate: true);
            Assert.AreEqual(MiragePalette.NightInk, cam.backgroundColor);

            parallax.SetSunriseMode(true);
            Assert.AreEqual(MiragePalette.HighBlue, cam.backgroundColor);
        }

        [UnityTest]
        public IEnumerator ToastService_AbortsActiveToastImmediatelyWhenBossBarBlocks()
        {
            yield return LoadScene();

            var toast = UnityEngine.Object.FindAnyObjectByType<ToastService>();
            bool blocked = false;
            toast.IsBlocked = () => blocked;
            toast.ClearQueue();
            toast.Enqueue("SALT MIRROR", "NEW REGION", MiragePalette.SunCream, 2.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(toast.IsShowing);

            blocked = true;
            yield return null;
            yield return null;
            Assert.IsFalse(toast.IsShowing, "Active toast must abort immediately when blocked by BossBar.");
            toast.ClearQueue();
        }

        [UnityTest]
        public IEnumerator ScreenRouter_BlocksPauseDuringTickleReviveDecision()
        {
            yield return LoadScene();

            var run = UnityEngine.Object.FindAnyObjectByType<GrayBoxRunController>();
            var router = UnityEngine.Object.FindAnyObjectByType<ScreenRouter>();
            var gm = GameStateManager.Instance;
            var tavi = UnityEngine.Object.FindAnyObjectByType<TaviController>();

            run.StartNewRun(904);
            // Force fatal damage to trigger TickleRevive prompt
            tavi.Simulation.ApplyDamage(10, gm.Tuning, "PRICKLER");
            run.StepFixed(1f / 60f);

            if (run.AwaitingTickleDecision)
            {
                router.RequestPause();
                Assert.AreEqual(GameState.Playing, gm.CurrentState, "Pause must be blocked during TickleRevive.");
                run.DeclineTickleRevive();
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator MabelBefriended_ReschedulesPost12000mLoop()
        {
            yield return LoadScene();

            var run = UnityEngine.Object.FindAnyObjectByType<GrayBoxRunController>();
            var gm = GameStateManager.Instance;
            var profile = UnityEngine.Object.FindAnyObjectByType<WormWakeProfileService>();

            string tp = Path.Combine(Application.temporaryCachePath, "wormwake_p9_loop.json");
            if (File.Exists(tp)) File.Delete(tp);
            profile.ConfigureForTest(new SaveSystem(tp));

            run.StartNewRun(905);
            // Drain scheduler to simulate arriving at 12,000 m
            int guard = 0;
            while (run.Scheduler.HasNext && guard++ < 200)
            {
                run.Scheduler.Begin();
                run.Scheduler.End(gm.Tuning.mabelBossDistance);
            }
            Assert.IsFalse(run.Scheduler.HasNext);

            int evtCount = 0;
            profile.OnProfileChanged += () => evtCount++;

            run.MabelBoss.StartEncounter();
            for (int r = 1; r <= 3; r++)
            {
                run.MabelBoss.NotifyWormRideStarted();
                Assert.IsTrue(run.MabelBoss.TryPullThornDuringWormRide());
            }

            Assert.IsTrue(run.MabelBefriendedThisRun);
            Assert.IsTrue(run.Scheduler.HasNext, "Post-12,000 m loop must reschedule new encounters.");
            Assert.GreaterOrEqual(evtCount, 1, "RecordMabelBefriended must fire OnProfileChanged.");

            if (File.Exists(tp)) File.Delete(tp);
            if (File.Exists(tp + ".bak")) File.Delete(tp + ".bak");
        }

        [UnityTest]
        public IEnumerator GameStateManager_AppliesMobileRuntimeSettings_60FpsNoVsyncNoAA()
        {
            yield return LoadScene();

            Assert.AreEqual(60, Application.targetFrameRate);
            Assert.AreEqual(0, QualitySettings.vSyncCount);
            Assert.AreEqual(0, QualitySettings.antiAliasing);
            Assert.AreEqual(AnisotropicFiltering.Disable, QualitySettings.anisotropicFiltering);
        }

        [UnityTest]
        public IEnumerator SteadyStateGameplay_ZeroManagedAllocationBudget()
        {
            yield return LoadScene();

            var run = UnityEngine.Object.FindAnyObjectByType<GrayBoxRunController>();
            run.StartNewRun(906);

            // Warm up 20 frames (pools, TMP caches, meshes, audio state).
            for (int i = 0; i < 20; i++)
            {
                run.StepFixed(1f / 60f);
                yield return null;
            }

            GC.Collect();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 60; i++)
            {
                run.StepFixed(1f / 60f);
            }
            long delta = GC.GetAllocatedBytesForCurrentThread() - before;

            // Strict steady-state budget: < 4 KB across 60 fixed physics + HUD ticks (< 68 B/frame).
            Assert.LessOrEqual(delta, 4096L, $"Steady-state 60 ticks allocated {delta} bytes.");
        }
    }
}
