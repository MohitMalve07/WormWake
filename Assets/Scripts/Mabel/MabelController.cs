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
        private const float HeadSinkMeters = 90f;
        private const float MaxPast = 0.4f * Mathf.PI; // This far beyond the arch a ring is deep in the sand anywhere.
        private const float BoilSightMeters = 150f;
        private const int NeckRings = 4;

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
        private float _headX;
        private float _boilX = float.NegativeInfinity;
        private SpriteRenderer _thornRenderer;
        private DangerLaneSign _biteLane;
        private bool _thornOnBack;
        private bool _neckUp;
        private float _thornFlight = -1f;
        private Vector2 _thornAt, _thornSpeed;

        public MabelSimulation Simulation => _simulation;
        public IMabelArchSurface ArchSurface => _simulation;
        public bool IsFriendMood { get; set; }
        /// <summary>On her head. The one on her back is the next to go.</summary>
        public int ThornsLeft { get; set; } = MabelBossSimulation.RequiredThorns;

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

            if (_biteLane == null) _biteLane = EnsureComponent<DangerLaneSign>(FindOrCreateChild("Mabel_BiteLane"));
            if (_thornRenderer == null)
            {
                _thornRenderer = EnsureComponent<SpriteRenderer>(FindOrCreateChild("Mabel_Thorn"));
                _thornRenderer.sortingOrder = -2;
                _thornRenderer.enabled = false;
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
            RunProgressionModifiers progMods)
        {
            EnsureVisuals();
            _biteAnimTimer = 0f;
            _sneezeAnimTimer = 0f;
            _headAnimClock = 0f;
            _boilX = float.NegativeInfinity;
            IsFriendMood = false;
            ThornsLeft = MabelBossSimulation.RequiredThorns;
            _thornOnBack = _neckUp = false;
            _thornFlight = -1f;
            _simulation.Reset(taviStartX, tuning, progMods);
            SyncVisual(null);
        }

        public void TickVisualTimers(float dt)
        {
            _headAnimClock += dt;
            if (_thornFlight >= 0f)
            {
                _thornFlight += dt;
                _thornSpeed.y -= 330f * dt;
                _thornAt += _thornSpeed * dt;
            }
            if (_biteAnimTimer > 0f) _biteAnimTimer = Mathf.Max(0f, _biteAnimTimer - dt);
            if (_sneezeAnimTimer > 0f) _sneezeAnimTimer = Mathf.Max(0f, _sneezeAnimTimer - dt);
        }

        public void StepSimulation(
            float dt,
            TaviController tavi,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods)
        {
            if (tavi == null) return;
            TickVisualTimers(dt);

            _simulation.Step(dt, tavi.WorldX, tavi.Speed, terrain, tuning, progMods);

            if (_simulation.CanBiteTavi(tavi.WorldX, terrain != null ? tavi.WorldY - terrain.GetHeight(tavi.WorldX) : 0f))
            {
                if (tavi.Simulation.ApplyMabelBite(tuning))
                {
                    TriggerBiteAnim();
                    _simulation.NotifyBiteCompleted(tavi.WorldX, tuning);
                }
            }

            SyncVisual(terrain);
        }

        /// <summary>The thorn is knocked out: it sails off ahead and drops behind the dunes.</summary>
        public void KnockOutThorn(float taviVx)
        {
            _thornOnBack = false;
            _thornFlight = 0f;
            _thornAt = new Vector2(_simulation.ThornX, _simulation.ThornY);
            _thornSpeed = new Vector2(taviVx + 60f, 150f);
        }

        private void SyncThorn(float front, DuneHeightfield terrain)
        {
            if (_simulation.IsThornUp) _thornOnBack = true;
            else if (!_simulation.IsBodyOut) _thornOnBack = false;
            bool flying = _thornFlight >= 0f;
            var frames = artLibrary != null ? artLibrary.mabelThorns : null;
            if (flying && terrain != null && _thornAt.y < terrain.GetHeight(_thornAt.x) - 45f) { _thornFlight = -1f; flying = false; }
            _thornRenderer.enabled = (_thornOnBack || flying) && frames != null && frames.Length >= 3;
            if (!_thornRenderer.enabled) return;

            Vector2 at = _thornAt;
            if (!flying)
            {
                // Rooted in one spot of her hide, so it comes up and goes down with it.
                float a = front - 0.6f * Mathf.PI;
                float past = Mathf.Max(0f, -0.2f * Mathf.PI - a, a - 1.2f * Mathf.PI);
                at = new Vector2(_simulation.ArchStartX + _simulation.ArchWidth * a / Mathf.PI,
                    _simulation.ArchBaseY + _simulation.ArchPeakHeight * (Mathf.Sin(a) - past) - 4f);
            }
            _thornRenderer.sprite = frames[flying ? 2 : Mathf.FloorToInt(_headAnimClock * 6f) & 1];
            _thornRenderer.transform.position = WorldScale.MetersToWorld(WorldScale.SnapMetersToPixel(at.x), WorldScale.SnapMetersToPixel(at.y), 0f);
        }

        public void SyncVisual(DuneHeightfield terrain)
        {
            EnsureVisuals();

            bool hasFinalRings = artLibrary != null && artLibrary.mabelRingAngles != null && artLibrary.mabelRingAngles.Length >= 8;

            SyncHeadAndBoil(terrain);
            if (_simulation.State == MabelState.Snapping && _simulation.SnapIn > 0f)
                _biteLane.Show(_simulation.IsHighSnap, _simulation.SnapIn, _simulation.HeadX + 34f, _simulation.HeadX + _simulation.DistanceToTavi, terrain);
            else _biteLane.Hide();
            // Her body slides along one fixed curve: out at the near end, back in at the far end, never switched on or off in sight.
            float front = Mathf.PI * (Mathf.Lerp(-0.55f, 1.2f, _simulation.Leap) + 0.9f * _simulation.Exit * (1f + _simulation.Exit));
            SyncThorn(front, terrain);
            if (_simulation.IsBodyOut)
            {
                if (_tailRenderer != null && artLibrary != null && artLibrary.mabelTail != null)
                {
                    _tailRenderer.enabled = true;
                    float tailX = _simulation.ArchStartX - 34f;
                    float tailY = terrain != null ? terrain.GetHeight(tailX) : _simulation.ArchBaseY;
                    _tailRenderer.transform.position = WorldScale.MetersToWorld(
                        WorldScale.SnapMetersToPixel(tailX),
                        WorldScale.SnapMetersToPixel(tailY + 8f - 40f * Mathf.Max(1f - _simulation.Leap, _simulation.Exit * 2f)),
                        0f);
                }

                for (int i = 0; i < RingCount; i++)
                {
                    // Same curve as TrySampleArch, carried on past both ends so her body goes down into the dune.
                    float a = front - 1.4f * Mathf.PI * (1f - i / (RingCount - 1f));
                    float past = Mathf.Max(0f, -0.2f * Mathf.PI - a, a - 1.2f * Mathf.PI);
                    // Her head leads the leap and goes down first.
                    bool leads = i == RingCount - 1 && _simulation.Leap < 1f;
                    if (leads) _headRenderer.enabled = true;
                    if (past > MaxPast)
                    {
                        _ringRenderers[i].enabled = false;
                        continue;
                    }
                    float wx = _simulation.ArchStartX + _simulation.ArchWidth * a / Mathf.PI;
                    float wy = _simulation.ArchBaseY + _simulation.ArchPeakHeight * (Mathf.Sin(a) - 1.5f * past);
                    float ang = Mathf.Atan(_simulation.ArchPeakHeight * Mathf.PI / _simulation.ArchWidth * Mathf.Cos(a));

                    _ringRenderers[i].enabled = true;
                    if (hasFinalRings)
                        _ringRenderers[i].sprite = artLibrary.mabelRingAngles[(Mathf.RoundToInt(ang / (Mathf.PI / 8f)) + 8) % 8];
                    // The top of the segment, not its center, is the surface Tavi rides.
                    _ringRenderers[i].transform.position = WorldScale.MetersToWorld(
                        WorldScale.SnapMetersToPixel(wx + Mathf.Sin(ang) * RingRadius),
                        WorldScale.SnapMetersToPixel(wy - Mathf.Cos(ang) * RingRadius),
                        0f);
                    if (leads)
                    {
                        _headRenderer.transform.position = _ringRenderers[i].transform.position + WorldScale.MetersToWorld(
                            10f, 4f - Mathf.Round(HeadSinkMeters * Mathf.InverseLerp(0.6f, 1f, _simulation.Leap)), 0f);
                        SetHeadSprite(4);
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
                SyncNeck();
            }
        }

        /// <summary>In her fight she rears up high, so there has to be a worm under the head.</summary>
        private void SyncNeck()
        {
            _neckUp = _headRenderer.enabled && (_neckUp || _simulation.IsBossLungeCadence);
            if (!_neckUp || artLibrary == null || artLibrary.mabelRingAngles == null || artLibrary.mabelRingAngles.Length < 8) return;
            for (int i = 0; i < NeckRings; i++)
            {
                _ringRenderers[i].enabled = true;
                _ringRenderers[i].sprite = artLibrary.mabelRingAngles[3];
                _ringRenderers[i].transform.position = _headRenderer.transform.position + WorldScale.MetersToWorld(-12f - 4f * (NeckRings - 1 - i), -34f - 16f * (NeckRings - 1 - i), 0f);
            }
        }

        private void SetHeadSprite(int mood)
        {
            if (artLibrary == null || artLibrary.mabelHeadFrames == null || artLibrary.mabelHeadFrames.Length < 12) return;
            int frame = (IsFriendMood ? 10 : mood) + (Mathf.FloorToInt(_headAnimClock * 6f) & 1);
            bool fewer = !IsFriendMood && ThornsLeft is 1 or 2 && artLibrary.bossMabelThorns != null && artLibrary.bossMabelThorns.Length >= 20;
            _headRenderer.sprite = fewer ? artLibrary.bossMabelThorns[frame + (ThornsLeft == 1 ? 10 : 0)] : artLibrary.mabelHeadFrames[frame];
        }

        private void SyncHeadAndBoil(DuneHeightfield terrain)
        {
            // While her body is out, HeadX is its far end; a head still sinking stays where it went down.
            if (!_simulation.IsBodyOut) _headX = _simulation.HeadX;
            if (_sneezeAnimTimer > 0f) SetHeadSprite(8);
            else if (_biteAnimTimer > 0f) SetHeadSprite(6);
            else if (_simulation.State == MabelState.Lunging) SetHeadSprite(2); // Her wind-up must show, near or far.
            else if (_simulation.IsBossLungeCadence) SetHeadSprite(_simulation.IsSnapOut ? 4 : _simulation.SnapWindUp > 0f ? 2 : 0);
            else SetHeadSprite(_simulation.CurrentWakeZone == WakeZone.Teeth ? 4 : 0);
            _headRenderer.enabled = _simulation.Surface > 0f;
            if (_headRenderer.enabled)
            {
                float up = Mathf.SmoothStep(0f, 1f, _simulation.Surface);
                float headY = (terrain != null ? terrain.GetHeight(_headX) : 0f) + 22f + 12f * _simulation.RearUp + _simulation.SnapLift - HeadSinkMeters * (1f - up);
                _headRenderer.transform.position = WorldScale.MetersToWorld(
                    WorldScale.SnapMetersToPixel(_headX - 18f),
                    WorldScale.SnapMetersToPixel(headY),
                    0f);
            }

            if (_wakeFxAnimator == null || artLibrary == null || artLibrary.fxMabelWake == null || artLibrary.fxMabelWake.Length == 0) return;
            // The sand she churns: at her neck, over her back as she burrows, then around the hole she leaps from.
            // Once her body is leaving, the hole stays where it is and Tavi rides away from it.
            float taviX = _simulation.HeadX + _simulation.DistanceToTavi;
            if (_simulation.IsArchRideable) _boilX = _simulation.ArchStartX;
            else if (!_simulation.IsBodyOut && _simulation.DistanceToTavi < BoilSightMeters) _boilX = _simulation.HeadX + MabelSimulation.BoilAheadMeters;
            bool showBoil = !_simulation.IsDormantForOnboarding && taviX - _boilX < BoilSightMeters;
            _wakeFxAnimator.Renderer.enabled = showBoil;
            if (!showBoil) return;
            _wakeFxAnimator.transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(_boilX),
                WorldScale.SnapMetersToPixel(terrain != null ? terrain.GetHeight(_boilX) : 12f),
                0f);
            _wakeFxAnimator.Play(artLibrary.fxMabelWake, 14f, loop: true);
        }

        private static void HandleWakeZoneChanged(WakeZone zone) => GameEvents.RaiseWakeZoneChanged(zone);
    }
}
