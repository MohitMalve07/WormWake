using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace WormWake.Tests
{
    public class WormWakePhase5PlayModeTests
    {
        private IEnumerator LoadScene()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            Assert.IsNotNull(op);
            while (!op.isDone) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Phase5Scene_BootsOnLastWellAndRoutesAllStatesCleanly()
        {
            yield return LoadScene();

            var gm = GameStateManager.Instance;
            var router = Object.FindAnyObjectByType<ScreenRouter>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(router);

            Assert.AreEqual(GameState.MainMenu, gm.CurrentState);
            Assert.IsTrue(router.MainMenu.gameObject.activeSelf);
            Assert.IsFalse(router.Hud.gameObject.activeSelf);
            Assert.IsFalse(router.Pause.gameObject.activeSelf);
            Assert.IsFalse(router.Results.gameObject.activeSelf);

            // Start run -> HUD active, MainMenu hidden.
            router.RequestStartRun();
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            Assert.IsFalse(router.MainMenu.gameObject.activeSelf);
            Assert.IsTrue(router.Hud.gameObject.activeSelf);

            // The dim sits behind every open window and goes away with it.
            Assert.IsNull(GameObject.Find("BackdropDim"));
            router.OpenModal(UiModalKind.Settings);
            Assert.IsNotNull(GameObject.Find("BackdropDim"));
            router.CloseModal();
            Assert.IsNull(GameObject.Find("BackdropDim"));
            router.ShowTickleRevive(1, "WATCH AD", null, null);
            Assert.IsNotNull(GameObject.Find("BackdropDim"));
            router.TickleRevive.Hide();
            Assert.IsNull(GameObject.Find("BackdropDim"));

            // Onboarding cue survives Pause (Hell Fall audit fix).
            router.Hud.ShowOnboardingCue("HOLD!");
            router.RequestPause();
            yield return null;
            Assert.AreEqual(GameState.Paused, gm.CurrentState);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);
            Assert.IsTrue(router.Pause.gameObject.activeSelf);
            Assert.AreEqual("HOLD!", router.Hud.ActiveOnboardingMessage);

            // Resume -> Playing & timeScale restored.
            router.RequestResume();
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            Assert.AreEqual("HOLD!", router.Hud.ActiveOnboardingMessage);

            // Return to Last Well.
            router.RequestReturnToLastWell();
            yield return null;
            Assert.AreEqual(GameState.MainMenu, gm.CurrentState);
            Assert.IsTrue(router.MainMenu.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator TactileAuditFixes_ButtonEnabledDeniedShakeFloatingClearAndToastReenable()
        {
            yield return LoadScene();

            var router = Object.FindAnyObjectByType<ScreenRouter>();
            var floating = Object.FindAnyObjectByType<FloatingTextManager>();
            var toast = Object.FindAnyObjectByType<ToastService>();
            Assert.IsNotNull(router);
            Assert.IsNotNull(floating);
            Assert.IsNotNull(toast);

            // 1. UIButtonFeedback must NEVER disable itself during/after pointer down/up.
            var fb = router.MainMenu.RideButton.GetComponent<UIButtonFeedback>();
            Assert.IsNotNull(fb);
            Assert.IsTrue(fb.enabled);
            var ped = new PointerEventData(EventSystem.current);
            var label = (RectTransform)fb.GetComponentInChildren<TMPro.TMP_Text>().transform;
            Vector2 rest = label.anchoredPosition;
            fb.OnPointerDown(ped);
            Assert.Less(label.anchoredPosition.y, rest.y, "The label sinks with the button's face.");
            yield return null;
            Assert.IsTrue(fb.enabled);
            fb.OnPointerUp(ped);
            Assert.AreEqual(rest, label.anchoredPosition);
            yield return null;
            Assert.IsTrue(fb.enabled);

            // 2. DeniedTapFeedback triggers on non-interactable selectable without idle Update.
            var deniedGo = new GameObject("TestDenied", typeof(RectTransform), typeof(Image), typeof(Button), typeof(DeniedTapFeedback));
            deniedGo.transform.SetParent(router.transform.parent, false);
            var btn = deniedGo.GetComponent<Button>();
            btn.interactable = false;
            var denied = deniedGo.GetComponent<DeniedTapFeedback>();
            denied.OnPointerClick(ped);
            Assert.AreEqual(1, denied.TriggerCount);
            Object.Destroy(deniedGo);

            // 3. FloatingTextManager.ClearAll() resets IsActive on every item.
            var item = floating.Spawn("SLAM!", Vector2.zero, MiragePalette.DewGlint);
            Assert.IsNotNull(item);
            Assert.IsTrue(item.IsActive);
            Assert.AreEqual(1, floating.ActiveCount);
            floating.ClearAll();
            Assert.IsFalse(item.IsActive);
            Assert.AreEqual(0, floating.ActiveCount);

            // 4. ToastService clears stale routine on disable and resumes cleanly on re-enable.
            toast.IsBlocked = null;
            toast.Enqueue("HELLO", "SUB", MiragePalette.DewCyan, 0.5f);
            yield return null;
            Assert.IsTrue(toast.IsShowing);
            toast.gameObject.SetActive(false);
            toast.Enqueue("QUEUED", string.Empty, MiragePalette.SunCream, 0.5f);
            toast.gameObject.SetActive(true);
            yield return null;
            Assert.IsTrue(toast.IsShowing);
            toast.ClearQueue();
        }

        [UnityTest]
        public IEnumerator UiMotion_SettlesBackAfterBeingCutShort()
        {
            yield return LoadScene();
            var router = Object.FindAnyObjectByType<ScreenRouter>();

            // A window closed mid-slide and opened again still lands where it belongs.
            router.OpenModal(UiModalKind.Upgrades);
            var slide = Object.FindAnyObjectByType<PanelSlideIn>();
            var window = (RectTransform)slide.transform;
            yield return new WaitForSecondsRealtime(0.5f);
            Vector2 home = window.anchoredPosition;
            router.CloseModal();
            router.OpenModal(UiModalKind.Upgrades);
            yield return null;
            Assert.AreNotEqual(home, window.anchoredPosition, "Still sliding.");
            router.CloseModal();
            router.OpenModal(UiModalKind.Upgrades);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(home, window.anchoredPosition);

            // The list rests on whole art pixels wherever it is let go.
            var list = Object.FindAnyObjectByType<UnityEngine.UI.ScrollRect>();
            list.verticalNormalizedPosition = 0.437f;
            yield return null;
            yield return null;
            Assert.Greater(list.content.anchoredPosition.y, 0f);
            Assert.AreEqual(PixelText.Snap(list.content.anchoredPosition.y), list.content.anchoredPosition.y, 0.001f);
            router.CloseModal();

            // A button hidden while held comes back unpressed.
            var ride = router.MainMenu.RideButton;
            var label = (RectTransform)ride.GetComponentInChildren<TMPro.TMP_Text>().transform;
            Vector2 rest = label.anchoredPosition;
            ride.GetComponent<UIButtonFeedback>().OnPointerDown(new PointerEventData(EventSystem.current));
            Assert.AreNotEqual(rest, label.anchoredPosition);
            ride.gameObject.SetActive(false);
            ride.gameObject.SetActive(true);
            Assert.AreEqual(rest, label.anchoredPosition);

            // Refusing the tickle opens Results, and the dim stays for it.
            router.RequestStartRun();
            yield return null;
            router.ShowTickleRevive(1, "WATCH AD", null, () => router.ApplyState(GameState.Results));
            yield return null;
            Assert.AreEqual(Vector3.zero, router.Hud.PauseButton.transform.localScale, "Pause steps aside for a window.");
            router.TickleRevive.DeclineButton.onClick.Invoke();
            Assert.IsTrue(router.Results.gameObject.activeSelf);
            Assert.IsNotNull(GameObject.Find("BackdropDim"));
        }

        [UnityTest]
        public IEnumerator SettingsAndResults_PersistAccessibilityAndGateDoubleDewAt30Seconds()
        {
            yield return LoadScene();

            var profile = Object.FindAnyObjectByType<WormWakeProfileService>();
            var router = Object.FindAnyObjectByType<ScreenRouter>();
            var cam = Object.FindAnyObjectByType<SurfCameraController>();
            var flash = Object.FindAnyObjectByType<ScreenFlashController>();

            string tempPath = Path.Combine(Application.temporaryCachePath, "wormwake_p5_test_save.json");
            if (File.Exists(tempPath)) File.Delete(tempPath);
            var testSave = new SaveSystem(tempPath);
            profile.ConfigureForTest(testSave);

            // Open Settings, flip all 3 accessibility toggles, verify live + persisted state.
            router.OpenModal(UiModalKind.Settings);
            yield return null;
            router.Settings.ShakeToggleButton.onClick.Invoke();
            router.Settings.FlashToggleButton.onClick.Invoke();
            router.Settings.VibrationToggleButton.onClick.Invoke();
            Assert.IsFalse(cam.ScreenShakeEnabled);
            Assert.IsFalse(flash.FlashesEnabled);
            Assert.IsFalse(MobileHaptics.Enabled);

            var reloaded = new SaveSystem(tempPath);
            reloaded.Load();
            Assert.IsFalse(reloaded.Data.screenShakeEnabled);
            Assert.IsFalse(reloaded.Data.flashesEnabled);
            Assert.IsFalse(reloaded.Data.vibrationEnabled);
            router.CloseModal();

            // Double Dew blocked on short runs (<= 30 s) and allowed once on > 30 s runs.
            var shortRun = new RunSummaryData { DistanceMeters = 400, RunDew = 25, RunDurationSeconds = 20f };
            Assert.IsFalse(profile.CanClaimDoubleDew(in shortRun));
            Assert.IsFalse(profile.TryClaimDoubleDew(ref shortRun));

            var longRun = new RunSummaryData { DistanceMeters = 2400, RunDew = 60, RunDurationSeconds = 42f };
            profile.RecordRunResult(ref longRun);
            Assert.AreEqual(60, profile.Data.totalDew);
            Assert.IsTrue(profile.CanClaimDoubleDew(in longRun));
            Assert.IsTrue(profile.TryClaimDoubleDew(ref longRun));
            Assert.AreEqual(120, profile.Data.totalDew);
            Assert.IsFalse(profile.TryClaimDoubleDew(ref longRun));

            // Restore defaults cleanly.
            MobileHaptics.Enabled = true;
            if (File.Exists(tempPath)) File.Delete(tempPath);
            if (File.Exists(tempPath + ".bak")) File.Delete(tempPath + ".bak");
        }

        [UnityTest]
        public IEnumerator HudAndButtons_KeepBottomQuarterClearAndMeetTouchMinimums()
        {
            yield return LoadScene();

            var router = Object.FindAnyObjectByType<ScreenRouter>();
            Assert.IsTrue(router.MainMenu.RideButton.GetComponent<RectTransform>().rect.height >= 68f);
            Assert.IsTrue(router.MainMenu.MuseumButton.GetComponent<RectTransform>().rect.height >= 68f);
            Assert.IsTrue(router.Hud.PauseButton.GetComponent<RectTransform>().rect.height >= 68f);

            router.RequestStartRun();
            yield return null;
            router.Hud.UpdateHud(2, 3, 42, 350, FlowStage.Gale, WakeZone.Teeth);
            var pauseRt = router.Hud.PauseButton.GetComponent<RectTransform>();
            Assert.Greater(pauseRt.anchorMin.y, 0.25f, "HUD controls must stay above the bottom quarter.");
        }

        [UnityTest]
        public IEnumerator AuditRegressions_PauseButtonPoolCapScarfWorldSpaceMabelTimersBossDefeatDamageAndModals()
        {
            yield return LoadScene();

            var gm = GameStateManager.Instance;
            var router = Object.FindAnyObjectByType<ScreenRouter>();
            var run = Object.FindAnyObjectByType<GrayBoxRunController>();
            var tavi = Object.FindAnyObjectByType<TaviController>();
            var mabel = Object.FindAnyObjectByType<MabelController>();
            var pool = PoolManager.Instance;
            var art = tavi.ArtLibrary;

            // 1. Runtime Pause button must work without manual BindPause.
            router.RequestStartRun();
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.CurrentState);
            router.Hud.PauseButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(GameState.Paused, gm.CurrentState);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);

            // 2. Opening Settings from Pause hides PausePanel; closing restores PausePanel.
            router.OpenModal(UiModalKind.Settings);
            yield return null;
            Assert.IsFalse(router.Pause.gameObject.activeSelf);
            Assert.IsTrue(router.Settings.gameObject.activeSelf);
            router.CloseModal();
            yield return null;
            Assert.IsFalse(router.Settings.gameObject.activeSelf);
            Assert.IsTrue(router.Pause.gameObject.activeSelf);
            router.RequestResume();
            yield return null;

            // 3. Repeated PoolManager.RegisterPrefab must NOT spawn duplicate inactive instances.
            var dummy = new GameObject("AuditDummy");
            dummy.SetActive(false);
            for (int i = 0; i < 5; i++) pool.RegisterPrefab("audit_cap_key", dummy, 4);
            Assert.AreEqual(4, pool.TotalCount("audit_cap_key"));
            Object.Destroy(dummy);

            // 4. FlowScarf mesh vertices must align with Tavi in world space (not 2x off-screen).
            tavi.Simulation.PlaceForTest(200f, 30f, 100f, 0f, TaviRideMode.GroundedDune, 1);
            tavi.SyncVisual();
            run.ScarfRenderer.ResetScarf(tavi.WorldX - 4f, tavi.WorldY + 14f, FlowStage.Breeze);
            var mesh = run.ScarfRenderer.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsNotNull(mesh);
            Vector3 firstFillVertWorld = run.ScarfRenderer.transform.TransformPoint(mesh.vertices[20 * 4]);
            Assert.LessOrEqual(Mathf.Abs(firstFillVertWorld.x - tavi.transform.position.x), 2f);

            // 5. Mabel visual timers tick during GrayBoxRunController.StepFixed (biting frame clears).
            mabel.TriggerBiteAnim(0.3f);
            mabel.SyncVisual(Object.FindAnyObjectByType<DuneTerrainSystem>().Heightfield);
            Sprite biteFrame = mabel.GetComponentInChildren<SpriteRenderer>().sprite;
            Assert.IsNotNull(art);
            for (int i = 0; i < 35; i++) run.StepFixed(1f / 60f);
            Assert.AreNotSame(art.mabelHeadFrames[6], mabel.transform.Find("Mabel_Head").GetComponent<SpriteRenderer>().sprite);
            Assert.AreNotSame(art.mabelHeadFrames[7], mabel.transform.Find("Mabel_Head").GetComponent<SpriteRenderer>().sprite);
            Assert.IsNotNull(biteFrame);

            // 6. Mabel bite fires hit FX / haptic ONCE and sets LastDamageSource == "BITE".
            MobileHaptics.Enabled = true;
            MobileHaptics.ResetMetricsForTest();
            tavi.Simulation.PlaceForTest(400f, 40f, 100f, 0f, TaviRideMode.GroundedDune, 1);
            Assert.IsTrue(tavi.Simulation.ApplyMabelBite(gm.Tuning));
            Assert.AreEqual("BITE", tavi.Simulation.LastDamageSource);
            Assert.AreEqual(1, MobileHaptics.TriggerCount, "Mabel bite must fire haptic exactly once.");

            // 7. Toll Crab defeat animation finishes and transitions to Inactive + hides SpriteRenderer.
            var terrain = Object.FindAnyObjectByType<DuneTerrainSystem>();
            run.TollCrab.StartEncounter(tavi.WorldX, terrain.Heightfield);
            for (int hit = 0; hit < 4; hit++)
            {
                run.TollCrab.Simulation.ForceOpenClawForTest();
                run.TollCrab.Simulation.TryRegisterClawSlam();
            }
            Assert.AreEqual(TollCrabPhase.Defeated, run.TollCrab.Simulation.Phase);
            for (int i = 0; i < 100; i++) run.StepFixed(1f / 60f);
            Assert.AreEqual(TollCrabPhase.Inactive, run.TollCrab.Simulation.Phase);
            Assert.IsFalse(run.TollCrab.GetComponent<SpriteRenderer>().enabled);
        }
    }
}
