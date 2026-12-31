using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pooled enemy entity supporting Scuttle, Prickler, and Snatcher with final Pixel-Core art,
    /// 4-frame idle, then 0.3s warning and 25% squash hit frames, HP for Pip softening, and flee state.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class GrayBoxEntity : MonoBehaviour, IPoolable
    {
        [SerializeField] private EnemyType enemyType;
        [SerializeField] private float radiusMeters = 12f;

        private SpriteRenderer _spriteRenderer;
        private Sprite[] _frames;
        private float _animClock;

        public string PoolKey { get; set; }
        public EnemyType Type => enemyType;
        public float WorldX { get; set; }
        public float WorldY { get; set; }
        public float BaseY { get; private set; }
        public float RadiusMeters => radiusMeters;
        public bool IsConsumed { get; set; }
        public bool HitTavi { get; set; }
        public bool ThreaderChecked { get; set; }
        public float MinClearanceMeters { get; set; } = float.PositiveInfinity;

        public float Hp { get; set; } = 2f;
        public float MaxHp { get; private set; } = 2f;
        public bool IsFleeing { get; set; }
        public bool HasStolenDew { get; set; }
        public float WarningTimer { get; set; }
        public float HitSquashTimer { get; set; }
        public float BobPhase { get; set; }
        public float AttackCooldown { get; set; } = 1.8f;
        public bool IsProjectile { get; set; }
        public float Vx { get; set; }
        public float Vy { get; set; }

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Configure(EnemyType type, float worldX, float worldY, float radius, ArtLibrary art = null)
        {
            enemyType = type;
            WorldX = worldX;
            WorldY = worldY;
            BaseY = worldY;
            radiusMeters = radius;
            IsConsumed = false;
            HitTavi = false;
            ThreaderChecked = false;
            MinClearanceMeters = float.PositiveInfinity;
            MaxHp = type == EnemyType.Snatcher ? 3f : 2f;
            Hp = MaxHp;
            IsFleeing = false;
            HasStolenDew = false;
            WarningTimer = 0f;
            HitSquashTimer = 0f;
            BobPhase = (worldX * 0.1f) % (Mathf.PI * 2f);
            AttackCooldown = 1.8f;
            IsProjectile = false;
            Vx = 0f;
            Vy = 0f;
            _animClock = 0f;

            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            _frames = ResolveFrames(type, art);
            if (_frames != null && _frames.Length > 0)
            {
                _spriteRenderer.sprite = _frames[0];
            }
            else
            {
                _spriteRenderer.sprite = type == EnemyType.Scuttle
                    ? PixelSpriteFactory.GetScuttleSprite()
                    : PixelSpriteFactory.GetPricklerSprite();
            }

            _spriteRenderer.sortingOrder = type == EnemyType.Snatcher ? 16 : (type == EnemyType.Scuttle ? 12 : 11);
            SyncVisual(0f);
        }

        public void SyncVisual(float dt)
        {
            _animClock += dt;
            if (WarningTimer > 0f) WarningTimer = Mathf.Max(0f, WarningTimer - dt);
            if (HitSquashTimer > 0f) HitSquashTimer = Mathf.Max(0f, HitSquashTimer - dt);

            if (IsProjectile && _frames != null && _frames.Length >= 2 && _spriteRenderer != null)
            {
                _spriteRenderer.sprite = _frames[(Mathf.FloorToInt(_animClock * 10f)) % _frames.Length];
            }
            else if (_frames != null && _frames.Length >= 4 && _spriteRenderer != null)
            {
                // The strip is idle frames, then warning, then hit.
                int idle = _frames.Length - 2;
                int idx = HitSquashTimer > 0f ? idle + 1
                    : WarningTimer > 0f ? idle
                    : Mathf.FloorToInt(_animClock * 8f) % idle;
                _spriteRenderer.sprite = _frames[idx];
                _spriteRenderer.flipX = IsFleeing; // everyone faces Tavi until they run off
            }

            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(WorldX),
                WorldScale.SnapMetersToPixel(WorldY),
                0f);
        }

        private static Sprite[] ResolveFrames(EnemyType type, ArtLibrary art)
        {
            if (art == null) return null;
            switch (type)
            {
                case EnemyType.Scuttle: return art.enemyScuttle;
                case EnemyType.Prickler: return art.enemyPrickler;
                case EnemyType.Snatcher: return art.enemySnatcher;
                case EnemyType.Tumbler: return art.enemyTumbler;
                case EnemyType.Finback: return art.enemyFinback;
                case EnemyType.Potshot: return art.enemyPotshot;
                case EnemyType.Sinker: return art.enemySinker;
                default: return null;
            }
        }

        public void SetProjectileSprite(Sprite[] frames)
        {
            _frames = frames;
            IsProjectile = true;
            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            if (frames != null && frames.Length > 0) _spriteRenderer.sprite = frames[0];
            _spriteRenderer.sortingOrder = 21;
            _spriteRenderer.flipX = false;
        }

        public void OnSpawned()
        {
            IsConsumed = false;
            IsFleeing = false;
            HasStolenDew = false;
        }

        public void OnDespawned()
        {
            IsConsumed = true;
        }
    }
}
