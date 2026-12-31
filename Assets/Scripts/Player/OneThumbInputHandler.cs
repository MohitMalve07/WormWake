using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WormWake
{
    public struct InputFrame
    {
        /// <summary>Thumb is down. A new press means "down": dive in the air, tuck on a downhill.</summary>
        public bool IsHolding;
        /// <summary>Sideways drag, -1 back to 1 forward: steers a dive, brakes on sand.</summary>
        public float SlideX;
        /// <summary>Swipe up means "up": hop, Gust, or jump off Mabel.</summary>
        public bool GustFlickTriggered;
    }

    /// <summary>
    /// New Input System one-thumb reader for touch, mouse and keyboard. The newest finger is in charge.
    /// Taps and swipes are kept until the next fixed step takes them, so none are lost between frames.
    /// </summary>
    [DefaultExecutionOrder(-50)] // Reads the thumb before the ride steps, so a tap counts in the frame it happens.
    public class OneThumbInputHandler : MonoBehaviour
    {
        private const int NoTouch = 0;
        private const int MouseId = -1;

        [SerializeField] private GameTuningConfig tuning;

        private readonly ThumbGestureReader _thumb = new ThumbGestureReader();
        private int _activeId = NoTouch;
        private bool _pressWaiting;
        private bool _swipeWaiting;
        private bool _lastHolding;
        private bool _keyHold;
        private float _keyLean;

        private bool _useSimulatedInput;
        private bool _simHolding;
        private float _simSlideX;
        private bool _simGustLatched;

        public void SetTuning(GameTuningConfig config)
        {
            tuning = config;
        }

        public void SetSimulatedInput(bool enabled, bool holding, float slideX, bool triggerGustFlick = false)
        {
            _useSimulatedInput = enabled;
            _simHolding = holding;
            _simSlideX = Mathf.Clamp(slideX, -1f, 1f);
            if (triggerGustFlick) _simGustLatched = true;
        }

        public void ResetInput()
        {
            _thumb.Reset();
            _activeId = NoTouch;
            _pressWaiting = false;
            _swipeWaiting = false;
            _lastHolding = false;
            _keyHold = false;
            _keyLean = 0f;
            _simGustLatched = false;
        }

        private void Update()
        {
            if (_useSimulatedInput) return;
            // A finger still down from PLAY or RESUME is dropped here and must lift before it can steer.
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                ResetInput();
                return;
            }
            SamplePointers();
            SampleKeyboard();
            _pressWaiting |= _thumb.TakePress();
            _swipeWaiting |= _thumb.TakeSwipeUp();
        }

        public InputFrame ConsumeFixedFrame()
        {
            if (_useSimulatedInput)
            {
                var frame = new InputFrame
                {
                    IsHolding = _simHolding,
                    SlideX = _simSlideX,
                    GustFlickTriggered = _simGustLatched
                };
                _simGustLatched = false;
                return frame;
            }

            bool holding = _thumb.IsPressing || _keyHold;
            if (_pressWaiting)
            {
                // Tapped again before the last press was seen to end: show the gap first, then the new press.
                holding = !_lastHolding;
                if (holding) _pressWaiting = false;
            }
            _lastHolding = holding;

            var outFrame = new InputFrame
            {
                IsHolding = holding,
                SlideX = _keyLean != 0f ? _keyLean : _thumb.Lean,
                GustFlickTriggered = _swipeWaiting
            };
            _swipeWaiting = false;
            return outFrame;
        }

        private void SamplePointers()
        {
            var screen = Touchscreen.current;
            if (screen != null)
            {
                var touches = screen.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (touches[i].press.wasPressedThisFrame)
                        BeginPointer(touches[i].touchId.ReadValue(), touches[i].startPosition.ReadValue());
                }
                if (_activeId > 0)
                {
                    bool found = false;
                    for (int i = 0; i < touches.Count; i++)
                    {
                        if (touches[i].touchId.ReadValue() != _activeId) continue;
                        found = true;
                        MovePointer(touches[i].position.ReadValue(), touches[i].press.isPressed);
                        break;
                    }
                    if (!found) EndPointer();
                    return;
                }
            }

            // Mouse or stylus.
            var pointer = Pointer.current;
            if (pointer == null || pointer is Touchscreen) return;
            if (pointer.press.wasPressedThisFrame) BeginPointer(MouseId, pointer.position.ReadValue());
            if (_activeId == MouseId) MovePointer(pointer.position.ReadValue(), pointer.press.isPressed);
        }

        private void BeginPointer(int id, Vector2 pos)
        {
            if (IsScreenPointOverUiButton(pos)) return;
            _activeId = id;
            _thumb.Begin(pos);
        }

        private void MovePointer(Vector2 pos, bool stillDown)
        {
            // Read the last position too, so a flick that ends within one frame still counts.
            float pxPerMm = ThumbGestureReader.PixelsPerMm(Screen.dpi, Screen.width, Screen.height);
            _thumb.Move(
                pos,
                Time.unscaledDeltaTime,
                pxPerMm,
                tuning != null ? tuning.swipeUpMm : 4f,
                tuning != null ? tuning.leanDeadMm : 2.5f,
                tuning != null ? tuning.leanFullMm : 12f);
            if (!stillDown) EndPointer();
        }

        private void EndPointer()
        {
            _activeId = NoTouch;
            _thumb.End();
        }

        private void SampleKeyboard()
        {
            _keyHold = false;
            _keyLean = 0f;
            var kb = Keyboard.current;
            if (kb == null) return;
            _keyHold = kb.spaceKey.isPressed || kb.sKey.isPressed || kb.downArrowKey.isPressed;
            _pressWaiting |= kb.spaceKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
            _swipeWaiting |= kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) _keyLean -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) _keyLean += 1f;
        }

        private readonly System.Collections.Generic.List<RaycastResult> _uiHits = new System.Collections.Generic.List<RaycastResult>(8);
        private PointerEventData _cachedPointerData;
        private EventSystem _cachedEventSystem;

        private bool IsScreenPointOverUiButton(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (_cachedPointerData == null || _cachedEventSystem != es)
            {
                _cachedEventSystem = es;
                _cachedPointerData = new PointerEventData(es);
            }
            _cachedPointerData.position = screenPos;
            _uiHits.Clear();
            es.RaycastAll(_cachedPointerData, _uiHits);
            for (int i = 0; i < _uiHits.Count; i++)
            {
                var go = _uiHits[i].gameObject;
                if (go != null && go.GetComponentInParent<Selectable>() != null)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
