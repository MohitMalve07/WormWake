using System;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Frame-accurate sprite-strip animator tuned for pixel art (Art Bible VFX cadence: 14 fps).
    /// Avoids dozens of AnimatorController assets and guarantees crisp frame timing.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class PixelSpriteAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private float defaultFps = 14f;

        private Sprite[] _frames;
        private float _fps = 14f;
        private bool _loop = true;
        private float _timer;
        private int _frameIndex;
        private bool _isPlaying;
        private Action _onComplete;
        private bool _useUnscaledTime;

        public SpriteRenderer Renderer
        {
            get
            {
                if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
                return spriteRenderer;
            }
        }

        public int CurrentFrame => _frameIndex;
        public bool IsPlaying => _isPlaying;
        public Sprite[] CurrentFrames => _frames;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Play(
            Sprite[] frames,
            float fps = -1f,
            bool loop = true,
            bool restart = false,
            Action onComplete = null,
            bool useUnscaledTime = false)
        {
            if (frames == null || frames.Length == 0) return;

            bool sameClip = _frames == frames;
            if (sameClip && !restart && _isPlaying)
            {
                _fps = fps > 0f ? fps : defaultFps;
                _loop = loop;
                _useUnscaledTime = useUnscaledTime;
                return;
            }

            _frames = frames;
            _fps = fps > 0f ? fps : defaultFps;
            _loop = loop;
            _onComplete = onComplete;
            _useUnscaledTime = useUnscaledTime;
            _frameIndex = 0;
            _timer = 0f;
            _isPlaying = true;

            if (Renderer != null) Renderer.sprite = _frames[0];
        }

        public void PlaySingle(Sprite sprite)
        {
            _frames = null;
            _isPlaying = false;
            _onComplete = null;
            if (Renderer != null) Renderer.sprite = sprite;
        }

        public void SetFrame(int index)
        {
            if (_frames == null || _frames.Length == 0) return;
            _frameIndex = Mathf.Clamp(index, 0, _frames.Length - 1);
            if (Renderer != null) Renderer.sprite = _frames[_frameIndex];
        }

        public void Stop()
        {
            _isPlaying = false;
            _onComplete = null;
        }

        private void Update()
        {
            if (!_isPlaying || _frames == null || _frames.Length <= 1) return;

            float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt <= 0f) return;

            float frameDuration = 1f / Mathf.Max(0.1f, _fps);
            _timer += dt;
            if (_timer < frameDuration) return;

            _timer -= frameDuration;
            _frameIndex++;

            if (_frameIndex >= _frames.Length)
            {
                if (_loop)
                {
                    _frameIndex = 0;
                }
                else
                {
                    _frameIndex = _frames.Length - 1;
                    _isPlaying = false;
                    if (Renderer != null) Renderer.sprite = _frames[_frameIndex];
                    var callback = _onComplete;
                    _onComplete = null;
                    callback?.Invoke();
                    return;
                }
            }

            if (Renderer != null) Renderer.sprite = _frames[_frameIndex];
        }
    }
}
