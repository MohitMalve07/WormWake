using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pooled one-shot pixel VFX playing at 14 fps (Art Bible p. 9) and auto-despawning on completion.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(PixelSpriteAnimator))]
    public class VfxOneShot : MonoBehaviour, IPoolable
    {
        private SpriteRenderer _spriteRenderer;
        private PixelSpriteAnimator _animator;
        private PoolManager _pool;
        private int _spawnToken;
        private Transform _rider;
        private Vector3 _fromRider;

        public string PoolKey { get; set; }

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _animator = GetComponent<PixelSpriteAnimator>();
        }

        public void Play(PoolManager pool, Sprite[] frames, float worldXM, float worldYM, int sortingOrder, float fps = 14f, Transform rider = null)
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            if (_animator == null) _animator = GetComponent<PixelSpriteAnimator>();

            _pool = pool;
            _spawnToken = pool != null ? pool.GetSpawnToken(gameObject) : 0;

            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(worldXM),
                WorldScale.SnapMetersToPixel(worldYM),
                0f);
            _spriteRenderer.sortingOrder = sortingOrder;
            _rider = rider;
            if (rider != null) _fromRider = transform.position - rider.position;

            if (frames == null || frames.Length == 0)
            {
                DespawnSelf();
                return;
            }

            _animator.Play(frames, fps, loop: false, restart: true, onComplete: DespawnSelf);
        }

        // After the rider has moved. Left where it started, an effect is off the screen before it has played out.
        private void LateUpdate()
        {
            if (_rider != null) transform.position = _rider.position + _fromRider;
        }

        private void DespawnSelf()
        {
            if (_pool != null)
            {
                _pool.DespawnIfTokenMatches(gameObject, _spawnToken);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public void OnSpawned() { }

        public void OnDespawned()
        {
            if (_animator != null) _animator.Stop();
            _spawnToken = 0;
            _rider = null;
        }
    }
}
