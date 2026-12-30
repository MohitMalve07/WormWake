using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Spawns and updates pooled Goldsand Sea enemies (Scuttle, Prickler, Snatcher)
    /// using final Pixel-Core art, 0.3s warning telegraph, 25% hit squash, Golden Hour conversion,
    /// Threader detection, Gale scarf slicing, Storm/HeavyHeart shockwaves, and 0.4s right-edge danger check.
    /// </summary>
    public class GrayBoxEntitySpawner : MonoBehaviour
    {
        public const string ScuttlePoolKey = "GB_Scuttle";
        public const string PricklerPoolKey = "GB_Prickler";
        public const string SnatcherPoolKey = "GB_Snatcher";
        public const string TumblerPoolKey = "GB_Tumbler";
        public const string FinbackPoolKey = "GB_Finback";
        public const string PotshotPoolKey = "GB_Potshot";
        public const string SinkerPoolKey = "GB_Sinker";
        public const string PotshotProjPoolKey = "GB_PotshotProj";

        [SerializeField] private GameObject scuttlePrefab;
        [SerializeField] private GameObject pricklerPrefab;
        [SerializeField] private GameObject snatcherPrefab;
        [SerializeField] private DuneTerrainSystem terrain;
        [SerializeField] private PoolManager poolManager;
        [SerializeField] private ArtLibrary artLibrary;

        private readonly List<GrayBoxEntity> _active = new List<GrayBoxEntity>(48);
        private IGeneratorRng _rng = UnityGeneratorRng.Shared;
        private bool _subscribed;
        private GameTuningConfig _dailyTuning;
        private string _dailySalt;

        public bool IsGoldenHourActive { get; set; }
        public bool SuppressProceduralSpawns { get; set; }
        public RegionId ActiveRegion { get; set; } = RegionId.GoldsandSea;
        /// <summary>Where the active region began, so its enemies blend in from there.</summary>
        public float RegionStartMeters { get; set; }
        public int RegionLoopCount { get; set; }
        public IReadOnlyList<GrayBoxEntity> ActiveEntities => _active;

        public event Action OnThreaderPassed;
        public event Action OnScuttleSliced;
        public event Action<int> OnSnatcherStoleDew;
        public event Action<int> OnSnatcherSlammed;

        public void Configure(
            DuneTerrainSystem terrainSystem,
            PoolManager pool,
            GameObject scuttle,
            GameObject prickler,
            GameObject snatcher = null,
            ArtLibrary art = null)
        {
            terrain = terrainSystem;
            poolManager = pool;
            scuttlePrefab = scuttle;
            pricklerPrefab = prickler;
            if (snatcher != null) snatcherPrefab = snatcher;
            if (art != null) artLibrary = art;
            EnsurePoolsRegistered();
            EnsureSubscribed();
        }

        private void Awake()
        {
            EnsurePoolsRegistered();
            EnsureSubscribed();
        }

        private void OnDestroy()
        {
            if (_subscribed && terrain != null)
            {
                terrain.OnDuneAdded -= HandleDuneAdded;
                _subscribed = false;
            }
        }

        private void EnsurePoolsRegistered()
        {
            if (poolManager == null) poolManager = PoolManager.Instance;
            if (poolManager == null) return;

            if (scuttlePrefab != null) poolManager.RegisterPrefab(ScuttlePoolKey, scuttlePrefab, 16);
            if (pricklerPrefab != null) poolManager.RegisterPrefab(PricklerPoolKey, pricklerPrefab, 16);
            if (snatcherPrefab != null) poolManager.RegisterPrefab(SnatcherPoolKey, snatcherPrefab, 8);
            if (pricklerPrefab != null)
            {
                poolManager.RegisterPrefab(TumblerPoolKey, pricklerPrefab, 8);
                poolManager.RegisterPrefab(PotshotPoolKey, pricklerPrefab, 6);
                poolManager.RegisterPrefab(SinkerPoolKey, pricklerPrefab, 6);
                poolManager.RegisterPrefab(PotshotProjPoolKey, pricklerPrefab, 8);
            }
            if (snatcherPrefab != null) poolManager.RegisterPrefab(FinbackPoolKey, snatcherPrefab, 8);
        }

        private void EnsureSubscribed()
        {
            if (_subscribed || terrain == null) return;
            terrain.OnDuneAdded += HandleDuneAdded;
            _subscribed = true;
        }

        public void ResetSpawner(IGeneratorRng rng = null)
        {
            _rng = rng ?? UnityGeneratorRng.Shared;
            _dailyTuning = null;
            IsGoldenHourActive = false;
            SuppressProceduralSpawns = false;
            EnsurePoolsRegistered();
            EnsureSubscribed();

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null && poolManager != null)
                    poolManager.Despawn(_active[i].gameObject);
            }
            _active.Clear();
        }

        /// <summary>Call after ResetSpawner: spawns then depend only on the day's seed and the dune.</summary>
        public void UseDailyRoute(int seed, GameTuningConfig tuning)
        {
            _dailyTuning = tuning;
            _dailySalt = "DAILY_SPAWN_" + seed;
        }

        public GrayBoxEntity SpawnDirect(EnemyType type, float worldX, float worldY)
        {
            EnsurePoolsRegistered();
            if (poolManager == null) return null;

            string key;
            float radius;
            switch (type)
            {
                case EnemyType.Scuttle: key = ScuttlePoolKey; radius = 12f; break;
                case EnemyType.Snatcher: key = SnatcherPoolKey; radius = 15f; break;
                case EnemyType.Tumbler: key = TumblerPoolKey; radius = 12f; break;
                case EnemyType.Finback: key = FinbackPoolKey; radius = 13f; break;
                case EnemyType.Potshot: key = PotshotPoolKey; radius = 12f; break;
                case EnemyType.Sinker: key = SinkerPoolKey; radius = 16f; break;
                default: key = PricklerPoolKey; radius = 13f; break;
            }

            var entity = poolManager.Spawn<GrayBoxEntity>(key, Vector3.zero, Quaternion.identity);
            if (entity == null) return null;

            entity.Configure(type, worldX, worldY, radius, artLibrary);
            _active.Add(entity);
            return entity;
        }

        public GrayBoxEntity SpawnPotshotProjectile(float worldX, float worldY, float vx, float vy)
        {
            EnsurePoolsRegistered();
            if (poolManager == null) return null;
            var proj = poolManager.Spawn<GrayBoxEntity>(PotshotProjPoolKey, Vector3.zero, Quaternion.identity);
            if (proj == null) return null;
            proj.Configure(EnemyType.Potshot, worldX, worldY, 5f, artLibrary);
            proj.SetProjectileSprite(artLibrary != null ? artLibrary.projPotshot : null);
            proj.Hp = 1f;
            proj.Vx = vx;
            proj.Vy = vy;
            _active.Add(proj);
            return proj;
        }

        public void StepEntities(float dt, float taviX)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                if (e == null || !e.gameObject.activeInHierarchy || e.IsConsumed)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                if (e.IsProjectile)
                {
                    e.WorldX += e.Vx * dt;
                    e.WorldY += e.Vy * dt;
                    e.Vy -= 60f * dt;
                    if (e.WorldX < taviX - 180f || e.WorldY < -80f)
                    {
                        DespawnAt(i);
                        continue;
                    }
                    e.SyncVisual(dt);
                    continue;
                }

                if (e.Type == EnemyType.Snatcher)
                {
                    if (e.IsFleeing)
                    {
                        e.WorldX += 125f * dt;
                        e.WorldY += 26f * dt;
                        if (e.WorldX > taviX + 260f)
                        {
                            DespawnAt(i);
                            continue;
                        }
                    }
                    else
                    {
                        e.BobPhase += dt * 4f;
                        e.WorldY = e.BaseY + Mathf.Sin(e.BobPhase) * 6f;
                        if (e.WorldX - taviX < 130f && e.WorldX > taviX)
                        {
                            e.WorldX -= 18f * dt;
                            e.WarningTimer = 0.3f;
                        }
                    }
                }
                else if (e.Type == EnemyType.Tumbler)
                {
                    e.WorldX -= 46f * dt;
                    if (terrain != null) e.WorldY = terrain.Heightfield.GetHeight(e.WorldX) + 8f;
                    if (e.WorldX - taviX > 0f && e.WorldX - taviX < 95f) e.WarningTimer = 0.3f;
                }
                else if (e.Type == EnemyType.Finback)
                {
                    e.BobPhase += dt * 2.8f;
                    float arc = Mathf.Max(0f, Mathf.Sin(e.BobPhase));
                    e.WorldY = e.BaseY + arc * 52f;
                    if (arc > 0.1f && e.WorldX - taviX < 120f && e.WorldX > taviX) e.WarningTimer = 0.3f;
                }
                else if (e.Type == EnemyType.Potshot)
                {
                    float dist = e.WorldX - taviX;
                    if (dist > 20f && dist < 170f)
                    {
                        e.AttackCooldown -= dt;
                        if (e.AttackCooldown <= 0.3f) e.WarningTimer = 0.3f;
                        if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = 2.4f;
                            SpawnPotshotProjectile(e.WorldX - 6f, e.WorldY + 18f, -68f, 62f);
                        }
                    }
                }
                else if (e.Type == EnemyType.Sinker && e.WorldX - taviX > 0f && e.WorldX - taviX < 80f)
                {
                    e.WarningTimer = 0.3f;
                }
                else if (e.Type == EnemyType.Prickler && e.WorldX - taviX > 0f && e.WorldX - taviX < 85f)
                {
                    e.WarningTimer = 0.3f;
                }

                e.SyncVisual(dt);
            }
        }

        public bool TryDamageEnemyByPip(GrayBoxEntity entity, float damage)
        {
            if (entity == null || entity.IsConsumed || entity.Type == EnemyType.Prickler) return false;
            entity.Hp -= Mathf.Max(0.1f, damage);
            entity.HitSquashTimer = 0.14f;
            if (entity.Hp <= 0f)
            {
                entity.IsConsumed = true;
                int idx = _active.IndexOf(entity);
                if (idx >= 0) DespawnAt(idx);
                else if (poolManager != null) poolManager.Despawn(entity.gameObject);
                return true;
            }
            return false;
        }

        public void CheckInteractions(TaviController tavi, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            CheckInteractions(tavi, tuning, kiteMods, default);
        }

        public void CheckInteractions(TaviController tavi, GameTuningConfig tuning, RunKiteModifiers kiteMods, RunProgressionModifiers progMods)
        {
            if (tavi == null || !tavi.IsAlive) return;

            float tx = tavi.WorldX;
            float ty = tavi.WorldY + 10f;
            const float taviRadius = 10f;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                // A slam's shockwave can remove several enemies from this list mid-loop.
                if (i >= _active.Count) continue;
                var entity = _active[i];
                if (entity == null || !entity.gameObject.activeInHierarchy || entity.IsConsumed)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                if (entity.WorldX < tx - 240f)
                {
                    DespawnAt(i);
                    continue;
                }

                float dx = tx - entity.WorldX;
                float dy = ty - entity.WorldY;
                float hitR = taviRadius + entity.RadiusMeters;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (entity.Type == EnemyType.Prickler && !entity.ThreaderChecked)
                {
                    float clearance = dist - hitR;
                    if (clearance > 0f && clearance < entity.MinClearanceMeters)
                        entity.MinClearanceMeters = clearance;

                    if (!entity.HitTavi && entity.WorldX < tx - 6f)
                    {
                        entity.ThreaderChecked = true;
                        if (entity.MinClearanceMeters > 0f && entity.MinClearanceMeters <= 8f)
                            OnThreaderPassed?.Invoke();
                    }
                }

                if (dist > hitR) continue;

                if (entity.IsProjectile)
                {
                    entity.IsConsumed = true;
                    DespawnAt(i);
                    tavi.Simulation.ApplyDamage(1, tuning, "POTSHOT");
                    continue;
                }

                if (entity.Type == EnemyType.Scuttle || entity.Type == EnemyType.Finback || entity.Type == EnemyType.Potshot)
                {
                    if (tavi.Mode == TaviRideMode.Airborne || tavi.Simulation.Vy <= 15f)
                    {
                        entity.IsConsumed = true;
                        DespawnAt(i);
                        tavi.Simulation.ApplySlamBounce(tuning, kiteMods, progMods.SlamPowerScale);
                    }
                }
                else if (entity.Type == EnemyType.Sinker)
                {
                    if (tavi.Mode == TaviRideMode.GroundedDune && !entity.HitTavi)
                    {
                        entity.HitTavi = true;
                        tavi.Simulation.TriggerSinkerTrap(0.65f);
                    }
                }
                else if (entity.Type == EnemyType.Tumbler)
                {
                    if (kiteMods.HasCactusBoots && tavi.Mode == TaviRideMode.Airborne)
                    {
                        entity.IsConsumed = true;
                        DespawnAt(i);
                        tavi.Simulation.ApplySlamBounce(tuning, kiteMods, progMods.SlamPowerScale);
                    }
                    else if (tavi.Simulation.ApplyDamage(1, tuning, "TUMBLER") && tavi.IsAlive)
                    {
                        tavi.Simulation.PlaceForTest(tavi.WorldX, Mathf.Max(tavi.WorldY, entity.WorldY + 8f), Mathf.Max(tavi.Simulation.Vx, tuning.minSpeed), 105f, TaviRideMode.Airborne, kiteMods.MaxGustsPerFlight);
                    }
                }
                else if (entity.Type == EnemyType.Snatcher)
                {
                    if (entity.IsFleeing) continue;
                    bool isSlam = tavi.Mode == TaviRideMode.Airborne && (tavi.Simulation.Vy <= 20f || ty >= entity.WorldY + 2f);
                    if (isSlam)
                    {
                        entity.IsConsumed = true;
                        DespawnAt(i);
                        tavi.Simulation.ApplySlamBounce(tuning, kiteMods, progMods.SlamPowerScale);
                        OnSnatcherSlammed?.Invoke(20);
                    }
                    else if (!entity.HasStolenDew)
                    {
                        entity.HasStolenDew = true;
                        entity.IsFleeing = true;
                        OnSnatcherStoleDew?.Invoke(10);
                    }
                }
                else if (entity.Type == EnemyType.Prickler)
                {
                    if (kiteMods.HasCactusBoots && tavi.Mode == TaviRideMode.Airborne)
                    {
                        entity.IsConsumed = true;
                        DespawnAt(i);
                        tavi.Simulation.ApplySlamBounce(tuning, kiteMods, progMods.SlamPowerScale);
                        continue;
                    }
                    entity.HitTavi = true;
                    entity.ThreaderChecked = true;
                    if (tavi.Simulation.ApplyDamage(1, tuning, "PRICKLER") && tavi.IsAlive)
                    {
                        tavi.Simulation.PlaceForTest(
                            tavi.WorldX,
                            Mathf.Max(tavi.WorldY, entity.WorldY + 8f),
                            Mathf.Max(tavi.Simulation.Vx, tuning.minSpeed),
                            105f,
                            TaviRideMode.Airborne,
                            kiteMods.MaxGustsPerFlight);
                    }
                }
            }
        }

        /// <summary>Art Bible p. 10: warn 0.4 s before a Prickler or Tumbler enters the right screen edge.</summary>
        public bool HasImminentRightEdgeDanger(float camRightX, float taviSpeed, float warningSec, out float threatWorldY)
        {
            float lookSpan = Mathf.Max(20f, taviSpeed * warningSec);
            threatWorldY = 0f;
            for (int i = 0; i < _active.Count; i++)
            {
                var e = _active[i];
                if (e == null || e.IsConsumed) continue;
                if (e.Type != EnemyType.Prickler && e.Type != EnemyType.Tumbler) continue;
                if (e.WorldX >= camRightX && e.WorldX <= camRightX + lookSpan)
                {
                    threatWorldY = e.WorldY;
                    return true;
                }
            }
            return false;
        }

        public void ConvertAheadPricklersToScuttles(float taviX, float aheadMeters = 220f)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var entity = _active[i];
                if (entity == null || entity.Type != EnemyType.Prickler) continue;
                if (entity.WorldX >= taviX && entity.WorldX <= taviX + aheadMeters)
                {
                    float ex = entity.WorldX;
                    float ey = entity.WorldY;
                    DespawnAt(i);
                    SpawnDirect(EnemyType.Scuttle, ex, ey + 2f);
                }
            }
        }

        public int CheckGaleScarfSlice(FlowScarfRenderer scarf)
        {
            if (scarf == null || scarf.ActiveBlockCount <= 0) return 0;

            int sliced = 0;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var entity = _active[i];
                if (entity == null || entity.IsConsumed || entity.Type != EnemyType.Scuttle) continue;

                float hitR = entity.RadiusMeters + 3f;
                float hitRSq = hitR * hitR;
                for (int b = 0; b < scarf.ActiveBlockCount; b++)
                {
                    Vector2 bp = scarf.GetBlockPositionMeters(b);
                    float dx = bp.x - entity.WorldX;
                    float dy = bp.y - entity.WorldY;
                    if (dx * dx + dy * dy <= hitRSq)
                    {
                        entity.IsConsumed = true;
                        DespawnAt(i);
                        sliced++;
                        OnScuttleSliced?.Invoke();
                        break;
                    }
                }
            }
            return sliced;
        }

        public int ApplyStormSlamShockwave(float originX, float originY, float radiusMeters)
        {
            float rSq = radiusMeters * radiusMeters;
            int popped = 0;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var entity = _active[i];
                if (entity == null || entity.IsConsumed || entity.Type == EnemyType.Prickler) continue;
                float dx = entity.WorldX - originX;
                float dy = entity.WorldY - originY;
                if (dx * dx + dy * dy <= rSq)
                {
                    entity.IsConsumed = true;
                    DespawnAt(i);
                    popped++;
                }
            }
            return popped;
        }

        public int ClearAllEnemiesOnScreen(float centerX, float halfSpanMeters = 240f)
        {
            int cleared = 0;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                if (e == null || e.IsConsumed) continue;
                if (Mathf.Abs(e.WorldX - centerX) <= halfSpanMeters)
                {
                    e.IsConsumed = true;
                    DespawnAt(i);
                    cleared++;
                }
            }
            return cleared;
        }

        private void DespawnAt(int index)
        {
            var entity = _active[index];
            _active.RemoveAt(index);
            if (entity != null && poolManager != null)
                poolManager.Despawn(entity.gameObject);
        }

        private void HandleDuneAdded(DuneSegment seg)
        {
            if (SuppressProceduralSpawns || seg.isOpeningRunway || seg.index < 2 || terrain == null || poolManager == null) return;

            IGeneratorRng rng = _rng;
            RegionId region = ActiveRegion;
            float regionStart = RegionStartMeters;
            if (_dailyTuning != null)
            {
                // Each dune rolls from its own seed, so nothing a player does can shift later dunes.
                rng = new SeededGeneratorRng(SeededGeneratorRng.HashDateKey(seg.index.ToString(), _dailySalt));
                // Later loops start wherever Mabel was beaten, so they follow the region on screen instead.
                if (RegionLoopCount == 0)
                {
                    region = RegionProgressionRules.GetRegionForDistance(Mathf.FloorToInt(seg.crestX), _dailyTuning);
                    regionStart = RegionProgressionRules.GetRegionStartMeters(region, _dailyTuning);
                }
            }

            float placedScuttleX = float.NegativeInfinity;

            if (IsGoldenHourActive || rng.Value() < 0.55f)
            {
                float sx = seg.crestX + rng.Range(-8f, 10f);
                float sy = terrain.Heightfield.GetHeight(sx);
                SpawnDirect(EnemyType.Scuttle, sx, sy);
                placedScuttleX = sx;
            }

            if (IsGoldenHourActive) return;

            // Snatcher swoops in from 450 m onward.
            if (seg.crestX >= 450f && rng.Value() < 0.25f)
            {
                float bx = seg.crestX + rng.Range(10f, 36f);
                float by = terrain.Heightfield.GetHeight(bx) + rng.Range(38f, 62f);
                SpawnDirect(EnemyType.Snatcher, bx, by);
            }

            // Prickler: 7% -> 45% across 9,000 m blended smoothly (GDD p. 10).
            float pricklerChance = RegionProgressionRules.ComputePricklerChance(seg.crestX, RegionLoopCount);
            if (rng.Value() < pricklerChance)
            {
                float fallWidth = seg.endX - seg.crestX;
                float px = seg.crestX + fallWidth * rng.Range(0.45f, 0.72f);
                if (Mathf.Abs(px - placedScuttleX) >= 28f)
                {
                    float py = terrain.Heightfield.GetHeight(px);
                    SpawnDirect(EnemyType.Prickler, px, py);
                }
            }

            // Region signature enemies blended in smoothly over 400 m past region border.
            if (region == RegionId.SaltMirror)
            {
                float w = RegionProgressionRules.ComputeRegionEnemyBlend(seg.crestX, Mathf.RoundToInt(regionStart), 400);
                if (rng.Value() < 0.35f * w)
                {
                    float tx = seg.crestX + 20f;
                    SpawnDirect(EnemyType.Tumbler, tx, terrain.Heightfield.GetHeight(tx) + 8f);
                }
                else if (rng.Value() < 0.30f * w)
                {
                    float fx = seg.endX - 10f;
                    SpawnDirect(EnemyType.Finback, fx, terrain.Heightfield.GetHeight(fx) - 6f);
                }
            }
            else if (region == RegionId.SunkenCity)
            {
                float w = RegionProgressionRules.ComputeRegionEnemyBlend(seg.crestX, Mathf.RoundToInt(regionStart), 400);
                if (rng.Value() < 0.35f * w)
                {
                    float px = seg.crestX + 18f;
                    SpawnDirect(EnemyType.Potshot, px, terrain.Heightfield.GetHeight(px));
                }
            }
            else if (region == RegionId.BlackGlass)
            {
                float w = RegionProgressionRules.ComputeRegionEnemyBlend(seg.crestX, Mathf.RoundToInt(regionStart), 400);
                if (rng.Value() < 0.35f * w)
                {
                    float sx = seg.endX - 6f;
                    SpawnDirect(EnemyType.Sinker, sx, terrain.Heightfield.GetHeight(sx) - 2f);
                }
                else if (rng.Value() < 0.25f * w)
                {
                    float tx = seg.crestX + 20f;
                    SpawnDirect(EnemyType.Tumbler, tx, terrain.Heightfield.GetHeight(tx) + 8f);
                }
            }
        }
    }
}
