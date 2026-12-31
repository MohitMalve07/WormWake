using System;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Scene controller for Boss 1: The Toll Crab (5,000 m), driving Pixel-Core crack stages,
    /// open-claw slam vulnerability, and post-defeat reward callback.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TollCrabController : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private int sortingOrder = 14;

        private readonly TollCrabSimulation _simulation = new TollCrabSimulation();
        private SpriteRenderer _sr;
        private float _animClock;
        private float _defeatHideTimer;
        private TollCrabPhase _lastPhase = TollCrabPhase.Inactive;

        public TollCrabSimulation Simulation => _simulation;
        public event Action OnBossDefeated;
        public event Action OnBossLeft;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _sr.sortingOrder = sortingOrder;
            _sr.enabled = false;
            _simulation.OnDefeated += HandleDefeated;
            _simulation.OnLeft += HandleLeft;
            _simulation.OnTowerCracked += HandleTowerCracked;
        }

        private void OnDestroy()
        {
            _simulation.OnDefeated -= HandleDefeated;
            _simulation.OnLeft -= HandleLeft;
            _simulation.OnTowerCracked -= HandleTowerCracked;
        }

        public void SetArtLibrary(ArtLibrary art) => artLibrary = art;

        public void ResetBoss()
        {
            _simulation.Reset();
            _defeatHideTimer = 0f;
            if (_sr != null) _sr.enabled = false;
        }

        public void StartEncounter(float taviX, DuneHeightfield terrain)
        {
            _simulation.StartEncounter(taviX, terrain);
            _animClock = 0f;
            _defeatHideTimer = 0f;
            if (_sr != null) _sr.enabled = true;
            SyncVisual();
            GameEvents.RaiseBossEncounterStarted(BossType.TollCrab);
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
            if (_simulation.Phase == TollCrabPhase.Defeated)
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
            _simulation.Step(dt, tavi.WorldX, terrain, out bool requestScuttle);
            if (_simulation.Phase != _lastPhase)
            {
                _lastPhase = _simulation.Phase;
                if (_lastPhase == TollCrabPhase.ClawWarning) AudioManager.Instance?.PlaySfx("boss_tollcrab_warn");
            }

            if (requestScuttle && spawner != null && terrain != null)
            {
                float sx = tavi.WorldX + 54f;
                spawner.SpawnDirect(EnemyType.Scuttle, sx, terrain.GetHeight(sx));
            }

            // Claw hitbox lies on the front-left side of the 120x112 boss facing Tavi.
            if (_simulation.IsClawTouching(tavi.WorldX, tavi.WorldY))
            {
                // Only a dive that comes down onto the claw counts. His Scuttles bounce everybody up, so a mere touch would beat him for a sleeping player.
                if (_simulation.IsClawVulnerable && tavi.Mode == TaviRideMode.Airborne && tavi.Simulation.IsDiving && tavi.Simulation.Vy <= 20f)
                {
                    if (_simulation.TryRegisterClawSlam())
                    {
                        tavi.Simulation.ApplySlamBounce(tuning);
                        if (vfx != null) vfx.PlaySlam(_simulation.ClawX, _simulation.ClawY);
                        if (cam != null) cam.AddShake(0.32f);
                    }
                }
                // The strike sweeps the sand, so being in the air dodges it.
                else if (_simulation.Phase == TollCrabPhase.ClawStrike && tavi.Mode != TaviRideMode.Airborne)
                {
                    if (tavi.Simulation.ApplyDamage(1, tuning, "BOSS") && cam != null)
                    {
                        cam.AddShake(0.30f);
                    }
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

            if (_simulation.Phase == TollCrabPhase.Defeated && artLibrary.bossTollCrabDefeat?.Length > 0)
            {
                _sr.sprite = artLibrary.bossTollCrabDefeat[toggle % artLibrary.bossTollCrabDefeat.Length];
            }
            else if (_simulation.Phase == TollCrabPhase.HitStagger && _simulation.HitsTaken > 0 && artLibrary.bossTollCrabCracks?.Length > 0)
            {
                // Three frames per damage step: two moving, then the bright hit frame.
                _sr.sprite = artLibrary.bossTollCrabCracks[(_simulation.HitsTaken - 1) * 3 + (_simulation.PhaseTimer > 0.3f ? 2 : toggle & 1)];
            }
            else if (_simulation.IsClawVulnerable && artLibrary.bossTollCrabClaw?.Length > 0)
            {
                _sr.sprite = artLibrary.bossTollCrabClaw[_simulation.HitsTaken * 2 + (toggle & 1)];
            }
            else if (_simulation.HitsTaken > 0 && artLibrary.bossTollCrabCracks?.Length > 0)
            {
                _sr.sprite = artLibrary.bossTollCrabCracks[(_simulation.HitsTaken - 1) * 3 + (toggle & 1)];
            }
            else if (artLibrary.bossTollCrabIdle?.Length > 0)
            {
                _sr.sprite = artLibrary.bossTollCrabIdle[toggle % artLibrary.bossTollCrabIdle.Length];
            }
        }

        private void HandleTowerCracked(int hits, int max)
        {
            AudioManager.Instance?.PlaySfx("boss_tollcrab_crack");
        }

        private void HandleLeft()
        {
            if (_sr != null) _sr.enabled = false;
            OnBossLeft?.Invoke();
        }

        private void HandleDefeated()
        {
            _defeatHideTimer = 1.4f;
            GameEvents.RaiseBossDefeated(BossType.TollCrab);
            OnBossDefeated?.Invoke();
        }
    }
}
