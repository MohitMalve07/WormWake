using System;
using UnityEngine;

namespace WormWake
{
    public enum RewardedAdResult
    {
        Completed,
        Declined,
        Failed,
        Unavailable
    }

    /// <summary>
    /// AdMob-compliant rewarded ad abstraction (GDD p. 12):
    /// upfront reward disclosure, free refusal, and zero forced ads at launch.
    /// </summary>
    public interface IRewardedAdService
    {
        bool IsAdReady(RewardedAdPlacement placement);
        string GetUpfrontDisclosure(RewardedAdPlacement placement);
        void ShowRewardedAd(RewardedAdPlacement placement, Action<RewardedAdResult> onFinished);
    }

    /// <summary>Used in release builds until a real ad provider is wired: no offers, no free rewards.</summary>
    public class UnavailableRewardedAdService : IRewardedAdService
    {
        public bool IsAdReady(RewardedAdPlacement placement) => false;
        public string GetUpfrontDisclosure(RewardedAdPlacement placement) => string.Empty;

        public void ShowRewardedAd(RewardedAdPlacement placement, Action<RewardedAdResult> onFinished)
        {
            onFinished?.Invoke(RewardedAdResult.Unavailable);
        }
    }

    /// <summary>
    /// Deterministic editor/test provider supporting Completed, Declined, and Failed simulation.
    /// </summary>
    public class MockRewardedAdService : IRewardedAdService
    {
        public RewardedAdResult SimulatedResult { get; set; } = RewardedAdResult.Completed;
        public int ShowCount { get; private set; }
        public RewardedAdPlacement LastPlacement { get; private set; }

        public bool IsAdReady(RewardedAdPlacement placement)
        {
            return SimulatedResult != RewardedAdResult.Unavailable;
        }

        public string GetUpfrontDisclosure(RewardedAdPlacement placement)
        {
            switch (placement)
            {
                case RewardedAdPlacement.DoubleDew:
                    return "WATCH AD TO DOUBLE RUN DEW";
                case RewardedAdPlacement.Tickle:
                    return "WATCH AD: PIP TICKLES MABEL (+1 CANTEEN, KEEP RELICS)";
                case RewardedAdPlacement.DigAgain:
                    return "WATCH AD TO RECOVER LOST RELICS";
                case RewardedAdPlacement.Peddler:
                    return "WATCH AD FOR A FREE DEW + RELIC CRATE";
                case RewardedAdPlacement.ExtraRoute:
                    return "WATCH AD FOR A 4TH DAILY ROUTE TRY";
                default:
                    return "OPTIONAL REWARDED AD";
            }
        }

        public void ShowRewardedAd(RewardedAdPlacement placement, Action<RewardedAdResult> onFinished)
        {
            ShowCount++;
            LastPlacement = placement;
            onFinished?.Invoke(SimulatedResult);
        }
    }
}
