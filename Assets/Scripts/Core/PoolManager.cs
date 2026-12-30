using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Generic GameObject object pool for dew, enemies, projectiles, relics, and VFX.
    /// Zero per-frame allocation during active play and instant reset on restart.
    /// </summary>
    public class PoolManager : MonoBehaviour
    {
        private class PoolBucket
        {
            public GameObject Prefab;
            public Transform Root;
            public readonly Stack<GameObject> Inactive = new Stack<GameObject>(32);
            public readonly HashSet<GameObject> Active = new HashSet<GameObject>();
        }

        public static PoolManager Instance { get; private set; }

        private readonly Dictionary<string, PoolBucket> _buckets = new Dictionary<string, PoolBucket>();
        private readonly Dictionary<GameObject, string> _instanceToKey = new Dictionary<GameObject, string>();
        private readonly Dictionary<GameObject, IPoolable[]> _instancePoolables = new Dictionary<GameObject, IPoolable[]>();
        private readonly Dictionary<GameObject, int> _spawnTokens = new Dictionary<GameObject, int>();
        private readonly List<GameObject> _returnBuffer = new List<GameObject>(64);
        private int _nextSpawnToken = 1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void RegisterPrefab(string key, GameObject prefab, int prewarmCount = 0)
        {
            if (string.IsNullOrEmpty(key) || prefab == null) return;
            if (!_buckets.TryGetValue(key, out var bucket))
            {
                var rootGo = new GameObject($"Pool_{key}");
                rootGo.transform.SetParent(transform, false);
                bucket = new PoolBucket { Prefab = prefab, Root = rootGo.transform };
                _buckets[key] = bucket;
            }
            else
            {
                bucket.Prefab = prefab;
            }

            int existing = bucket.Inactive.Count + bucket.Active.Count;
            for (int i = existing; i < prewarmCount; i++)
            {
                var go = CreateNewInstance(key, bucket);
                go.SetActive(false);
                bucket.Inactive.Push(go);
            }
        }

        private GameObject CreateNewInstance(string key, PoolBucket bucket)
        {
            var go = Instantiate(bucket.Prefab, bucket.Root);
            _instanceToKey[go] = key;
            var poolables = go.GetComponents<IPoolable>();
            _instancePoolables[go] = poolables;
            for (int i = 0; i < poolables.Length; i++) poolables[i].PoolKey = key;
            return go;
        }

        public GameObject Spawn(string key, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (!_buckets.TryGetValue(key, out var bucket) || bucket.Prefab == null)
            {
                Debug.LogWarning($"[PoolManager] Unregistered pool key: {key}");
                return null;
            }

            GameObject go = null;
            while (bucket.Inactive.Count > 0 && go == null)
            {
                go = bucket.Inactive.Pop();
            }

            if (go == null) go = CreateNewInstance(key, bucket);

            go.transform.SetParent(parent != null ? parent : bucket.Root, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = bucket.Prefab.transform.localScale;
            go.SetActive(true);
            bucket.Active.Add(go);
            _spawnTokens[go] = _nextSpawnToken++;

            if (_instancePoolables.TryGetValue(go, out var poolables))
            {
                for (int i = 0; i < poolables.Length; i++)
                {
                    poolables[i].PoolKey = key;
                    poolables[i].OnSpawned();
                }
            }

            return go;
        }

        public T Spawn<T>(string key, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            var go = Spawn(key, position, rotation, parent);
            return go != null ? go.GetComponent<T>() : null;
        }

        public void Despawn(GameObject go)
        {
            if (go == null) return;
            if (!_instanceToKey.TryGetValue(go, out var key) || !_buckets.TryGetValue(key, out var bucket))
            {
                Destroy(go);
                return;
            }

            if (!bucket.Active.Remove(go)) return;

            if (_instancePoolables.TryGetValue(go, out var poolables))
            {
                for (int i = 0; i < poolables.Length; i++)
                    poolables[i].OnDespawned();
            }

            go.SetActive(false);
            go.transform.SetParent(bucket.Root, false);
            bucket.Inactive.Push(go);
        }

        public void ReturnAllActive()
        {
            foreach (var kvp in _buckets)
            {
                _returnBuffer.Clear();
                foreach (var go in kvp.Value.Active)
                {
                    if (go != null) _returnBuffer.Add(go);
                }
                for (int i = 0; i < _returnBuffer.Count; i++)
                {
                    Despawn(_returnBuffer[i]);
                }
            }
            _returnBuffer.Clear();
        }

        public int GetSpawnToken(GameObject go)
        {
            return (go != null && _spawnTokens.TryGetValue(go, out int token)) ? token : 0;
        }

        public bool DespawnIfTokenMatches(GameObject go, int expectedToken)
        {
            if (go == null || expectedToken <= 0 || !go.activeInHierarchy) return false;
            if (GetSpawnToken(go) != expectedToken) return false;
            Despawn(go);
            return true;
        }

        public int ActiveCount(string key)
        {
            return _buckets.TryGetValue(key, out var bucket) ? bucket.Active.Count : 0;
        }

        public int TotalCount(string key)
        {
            return _buckets.TryGetValue(key, out var bucket) ? bucket.Inactive.Count + bucket.Active.Count : 0;
        }
    }
}
