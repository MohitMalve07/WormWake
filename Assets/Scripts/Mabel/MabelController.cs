using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// MonoBehaviour wrapper around MabelSimulation rendering final Pixel-Core art:
    /// 12-frame expressive head, 8-angle arch ring segments (never freely rotated),
    /// tail, looping sand-boil Wake FX, and up to 6 relics protruding 2/3 from her back.
    /// </summary>
    public class MabelController : MonoBehaviour
    {
        private const int RingCount = 11;
        private const float RingRadius = 35f;
        // She lives in the sand: every body part draws behind the dune (order 0) and in front of the backdrop.
        private const int BodyOrder = -19;
        private const int MaxRelicMarkers = 6;

        [SerializeField] private ArtLibrary artLibrary;

        private readonly MabelSimulation _simulation = new MabelSimulation();
        private SpriteRenderer _headRenderer;
        private SpriteRenderer _tailRenderer;
        private PixelSpriteAnimator _wakeFxAnimator;
        private SpriteRenderer[] _ringRenderers;
        private SpriteRenderer[] _relicRenderers;
        private int _visibleRelicCount;
        private float _biteAnimTimer;
        private float _sneezeAnimTimer;
        private float _headAnimClock;

        public MabelSimulation Simulation => _simulation;
        public IMabelArchSurface ArchSurface => _simulation;
        public bool IsFriendMood { get; set; }

        private void Awake()
        {
            EnsureVisuals();
            _simulation.OnWakeZoneChanged += HandleWakeZoneChanged;
        }

        private void OnDestroy()
        {
            _simulation.OnWakeZoneChanged -= HandleWakeZoneChanged;
        }

        public void SetArtLibrary(ArtLibrary art)
        {
            artLibrary = art;
            ApplyArt();
        }

        public void TriggerBiteAnim(float duration = 0.4f) => _biteAnimTimer = duration;
        public void TriggerSneezeAnim(float duration = 0.55f) => _sneezeAnimTimer = duration;

        private void EnsureVisuals()
        {
            if (_headRenderer == null)
            {
                var headGo = FindOrCreateChild("Mabel_Head");
                _headRenderer = EnsureComponent<SpriteRenderer>(headGo);
                _headRenderer.sortingOrder = -1;
            }

            if (_tailRenderer == null)
            {
                var tailGo = FindOrCreateChild("Mabel_Tail");
                _tailRenderer = EnsureComponent<SpriteRenderer>(tailGo);
                _tailRenderer.sortingOrder = BodyOrder;
                _tailRenderer.enabled = false;
            }

            if (_wakeFxAnimator == null)
            {
                var wakeGo = FindOrCreateChild("Mabel_WakeFx");
                var wakeSr = EnsureComponent<SpriteRenderer>(wakeGo);
                wakeSr.sortingOrder = 2;
                _wakeFxAnimator = EnsureComponent<PixelSpriteAnimator>(wakeGo);
                wakeSr.enabled = false;
            }

            if (_ringRenderers == null || _ringRenderers.Length != RingCount)
            {
                _ringRenderers = new SpriteRenderer[RingCount];
                for (int i = 0; i < RingCount; i++)
                {
                    var ringGo = FindOrCreateChild($"Mabel_Ring_{i:00}");
                    var sr = EnsureComponent<SpriteRenderer>(ringGo);
                    sr.sortingOrder = BodyOrder + i; // each segment overlaps the one behind it
                    sr.enabled = false;
                    _ringRenderers[i] = sr;
                }
            }

            if (_relicRenderers == null || _relicRenderers.Length != MaxRelicMarkers)
            {
                _relicRenderers = new SpriteRenderer[MaxRelicMarkers];
                for (int i = 0; i < MaxRelicMarkers; i++)
                {
                    var relGo = FindOrCreateChild($"Mabel_Relic_{i:00}");
                    var sr = EnsureComponent<SpriteRenderer>(relGo);
                    sr.sortingOrder = -1;
                    sr.enabled = false;
                    _relicRenderers[i] = sr;
                }
            }

            ApplyArt();
        }

        private void ApplyArt()
        {
            if (_headRenderer != null && (artLibrary == null || artLibrary.mabelHeadFrames == null || artLibrary.mabelHeadFrames.Length == 0))
                _headRenderer.sprite = PixelSpriteFactory.GetMabelHeadSprite();

            if (_tailRenderer != null && artLibrary != null && artLibrary.mabelTail != null)
                _tailRenderer.sprite = artLibrary.mabelTail;

            if (_ringRenderers != null && (artLibrary == null || artLibrary.mabelRingAngles == null || artLibrary.mabelRingAngles.Length == 0))
            {
                Sprite fallbackRing = PixelSpriteFactory.GetMabelRingSprite();
                for (int i = 0; i < _ringRenderers.Length; i++)
                    if (_ringRenderers[i] != null) _ringRenderers[i].sprite = fallbackRing;
            }

            if (_relicRenderers != null)
            {
                Sprite fallbackRelic = PixelSpriteFactory.GetRelicSprite();
                for (int i = 0; i < _relicRenderers.Length; i++)
                {
                    if (_relicRenderers[i] == null) continue;
                    bool hasFinal = artLibrary != null && artLibrary.relicSprites != null && artLibrary.relicSprites.Length > 0;
                    _relicRenderers[i].sprite = hasFinal
                        ? artLibrary.relicSprites[i % artLibrary.relicSprites.Length]
                        : fallbackRelic;
                }
            }
        }

        private GameObject FindOrCreateChild(string childName)
        {
            var t = transform.Find(childName);
            if (t != null) return t.gameObject;
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go;
        }

        private static T EnsureComponent<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        public void SetVisibleRelicCount(int count) => _visibleRelicCount = Mathf.Clamp(count, 0, MaxRelicMarkers);

        public void ResetForRun(
            float taviStartX,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            EnsureVisuals();
            _biteAnimTimer = 0f;
            _sneezeAnimTimer = 0f;
            _headAnimClock = 0f;
            IsFriendMood = false;
            _simulation.Reset(taviStartX, tuning, progMods, kiteMods);
            SyncVisual(null);
        }

        public void TickVisualTimers(float dt)
        {
            _headAnimClock += dt;
            if (_biteAnimTimer > 0f) _biteAnimTimer = Mathf.Max(0f, _biteAnimTimer - dt);
            if (_sneezeAnimTimer > 0f) _sneezeAnimTimer = Mathf.Max(0f, _sneezeAnimTimer - dt);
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
            TickVisualTimers(dt);

            _simulation.Step(dt, tavi.WorldX, tavi.Speed, terrain, tuning, progMods, kiteMods);

            if (_simulation.CanBiteTavi(tavi.WorldX))
            {
                if (tavi.Simulation.ApplyMabelBite(tuning))
                {
                    TriggerBiteAnim();
                    _simulation.NotifyBiteCompleted(tavi.WorldX, tuning, kiteMods);
                }
            }

            SyncVisual(terrain);
        }

        public void SyncVisual(DuneHeightfield terrain)
        {
            EnsureVisuals();

            bool hasFinalRings = artLibrary != null && artLibrary.mabelRingAngles != null && artLibrary.mabelRingAngles.Length >= 8;

            if (_simulation.IsArchRideable)
            {
                _headRenderer.enabled = false;
                if (_wakeFxAnimator != null) _wakeFxAnimator.Renderer.enabled = false;

                if (_tailRenderer != null && artLibrary != null && artLibrary.mabelTail != null)
                {
                    _tailRenderer.enabled = true;
                    float tailX = _simulation.ArchStartX - 34f;
                    float tailY = terrain != null ? terrain.GetHeight(tailX) : _simulation.ArchBaseY;
                    _tailRenderer.transform.position = WorldScale.MetersToWorld(
                        WorldScale.SnapMetersToPixel(tailX),
                        WorldScale.SnapMetersToPixel(tailY + 8f),
                        0f);
                }

                for (int i = 0; i < RingCount; i++)
                {
                    // Same curve as TrySampleArch, carried on past both ends so her body goes down into the dune.
                    float a = Mathf.PI * Mathf.Lerp(-0.2f, 1.2f, i / (RingCount - 1f));
                    float wx = _simulation.ArchStartX + _simulation.ArchWidth * a / Mathf.PI;
                    float wy = _simulation.ArchBaseY + _simulation.ArchPeakHeight * Mathf.Sin(a);
                    float ang = Mathf.Atan(_simulation.ArchPeakHeight * Mathf.PI / _simulation.ArchWidth * Mathf.Cos(a));

                    _ringRenderers[i].enabled = true;
                    if (hasFinalRings)
                        _ringRenderers[i].sprite = artLibrary.mabelRingAngles[(Mathf.RoundToInt(ang / (Mathf.PI / 8f)) + 8) % 8];
                    // The top of the segment, not its center, is the surface Tavi rides.
                    _ringRenderers[i].transform.position = WorldScale.MetersToWorld(
                        WorldScale.SnapMetersToPixel(wx + Mathf.Sin(ang) * RingRadius),
                        WorldScale.SnapMetersToPixel(wy - Mathf.Cos(ang) * RingRadius),
                        0f);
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
                                WorldScale.SnapMetersToPixel(wy - 4f),
                                0f);
                            continue;
                        }
                    }
                    _relicRenderers[i].enabled = false;
                }
            }
            else
            {
                if (_tailRenderer != null) _tailRenderer.enabled = false;
                for (int i = 0; i < RingCount; i++) _ringRenderers[i].enabled = false;
                for (int i = 0; i < MaxRelicMarkers; i++) _relicRenderers[i].enabled = false;

                _headRenderer.enabled = true;
                float headY = terrain != null ? terrain.GetHeight(_simulation.HeadX) + 22f : 22f;
                _headRenderer.transform.position = WorldScale.MetersToWorld(
                    WorldScale.SnapMetersToPixel(_simulation.HeadX - 18f),
                    WorldScale.SnapMetersToPixel(headY),
                    0f);

                if (artLibrary != null && artLibrary.mabelHeadFrames != null && artLibrary.mabelHeadFrames.Length >= 12)
                {
                    int frameToggle = Mathf.FloorToInt(_headAnimClock * 6f) & 1;
                    int baseIdx;
                    if (IsFriendMood) baseIdx = 10;
                    else if (_sneezeAnimTimer > 0f) baseIdx = 8;
                    else if (_biteAnimTimer > 0f) baseIdx = 6;
                    else if (_simulation.CurrentWakeZone == WakeZone.Teeth) baseIdx = 4;
                    else if (_simulation.State == MabelState.Lunging) baseIdx = 2;
                    else baseIdx = 0;
                    _headRenderer.sprite = artLibrary.mabelHeadFrames[baseIdx + frameToggle];
                }

                if (_wakeFxAnimator != null && artLibrary != null && artLibrary.fxMabelWake != null && artLibrary.fxMabelWake.Length > 0)
                {
                    bool showWake = _simulation.CurrentWakeZone != WakeZone.Safe && !_simulation.IsDormantForOnboarding;
                    _wakeFxAnimator.Renderer.enabled = showWake;
                    if (showWake)
                    {
                        float wx = _simulation.HeadX + 12f;
                        float wy = terrain != null ? terrain.GetHeight(wx) : headY - 10f;
                        _wakeFxAnimator.transform.position = WorldScale.MetersToWorld(
                            WorldScale.SnapMetersToPixel(wx),
                            WorldScale.SnapMetersToPixel(wy),
                            0f);
                        _wakeFxAnimator.Play(artLibrary.fxMabelWake, 14f, loop: true);
                    }
                }
            }
        }

        private static void HandleWakeZoneChanged(WakeZone zone) => GameEvents.RaiseWakeZoneChanged(zone);
    }
}
