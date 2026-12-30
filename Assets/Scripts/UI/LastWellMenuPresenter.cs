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
            if (mabelSpeechText != null) mabelSpeechText.text = speech;
            ApplyMabelFrame(frameIdx);

            // Affordance dots (zero clutter, calm communication).
            if (museumDot != null) museumDot.SetActive(data != null && data.collectedRelicIds.Count > 0 && data.completedShelfIds.Count < 2);
            if (upgradesDot != null) upgradesDot.SetActive(data != null && data.totalDew >= 80);
            if (dailyDot != null) dailyDot.SetActive(data != null && data.dailyAttemptsUsed < 3);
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
                logoTransform.anchoredPosition = new Vector2(_logoBasePos.x, _logoBasePos.y + bobY);
            }

            if (artLibrary != null && artLibrary.mabelHeadFrames != null && artLibrary.mabelHeadFrames.Length > _mabelBaseFrame + 1)
            {
                int idleToggle = Mathf.FloorToInt(t * 2f) & 1;
                ApplyMabelFrame(_mabelBaseFrame + idleToggle);
            }
        }
    }
}
