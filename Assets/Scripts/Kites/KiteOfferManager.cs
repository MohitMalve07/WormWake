using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Zero-pause 3-height Kite drafting at every other Oasis (first 6 Goldsand Sea kites).
    /// Flying through one selects it immediately and dismisses siblings; missing all 3 continues cleanly.
    /// </summary>
    public class KiteOfferManager : MonoBehaviour
    {
        public const string KitePoolKey = "Kite_Offer";

        public static readonly KiteType[] GoldsandKitePool =
        {
            KiteType.Tailwind,
            KiteType.HeavyHeart,
            KiteType.SnakeCharmer,
            KiteType.DewCatcher,
            KiteType.SilkScarf,
            KiteType.FoxFire
        };

        public static readonly KiteType[] FullKitePool =
        {
            KiteType.Tailwind,
            KiteType.HeavyHeart,
            KiteType.SnakeCharmer,
            KiteType.DewCatcher,
            KiteType.SilkScarf,
            KiteType.FoxFire,
            KiteType.CactusBoots,
            KiteType.SweetTooth,
            KiteType.EmptyCanteen,
            KiteType.HotSand
        };

        public bool UseFullPool { get; set; }

        [SerializeField] private PoolManager poolManager;
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private GameObject kitePrefab;

        private readonly List<KiteOfferItem> _active = new List<KiteOfferItem>(3);
        private readonly List<KiteType> _candidates = new List<KiteType>(6);

        public IReadOnlyList<KiteOfferItem> ActiveOffers => _active;

        public void Configure(PoolManager pool, ArtLibrary art, GameObject prefab)
        {
            poolManager = pool;
            artLibrary = art;
            kitePrefab = prefab;
            EnsureRegistered();
        }

        private void Awake() => EnsureRegistered();

        private void EnsureRegistered()
        {
            if (poolManager == null) poolManager = PoolManager.Instance;
            if (poolManager != null && kitePrefab != null)
            {
                poolManager.RegisterPrefab(KitePoolKey, kitePrefab, 6);
            }
        }

        public void ClearOffers()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null && poolManager != null)
                    poolManager.Despawn(_active[i].gameObject);
            }
            _active.Clear();
        }

        public void SpawnThreeKiteOffer(float worldX, DuneHeightfield terrain, IGeneratorRng rng, IReadOnlyList<KiteType> alreadyOwned)
        {
            EnsureRegistered();
            ClearOffers();
            if (poolManager == null || terrain == null) return;

            var sourcePool = UseFullPool ? FullKitePool : GoldsandKitePool;
            var r = rng ?? UnityGeneratorRng.Shared;
            _candidates.Clear();
            for (int i = 0; i < sourcePool.Length; i++)
            {
                var k = sourcePool[i];
                if (alreadyOwned == null || !Contains(alreadyOwned, k)) _candidates.Add(k);
            }
            if (_candidates.Count < 3)
            {
                _candidates.Clear();
                _candidates.AddRange(sourcePool);
            }

            float groundY = terrain.GetHeight(worldX);
            float[] heights = { 24f, 64f, 104f };

            for (int i = 0; i < 3 && _candidates.Count > 0; i++)
            {
                int pickIdx = r.Range(0, _candidates.Count);
                KiteType picked = _candidates[pickIdx];
                _candidates.RemoveAt(pickIdx);

                var item = poolManager.Spawn<KiteOfferItem>(KitePoolKey, Vector3.zero, Quaternion.identity);
                if (item == null) continue;
                int badgeIdx = GetBadgeIndex(picked);
                item.Configure(picked, badgeIdx, worldX, groundY + heights[i], artLibrary);
                _active.Add(item);
            }
        }

        public void SpawnDeterministicKiteOffer(float worldX, DuneHeightfield terrain, KiteType[] fixedThree)
        {
            EnsureRegistered();
            ClearOffers();
            if (poolManager == null || terrain == null || fixedThree == null || fixedThree.Length == 0) return;

            float groundY = terrain.GetHeight(worldX);
            float[] heights = { 24f, 64f, 104f };
            int count = Mathf.Min(3, fixedThree.Length);
            for (int i = 0; i < count; i++)
            {
                var item = poolManager.Spawn<KiteOfferItem>(KitePoolKey, Vector3.zero, Quaternion.identity);
                if (item == null) continue;
                KiteType k = fixedThree[i];
                item.Configure(k, GetBadgeIndex(k), worldX, groundY + heights[i], artLibrary);
                _active.Add(item);
            }
        }

        public bool CheckSelection(TaviController tavi, out KiteType selectedType)
        {
            selectedType = default;
            if (_active.Count == 0 || tavi == null) return false;

            float tx = tavi.WorldX;
            float ty = tavi.WorldY + 10f;

            for (int i = 0; i < _active.Count; i++)
            {
                var item = _active[i];
                if (item == null) continue;

                float dx = tx - item.WorldX;
                float dy = ty - item.WorldY;
                float r = item.RadiusMeters + 10f;
                if (dx * dx + dy * dy <= r * r)
                {
                    selectedType = item.Type;
                    ClearOffers();
                    return true;
                }
            }

            // Dismiss if player passed all 3 without picking one.
            if (_active[0] != null && _active[0].WorldX < tx - 80f)
            {
                ClearOffers();
            }
            return false;
        }

        private static bool Contains(IReadOnlyList<KiteType> list, KiteType item)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == item) return true;
            return false;
        }

        public static int GetBadgeIndex(KiteType kite)
        {
            for (int i = 0; i < FullKitePool.Length; i++)
                if (FullKitePool[i] == kite) return i;
            return 0;
        }
    }
}
