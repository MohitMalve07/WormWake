using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Physical Best-Run Flag planted in the sand at the player's personal best (GDD p. 12).
    /// Hidden when target distance is under 50 m; switches pennant to Dew Cyan when passed.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BestRunFlagMarker : MonoBehaviour
    {
        public const int MinDisplayMeters = 50;

        private SpriteRenderer _sr;
        private int _targetMeters;
        private bool _passed;
        private bool _hasTarget;

        public int TargetMeters => _targetMeters;
        public bool IsPassed => _passed;
        public bool IsVisible => _sr != null && _sr.enabled;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _sr.sortingOrder = 14;
            _sr.enabled = false;
        }

        public void SetTarget(int bestMeters, DuneHeightfield terrain)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            _targetMeters = bestMeters;
            _passed = false;
            _hasTarget = bestMeters >= MinDisplayMeters;

            if (!_hasTarget)
            {
                _sr.enabled = false;
                return;
            }

            _sr.sprite = PixelSpriteFactory.GetBestRunFlagSprite(passed: false);
            _sr.enabled = true;
            SyncPosition(terrain);
        }

        public bool CheckAndStep(float taviX, DuneHeightfield terrain)
        {
            if (!_hasTarget) return false;
            SyncPosition(terrain);

            if (!_passed && WorldScale.ToTraveled(taviX) >= _targetMeters)
            {
                _passed = true;
                if (_sr != null) _sr.sprite = PixelSpriteFactory.GetBestRunFlagSprite(passed: true);
                return true;
            }
            return false;
        }

        private void SyncPosition(DuneHeightfield terrain)
        {
            if (terrain == null) return;
            float x = WorldScale.TraveledToWorldX(_targetMeters);
            float gy = terrain.GetHeight(x);
            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(x),
                WorldScale.SnapMetersToPixel(gy),
                0f);
        }
    }
}
