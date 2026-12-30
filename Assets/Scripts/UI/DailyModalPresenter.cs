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
        public Image claimIcon;
        public Image rowFrame;
        public Image goalIcon;
        public RectTransform meterFill;
    }

    /// <summary>
    /// Interactive Daily Route modal: seeded twist, 3 tries/day (+1 Extra Route ad),
    /// 3 daily bounties (>= 1 style bounty) with claims, and Mabel's daily wanted relic mood.
    /// </summary>
    public class DailyModalPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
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
        [SerializeField] private Image extraTryIcon;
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

            if (headerText != null) headerText.text = FormatDate(spec.DateInt);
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
            UiKit.SetIcon(extraTryIcon, artLibrary, save.dailyExtraAttemptUsed ? UiIcon.Check : rem == 0 ? UiIcon.Play : UiIcon.Lock);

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

                if (row.descText != null) row.descText.text = cfg.description.ToUpperInvariant();
                if (row.progressText != null) row.progressText.text = $"{Mathf.Min(entry.progress, cfg.targetCount)}/{cfg.targetCount}";
                UiKit.SetIcon(row.goalIcon, artLibrary, GoalIcon(cfg.goalType));
                SetMeter(row.meterFill, entry.progress / (float)Mathf.Max(1, cfg.targetCount));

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
                    row.claimLabel.text = entry.rewardClaimed ? "DONE" : claimable ? "CLAIM" : $"+{cfg.dewReward}";
                }
                if (artLibrary != null) UiKit.SetFrame(row.rowFrame, artLibrary.uiRow, claimable);
                UiKit.SetIcon(row.claimIcon, artLibrary, entry.rewardClaimed ? UiIcon.Check : UiIcon.Dew);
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
            int claimed = profileService.Data.activeBounties.FindIndex(b => b.bountyId == bountyId);
            if (artLibrary != null && claimed >= 0 && claimed < bountyRows.Length)
                UiKit.Blink(this, bountyRows[claimed].rowFrame, artLibrary.uiRow, false);
        }

        private static void SetMeter(RectTransform fill, float amount)
        {
            if (fill == null) return;
            float room = ((RectTransform)fill.parent).rect.width - 2f * fill.anchoredPosition.x;
            fill.sizeDelta = new Vector2(PixelText.Snap(Mathf.Clamp01(amount) * room), fill.sizeDelta.y);
        }

        private static string FormatDate(int yyyymmdd) =>
            new DateTime(yyyymmdd / 10000, yyyymmdd / 100 % 100, yyyymmdd % 100)
                .ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();

        private static UiIcon GoalIcon(BountyGoalType goal) => goal switch
        {
            BountyGoalType.DistanceMeters => UiIcon.Flag,
            BountyGoalType.CleanLandings => UiIcon.Clean,
            BountyGoalType.Slams => UiIcon.Slam,
            BountyGoalType.SlamChain => UiIcon.Slam,
            BountyGoalType.DewInRun => UiIcon.Dew,
            BountyGoalType.RelicsSaved => UiIcon.Relic,
            BountyGoalType.Threaders => UiIcon.Arch,
            BountyGoalType.ReachGale => UiIcon.Flow,
            _ => UiIcon.Teeth
        };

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
