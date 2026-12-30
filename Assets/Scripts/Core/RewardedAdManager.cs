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
                if (_provider == null) _provider = _mock;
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
            if (_provider == null) _provider = _mock;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetProvider(IRewardedAdService provider)
        {
            _provider = provider ?? _mock;
        }

        public bool IsAdReady(RewardedAdPlacement placement) => Provider.IsAdReady(placement);
        public string GetUpfrontDisclosure(RewardedAdPlacement placement) => Provider.GetUpfrontDisclosure(placement);

        public void ShowRewardedAd(RewardedAdPlacement placement, Action<RewardedAdResult> onFinished)
        {
            Provider.ShowRewardedAd(placement, onFinished);
        }
    }
}
