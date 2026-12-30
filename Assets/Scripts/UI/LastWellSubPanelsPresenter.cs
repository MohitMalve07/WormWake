using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Lazy-refreshed Last Well sub-modals (Museum, Upgrades, Boards, Daily) previewing
    /// Goldsand Sea content cleanly in Phase 5 ahead of Phase 7 economy unlocking.
    /// </summary>
    public class LastWellSubPanelsPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private ScreenRouter router;

        [SerializeField] private GameObject museumPanel;
        [SerializeField] private TextMeshProUGUI museumCaptionText;
        [SerializeField] private Image[] museumRelicIcons;
        [SerializeField] private Button museumCloseButton;

        [SerializeField] private GameObject upgradesPanel;
        [SerializeField] private Button upgradesCloseButton;

        [SerializeField] private GameObject boardsPanel;
        [SerializeField] private Button boardsCloseButton;

        [SerializeField] private GameObject dailyPanel;
        [SerializeField] private Button dailyCloseButton;

        [SerializeField] private MuseumModalPresenter museumModal;
        [SerializeField] private UpgradesModalPresenter upgradesModal;
        [SerializeField] private BoardsModalPresenter boardsModal;
        [SerializeField] private DailyModalPresenter dailyModal;

        public MuseumModalPresenter MuseumModal => museumModal;
        public UpgradesModalPresenter UpgradesModal => upgradesModal;
        public BoardsModalPresenter BoardsModal => boardsModal;
        public DailyModalPresenter DailyModal => dailyModal;

        public void ConfigurePhase7Presenters(
            MuseumModalPresenter mus,
            UpgradesModalPresenter upg,
            BoardsModalPresenter brd,
            DailyModalPresenter day)
        {
            museumModal = mus;
            upgradesModal = upg;
            boardsModal = brd;
            dailyModal = day;
        }

        public void Configure(
            ArtLibrary art,
            WormWakeProfileService profile,
            ScreenRouter screenRouter,
            GameObject musPanel,
            TextMeshProUGUI musCaption,
            Image[] musIcons,
            Button musClose,
            GameObject upgPanel,
            Button upgClose,
            GameObject brdPanel,
            Button brdClose,
            GameObject dayPanel,
            Button dayClose)
        {
            artLibrary = art;
            profileService = profile;
            router = screenRouter;
            museumPanel = musPanel;
            museumCaptionText = musCaption;
            museumRelicIcons = musIcons;
            museumCloseButton = musClose;
            upgradesPanel = upgPanel;
            upgradesCloseButton = upgClose;
            boardsPanel = brdPanel;
            boardsCloseButton = brdClose;
            dailyPanel = dayPanel;
            dailyCloseButton = dayClose;

            WireClose(museumCloseButton);
            WireClose(upgradesCloseButton);
            WireClose(boardsCloseButton);
            WireClose(dailyCloseButton);
        }

        private void Awake()
        {
            WireClose(museumCloseButton);
            WireClose(upgradesCloseButton);
            WireClose(boardsCloseButton);
            WireClose(dailyCloseButton);
        }

        private void WireClose(Button btn)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => router?.CloseModal());
        }

        public void ShowModal(UiModalKind modal)
        {
            if (museumPanel != null) museumPanel.SetActive(modal == UiModalKind.Museum);
            if (upgradesPanel != null) upgradesPanel.SetActive(modal == UiModalKind.Upgrades);
            if (boardsPanel != null) boardsPanel.SetActive(modal == UiModalKind.Boards);
            if (dailyPanel != null) dailyPanel.SetActive(modal == UiModalKind.Daily);

            if (modal == UiModalKind.Museum)
            {
                if (museumModal != null) museumModal.Refresh();
                else RefreshMuseum();
            }
            else if (modal == UiModalKind.Upgrades && upgradesModal != null) upgradesModal.Refresh();
            else if (modal == UiModalKind.Boards && boardsModal != null) boardsModal.Refresh();
            else if (modal == UiModalKind.Daily && dailyModal != null) dailyModal.Refresh();
        }

        public void HideAll()
        {
            ShowModal(UiModalKind.None);
        }

        private void RefreshMuseum()
        {
            var save = profileService != null ? profileService.Data : null;
            var shelves = profileService != null ? profileService.Shelves : null;
            if (museumRelicIcons == null) return;

            int ownedCount = 0;
            int totalSlots = 0;
            string sampleJoke = "RIDE ON MABEL'S BACK TO FIND RELICS!";

            if (shelves != null)
            {
                for (int s = 0; s < shelves.Length; s++)
                {
                    var shelf = shelves[s];
                    if (shelf?.relics == null) continue;
                    for (int r = 0; r < shelf.relics.Length; r++)
                    {
                        var relic = shelf.relics[r];
                        if (relic == null || totalSlots >= museumRelicIcons.Length) continue;

                        var img = museumRelicIcons[totalSlots];
                        bool owned = save != null && save.collectedRelicIds.Contains(relic.relicId);
                        if (img != null)
                        {
                            img.enabled = true;
                            img.sprite = ResolveRelicSprite(relic.relicId);
                            img.color = owned ? Color.white : MiragePalette.NightInk;
                        }
                        if (owned)
                        {
                            ownedCount++;
                            if (!string.IsNullOrEmpty(relic.oneLineJoke)) sampleJoke = relic.oneLineJoke.ToUpperInvariant();
                        }
                        totalSlots++;
                    }
                }
            }

            if (museumCaptionText != null)
            {
                museumCaptionText.text = $"{ownedCount}/{totalSlots} FOUND - {sampleJoke}";
            }
        }

        private Sprite ResolveRelicSprite(string relicId)
        {
            if (artLibrary?.relicSprites == null || string.IsNullOrEmpty(relicId)) return null;
            for (int i = 0; i < artLibrary.relicSprites.Length; i++)
            {
                var sp = artLibrary.relicSprites[i];
                if (sp != null && sp.name == relicId) return sp;
            }
            return artLibrary.relicSprites.Length > 0 ? artLibrary.relicSprites[0] : null;
        }
    }
}
