using System;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Scene controller for Boss 2: The Kite Baron (8,500 m).
    /// Renders Pixel-Core kite knots, spawns bouncy escort Scuttles/Finbacks, and rewards canteen refill.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class KiteBaronController : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private int sortingOrder = 15;

        private readonly KiteBaronSimulation _simulation = new KiteBaronSimulation();
        private SpriteRenderer _sr;
        private DangerLaneSign _lane;
        private float _animClock;
        private float _defeatHideTimer;
        private KiteBaronPhase _lastPhase = KiteBaronPhase.Inactive;

        public KiteBaronSimulation Simulation => _simulation;
        public event Action OnBossDefeated;
        public event Action OnBossLeft;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _sr.sortingOrder = sortingOrder;
            _sr.enabled = false;
            _simulation.OnDefeated += HandleDefeated;
            _simulation.OnLeft += HandleLeft;
            _simulation.OnKnotPopped += HandleKnotPopped;
        }

        private void OnDestroy()
        {
            _simulation.OnDefeated -= HandleDefeated;
            _simulation.OnLeft -= HandleLeft;
            _simulation.OnKnotPopped -= HandleKnotPopped;
        }

        public void SetArtLibrary(ArtLibrary art) => artLibrary = art;

        public void ResetBoss()
        {
            _simulation.Reset();
            _defeatHideTimer = 0f;
            if (_lane != null) _lane.Hide();
            if (_sr != null) _sr.enabled = false;
        }

        public void StartEncounter(float taviX, DuneHeightfield terrain)
        {
            _simulation.StartEncounter(taviX, terrain);
            _animClock = 0f;
            _defeatHideTimer = 0f;
            if (_sr != null) _sr.enabled = true;
            SyncVisual();
            GameEvents.RaiseBossEncounterStarted(BossType.KiteBaron);
        }

        public void StepBoss(
            float dt,
            TaviController tavi,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            GrayBoxEntitySpawner spawner,
            VfxManager vfx,
            SurfCameraController cam)
        {
            if (_simulation.Phase == KiteBaronPhase.Defeated)
            {
                _animClock += dt;
                _defeatHideTimer -= dt;
                SyncVisual();
                if (_defeatHideTimer <= 0f)
                {
                    if (_sr != null) _sr.enabled = false;
                    _simulation.FinishDefeatTransition();
                }
                return;
            }

            if (!_simulation.IsActive || tavi == null) return;

            _animClock += dt;
            _simulation.Step(dt, tavi.WorldX, terrain, out bool requestBird);
            if (_simulation.Phase != _lastPhase)
            {
                _lastPhase = _simulation.Phase;
                if (_lastPhase == KiteBaronPhase.Warning) AudioManager.Instance?.PlaySfx("boss_tollcrab_warn");
                else if (_lastPhase == KiteBaronPhase.SwoopWarning) AudioManager.Instance?.PlaySfx("boss_tollcrab_warn", 1.5f);
                else if (_lastPhase == KiteBaronPhase.Swooping) AudioManager.Instance?.PlaySfx("surf_gust", 0.7f);
            }
            if (_lane == null) _lane = new GameObject("BaronSwoopLane").AddComponent<DangerLaneSign>();
            if (_lastPhase == KiteBaronPhase.SwoopWarning) _lane.Show(true, _simulation.PhaseTimer, _simulation.WorldX - 26f, tavi.WorldX, terrain);
            else _lane.Hide();
            if (_simulation.TrySwoopHit(tavi.WorldY - (terrain != null ? terrain.GetHeight(tavi.WorldX) : 0f))) tavi.Simulation.ApplyDamage(1, tuning, "BOSS");

            if (requestBird && spawner != null && terrain != null)
            {
                float bx = tavi.WorldX + 52f;
                spawner.SpawnDirect(EnemyType.Scuttle, bx, terrain.GetHeight(bx) + 18f);
            }

            // Only a dive pops a knot. His birds bounce everybody up, so a mere touch would beat him for a sleeping player.
            if (_simulation.IsKnotVulnerable && tavi.Mode == TaviRideMode.Airborne && tavi.Simulation.IsDiving && _simulation.IsKnotTouching(tavi.WorldX, tavi.WorldY))
            {
                if (_simulation.TryPopKnot())
                {
                    tavi.Simulation.ApplySlamBounce(tuning);
                    if (vfx != null) vfx.PlaySlam(_simulation.WorldX, _simulation.WorldY);
                    if (cam != null) cam.AddShake(0.28f);
                }
            }

            SyncVisual();
        }

        private void SyncVisual()
        {
            if (_sr == null) return;
            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(_simulation.WorldX),
                WorldScale.SnapMetersToPixel(_simulation.WorldY),
                0f);

            if (artLibrary == null) return;
            int toggle = Mathf.FloorToInt(_animClock * 6f);
            if (_simulation.Phase == KiteBaronPhase.Defeated && artLibrary.bossKiteBaronDefeat?.Length > 0)
            {
                _sr.sprite = artLibrary.bossKiteBaronDefeat[toggle % artLibrary.bossKiteBaronDefeat.Length];
            }
            else if (_simulation.IsKnotVulnerable && artLibrary.bossKiteBaronWarn?.Length > 0)
            {
                _sr.sprite = artLibrary.bossKiteBaronWarn[_simulation.KnotsPopped * 2 + (toggle & 1)];
            }
            else if (_simulation.KnotsPopped > 0 && artLibrary.bossKiteBaronKnots?.Length > 0)
            {
                // Three frames per popped knot: two moving, then the bright hit frame.
                bool justHit = _simulation.Phase == KiteBaronPhase.HitStagger && _simulation.PhaseTimer > 0.3f;
                _sr.sprite = artLibrary.bossKiteBaronKnots[(_simulation.KnotsPopped - 1) * 3 + (justHit ? 2 : toggle & 1)];
            }
            else if (artLibrary.bossKiteBaronIdle?.Length > 0)
            {
                _sr.sprite = artLibrary.bossKiteBaronIdle[toggle % artLibrary.bossKiteBaronIdle.Length];
            }
        }

        private void HandleKnotPopped(int popped, int total)
        {
            AudioManager.Instance?.PlaySfx("boss_tollcrab_crack", 1f + popped * 0.08f);
        }

        private void HandleLeft()
        {
            if (_sr != null) _sr.enabled = false;
            OnBossLeft?.Invoke();
        }

        private void HandleDefeated()
        {
            _defeatHideTimer = 1.4f;
            GameEvents.RaiseBossDefeated(BossType.KiteBaron);
            OnBossDefeated?.Invoke();
        }
    }
}
