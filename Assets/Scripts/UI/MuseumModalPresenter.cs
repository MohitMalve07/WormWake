using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Paged Museum modal showing all 60 relics across 10 shelves of 6,
    /// Night Ink silhouettes for missing relics, one-line jokes on tap, and Town Growth level.
    /// </summary>
    public class MuseumModalPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private ScreenRouter router;

        [SerializeField] private TextMeshProUGUI shelfHeaderText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private TextMeshProUGUI rewardText;
        [SerializeField] private TextMeshProUGUI captionText;
        [SerializeField] private Image[] slotIcons;
        [SerializeField] private Button[] slotButtons;
        [SerializeField] private Button prevShelfButton;
        [SerializeField] private Button nextShelfButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject thornWing;

        private int _shelfIndex;

        public int CurrentShelfIndex => _shelfIndex;
        public Button PrevShelfButton => prevShelfButton;
        public Button NextShelfButton => nextShelfButton;

        public void Configure(
            ArtLibrary art,
            WormWakeProfileService profile,
            ScreenRouter screenRouter,
            TextMeshProUGUI shelfHeader,
            TextMeshProUGUI progress,
            TextMeshProUGUI reward,
            TextMeshProUGUI caption,
            Image[] icons,
            Button[] buttons,
            Button prevBtn,
            Button nextBtn,
            Button closeBtn)
        {
            artLibrary = art;
            profileService = profile;
            router = screenRouter;
            shelfHeaderText = shelfHeader;
            progressText = progress;
            rewardText = reward;
            captionText = caption;
            slotIcons = icons;
            slotButtons = buttons;
            prevShelfButton = prevBtn;
            nextShelfButton = nextBtn;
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
            if (prevShelfButton != null)
            {
                prevShelfButton.onClick.RemoveAllListeners();
                prevShelfButton.onClick.AddListener(() => StepShelf(-1));
            }
            if (nextShelfButton != null)
            {
                nextShelfButton.onClick.RemoveAllListeners();
                nextShelfButton.onClick.AddListener(() => StepShelf(1));
            }
            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    if (slotButtons[i] == null) continue;
                    int idx = i;
                    slotButtons[i].onClick.RemoveAllListeners();
                    slotButtons[i].onClick.AddListener(() => HandleSlotClicked(idx));
                }
            }
        }

        private void OnEnable() => Refresh();

        public void StepShelf(int delta)
        {
            var shelves = profileService != null ? profileService.Shelves : null;
            if (shelves == null || shelves.Length == 0) return;
            _shelfIndex = (_shelfIndex + delta + shelves.Length) % shelves.Length;
            AudioManager.Instance?.PlaySfx("ui_tap");
            Refresh();
        }

        public void Refresh()
        {
            var save = profileService != null ? profileService.Data : null;
            var shelves = profileService != null ? profileService.Shelves : null;
            if (shelves == null || shelves.Length == 0) return;

            _shelfIndex = Mathf.Clamp(_shelfIndex, 0, shelves.Length - 1);
            var shelf = shelves[_shelfIndex];
            int townLv = EconomyAndProgressionService.GetTownGrowthLevel(save);
            int totalRelics = save?.collectedRelicIds != null ? save.collectedRelicIds.Count : 0;

            if (shelfHeaderText != null)
                shelfHeaderText.text = $"SHELF {_shelfIndex + 1}/{shelves.Length}: {shelf.title.ToUpperInvariant()}";

            int shelfOwned = 0;
            string sampleCaption = "TAP A FOUND RELIC FOR ITS STORY";
            for (int i = 0; i < 6; i++)
            {
                var relic = shelf.relics != null && i < shelf.relics.Length ? shelf.relics[i] : null;
                var img = slotIcons != null && i < slotIcons.Length ? slotIcons[i] : null;
                if (relic == null || img == null) continue;

                bool owned = save != null && save.collectedRelicIds.Contains(relic.relicId);
                UiKit.SetRelic(img, artLibrary, ResolveRelicSprite(relic.relicId), owned);
                if (owned)
                {
                    shelfOwned++;
                    if (!string.IsNullOrEmpty(relic.oneLineJoke))
                        sampleCaption = $"{relic.displayName.ToUpperInvariant()}: {relic.oneLineJoke.ToUpperInvariant()}";
                }
            }

            if (progressText != null)
            {
                progressText.text = $"{shelfOwned}/6   TOTAL {totalRelics}/60   TOWN LV {townLv}/{shelves.Length}";
            }
            if (thornWing != null) thornWing.SetActive(save != null && save.mabelBefriended);

            bool complete = save != null && save.completedShelfIds.Contains(shelf.shelfId);
            if (rewardText != null)
            {
                bool hasItem = !string.IsNullOrEmpty(shelf.rewardDescription);
                string item = hasItem ? shelf.rewardDescription.ToUpperInvariant() : $"+{shelf.completionDewBonus} DEW";
                rewardText.text = complete ? $"COMPLETE! REWARD: {item}"
                    : hasItem ? $"FINISH FOR: {item} (+{shelf.completionDewBonus} DEW)" : $"FINISH FOR: {item}";
                rewardText.color = complete ? MiragePalette.SunCream : MiragePalette.DewCyan;
            }

            if (captionText != null) captionText.text = sampleCaption;
        }

        private void HandleSlotClicked(int idx)
        {
            var save = profileService != null ? profileService.Data : null;
            var shelves = profileService != null ? profileService.Shelves : null;
            if (shelves == null || _shelfIndex >= shelves.Length) return;
            var shelf = shelves[_shelfIndex];
            if (shelf?.relics == null || idx >= shelf.relics.Length) return;
            var relic = shelf.relics[idx];
            if (relic == null) return;

            bool owned = save != null && save.collectedRelicIds.Contains(relic.relicId);
            if (captionText != null)
            {
                captionText.text = owned
                    ? $"{relic.displayName.ToUpperInvariant()}: {relic.oneLineJoke.ToUpperInvariant()}"
                    : "STILL INSIDE MABEL! KEEP SURFING.";
            }
            AudioManager.Instance?.PlaySfx(owned ? "pickup_relic" : "ui_tap");
        }

        private Sprite ResolveRelicSprite(string relicId)
        {
            if (artLibrary == null || string.IsNullOrEmpty(relicId)) return null;
            if (artLibrary.relicSpritesAll != null)
            {
                for (int i = 0; i < artLibrary.relicSpritesAll.Length; i++)
                {
                    var sp = artLibrary.relicSpritesAll[i];
                    if (sp != null && sp.name == relicId) return sp;
                }
            }
            if (artLibrary.relicSprites != null)
            {
                for (int i = 0; i < artLibrary.relicSprites.Length; i++)
                {
                    var sp = artLibrary.relicSprites[i];
                    if (sp != null && sp.name == relicId) return sp;
                }
                if (artLibrary.relicSprites.Length > 0) return artLibrary.relicSprites[0];
            }
            return null;
        }
    }
}
