using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Pooled floating kite offering rendered with kite_base + distinct badge icon (zero pause).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class KiteOfferItem : MonoBehaviour, IPoolable
    {
        private SpriteRenderer _baseRenderer;
        private PixelSpriteAnimator _baseAnimator;
        private SpriteRenderer _badgeRenderer;

        public string PoolKey { get; set; }
        public KiteType Type { get; private set; }
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public float RadiusMeters => 18f;

        public void Configure(KiteType type, int badgeIndex, float worldX, float worldY, ArtLibrary art)
        {
            Type = type;
            WorldX = worldX;
            WorldY = worldY;

            if (_baseRenderer == null) _baseRenderer = GetComponent<SpriteRenderer>();
            if (_baseAnimator == null) _baseAnimator = GetComponent<PixelSpriteAnimator>();
            if (_baseAnimator == null) _baseAnimator = gameObject.AddComponent<PixelSpriteAnimator>();
            _baseRenderer.sortingOrder = 17;

            if (_badgeRenderer == null)
            {
                var child = transform.Find("Badge");
                var go = child != null ? child.gameObject : new GameObject("Badge");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = WorldScale.MetersToWorld(0f, 9f, 0f);
                _badgeRenderer = go.GetComponent<SpriteRenderer>();
                if (_badgeRenderer == null) _badgeRenderer = go.AddComponent<SpriteRenderer>();
                _badgeRenderer.sortingOrder = 18;
            }

            if (art != null && art.kiteSprites != null && art.kiteSprites.Length > 0)
            {
                _baseAnimator.Play(art.kiteSprites, 4f, loop: true);
            }
            if (art != null && badgeIndex >= 6 && art.kiteBadgesPhase8 != null && art.kiteBadgesPhase8.Length > 0)
            {
                int safeIdx = Mathf.Clamp(badgeIndex - 6, 0, art.kiteBadgesPhase8.Length - 1);
                _badgeRenderer.sprite = art.kiteBadgesPhase8[safeIdx];
                _badgeRenderer.enabled = true;
            }
            else if (art != null && art.kiteBadges != null && art.kiteBadges.Length > 0)
            {
                int safeIdx = Mathf.Clamp(badgeIndex, 0, art.kiteBadges.Length - 1);
                _badgeRenderer.sprite = art.kiteBadges[safeIdx];
                _badgeRenderer.enabled = true;
            }
            else
            {
                _badgeRenderer.enabled = false;
            }

            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(worldX),
                WorldScale.SnapMetersToPixel(worldY),
                0f);
        }

        public void OnSpawned() { }
        public void OnDespawned()
        {
            if (_baseAnimator != null) _baseAnimator.Stop();
        }
    }
}
