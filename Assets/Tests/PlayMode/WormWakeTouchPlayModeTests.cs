using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace WormWake.Tests
{
    /// <summary>Real touch events, read by the real input handler.</summary>
    public class WormWakeTouchPlayModeTests
    {
        private Touchscreen _screen;
        private OneThumbInputHandler _input;
        private GameObject _go;
        private float _mm;
        private Vector2 _mid;
        private InputSettings.BackgroundBehavior _oldBackground;
        private InputSettings.EditorInputBehaviorInPlayMode _oldEditor;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var op = SceneManager.LoadSceneAsync("WormWake", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;
            Object.FindAnyObjectByType<GrayBoxRunController>().StartNewRun(7);
            yield return null;
            // Without this Unity drops every touch while its window is in the background.
            _oldBackground = InputSystem.settings.backgroundBehavior;
            _oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _screen = InputSystem.AddDevice<Touchscreen>();
            _go = new GameObject("TestInput");
            _input = _go.AddComponent<OneThumbInputHandler>();
            _mm = ThumbGestureReader.PixelsPerMm(Screen.dpi, Screen.width, Screen.height);
            _mid = new Vector2(Screen.width * 0.5f, Screen.height * 0.3f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_go);
            InputSystem.RemoveDevice(_screen);
            InputSystem.settings.backgroundBehavior = _oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = _oldEditor;
        }

        private void Touch(int id, TouchPhase phase, Vector2 pos) =>
            InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, phase = phase, position = pos });

        [UnityTest]
        public IEnumerator Touch_TapSwipeAndSecondThumbAllArrive()
        {
            // A tap that starts and ends between two fixed steps still gives one press, then one release.
            Touch(1, TouchPhase.Began, _mid);
            yield return null;
            Touch(1, TouchPhase.Ended, _mid);
            yield return null;
            var f = _input.ConsumeFixedFrame();
            Assert.IsTrue(f.IsHolding);
            Assert.IsFalse(f.GustFlickTriggered);
            Assert.IsFalse(_input.ConsumeFixedFrame().IsHolding);

            // A swipe up ending on its last sample.
            Touch(2, TouchPhase.Began, _mid);
            yield return null;
            Touch(2, TouchPhase.Ended, _mid + Vector2.up * 9f * _mm);
            yield return null;
            Assert.IsTrue(_input.ConsumeFixedFrame().GustFlickTriggered);
            Assert.IsFalse(_input.ConsumeFixedFrame().GustFlickTriggered, "One swipe, one jump.");
            _input.ConsumeFixedFrame();

            // The other thumb lands while the first still rests: the newest one is in charge.
            Touch(3, TouchPhase.Began, _mid);
            yield return null;
            Assert.IsTrue(_input.ConsumeFixedFrame().IsHolding);
            Touch(4, TouchPhase.Began, _mid + Vector2.right * 20f * _mm);
            yield return null;
            Assert.IsFalse(_input.ConsumeFixedFrame().IsHolding, "A new press shows a gap first.");
            Assert.IsTrue(_input.ConsumeFixedFrame().IsHolding);
            Touch(4, TouchPhase.Ended, _mid + Vector2.right * 20f * _mm);
            yield return null;
            Assert.IsFalse(_input.ConsumeFixedFrame().IsHolding);
            Touch(3, TouchPhase.Ended, _mid);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Touch_HeldOverFromAMenuDoesNothing()
        {
            var gm = GameStateManager.Instance;
            gm.SetState(GameState.MainMenu);
            Touch(1, TouchPhase.Began, _mid);
            yield return null;
            Assert.IsTrue(_screen.primaryTouch.press.isPressed, "The touch itself must arrive.");
            gm.SetState(GameState.Playing);
            yield return null;
            Touch(1, TouchPhase.Moved, _mid + Vector2.up * 9f * _mm);
            yield return null;
            var f = _input.ConsumeFixedFrame();
            Assert.IsFalse(f.IsHolding || f.GustFlickTriggered);
            Touch(1, TouchPhase.Ended, _mid);
            yield return null;
        }
    }
}
