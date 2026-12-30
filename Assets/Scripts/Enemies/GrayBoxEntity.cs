using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pooled Phase 1 gray-box enemy marker (Scuttle or Prickler).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class GrayBoxEntity : MonoBehaviour, IPoolable
    {
        [SerializeField] private EnemyType enemyType;
        [SerializeField] private float radiusMeters = 12f;

        private SpriteRenderer _spriteRenderer;

        public string PoolKey { get; set; }
        public EnemyType Type => enemyType;
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public float RadiusMeters => radiusMeters;
        public bool IsConsumed { get; set; }
        public bool HitTavi { get; set; }
        public bool ThreaderChecked { get; set; }
        public float MinClearanceMeters { get; set; } = float.PositiveInfinity;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Configure(EnemyType type, float worldX, float worldY, float radius)
        {
            enemyType = type;
            WorldX = worldX;
            WorldY = worldY;
            radiusMeters = radius;
            IsConsumed = false;
            HitTavi = false;
            ThreaderChecked = false;
            MinClearanceMeters = float.PositiveInfinity;

            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            _spriteRenderer.sprite = type == EnemyType.Scuttle
                ? PixelSpriteFactory.GetScuttleSprite()
                : PixelSpriteFactory.GetPricklerSprite();
            _spriteRenderer.sortingOrder = type == EnemyType.Scuttle ? 12 : 11;

            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(worldX),
                WorldScale.SnapMetersToPixel(worldY),
                0f);
        }

        public void OnSpawned()
        {
            IsConsumed = false;
        }

        public void OnDespawned()
        {
            IsConsumed = true;
        }
    }
}
