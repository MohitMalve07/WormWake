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
        [SerializeField] private Button lastWellButton;

        private RunSummaryData _currentSummary;
        private Coroutine _animRoutine;

        public Button RideAgainButton => rideAgainButton;
        public Button DoubleDewButton => doubleDewButton;
        public Button LastWellButton => lastWellButton;
        public string CurrentHeadline => headlineText != null ? headlineText.text : string.Empty;
        public RunSummaryData CurrentSummary => _currentSummary;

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
        }

        private void OnDisable()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            if (cardTransform != null) cardTransform.localScale = Vector3.one;
        }

        public void Show(in RunSummaryData summary)
        {
            _currentSummary = summary;
            gameObject.SetActive(true);

            var tuning = profileService != null ? profileService.Tuning : null;
            var save = profileService != null ? profileService.Data : null;
            var shelves = profileService != null ? profileService.Shelves : null;

            int nextMilestone = ResultsHeadlineSelector.GetNextMilestoneMeters(summary.DistanceMeters, tuning);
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
                nextGoalText.text = NextGoalEvaluator.Evaluate(save, shelves, tuning);
            }

            PopulateFeaturedShelf(summary, save);
            RefreshDoubleDewButton();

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

                img.enabled = true;
                img.sprite = ResolveRelicSprite(relic.relicId);
                bool owned = save != null && save.collectedRelicIds.Contains(relic.relicId);
                // Missing relics render as solid Night Ink silhouettes (Art Bible p. 10).
                img.color = owned ? Color.white : MiragePalette.NightInk;
            }
        }

        private Sprite ResolveRelicSprite(string relicId)
        {
            if (artLibrary?.relicSprites == null || string.IsNullOrEmpty(relicId)) return null;
            for (int i = 0; i < artLibrary.relicSprites.Length; i++)
            {
                var s = artLibrary.relicSprites[i];
                if (s != null && s.name == relicId) return s;
            }
            return artLibrary.relicSprites.Length > 0 ? artLibrary.relicSprites[0] : null;
        }

        public void RefreshDoubleDewButton()
        {
            bool canClaim = profileService != null && profileService.CanClaimDoubleDew(in _currentSummary);
            if (doubleDewButton != null) doubleDewButton.interactable = canClaim;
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

        private void HandleDoubleDewClicked()
        {
            if (profileService == null) return;
            if (profileService.TryClaimDoubleDew(ref _currentSummary))
            {
                MobileHaptics.RelicSaved();
                if (dewValueText != null) dewValueText.text = (_currentSummary.RunDew * 2).ToString();
                RefreshDoubleDewButton();
            }
        }

        private IEnumerator AnimateReveal()
        {
            ApplyStatsAtProgress(0f);
            if (cardTransform != null)
            {
                cardTransform.localScale = new Vector3(0.84f, 0.84f, 1f);
                yield return JuiceEase.Tween(
                    0.32f,
                    k =>
                    {
                        float s = Mathf.LerpUnclamped(0.84f, 1f, k);
                        cardTransform.localScale = new Vector3(s, s, 1f);
                    },
                    JuiceEase.OutBack,
                    unscaled: true);
                cardTransform.localScale = Vector3.one;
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
