using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// MonoBehaviour wrapper around MabelSimulation rendering Mabel's Mirage 32 head
    /// and 12 ring segments placed along her rideable arch spline.
    /// </summary>
    public class MabelController : MonoBehaviour
    {
        private const int RingCount = 12;
        private const int MaxRelicMarkers = 6;

        [SerializeField] private int sortingOrder = 18;

        private readonly MabelSimulation _simulation = new MabelSimulation();
        private SpriteRenderer _headRenderer;
        private SpriteRenderer[] _ringRenderers;
        private SpriteRenderer[] _relicRenderers;
        private int _visibleRelicCount;

        public MabelSimulation Simulation => _simulation;
        public IMabelArchSurface ArchSurface => _simulation;

        private void Awake()
        {
            EnsureVisuals();
            _simulation.OnWakeZoneChanged += HandleWakeZoneChanged;
        }

        private void OnDestroy()
        {
            _simulation.OnWakeZoneChanged -= HandleWakeZoneChanged;
        }

        private void EnsureVisuals()
        {
            if (_headRenderer == null)
            {
                var headGo = new GameObject("Mabel_Head");
                headGo.transform.SetParent(transform, false);
                _headRenderer = headGo.AddComponent<SpriteRenderer>();
                _headRenderer.sprite = PixelSpriteFactory.GetMabelHeadSprite();
                _headRenderer.sortingOrder = sortingOrder + 1;
            }

            if (_ringRenderers == null || _ringRenderers.Length != RingCount)
            {
                _ringRenderers = new SpriteRenderer[RingCount];
                Sprite ringSprite = PixelSpriteFactory.GetMabelRingSprite();
                for (int i = 0; i < RingCount; i++)
                {
                    var ringGo = new GameObject($"Mabel_Ring_{i:00}");
                    ringGo.transform.SetParent(transform, false);
                    var sr = ringGo.AddComponent<SpriteRenderer>();
                    sr.sprite = ringSprite;
                    sr.sortingOrder = sortingOrder - (i % 2);
                    sr.enabled = false;
                    _ringRenderers[i] = sr;
                }
            }

            if (_relicRenderers == null || _relicRenderers.Length != MaxRelicMarkers)
            {
                _relicRenderers = new SpriteRenderer[MaxRelicMarkers];
                Sprite relicSprite = PixelSpriteFactory.GetRelicSprite();
                for (int i = 0; i < MaxRelicMarkers; i++)
                {
                    var relGo = new GameObject($"Mabel_Relic_{i:00}");
                    relGo.transform.SetParent(transform, false);
                    var sr = relGo.AddComponent<SpriteRenderer>();
                    sr.sprite = relicSprite;
                    sr.sortingOrder = sortingOrder + 2;
                    sr.enabled = false;
                    _relicRenderers[i] = sr;
                }
            }
        }

        public void SetVisibleRelicCount(int count)
        {
            _visibleRelicCount = Mathf.Clamp(count, 0, MaxRelicMarkers);
        }

        public void ResetForRun(
            float taviStartX,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            EnsureVisuals();
            _simulation.Reset(taviStartX, tuning, progMods, kiteMods);
            SyncVisual(null);
        }

        public void StepSimulation(
            float dt,
            TaviController tavi,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            if (tavi == null) return;

            _simulation.Step(dt, tavi.WorldX, tavi.Speed, terrain, tuning, progMods, kiteMods);

            if (_simulation.CanBiteTavi(tavi.WorldX))
            {
                if (tavi.Simulation.ApplyMabelBite(tuning))
                {
                    _simulation.NotifyBiteCompleted(tavi.WorldX, tuning, kiteMods);
                }
            }

            SyncVisual(terrain);
        }

        public void SyncVisual(DuneHeightfield terrain)
        {
            EnsureVisuals();

            if (_simulation.IsArchRideable)
            {
                _headRenderer.enabled = false;
                for (int i = 0; i < RingCount; i++)
                {
                    float u = (i + 0.5f) / RingCount;
                    float wx = Mathf.Lerp(_simulation.ArchStartX, _simulation.ArchEndX, u);
                    if (_simulation.TrySampleArch(wx, out float wy, out _))
                    {
                        _ringRenderers[i].enabled = true;
                        _ringRenderers[i].transform.position = WorldScale.MetersToWorld(
                            WorldScale.SnapMetersToPixel(wx),
                            WorldScale.SnapMetersToPixel(wy - 6f),
                            0f);
                    }
                    else
                    {
                        _ringRenderers[i].enabled = false;
                    }
                }

                // Relics protrude 2/3 out of Mabel's arch back with intact Night Ink outline.
                int showCount = _simulation.State == MabelState.Riding ? _visibleRelicCount : 0;
                for (int i = 0; i < MaxRelicMarkers; i++)
                {
                    if (i < showCount)
                    {
                        float u = (i + 1f) / (showCount + 1f);
                        float wx = Mathf.Lerp(_simulation.ArchStartX + 20f, _simulation.ArchEndX - 20f, u);
                        if (_simulation.TrySampleArch(wx, out float wy, out _))
                        {
                            _relicRenderers[i].enabled = true;
                            _relicRenderers[i].transform.position = WorldScale.MetersToWorld(
                                WorldScale.SnapMetersToPixel(wx),
                                WorldScale.SnapMetersToPixel(wy + 3f),
                                0f);
                            continue;
                        }
                    }
                    _relicRenderers[i].enabled = false;
                }
            }
            else
            {
                for (int i = 0; i < RingCount; i++)
                {
                    _ringRenderers[i].enabled = false;
                }
                for (int i = 0; i < MaxRelicMarkers; i++)
                {
                    _relicRenderers[i].enabled = false;
                }

                _headRenderer.enabled = true;
                float headY = terrain != null ? terrain.GetHeight(_simulation.HeadX) + 8f : 12f;
                _headRenderer.transform.position = WorldScale.MetersToWorld(
                    WorldScale.SnapMetersToPixel(_simulation.HeadX),
                    WorldScale.SnapMetersToPixel(headY),
                    0f);
            }
        }

        private static void HandleWakeZoneChanged(WakeZone zone)
        {
            GameEvents.RaiseWakeZoneChanged(zone);
        }
    }
}
