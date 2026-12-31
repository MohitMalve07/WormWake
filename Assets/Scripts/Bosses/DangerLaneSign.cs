using UnityEngine;

namespace WormWake
{
    /// <summary>Danger arrows that run from a boss to Tavi before it strikes: along the sand (jump!) or up in the air (stay low!).</summary>
    public class DangerLaneSign : MonoBehaviour
    {
        private const int Arrows = 6;
        private const float SpacingMeters = 16f;
        private const float LowLaneMeters = 9f;
        private const float HighLaneMeters = 36f;

        private readonly SpriteRenderer[] _arrows = new SpriteRenderer[Arrows];

        private void Build()
        {
            for (int i = 0; i < Arrows; i++)
            {
                var go = new GameObject("Arrow_" + i);
                go.transform.SetParent(transform, false);
                _arrows[i] = go.AddComponent<SpriteRenderer>();
                _arrows[i].sprite = PixelSpriteFactory.GetDangerArrowSprite();
                _arrows[i].sortingOrder = 16;
                _arrows[i].enabled = false;
            }
        }

        public void Hide()
        {
            if (_arrows[0] == null) return;
            foreach (var a in _arrows) a.enabled = false;
        }

        /// <param name="fromX">The arrows start here, so they never lie across the boss.</param>
        public void Show(bool high, float secondsLeft, float fromX, float taviX, DuneHeightfield terrain)
        {
            if (_arrows[0] == null) Build();
            float way = fromX < taviX ? 1f : -1f;
            float march = Mathf.Repeat(-secondsLeft * 60f, SpacingMeters);
            for (int i = 0; i < Arrows; i++)
            {
                float x = taviX + way * (8f - i * SpacingMeters + march);
                _arrows[i].enabled = (x - fromX) * way > 0f;
                if (!_arrows[i].enabled) continue;
                _arrows[i].flipX = way < 0f;
                float y = (terrain != null ? terrain.GetHeight(x) : 0f) + (high ? HighLaneMeters : LowLaneMeters);
                _arrows[i].transform.position = WorldScale.MetersToWorld(WorldScale.SnapMetersToPixel(x), WorldScale.SnapMetersToPixel(y), 0f);
            }
        }
    }
}
