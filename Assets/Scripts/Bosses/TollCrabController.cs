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

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _sr.sortingOrder = sortingOrder;
            _sr.enabled = false;
            _simulation.OnDefeated += HandleDefeated;
            _simulation.OnTowerCracked += HandleTowerCracked;
        }

        private void OnDestroy()
        {
            _simulation.OnDefeated -= HandleDefeated;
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
            RunKiteModifiers kiteMods,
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
            float clawX = _simulation.WorldX - 34f;
            float clawY = _simulation.WorldY + 34f;
            float dx = tavi.WorldX - clawX;
            float dy = (tavi.WorldY + 10f) - clawY;
            if (dx * dx + dy * dy <= 34f * 34f)
            {
                if (_simulation.IsClawVulnerable && tavi.Mode == TaviRideMode.Airborne)
                {
                    if (_simulation.TryRegisterClawSlam())
                    {
                        tavi.Simulation.ApplySlamBounce(tuning, kiteMods);
                        if (vfx != null) vfx.PlaySlam(clawX, clawY);
                        if (cam != null) cam.AddShake(0.32f);
                    }
                }
                else if (_simulation.Phase == TollCrabPhase.ClawStrike)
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
                int idx = Mathf.Clamp(_simulation.HitsTaken - 1, 0, artLibrary.bossTollCrabCracks.Length - 1);
                _sr.sprite = artLibrary.bossTollCrabCracks[idx];
            }
            else if (_simulation.IsClawVulnerable && artLibrary.bossTollCrabClaw?.Length > 0)
            {
                _sr.sprite = artLibrary.bossTollCrabClaw[toggle % artLibrary.bossTollCrabClaw.Length];
            }
            else if (_simulation.HitsTaken > 0 && artLibrary.bossTollCrabCracks?.Length > 0)
            {
                int idx = Mathf.Clamp(_simulation.HitsTaken - 1, 0, artLibrary.bossTollCrabCracks.Length - 1);
                _sr.sprite = artLibrary.bossTollCrabCracks[idx];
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

        private void HandleDefeated()
        {
            _defeatHideTimer = 1.4f;
            GameEvents.RaiseBossDefeated(BossType.TollCrab);
            OnBossDefeated?.Invoke();
        }
    }
}
