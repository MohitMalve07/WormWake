using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Spawns pooled Scuttles near crests and Pricklers on downhill lazy-dive zones
    /// (7% rising toward 45% across 9,000 m per GDD p. 10) with zero per-frame allocations.
    /// Supports Golden Hour conversion, Threader near-miss detection, Gale scarf slicing,
    /// and Storm slam shockwaves.
    /// </summary>
    public class GrayBoxEntitySpawner : MonoBehaviour
    {
        public const string ScuttlePoolKey = "GB_Scuttle";
        public const string PricklerPoolKey = "GB_Prickler";

        [SerializeField] private GameObject scuttlePrefab;
        [SerializeField] private GameObject pricklerPrefab;
        [SerializeField] private DuneTerrainSystem terrain;
        [SerializeField] private PoolManager poolManager;

        private readonly List<GrayBoxEntity> _active = new List<GrayBoxEntity>(48);
        private IGeneratorRng _rng = UnityGeneratorRng.Shared;
        private bool _subscribed;

        public bool IsGoldenHourActive { get; set; }
        public bool SuppressProceduralSpawns { get; set; }
        public IReadOnlyList<GrayBoxEntity> ActiveEntities => _active;

        public event Action OnThreaderPassed;
        public event Action OnScuttleSliced;

        public void Configure(DuneTerrainSystem terrainSystem, PoolManager pool, GameObject scuttle, GameObject prickler)
        {
            terrain = terrainSystem;
            poolManager = pool;
            scuttlePrefab = scuttle;
            pricklerPrefab = prickler;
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
            IsGoldenHourActive = false;
            SuppressProceduralSpawns = false;
            EnsurePoolsRegistered();
            EnsureSubscribed();

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null && poolManager != null)
                {
                    poolManager.Despawn(_active[i].gameObject);
                }
            }
            _active.Clear();
        }

        public GrayBoxEntity SpawnDirect(EnemyType type, float worldX, float worldY)
        {
            EnsurePoolsRegistered();
            if (poolManager == null) return null;

            string key = type == EnemyType.Scuttle ? ScuttlePoolKey : PricklerPoolKey;
            float radius = type == EnemyType.Scuttle ? 12f : 13f;
            var entity = poolManager.Spawn<GrayBoxEntity>(key, Vector3.zero, Quaternion.identity);
            if (entity == null) return null;

            entity.Configure(type, worldX, worldY, radius);
            _active.Add(entity);
            return entity;
        }

        public void CheckInteractions(TaviController tavi, GameTuningConfig tuning, RunKiteModifiers kiteMods)
        {
            if (tavi == null || !tavi.IsAlive) return;

            float tx = tavi.WorldX;
            float ty = tavi.WorldY + 10f;
            const float taviRadius = 10f;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var entity = _active[i];
                if (entity == null || !entity.gameObject.activeInHierarchy || entity.IsConsumed)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                // Prune far behind Tavi.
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
                    {
                        entity.MinClearanceMeters = clearance;
                    }
                    if (!entity.HitTavi && entity.WorldX < tx - 6f)
                    {
                        entity.ThreaderChecked = true;
                        if (entity.MinClearanceMeters > 0f && entity.MinClearanceMeters <= 8f)
                        {
                            OnThreaderPassed?.Invoke();
                        }
                    }
                }

                if (dist > hitR) continue;

                if (entity.Type == EnemyType.Scuttle)
                {
                    if (tavi.Mode == TaviRideMode.Airborne || tavi.Simulation.Vy <= 15f)
                    {
                        entity.IsConsumed = true;
                        tavi.Simulation.ApplySlamBounce(tuning, kiteMods);
                        DespawnAt(i);
                    }
                }
                else if (entity.Type == EnemyType.Prickler)
                {
                    entity.HitTavi = true;
                    entity.ThreaderChecked = true;
                    if (tavi.Simulation.ApplyDamage(1, tuning))
                    {
                        if (tavi.IsAlive)
                        {
                            // Pop Tavi gently upward after a hit so they clear the cactus.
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
                if (entity == null || entity.IsConsumed || entity.Type != EnemyType.Scuttle) continue;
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

        private void DespawnAt(int index)
        {
            var entity = _active[index];
            _active.RemoveAt(index);
            if (entity != null && poolManager != null)
            {
                poolManager.Despawn(entity.gameObject);
            }
        }

        private void HandleDuneAdded(DuneSegment seg)
        {
            if (SuppressProceduralSpawns || seg.isOpeningRunway || seg.index < 2 || terrain == null || poolManager == null) return;

            float placedScuttleX = float.NegativeInfinity;

            // Scuttle near dune crests (100% during Golden Hour, 55% normally).
            if (IsGoldenHourActive || _rng.Value() < 0.55f)
            {
                float sx = seg.crestX + _rng.Range(-8f, 10f);
                float sy = terrain.Heightfield.GetHeight(sx) + 6f;
                SpawnDirect(EnemyType.Scuttle, sx, sy);
                placedScuttleX = sx;
            }

            if (IsGoldenHourActive) return;

            // Prickler on downhill lazy-dive zone: 7% -> 45% across 9,000 m (GDD p. 10).
            float progress = Mathf.Clamp01(Mathf.Max(0f, seg.crestX) / 9000f);
            float pricklerChance = Mathf.Lerp(0.07f, 0.45f, progress);
            if (_rng.Value() < pricklerChance)
            {
                float fallWidth = seg.endX - seg.crestX;
                float px = seg.crestX + fallWidth * _rng.Range(0.45f, 0.72f);
                if (Mathf.Abs(px - placedScuttleX) >= 28f)
                {
                    float py = terrain.Heightfield.GetHeight(px) + 4f;
                    SpawnDirect(EnemyType.Prickler, px, py);
                }
            }
        }
    }
}
