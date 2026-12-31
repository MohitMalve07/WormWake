using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Last Well Main Menu presenter (Art Bible p. 10):
    /// oasis town backdrop, bobbing WORMWAKE logo, peeking Mabel reacting to last run,
    /// single Cyan RIDE button, compact Deep Plum nav row with dots, and Settings button.
    /// </summary>
    public class LastWellMenuPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private ScreenRouter router;

        [SerializeField] private RectTransform logoTransform;
        [SerializeField] private Image mabelHeadImage;
        [SerializeField] private TextMeshProUGUI mabelSpeechText;
        [SerializeField] private TextMeshProUGUI bankDewText;
        [SerializeField] private TextMeshProUGUI bestDistText;

        [SerializeField] private Button rideButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button museumButton;
        [SerializeField] private Button upgradesButton;
        [SerializeField] private Button boardsButton;
        [SerializeField] private Button dailyButton;

        [SerializeField] private GameObject museumDot;
        [SerializeField] private GameObject upgradesDot;
        [SerializeField] private GameObject dailyDot;

        // Phase 7 — Last Well Town Growth, Peddler Crate ad button, and Mabel Mood gift.
        [SerializeField] private GameObject[] townGrowthProps;
        [SerializeField] private Button peddlerButton;
        [SerializeField] private TextMeshProUGUI peddlerLabel;
        [SerializeField] private Image peddlerIcon;
        [SerializeField] private Button mabelGiftButton;
        [SerializeField] private TextMeshProUGUI mabelGiftLabel;
        [SerializeField] private RewardedAdManager adManager;

        private bool _hasLastRun;
        private RunSummaryData _lastRun;
        private Vector2 _logoBasePos;
        private bool _logoBaseCaptured;
        private int _mabelBaseFrame;

        public Button RideButton => rideButton;
        public Button SettingsButton => settingsButton;
        public Button MuseumButton => museumButton;
        public Button UpgradesButton => upgradesButton;
        public Button BoardsButton => boardsButton;
        public Button DailyButton => dailyButton;
        public Button PeddlerButton => peddlerButton;
        public Button MabelGiftButton => mabelGiftButton;
        public GameObject[] TownGrowthProps => townGrowthProps;

        public void ConfigurePhase7(
            GameObject[] growthProps,
            Button peddlerBtn,
            TextMeshProUGUI peddlerLbl,
            Button giftBtn,
            TextMeshProUGUI giftLbl,
            RewardedAdManager ads)
        {
            townGrowthProps = growthProps;
            peddlerButton = peddlerBtn;
            peddlerLabel = peddlerLbl;
            mabelGiftButton = giftBtn;
            mabelGiftLabel = giftLbl;
            adManager = ads;
            WirePhase7Buttons();
        }

        public void Configure(
            ArtLibrary art,
            WormWakeProfileService profile,
            ScreenRouter screenRouter,
            RectTransform logo,
            Image mabelHead,
            TextMeshProUGUI mabelSpeech,
            TextMeshProUGUI dewTxt,
            TextMeshProUGUI bestTxt,
            Button rideBtn,
            Button settingsBtn,
            Button museumBtn,
            Button upgradesBtn,
            Button boardsBtn,
            Button dailyBtn,
            GameObject musDot,
            GameObject upgDot,
            GameObject dayDot)
        {
            artLibrary = art;
            profileService = profile;
            router = screenRouter;
            logoTransform = logo;
            mabelHeadImage = mabelHead;
            mabelSpeechText = mabelSpeech;
            bankDewText = dewTxt;
            bestDistText = bestTxt;
            rideButton = rideBtn;
            settingsButton = settingsBtn;
            museumButton = museumBtn;
            upgradesButton = upgradesBtn;
            boardsButton = boardsBtn;
            dailyButton = dailyBtn;
            museumDot = musDot;
            upgradesDot = upgDot;
            dailyDot = dayDot;

            WireButtons();
        }

        private void Awake()
        {
            if (logoTransform != null && !_logoBaseCaptured)
            {
                _logoBasePos = logoTransform.anchoredPosition;
                _logoBaseCaptured = true;
            }
            WireButtons();
        }

        private void WireButtons()
        {
            if (rideButton != null)
            {
                rideButton.onClick.RemoveAllListeners();
                rideButton.onClick.AddListener(() => router?.RequestStartRun());
            }
            if (settingsButton != null)
            {
                settingsButton.onClick.RemoveAllListeners();
                settingsButton.onClick.AddListener(() => router?.OpenModal(UiModalKind.Settings));
            }
            if (museumButton != null)
            {
                museumButton.onClick.RemoveAllListeners();
                museumButton.onClick.AddListener(() => router?.OpenModal(UiModalKind.Museum));
            }
            if (upgradesButton != null)
            {
                upgradesButton.onClick.RemoveAllListeners();
                upgradesButton.onClick.AddListener(() => router?.OpenModal(UiModalKind.Upgrades));
            }
            if (boardsButton != null)
            {
                boardsButton.onClick.RemoveAllListeners();
                boardsButton.onClick.AddListener(() => router?.OpenModal(UiModalKind.Boards));
            }
            if (dailyButton != null)
            {
                dailyButton.onClick.RemoveAllListeners();
                dailyButton.onClick.AddListener(() => router?.OpenModal(UiModalKind.Daily));
            }
            WirePhase7Buttons();
        }

        private void WirePhase7Buttons()
        {
            if (peddlerButton != null)
            {
                peddlerButton.onClick.RemoveAllListeners();
                peddlerButton.onClick.AddListener(HandlePeddlerClicked);
            }
            if (mabelGiftButton != null)
            {
                mabelGiftButton.onClick.RemoveAllListeners();
                mabelGiftButton.onClick.AddListener(HandleMabelGiftClicked);
            }
        }

        private void OnEnable()
        {
            if (logoTransform != null && !_logoBaseCaptured)
            {
                _logoBasePos = logoTransform.anchoredPosition;
                _logoBaseCaptured = true;
            }
            Refresh();
        }

        public void SetLastRunSummary(RunSummaryData summary)
        {
            _hasLastRun = true;
            _lastRun = summary;
            if (isActiveAndEnabled) Refresh();
        }

        public void Refresh()
        {
            var data = profileService != null ? profileService.Data : null;
            if (bankDewText != null) bankDewText.text = data != null ? data.totalDew.ToString() : "0";
            if (bestDistText != null) bestDistText.text = data != null ? $"BEST {data.bestDistanceMeters}M" : "BEST 0M";

            var (frameIdx, speech) = LastWellMabelMood.Evaluate(_hasLastRun, in _lastRun, data);
            _mabelBaseFrame = frameIdx;
            if (mabelSpeechText != null)
            {
                if (data != null && data.mabelGiftReady && !data.mabelGiftClaimed)
                    mabelSpeechText.text = "GIFT AT THE POOL!";
                else if (data != null && !string.IsNullOrEmpty(data.mabelWantedCategory) && !data.mabelGiftClaimed && !_hasLastRun)
                    mabelSpeechText.text = $"FIND: {data.mabelWantedCategory.ToUpperInvariant()}!";
                else
                    mabelSpeechText.text = speech;
            }
            ApplyMabelFrame(frameIdx);

            // Town Growth props unlock sequentially as museum shelves complete.
            int townLv = EconomyAndProgressionService.GetTownGrowthLevel(data);
            if (townGrowthProps != null)
            {
                for (int i = 0; i < townGrowthProps.Length; i++)
                {
                    if (townGrowthProps[i] != null) townGrowthProps[i].SetActive(i < townLv);
                }
            }

            // Peddler free crate (3/day rewarded ad).
            if (peddlerButton != null && profileService != null)
            {
                peddlerButton.gameObject.SetActive(RewardedAdManager.CanOffer(adManager, RewardedAdPlacement.Peddler));
                int rem = profileService.GetPeddlerCratesRemaining();
                peddlerButton.interactable = rem > 0;
                UiKit.SetIcon(peddlerIcon, artLibrary, rem > 0 ? UiIcon.Play : UiIcon.Check);
                if (peddlerLabel != null)
                    peddlerLabel.text = rem > 0 ? $"PEDDLER {rem}/3" : "CRATES DONE";
            }

            // Mabel's Mood bonus gift button (appears only when earned).
            if (mabelGiftButton != null)
            {
                bool showGift = data != null && data.mabelGiftReady && !data.mabelGiftClaimed;
                mabelGiftButton.gameObject.SetActive(showGift);
                if (showGift && mabelGiftLabel != null) mabelGiftLabel.text = "CLAIM GIFT!";
            }

            // Affordance dots (zero clutter, calm communication).
            int totalShelves = profileService?.Shelves != null ? profileService.Shelves.Length : 2;
            if (museumDot != null) museumDot.SetActive(data != null && data.collectedRelicIds.Count > 0 && data.completedShelfIds.Count < totalShelves);
            if (upgradesDot != null)
                upgradesDot.SetActive(profileService != null && (profileService.Upgrades != null && profileService.Upgrades.Length > 0
                    ? profileService.HasAffordableUpgrade()
                    : data != null && data.totalDew >= 80));
            if (dailyDot != null)
                dailyDot.SetActive(data != null && (DailyRouteService.CanStartDailyAttempt(data) || DailyRouteService.HasClaimableBounty(data)));
        }

        private void HandlePeddlerClicked()
        {
            if (profileService == null || !profileService.CanClaimPeddlerCrate()) return;
            var ads = adManager != null ? adManager : RewardedAdManager.Instance;
            if (ads == null) return;

            ads.ShowRewardedAd(RewardedAdPlacement.Peddler, result =>
            {
                if (result == RewardedAdResult.Completed && profileService.TryClaimPeddlerCrate(out int dew, out string relicId))
                {
                    AudioManager.Instance?.PlaySfx("pickup_relic");
                    MobileHaptics.RelicSaved();
                    if (mabelSpeechText != null)
                        mabelSpeechText.text = !string.IsNullOrEmpty(relicId) ? $"+{dew} DEW + RELIC!" : $"+{dew} DEW CRATE!";
                }
                else
                {
                    AudioManager.Instance?.PlaySfx("ui_denied");
                }
                Refresh();
            });
        }

        private void HandleMabelGiftClicked()
        {
            if (profileService == null) return;
            if (profileService.TryClaimMabelMoodGift(out int dew, out string relicId))
            {
                AudioManager.Instance?.PlaySfx("pickup_relic");
                MobileHaptics.RelicSaved();
                if (mabelSpeechText != null)
                    mabelSpeechText.text = !string.IsNullOrEmpty(relicId) ? $"GIFT: +{dew} & RELIC!" : $"GIFT: +{dew} DEW!";
            }
            Refresh();
        }

        private void ApplyMabelFrame(int index)
        {
            if (mabelHeadImage == null || artLibrary == null || artLibrary.mabelHeadFrames == null || artLibrary.mabelHeadFrames.Length == 0)
                return;
            int clamped = Mathf.Clamp(index, 0, artLibrary.mabelHeadFrames.Length - 1);
            mabelHeadImage.sprite = artLibrary.mabelHeadFrames[clamped];
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            if (logoTransform != null && _logoBaseCaptured)
            {
                float bobY = Mathf.Round(Mathf.Sin(t * 2.1f) * 3f);
                logoTransform.anchoredPosition = new Vector2(_logoBasePos.x, _logoBasePos.y + PixelText.Snap(bobY));
            }

            if (artLibrary != null && artLibrary.mabelHeadFrames != null && artLibrary.mabelHeadFrames.Length > _mabelBaseFrame + 1)
            {
                int idleToggle = Mathf.FloorToInt(t * 2f) & 1;
                ApplyMabelFrame(_mabelBaseFrame + idleToggle);
            }
        }
    }
}
