using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Spawns pooled Scuttles near crests and Pricklers on downhill lazy-dive zones
    /// (7% rising toward 45% across 9,000 m per GDD p. 10) with zero per-frame allocations.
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

        public IReadOnlyList<GrayBoxEntity> ActiveEntities => _active;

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
                if (dx * dx + dy * dy > hitR * hitR) continue;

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
            if (seg.isOpeningRunway || seg.index < 2 || terrain == null || poolManager == null) return;

            float placedScuttleX = float.NegativeInfinity;

            // Scuttle near dune crests (bouncy slam target).
            if (_rng.Value() < 0.55f)
            {
                float sx = seg.crestX + _rng.Range(-8f, 10f);
                float sy = terrain.Heightfield.GetHeight(sx) + 6f;
                SpawnDirect(EnemyType.Scuttle, sx, sy);
                placedScuttleX = sx;
            }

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
