using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Centralized pooled VFX spawner driving all Art Bible p. 9 effects at 14 fps.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        public const string VfxPoolKey = "VFX_OneShot";
        private const float DefaultFps = 14f;

        [SerializeField] private PoolManager poolManager;
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private GameObject vfxPrefab;

        public void Configure(PoolManager pool, ArtLibrary art, GameObject prefab)
        {
            poolManager = pool;
            artLibrary = art;
            vfxPrefab = prefab;
            EnsureRegistered();
        }

        private Sprite[] _slam, _wormRide;

        private void Awake()
        {
            EnsureRegistered();
        }

        private void EnsureRegistered()
        {
            if (poolManager == null) poolManager = PoolManager.Instance;
            if (poolManager != null && vfxPrefab != null)
            {
                poolManager.RegisterPrefab(VfxPoolKey, vfxPrefab, 24);
            }
        }

        public void PlayCleanLanding(Transform rider, float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxClean : null, xM, yM, 24, rider);
        /// <summary>Starts on the star: the full white disc before it hides Tavi and what was hit.</summary>
        public void PlaySlam(float xM, float yM) => Spawn(_slam ??= Pick(artLibrary != null ? artLibrary.fxSlam : null, 1, 2, 3, 4, 5), xM, yM, 26);
        /// <summary>The arrows build up and thin out again.</summary>
        public void PlayWormRide(Transform rider, float xM, float yM) => Spawn(_wormRide ??= Pick(artLibrary != null ? artLibrary.fxWormRide : null, 0, 1, 2, 3, 4, 1, 0), xM, yM, 25, rider);
        public void PlayBite(Transform rider, float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxBite : null, xM, yM, 30, rider);
        public void PlayDew(Transform rider, float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxDew : null, xM, yM, 25, rider);
        public void PlayFacePlant(float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxFacePlant : null, xM, yM, 24);

        private static Sprite[] Pick(Sprite[] frames, params int[] order) =>
            frames == null ? null : System.Array.ConvertAll(order, i => frames[Mathf.Min(i, frames.Length - 1)]);

        /// <summary>With a rider the effect travels along; without one it stays where it happened.</summary>
        private void Spawn(Sprite[] frames, float xM, float yM, int sortingOrder, Transform rider = null)
        {
            EnsureRegistered();
            if (poolManager == null || frames == null || frames.Length == 0) return;

            var fx = poolManager.Spawn<VfxOneShot>(VfxPoolKey, Vector3.zero, Quaternion.identity);
            if (fx != null)
            {
                fx.Play(poolManager, frames, xM, yM, sortingOrder, DefaultFps, rider);
            }
        }
    }
}
