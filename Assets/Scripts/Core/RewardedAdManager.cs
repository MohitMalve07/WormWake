using System;
using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Scene singleton routing all 5 optional GDD rewarded ad placements.
    /// Zero forced ads; swap provider at runtime or under WORMWAKE_ADMOB for live builds.
    /// </summary>
    public class RewardedAdManager : MonoBehaviour
    {
        public static RewardedAdManager Instance { get; private set; }

        private IRewardedAdService _provider;
        private readonly MockRewardedAdService _mock = new MockRewardedAdService();

        public IRewardedAdService Provider
        {
            get
            {
                if (_provider == null) _provider = CreateDefaultProvider(Application.isEditor || Debug.isDebugBuild);
                return _provider;
            }
        }

        public MockRewardedAdService MockProvider => _mock;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>The mock pays out for free, so only the Editor and development builds may use it.</summary>
        public IRewardedAdService CreateDefaultProvider(bool allowMock)
        {
            return allowMock ? _mock : (IRewardedAdService)new UnavailableRewardedAdService();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetProvider(IRewardedAdService provider)
        {
            _provider = provider;
        }

        /// <summary>True when an ad offer may be shown. Falls back to the scene singleton.</summary>
        public static bool CanOffer(RewardedAdManager manager, RewardedAdPlacement placement)
        {
            var ads = manager != null ? manager : Instance;
            return ads != null && ads.IsAdReady(placement);
        }

        public bool IsAdReady(RewardedAdPlacement placement) => Provider.IsAdReady(placement);
        public string GetUpfrontDisclosure(RewardedAdPlacement placement) => Provider.GetUpfrontDisclosure(placement);

        public void ShowRewardedAd(RewardedAdPlacement placement, Action<RewardedAdResult> onFinished)
        {
            Provider.ShowRewardedAd(placement, onFinished);
        }
    }
}
