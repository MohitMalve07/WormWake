using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pooled Dew teardrop pickup (static crest arcs and upward-erupting Wake drops).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class DewPickup : MonoBehaviour, IPoolable
    {
        private SpriteRenderer _spriteRenderer;

        public string PoolKey { get; set; }
        public float WorldX { get; set; }
        public float WorldY { get; set; }
        public float Vx { get; set; }
        public float Vy { get; set; }
        public bool IsErupting { get; set; }
        public float Lifetime { get; set; }
        public int BaseDewValue { get; set; } = 1;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Configure(float x, float y, float vx, float vy, bool erupting, int baseValue = 1, Sprite[] animFrames = null)
        {
            WorldX = x;
            WorldY = y;
            Vx = vx;
            Vy = vy;
            IsErupting = erupting;
            Lifetime = erupting ? 1.4f : 30f;
            BaseDewValue = baseValue;

            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            if (animFrames != null && animFrames.Length > 0)
            {
                var anim = GetComponent<PixelSpriteAnimator>();
                if (anim == null) anim = gameObject.AddComponent<PixelSpriteAnimator>();
                anim.Play(animFrames, 6f, loop: true);
            }
            else
            {
                _spriteRenderer.sprite = PixelSpriteFactory.GetDewSprite();
            }
            _spriteRenderer.sortingOrder = 15;
            SyncTransform();
        }

        public void SyncTransform()
        {
            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(WorldX),
                WorldScale.SnapMetersToPixel(WorldY),
                0f);
        }

        public void OnSpawned()
        {
            IsErupting = false;
            Vx = 0f;
            Vy = 0f;
        }

        public void OnDespawned()
        {
            IsErupting = false;
            var anim = GetComponent<PixelSpriteAnimator>();
            if (anim != null) anim.Stop();
        }
    }
}
