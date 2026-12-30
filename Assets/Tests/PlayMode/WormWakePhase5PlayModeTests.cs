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
            fb.OnPointerDown(ped);
            yield return null;
            Assert.IsTrue(fb.enabled);
            fb.OnPointerUp(ped);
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
    }
}
