using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    [Serializable]
    public class BountyRowView
    {
        public TextMeshProUGUI descText;
        public TextMeshProUGUI progressText;
        public Button claimButton;
        public TextMeshProUGUI claimLabel;
    }

    /// <summary>
    /// Interactive Daily Route modal: seeded twist, 3 tries/day (+1 Extra Route ad),
    /// 3 daily bounties (>= 1 style bounty) with claims, and Mabel's daily wanted relic mood.
    /// </summary>
    public class DailyModalPresenter : MonoBehaviour
    {
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private RewardedAdManager adManager;
        [SerializeField] private ScreenRouter router;

        [SerializeField] private TextMeshProUGUI headerText;
        [SerializeField] private TextMeshProUGUI twistText;
        [SerializeField] private TextMeshProUGUI triesText;
        [SerializeField] private TextMeshProUGUI moodText;
        [SerializeField] private Button rideDailyButton;
        [SerializeField] private Button extraTryButton;
        [SerializeField] private TextMeshProUGUI extraTryLabel;
        [SerializeField] private BountyRowView[] bountyRows;
        [SerializeField] private Button closeButton;

        public Button RideDailyButton => rideDailyButton;
        public Button ExtraTryButton => extraTryButton;
        public BountyRowView[] BountyRows => bountyRows;

        public void Configure(
            WormWakeProfileService profile,
            RewardedAdManager ads,
            ScreenRouter screenRouter,
            TextMeshProUGUI header,
            TextMeshProUGUI twist,
            TextMeshProUGUI tries,
            TextMeshProUGUI mood,
            Button rideBtn,
            Button extraBtn,
            TextMeshProUGUI extraLbl,
            BountyRowView[] rows,
            Button closeBtn)
        {
            profileService = profile;
            adManager = ads;
            router = screenRouter;
            headerText = header;
            twistText = twist;
            triesText = tries;
            moodText = mood;
            rideDailyButton = rideBtn;
            extraTryButton = extraBtn;
            extraTryLabel = extraLbl;
            bountyRows = rows;
            closeButton = closeBtn;
            Wire();
        }

        private void Awake() => Wire();

        private void Wire()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => router?.CloseModal());
            }
            if (rideDailyButton != null)
            {
                rideDailyButton.onClick.RemoveAllListeners();
                rideDailyButton.onClick.AddListener(() => router?.RequestStartDailyRun());
            }
            if (extraTryButton != null)
            {
                extraTryButton.onClick.RemoveAllListeners();
                extraTryButton.onClick.AddListener(HandleExtraTryClicked);
            }
        }

        private void OnEnable()
        {
            if (profileService != null) profileService.EnsureDailyRolled();
            Refresh();
        }

        public void Refresh()
        {
            if (profileService == null) return;
            var save = profileService.Data;
            var spec = profileService.GetDailyRouteSpec();

            if (headerText != null) headerText.text = $"DAILY ROUTE  {spec.DateInt}";
            if (twistText != null) twistText.text = $"{spec.TwistTitle}: {spec.TwistDescription}";

            int rem = DailyRouteService.GetDailyAttemptsRemaining(save);
            int max = DailyRouteService.GetMaxDailyAttempts(save);
            if (triesText != null) triesText.text = $"TRIES {rem}/{max}   BEST {save.dailyBestDistance}M";
            if (moodText != null)
            {
                string cat = string.IsNullOrEmpty(save.mabelWantedCategory) ? "ANY" : save.mabelWantedCategory.ToUpperInvariant();
                moodText.text = save.mabelGiftClaimed
                    ? $"MABEL GOT {cat}! GIFT CLAIMED"
                    : (save.mabelGiftReady ? $"MABEL LOVED {cat}! GIFT AT POOL" : $"MABEL WANTS: {cat}");
            }

            if (rideDailyButton != null) rideDailyButton.interactable = rem > 0;
            bool canExtra = profileService.CanClaimExtraDailyRoute() && rem == 0;
            if (extraTryButton != null)
            {
                extraTryButton.interactable = canExtra;
                extraTryButton.gameObject.SetActive(RewardedAdManager.CanOffer(adManager, RewardedAdPlacement.ExtraRoute));
            }
            if (extraTryLabel != null)
            {
                extraTryLabel.text = save.dailyExtraAttemptUsed
                    ? "EXTRA USED"
                    : (rem == 0 ? "AD: +1 TRY" : "AFTER 3 TRIES");
            }

            if (bountyRows == null) return;
            var catalog = profileService.Bounties;
            for (int i = 0; i < bountyRows.Length; i++)
            {
                var row = bountyRows[i];
                if (row == null) continue;
                var entry = save.activeBounties != null && i < save.activeBounties.Count ? save.activeBounties[i] : null;
                var cfg = entry != null ? DailyRouteService.FindBounty(catalog, entry.bountyId) : null;

                if (entry == null || cfg == null)
                {
                    if (row.descText != null) row.descText.text = "---";
                    if (row.progressText != null) row.progressText.text = string.Empty;
                    if (row.claimButton != null) row.claimButton.interactable = false;
                    if (row.claimLabel != null) row.claimLabel.text = "--";
                    continue;
                }

                string tag = cfg.isStyleBounty ? "[STYLE] " : string.Empty;
                if (row.descText != null) row.descText.text = $"{tag}{cfg.description.ToUpperInvariant()}";
                if (row.progressText != null) row.progressText.text = $"{entry.progress}/{cfg.targetCount}  +{cfg.dewReward}";

                bool claimable = entry.completed && !entry.rewardClaimed;
                if (row.claimButton != null)
                {
                    row.claimButton.interactable = claimable;
                    row.claimButton.onClick.RemoveAllListeners();
                    string id = entry.bountyId;
                    row.claimButton.onClick.AddListener(() => HandleClaimBounty(id));
                }
                if (row.claimLabel != null)
                {
                    row.claimLabel.text = entry.rewardClaimed ? "DONE" : (claimable ? "CLAIM" : "GO");
                }
            }
        }

        private void HandleClaimBounty(string bountyId)
        {
            if (profileService == null) return;
            if (profileService.TryClaimBounty(bountyId, out _))
            {
                AudioManager.Instance?.PlaySfx("pickup_relic");
                MobileHaptics.RelicSaved();
            }
            Refresh();
        }

        private void HandleExtraTryClicked()
        {
            if (profileService == null || !profileService.CanClaimExtraDailyRoute()) return;
            var ads = adManager != null ? adManager : RewardedAdManager.Instance;
            if (ads == null) return;

            ads.ShowRewardedAd(RewardedAdPlacement.ExtraRoute, result =>
            {
                if (result == RewardedAdResult.Completed && profileService.TryGrantExtraDailyRoute())
                {
                    AudioManager.Instance?.PlaySfx("pickup_relic");
                    MobileHaptics.RelicSaved();
                }
                else
                {
                    AudioManager.Instance?.PlaySfx("ui_denied");
                }
                Refresh();
            });
        }
    }
}
