using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Shows on the sand where a dive started now would land, and how it ends: cyan arrow = good,
    /// cream dash = nothing gained, magenta cross = it hurts. Shapes differ too, for players who cannot see the colors.
    /// </summary>
    public class LandingMarker : MonoBehaviour
    {
        private const float MinHeightMeters = 6f;
        private const float DangerRadiusMeters = 26f;
        private const float SlamRadiusMeters = 18f;

        private SpriteRenderer _renderer;

        public bool IsVisible => _renderer != null && _renderer.enabled;
        public LandingOutcome Shown { get; private set; }
        public float LandX { get; private set; }

        private void Awake()
        {
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sortingOrder = 17;
            _renderer.enabled = false;
        }

        public void Hide() => _renderer.enabled = false;

        public void Sync(TaviSurfSimulation tavi, DuneHeightfield terrain, GrayBoxEntitySpawner spawner, GameTuningConfig tuning, RunProgressionModifiers progMods, float lean)
        {
            _renderer.enabled = tavi.Mode == TaviRideMode.Airborne
                && tavi.Y - terrain.GetHeight(tavi.X) >= MinHeightMeters
                && tavi.PredictDiveLanding(terrain, tuning, progMods, lean, out float x, out LandingOutcome outcome)
                && Place(x, terrain.GetHeight(x), outcome, spawner);
        }

        private bool Place(float x, float groundY, LandingOutcome outcome, GrayBoxEntitySpawner spawner)
        {
            if (spawner != null)
            {
                var enemies = spawner.ActiveEntities;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (e == null || e.IsConsumed) continue;
                    float dx = Mathf.Abs(e.WorldX - x);
                    float dy = Mathf.Abs(e.WorldY - groundY);
                    if ((e.Type == EnemyType.Prickler || e.Type == EnemyType.Tumbler) && dx < DangerRadiusMeters && dy < DangerRadiusMeters)
                    {
                        outcome = LandingOutcome.FacePlant;
                        break;
                    }
                    if (e.Type == EnemyType.Scuttle && dx < SlamRadiusMeters && dy < SlamRadiusMeters) outcome = LandingOutcome.Clean;
                }
            }

            LandX = x;
            Shown = outcome;
            _renderer.sprite = PixelSpriteFactory.GetLandingMarkerSprite(outcome);
            transform.position = WorldScale.MetersToWorld(WorldScale.SnapMetersToPixel(x), WorldScale.SnapMetersToPixel(groundY + 3f), 0f);
            return true;
        }
    }
}
