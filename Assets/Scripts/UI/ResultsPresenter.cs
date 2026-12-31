using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Results screen presenter (Art Bible p. 10 & GDD p. 12):
    /// expressive headline, 5 core stats with OutCubic count-up, One Next Goal spotlight,
    /// featured 6-slot Museum Shelf with Night Ink silhouettes, single Cyan RIDE AGAIN button,
    /// and optional Violet DOUBLE DEW ad button (> 30 s runs only).
    /// </summary>
    public class ResultsPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private ScreenRouter router;

        [SerializeField] private RectTransform cardTransform;
        [SerializeField] private TextMeshProUGUI headlineText;
        [SerializeField] private TextMeshProUGUI distanceValueText;
        [SerializeField] private TextMeshProUGUI distanceDeltaText;
        [SerializeField] private TextMeshProUGUI bestFlowValueText;
        [SerializeField] private TextMeshProUGUI teethTimeValueText;
        [SerializeField] private TextMeshProUGUI relicsValueText;
        [SerializeField] private TextMeshProUGUI dewValueText;
        [SerializeField] private TextMeshProUGUI nextGoalText;
        [SerializeField] private TextMeshProUGUI shelfTitleText;
        [SerializeField] private Image[] shelfSlotIcons;

        [SerializeField] private Button rideAgainButton;
        [SerializeField] private Button doubleDewButton;
        [SerializeField] private TextMeshProUGUI doubleDewLabel;
        [SerializeField] private Image doubleDewIcon;
        [SerializeField] private Button lastWellButton;
        [SerializeField] private Button digAgainButton;
        [SerializeField] private TextMeshProUGUI digAgainLabel;
        [SerializeField] private Image digAgainIcon;
        [SerializeField] private TextMeshProUGUI unlockNoteText;
        [SerializeField] private RewardedAdManager adManager;

        private RunSummaryData _currentSummary;
        private const float CardDropPx = 40f;
        private Coroutine _animRoutine;
        private Vector2? _cardHome;

        public Button RideAgainButton => rideAgainButton;
        public Button DoubleDewButton => doubleDewButton;
        public Button DigAgainButton => digAgainButton;
        public Button LastWellButton => lastWellButton;
        public string CurrentHeadline => headlineText != null ? headlineText.text : string.Empty;
        public RunSummaryData CurrentSummary => _currentSummary;

        public void ConfigurePhase7(
            Button digBtn,
            TextMeshProUGUI digLbl,
            TextMeshProUGUI unlockNote,
            RewardedAdManager ads)
        {
            digAgainButton = digBtn;
            digAgainLabel = digLbl;
            unlockNoteText = unlockNote;
            adManager = ads;
            WireDigAgain();
        }

        public void Configure(
            ArtLibrary art,
            WormWakeProfileService profile,
            ScreenRouter screenRouter,
            RectTransform card,
            TextMeshProUGUI headline,
            TextMeshProUGUI distVal,
            TextMeshProUGUI distDelta,
            TextMeshProUGUI flowVal,
            TextMeshProUGUI teethVal,
            TextMeshProUGUI relicsVal,
            TextMeshProUGUI dewVal,
            TextMeshProUGUI nextGoal,
            TextMeshProUGUI shelfTitle,
            Image[] shelfSlots,
            Button rideAgainBtn,
            Button doubleDewBtn,
            TextMeshProUGUI doubleDewLbl,
            Button lastWellBtn)
        {
            artLibrary = art;
            profileService = profile;
            router = screenRouter;
            cardTransform = card;
            headlineText = headline;
            distanceValueText = distVal;
            distanceDeltaText = distDelta;
            bestFlowValueText = flowVal;
            teethTimeValueText = teethVal;
            relicsValueText = relicsVal;
            dewValueText = dewVal;
            nextGoalText = nextGoal;
            shelfTitleText = shelfTitle;
            shelfSlotIcons = shelfSlots;
            rideAgainButton = rideAgainBtn;
            doubleDewButton = doubleDewBtn;
            doubleDewLabel = doubleDewLbl;
            lastWellButton = lastWellBtn;

            WireButtons();
        }

        private void Awake() => WireButtons();

        private void WireButtons()
        {
            if (rideAgainButton != null)
            {
                rideAgainButton.onClick.RemoveAllListeners();
                rideAgainButton.onClick.AddListener(() => router?.RequestStartRun());
            }
            if (lastWellButton != null)
            {
                lastWellButton.onClick.RemoveAllListeners();
                lastWellButton.onClick.AddListener(() => router?.RequestReturnToLastWell());
            }
            if (doubleDewButton != null)
            {
                doubleDewButton.onClick.RemoveAllListeners();
                doubleDewButton.onClick.AddListener(HandleDoubleDewClicked);
            }
            WireDigAgain();
        }

        private void WireDigAgain()
        {
            if (digAgainButton != null)
            {
                digAgainButton.onClick.RemoveAllListeners();
                digAgainButton.onClick.AddListener(HandleDigAgainClicked);
            }
        }

        private void OnDisable()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            if (cardTransform != null && _cardHome.HasValue) cardTransform.anchoredPosition = _cardHome.Value;
        }

        public void Show(in RunSummaryData summary)
        {
            _currentSummary = summary;
            gameObject.SetActive(true);

            var tuning = profileService != null ? profileService.Tuning : null;
            var save = profileService != null ? profileService.Data : null;
            var shelves = profileService != null ? profileService.Shelves : null;

            int nextMilestone = summary.ScheduleStartMeters
                + ResultsHeadlineSelector.GetNextMilestoneMeters(summary.DistanceMeters - summary.ScheduleStartMeters, tuning);
            if (headlineText != null) headlineText.text = ResultsHeadlineSelector.Pick(in summary, nextMilestone);

            if (distanceDeltaText != null)
            {
                if (summary.IsNewBest)
                {
                    distanceDeltaText.text = "NEW BEST!";
                    distanceDeltaText.color = MiragePalette.SunCream;
                }
                else if (summary.DeltaVsLastRun != 0)
                {
                    distanceDeltaText.text = summary.DeltaVsLastRun > 0
                        ? $"+{summary.DeltaVsLastRun}M VS LAST"
                        : $"{summary.DeltaVsLastRun}M VS LAST";
                    distanceDeltaText.color = summary.DeltaVsLastRun > 0
                        ? MiragePalette.DewCyan
                        : MiragePalette.DustGray;
                }
                else
                {
                    distanceDeltaText.text = string.Empty;
                }
            }

            if (bestFlowValueText != null)
            {
                bestFlowValueText.text = $"{summary.BestFlowStage.ToString().ToUpperInvariant()} X{(int)summary.BestFlowStage + 1}";
            }

            if (nextGoalText != null)
            {
                nextGoalText.text = NextGoalEvaluator.Evaluate(save, shelves, tuning, profileService != null ? profileService.Upgrades : null);
            }

            if (unlockNoteText != null)
            {
                if (summary.NewlyUnlockedItems != null && summary.NewlyUnlockedItems.Length > 0)
                    unlockNoteText.text = $"UNLOCKED: {string.Join(", ", summary.NewlyUnlockedItems)}";
                else if (summary.DuplicateRelicDew > 0)
                    unlockNoteText.text = $"DUPLICATE RELICS +{summary.DuplicateRelicDew} DEW";
                else if (summary.MatchedMabelMood)
                    unlockNoteText.text = "MABEL LOVED THAT RELIC! GIFT AT POOL";
                else
                    unlockNoteText.text = string.Empty;
            }

            PopulateFeaturedShelf(summary, save);
            RefreshDoubleDewButton();
            RefreshDigAgainButton();

            if (_animRoutine != null) StopCoroutine(_animRoutine);
            if (isActiveAndEnabled)
            {
                _animRoutine = StartCoroutine(AnimateReveal());
            }
            else
            {
                ApplyStatsAtProgress(1f);
            }
        }

        private void PopulateFeaturedShelf(in RunSummaryData summary, WormWakeSaveData save)
        {
            var shelf = profileService != null ? profileService.GetFeaturedShelfForResults(in summary) : null;
            if (shelfTitleText != null)
            {
                shelfTitleText.text = shelf != null && !string.IsNullOrEmpty(shelf.title)
                    ? $"SHELF: {shelf.title.ToUpperInvariant()}"
                    : "MUSEUM SHELF";
            }

            if (shelfSlotIcons == null) return;
            for (int i = 0; i < shelfSlotIcons.Length; i++)
            {
                var img = shelfSlotIcons[i];
                if (img == null) continue;

                RelicConfig relic = shelf?.relics != null && i < shelf.relics.Length ? shelf.relics[i] : null;
                if (relic == null)
                {
                    img.enabled = false;
                    continue;
                }

                bool owned = save != null && save.collectedRelicIds.Contains(relic.relicId);
                // Missing relics render as solid Night Ink silhouettes (Art Bible p. 10).
                UiKit.SetRelic(img, artLibrary, ResolveRelicSprite(relic.relicId), owned);
            }
        }

        private Sprite ResolveRelicSprite(string relicId)
        {
            if (artLibrary == null || string.IsNullOrEmpty(relicId)) return null;
            if (artLibrary.relicSpritesAll != null)
            {
                for (int i = 0; i < artLibrary.relicSpritesAll.Length; i++)
                {
                    var s = artLibrary.relicSpritesAll[i];
                    if (s != null && s.name == relicId) return s;
                }
            }
            if (artLibrary.relicSprites != null)
            {
                for (int i = 0; i < artLibrary.relicSprites.Length; i++)
                {
                    var s = artLibrary.relicSprites[i];
                    if (s != null && s.name == relicId) return s;
                }
                if (artLibrary.relicSprites.Length > 0) return artLibrary.relicSprites[0];
            }
            return null;
        }

        public void RefreshDoubleDewButton()
        {
            bool canClaim = profileService != null && profileService.CanClaimDoubleDew(in _currentSummary);
            if (doubleDewButton != null)
            {
                doubleDewButton.gameObject.SetActive(_currentSummary.DoubleDewClaimed || RewardedAdManager.CanOffer(adManager, RewardedAdPlacement.DoubleDew));
                doubleDewButton.interactable = canClaim;
            }
            UiKit.SetIcon(doubleDewIcon, artLibrary, _currentSummary.DoubleDewClaimed ? UiIcon.Check : canClaim ? UiIcon.Play : UiIcon.Lock);
            if (doubleDewLabel != null)
            {
                if (_currentSummary.DoubleDewClaimed)
                    doubleDewLabel.text = "CLAIMED";
                else if (canClaim)
                    doubleDewLabel.text = $"2X DEW +{_currentSummary.RunDew}";
                else
                    doubleDewLabel.text = "30S+ FOR 2X";
            }
        }

        public void RefreshDigAgainButton()
        {
            if (digAgainButton == null) return;
            bool hasLost = _currentSummary.LostWormRideRelicIds != null && _currentSummary.LostWormRideRelicIds.Length > 0;
            bool canClaim = profileService != null && profileService.CanClaimDigAgain(in _currentSummary);
            digAgainButton.gameObject.SetActive(hasLost && (_currentSummary.DigAgainClaimed || RewardedAdManager.CanOffer(adManager, RewardedAdPlacement.DigAgain)));
            digAgainButton.interactable = canClaim;
            UiKit.SetIcon(digAgainIcon, artLibrary, _currentSummary.DigAgainClaimed ? UiIcon.Check : UiIcon.Play);
            if (digAgainLabel != null)
            {
                if (_currentSummary.DigAgainClaimed)
                    digAgainLabel.text = "RECOVERED!";
                else if (hasLost)
                    digAgainLabel.text = $"DIG AGAIN ({_currentSummary.LostWormRideRelicIds.Length})";
            }
        }

        private void HandleDoubleDewClicked()
        {
            if (profileService == null || !profileService.CanClaimDoubleDew(in _currentSummary)) return;
            var ads = adManager != null ? adManager : RewardedAdManager.Instance;
            if (ads == null) return;
            ads.ShowRewardedAd(RewardedAdPlacement.DoubleDew, result =>
            {
                if (result == RewardedAdResult.Completed) CompleteDoubleDewClaim();
                else AudioManager.Instance?.PlaySfx("ui_denied");
            });
        }

        private void CompleteDoubleDewClaim()
        {
            if (profileService.TryClaimDoubleDew(ref _currentSummary))
            {
                MobileHaptics.RelicSaved();
                if (dewValueText != null) dewValueText.text = (_currentSummary.RunDew * 2).ToString();
                RefreshDoubleDewButton();
            }
        }

        private void HandleDigAgainClicked()
        {
            if (profileService == null || !profileService.CanClaimDigAgain(in _currentSummary)) return;
            var ads = adManager != null ? adManager : RewardedAdManager.Instance;
            if (ads == null) return;
            ads.ShowRewardedAd(RewardedAdPlacement.DigAgain, result =>
            {
                if (result == RewardedAdResult.Completed) CompleteDigAgainClaim();
                else AudioManager.Instance?.PlaySfx("ui_denied");
            });
        }

        private void CompleteDigAgainClaim()
        {
            if (profileService.TryClaimDigAgain(ref _currentSummary, out int recovered, out _))
            {
                AudioManager.Instance?.PlaySfx("pickup_relic");
                MobileHaptics.RelicSaved();
                if (relicsValueText != null) relicsValueText.text = _currentSummary.RelicsSaved.ToString();
                PopulateFeaturedShelf(_currentSummary, profileService.Data);
                RefreshDigAgainButton();
                if (unlockNoteText != null) unlockNoteText.text = $"RECOVERED {recovered} LOST RELIC{(recovered == 1 ? "" : "S")}!";
            }
        }

        private IEnumerator AnimateReveal()
        {
            ApplyStatsAtProgress(0f);
            if (cardTransform != null)
            {
                // Drops in by whole pixels: scaling the card would break the pixel grid.
                Vector2 home = _cardHome ??= cardTransform.anchoredPosition;
                cardTransform.anchoredPosition = home + new Vector2(0f, CardDropPx);
                yield return JuiceEase.Tween(
                    0.32f,
                    k =>
                    {
                        cardTransform.anchoredPosition = home + new Vector2(0f, PixelText.Snap(CardDropPx * (1f - k)));
                    },
                    JuiceEase.OutBack,
                    unscaled: true);
                cardTransform.anchoredPosition = home;
            }

            yield return JuiceEase.Tween(0.50f, ApplyStatsAtProgress, JuiceEase.OutCubic, unscaled: true);
            ApplyStatsAtProgress(1f);
            _animRoutine = null;
        }

        private void ApplyStatsAtProgress(float k)
        {
            float clamped = Mathf.Clamp01(k);
            if (distanceValueText != null)
                distanceValueText.text = Mathf.RoundToInt(_currentSummary.DistanceMeters * clamped) + "M";
            if (teethTimeValueText != null)
                teethTimeValueText.text = Mathf.RoundToInt(_currentSummary.SecondsInTeeth * clamped) + "S";
            if (relicsValueText != null)
                relicsValueText.text = Mathf.RoundToInt(_currentSummary.RelicsSaved * clamped).ToString();
            if (dewValueText != null)
            {
                int totalShown = _currentSummary.DoubleDewClaimed ? _currentSummary.RunDew * 2 : _currentSummary.RunDew;
                dewValueText.text = Mathf.RoundToInt(totalShown * clamped).ToString();
            }
        }
    }
}
