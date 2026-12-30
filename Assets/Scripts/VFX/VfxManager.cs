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

        public void PlayCleanLanding(float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxClean : null, xM, yM, 24);
        public void PlaySlam(float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxSlam : null, xM, yM, 26);
        public void PlayWormRide(float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxWormRide : null, xM, yM, 25);
        public void PlayBite(float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxBite : null, xM, yM, 30);
        public void PlayDew(float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxDew : null, xM, yM, 25);
        public void PlayFacePlant(float xM, float yM) => Spawn(artLibrary != null ? artLibrary.fxFacePlant : null, xM, yM, 24);

        private void Spawn(Sprite[] frames, float xM, float yM, int sortingOrder)
        {
            EnsureRegistered();
            if (poolManager == null || frames == null || frames.Length == 0) return;

            var fx = poolManager.Spawn<VfxOneShot>(VfxPoolKey, Vector3.zero, Quaternion.identity);
            if (fx != null)
            {
                fx.Play(poolManager, frames, xM, yM, sortingOrder, DefaultFps);
            }
        }
    }
}
