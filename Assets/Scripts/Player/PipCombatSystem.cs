using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Auto-targeting slingshot system for Pip (zero player input required).
    /// Weakens targetable enemies (Scuttles, Snatchers) ahead of Tavi without stealing slam rewards.
    /// </summary>
    public class PipCombatSystem : MonoBehaviour
    {
        public const string ShotPoolKey = "Pip_Shot";
        private const float TargetRangeMeters = 145f;
        private const float ShotSpeedMeters = 280f;

        [SerializeField] private PoolManager poolManager;
        [SerializeField] private GameObject shotPrefab;

        private readonly List<PipShot> _activeShots = new List<PipShot>(16);
        private float _fireCooldown;

        public int ActiveShotCount => _activeShots.Count;
        public event Action<int> OnEnemyKilledByPip;

        public void Configure(PoolManager pool, GameObject prefab)
        {
            poolManager = pool;
            shotPrefab = prefab;
            EnsureRegistered();
        }

        private void Awake() => EnsureRegistered();

        private void EnsureRegistered()
        {
            if (poolManager == null) poolManager = PoolManager.Instance;
            if (poolManager != null && shotPrefab != null)
            {
                poolManager.RegisterPrefab(ShotPoolKey, shotPrefab, 12);
            }
        }

        public void ResetSystem()
        {
            EnsureRegistered();
            _fireCooldown = 0.4f;
            for (int i = _activeShots.Count - 1; i >= 0; i--)
            {
                if (_activeShots[i] != null && poolManager != null)
                    poolManager.Despawn(_activeShots[i].gameObject);
            }
            _activeShots.Clear();
        }

        public void Step(
            float dt,
            TaviController tavi,
            GrayBoxEntitySpawner spawner,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            if (tavi == null || spawner == null || !tavi.IsAlive) return;

            // Advance active shots & test hits.
            for (int i = _activeShots.Count - 1; i >= 0; i--)
            {
                var shot = _activeShots[i];
                if (shot == null || !shot.gameObject.activeInHierarchy)
                {
                    _activeShots.RemoveAt(i);
                    continue;
                }

                shot.Lifetime -= dt;
                shot.WorldX += shot.Vx * dt;
                shot.WorldY += shot.Vy * dt;

                if (shot.Lifetime <= 0f || shot.WorldX > tavi.WorldX + 240f)
                {
                    DespawnAt(i);
                    continue;
                }

                bool hit = false;
                var enemies = spawner.ActiveEntities;
                for (int e = enemies.Count - 1; e >= 0; e--)
                {
                    var enemy = enemies[e];
                    if (enemy == null || enemy.IsConsumed || enemy.Type == EnemyType.Prickler) continue;
                    float dx = shot.WorldX - enemy.WorldX;
                    float dy = shot.WorldY - enemy.WorldY;
                    float r = enemy.RadiusMeters + 3f;
                    if (dx * dx + dy * dy <= r * r)
                    {
                        hit = true;
                        float shotDmg = kiteMods.HasCometPip ? shot.Damage * 2.2f : shot.Damage;
                        if (spawner.TryDamageEnemyByPip(enemy, shotDmg))
                        {
                            if (kiteMods.HasCometPip && !enemy.IsProjectile)
                                spawner.ApplyStormSlamShockwave(enemy.WorldX, enemy.WorldY, 32f);
                            OnEnemyKilledByPip?.Invoke(1);
                        }
                        break;
                    }
                }

                if (hit) DespawnAt(i);
                else shot.SyncTransform();
            }

            // Auto-fire at nearest targetable enemy ahead.
            _fireCooldown -= dt;
            if (_fireCooldown > 0f) return;

            GrayBoxEntity target = FindNearestTarget(tavi.WorldX, tavi.WorldY + 8f, spawner.ActiveEntities);
            if (target == null) return;

            float sx = tavi.WorldX - 8f;
            float sy = tavi.WorldY + 12f;
            Vector2 dir = new Vector2(target.WorldX - sx, target.WorldY - sy);
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
            else dir.Normalize();

            float dmg = Mathf.Max(0.1f, progMods.PipDamageMultiplier > 0f ? progMods.PipDamageMultiplier : 1f);
            EnsureRegistered();
            if (poolManager != null)
            {
                var shot = poolManager.Spawn<PipShot>(ShotPoolKey, Vector3.zero, Quaternion.identity);
                if (shot != null)
                {
                    shot.Configure(sx, sy, dir.x * ShotSpeedMeters, dir.y * ShotSpeedMeters, dmg);
                    _activeShots.Add(shot);
                }
            }

            tavi.TriggerPipShoot();
            AudioManager.Instance?.PlaySfx("combat_pip_shot");
            _fireCooldown = PipCombatMath.GetFireInterval(tavi.Mode == TaviRideMode.Airborne, kiteMods);
        }

        private static GrayBoxEntity FindNearestTarget(float fromX, float fromY, IReadOnlyList<GrayBoxEntity> entities)
        {
            GrayBoxEntity best = null;
            float bestDistSq = TargetRangeMeters * TargetRangeMeters;

            for (int i = 0; i < entities.Count; i++)
            {
                var e = entities[i];
                if (e == null || e.IsConsumed || e.IsFleeing) continue;
                if (!e.IsProjectile && (e.Type == EnemyType.Prickler || e.Type == EnemyType.Sinker)) continue;
                float dx = e.WorldX - fromX;
                if (dx < 8f || dx > TargetRangeMeters) continue;
                float dy = e.WorldY - fromY;
                float dSq = dx * dx + dy * dy;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }
            return best;
        }

        private void DespawnAt(int index)
        {
            var shot = _activeShots[index];
            _activeShots.RemoveAt(index);
            if (shot != null && poolManager != null)
            {
                poolManager.Despawn(shot.gameObject);
            }
        }
    }
}
