using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WormWake
{
    public struct InputFrame
    {
        public bool IsHolding;
        public float SlideX;
        public bool GustFlickTriggered;
    }

    /// <summary>
    /// New Input System one-thumb input reader supporting Touch, Pointer/Mouse, and Keyboard debug parity.
    /// Zero legacy UnityEngine.Input usage and zero per-frame allocations.
    /// </summary>
    public class OneThumbInputHandler : MonoBehaviour
    {
        private const int SampleCapacity = 16;
        private const float SlideFullRangeVirtualPx = 40f;

        private struct TouchSample
        {
            public float Time;
            public float VirtualY;
        }

        [SerializeField] private GameTuningConfig tuning;

        private readonly TouchSample[] _samples = new TouchSample[SampleCapacity];
        private int _sampleHead;
        private int _sampleCount;
        private bool _wasPointerDown;
        private float _anchorVirtualX;
        private bool _gustLatched;

        private bool _useSimulatedInput;
        private bool _simHolding;
        private float _simSlideX;
        private bool _simGustLatched;

        private InputFrame _currentFrame;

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
            _sampleHead = 0;
            _sampleCount = 0;
            _wasPointerDown = false;
            _gustLatched = false;
            _simGustLatched = false;
            _currentFrame = default;
        }

        private void Update()
        {
            if (_useSimulatedInput) return;
            SampleLiveInput();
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

            // Re-sample keyboard/pointer safely in case FixedUpdate ticks multiple times per frame.
            if (!_gustLatched)
            {
                var kb = Keyboard.current;
                if (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                {
                    _gustLatched = true;
                }
            }

            var outFrame = new InputFrame
            {
                IsHolding = _currentFrame.IsHolding,
                SlideX = _currentFrame.SlideX,
                GustFlickTriggered = _gustLatched
            };
            _gustLatched = false;
            return outFrame;
        }

        private readonly System.Collections.Generic.List<RaycastResult> _uiHits = new System.Collections.Generic.List<RaycastResult>(8);
        private PointerEventData _cachedPointerData;
        private EventSystem _cachedEventSystem;

        private void SampleLiveInput()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
            {
                _wasPointerDown = false;
                _currentFrame = default;
                return;
            }

            float refHeight = tuning != null ? tuning.refResolutionY : WorldScale.RefHeightMeters;
            float flickMinPx = tuning != null ? tuning.flickMinPixels : 12f;
            float flickMaxSec = tuning != null ? tuning.flickMaxSeconds : 0.10f;
            float virtualScale = Mathf.Max(1f, Screen.height / Mathf.Max(1f, refHeight));

            bool pointerDown = false;
            Vector2 pointerScreenPos = Vector2.zero;

            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                Vector2 pos = touch.primaryTouch.position.ReadValue();
                if (_wasPointerDown || !IsScreenPointOverUiButton(pos))
                {
                    pointerDown = true;
                    pointerScreenPos = pos;
                }
            }
            else
            {
                var pointer = Pointer.current;
                if (pointer != null && pointer.press.isPressed)
                {
                    Vector2 pos = pointer.position.ReadValue();
                    if (_wasPointerDown || !IsScreenPointOverUiButton(pos))
                    {
                        pointerDown = true;
                        pointerScreenPos = pos;
                    }
                }
            }

            bool keyHold = false;
            float keySlide = 0f;
            var kb = Keyboard.current;
            if (kb != null)
            {
                keyHold = kb.spaceKey.isPressed || kb.sKey.isPressed || kb.downArrowKey.isPressed;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keySlide -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keySlide += 1f;
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                {
                    _gustLatched = true;
                }
            }

            float slideX = keySlide;
            if (pointerDown)
            {
                float vx = pointerScreenPos.x / virtualScale;
                float vy = pointerScreenPos.y / virtualScale;
                float now = Time.unscaledTime;

                if (!_wasPointerDown)
                {
                    _anchorVirtualX = vx;
                    _sampleHead = 0;
                    _sampleCount = 0;
                }
                else
                {
                    float dx = vx - _anchorVirtualX;
                    slideX = Mathf.Clamp(dx / SlideFullRangeVirtualPx, -1f, 1f);
                }

                PushSample(now, vy);
                if (CheckUpwardFlick(now, vy, flickMinPx, flickMaxSec))
                {
                    _gustLatched = true;
                    _sampleHead = 0;
                    _sampleCount = 0;
                }
            }
            else if (_wasPointerDown)
            {
                _sampleHead = 0;
                _sampleCount = 0;
            }

            _wasPointerDown = pointerDown;
            _currentFrame.IsHolding = pointerDown || keyHold;
            _currentFrame.SlideX = Mathf.Clamp(slideX, -1f, 1f);
        }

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

        private void PushSample(float time, float virtualY)
        {
            _samples[_sampleHead] = new TouchSample { Time = time, VirtualY = virtualY };
            _sampleHead = (_sampleHead + 1) % SampleCapacity;
            if (_sampleCount < SampleCapacity) _sampleCount++;
        }

        private bool CheckUpwardFlick(float now, float currentVirtualY, float flickMinPx, float flickMaxSec)
        {
            for (int i = 0; i < _sampleCount; i++)
            {
                int idx = (_sampleHead - 1 - i + SampleCapacity) % SampleCapacity;
                var sample = _samples[idx];
                float dt = now - sample.Time;
                if (dt > flickMaxSec) break;
                if (currentVirtualY - sample.VirtualY >= flickMinPx)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
