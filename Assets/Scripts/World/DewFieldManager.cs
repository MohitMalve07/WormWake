using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Manages pooled Dew pickups across dune crests and Wake eruptions with Breeze+ magnet drift.
    /// Zero per-frame heap allocations.
    /// </summary>
    public class DewFieldManager : MonoBehaviour
    {
        public const string DewPoolKey = "GB_Dew";

        [SerializeField] private GameObject dewPrefab;
        [SerializeField] private PoolManager poolManager;
        [SerializeField] private ArtLibrary artLibrary;

        private readonly List<DewPickup> _active = new List<DewPickup>(64);

        public int ActiveCount => _active.Count;

        public void Configure(PoolManager pool, GameObject prefab, ArtLibrary art = null)
        {
            poolManager = pool;
            dewPrefab = prefab;
            if (art != null) artLibrary = art;
            EnsurePoolRegistered();
        }

        private void Awake()
        {
            EnsurePoolRegistered();
        }

        private void EnsurePoolRegistered()
        {
            if (poolManager == null) poolManager = PoolManager.Instance;
            if (poolManager != null && dewPrefab != null)
            {
                poolManager.RegisterPrefab(DewPoolKey, dewPrefab, 32);
            }
        }

        public void ResetField()
        {
            EnsurePoolRegistered();
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null && poolManager != null)
                {
                    poolManager.Despawn(_active[i].gameObject);
                }
            }
            _active.Clear();
        }

        public DewPickup SpawnDew(float x, float y, float vx = 0f, float vy = 0f, bool erupting = false, int baseValue = 1)
        {
            EnsurePoolRegistered();
            if (poolManager == null) return null;

            var drop = poolManager.Spawn<DewPickup>(DewPoolKey, Vector3.zero, Quaternion.identity);
            if (drop == null) return null;
            Sprite[] frames = artLibrary != null ? artLibrary.dewFrames : null;
            drop.Configure(x, y, vx, vy, erupting, baseValue, frames);
            _active.Add(drop);
            return drop;
        }

        public void SpawnCrestArc(DuneSegment seg, DuneHeightfield terrain, int count = 5)
        {
            if (terrain == null || count <= 0) return;
            float span = Mathf.Min(56f, (seg.endX - seg.startX) * 0.48f);
            float startX = seg.crestX - span * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? i / (float)(count - 1) : 0.5f;
                float x = startX + span * t;
                float archLift = Mathf.Sin(t * Mathf.PI) * 14f + 16f;
                float y = terrain.GetHeight(x) + archLift;
                SpawnDew(x, y, 0f, 0f, erupting: false, baseValue: 1);
            }
        }

        public void SpawnWakeEruption(float worldX, float groundY, IGeneratorRng rng)
        {
            var r = rng ?? UnityGeneratorRng.Shared;
            float vx = r.Range(-18f, 18f);
            float vy = r.Range(65f, 105f);
            SpawnDew(worldX, groundY + 4f, vx, vy, erupting: true, baseValue: 0);
        }

        public void StepAndCollect(
            float dt,
            TaviController tavi,
            FlowStage flowStage,
            RunProgressionModifiers progMods,
            out int collectedBaseDew)
        {
            collectedBaseDew = 0;
            if (tavi == null) return;

            float tx = tavi.WorldX;
            float ty = tavi.WorldY + 12f;
            float magnetRange = (flowStage >= FlowStage.Breeze ? 28f : 0f) + progMods.DewMagnetMeters;
            float magnetRangeSq = magnetRange * magnetRange;
            const float collectRadiusSq = 14f * 14f;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var drop = _active[i];
                if (drop == null || !drop.gameObject.activeInHierarchy)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                drop.Lifetime -= dt;
                if (drop.Lifetime <= 0f || drop.WorldX < tx - 220f)
                {
                    DespawnAt(i);
                    continue;
                }

                if (drop.IsErupting)
                {
                    drop.Vy -= 260f * dt;
                    drop.WorldX += drop.Vx * dt;
                    drop.WorldY += drop.Vy * dt;
                }

                if (drop.BaseDewValue > 0)
                {
                    float dx = tx - drop.WorldX;
                    float dy = ty - drop.WorldY;
                    float distSq = dx * dx + dy * dy;

                    if (distSq <= collectRadiusSq)
                    {
                        collectedBaseDew += drop.BaseDewValue;
                        DespawnAt(i);
                        continue;
                    }

                    if (magnetRangeSq > 0f && distSq <= magnetRangeSq && distSq > 0.01f)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        float pull = 140f * dt;
                        drop.WorldX += (dx / dist) * pull;
                        drop.WorldY += (dy / dist) * pull;
                    }
                }

                drop.SyncTransform();
            }
        }

        private void DespawnAt(int index)
        {
            var drop = _active[index];
            _active.RemoveAt(index);
            if (drop != null && poolManager != null)
            {
                poolManager.Despawn(drop.gameObject);
            }
        }
    }
}
