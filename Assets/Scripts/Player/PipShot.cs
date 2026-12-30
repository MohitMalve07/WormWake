using UnityEngine;

namespace WormWake
{
    public static class PipCombatMath
    {
        public const float BaseFireIntervalSeconds = 1.15f;

        /// <summary>Fox Fire doubles Pip's fire rate while Tavi is in the air (GDD p. 6).</summary>
        public static float GetFireInterval(bool airborne, RunKiteModifiers kiteMods)
        {
            return (airborne && kiteMods.HasFoxFire)
                ? BaseFireIntervalSeconds * 0.5f
                : BaseFireIntervalSeconds;
        }
    }

    /// <summary>
    /// Pooled pebble projectile fired automatically by Pip toward the nearest threat ahead.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class PipShot : MonoBehaviour, IPoolable
    {
        private SpriteRenderer _sr;
        private static Sprite _pebbleSprite;

        public string PoolKey { get; set; }
        public float WorldX { get; set; }
        public float WorldY { get; set; }
        public float Vx { get; set; }
        public float Vy { get; set; }
        public float Lifetime { get; set; }
        public float Damage { get; set; } = 1f;

        public void Configure(float x, float y, float vx, float vy, float damage)
        {
            WorldX = x;
            WorldY = y;
            Vx = vx;
            Vy = vy;
            Lifetime = 1.2f;
            Damage = damage;

            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_pebbleSprite == null) _pebbleSprite = BuildPebbleSprite();
            _sr.sprite = _pebbleSprite;
            _sr.sortingOrder = 22;
            SyncTransform();
        }

        public void SyncTransform()
        {
            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(WorldX),
                WorldScale.SnapMetersToPixel(WorldY),
                0f);
        }

        public void OnSpawned() { }
        public void OnDespawned() { }

        private static Sprite BuildPebbleSprite()
        {
            const int w = 5, h = 5;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 ink = MiragePalette.GetColor32(MirageColor.I0);
            Color32 cyan = MiragePalette.GetColor32(MirageColor.W2);
            Color32 glint = MiragePalette.GetColor32(MirageColor.W3);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            px[0 * w + 2] = ink;
            px[1 * w + 1] = ink; px[1 * w + 2] = cyan; px[1 * w + 3] = ink;
            px[2 * w + 0] = ink; px[2 * w + 1] = cyan; px[2 * w + 2] = glint; px[2 * w + 3] = cyan; px[2 * w + 4] = ink;
            px[3 * w + 1] = ink; px[3 * w + 2] = cyan; px[3 * w + 3] = ink;
            px[4 * w + 2] = ink;
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(2f / w, 2f / h), WorldScale.PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
    }
}
