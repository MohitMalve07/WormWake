using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    [Serializable]
    public class BoardRowView
    {
        public BoardType boardType;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI descText;
        public Button actionButton;
        public TextMeshProUGUI actionLabel;
        public Image actionIcon;
        public Image rowFrame;
    }

    /// <summary>
    /// Interactive Boards modal displaying all 5 GDD boards with distinct physics feel & unlocks.
    /// </summary>
    public class BoardsModalPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private ScreenRouter router;
        [SerializeField] private BoardRowView[] rows;
        [SerializeField] private Button closeButton;

        public BoardRowView[] Rows => rows;

        public void Configure(
            WormWakeProfileService profile,
            ScreenRouter screenRouter,
            BoardRowView[] rowViews,
            Button closeBtn)
        {
            profileService = profile;
            router = screenRouter;
            rows = rowViews;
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

            if (rows == null) return;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null || row.actionButton == null) continue;
                BoardType bt = row.boardType;
                row.actionButton.onClick.RemoveAllListeners();
                row.actionButton.onClick.AddListener(() => HandleEquipClicked(bt));
            }
        }

        private void OnEnable() => Refresh();

        public void Refresh()
        {
            var save = profileService != null ? profileService.Data : null;
            var boards = profileService != null ? profileService.Boards : null;
            if (rows == null) return;

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                var cfg = FindBoard(boards, row.boardType);
                bool unlocked = EconomyAndProgressionService.IsBoardUnlocked(save, row.boardType);
                bool equipped = save != null && save.equippedBoard == row.boardType;

                if (row.nameText != null)
                {
                    row.nameText.text = cfg != null ? cfg.displayName.ToUpperInvariant() : row.boardType.ToString().ToUpperInvariant();
                    row.nameText.color = equipped ? MiragePalette.SunCream : MiragePalette.BoneWhite;
                }
                if (row.descText != null)
                {
                    if (!unlocked && cfg != null && !string.IsNullOrEmpty(cfg.unlockDescription))
                        row.descText.text = cfg.unlockDescription.ToUpperInvariant();
                    else if (cfg != null)
                        row.descText.text = cfg.description.ToUpperInvariant();
                    row.descText.color = unlocked ? MiragePalette.DewCyan : MiragePalette.Linen;
                }
                if (artLibrary != null) UiKit.SetFrame(row.rowFrame, artLibrary.uiRow, equipped);
                UiKit.SetIcon(row.actionIcon, artLibrary, equipped ? UiIcon.Check : unlocked ? UiIcon.Boards : UiIcon.Lock);

                if (row.actionButton != null) row.actionButton.interactable = unlocked && !equipped;
                if (row.actionLabel != null)
                {
                    if (equipped) row.actionLabel.text = "RIDING";
                    else if (unlocked) row.actionLabel.text = "EQUIP";
                    else row.actionLabel.text = "LOCKED";
                }
            }
        }

        private void HandleEquipClicked(BoardType type)
        {
            if (profileService == null) return;
            if (profileService.TryEquipBoard(type))
            {
                AudioManager.Instance?.PlaySfx("ui_tap");
                MobileHaptics.CleanLanding();
                if (artLibrary != null) UiKit.Blink(this, System.Array.Find(rows, r => r.boardType == type)?.rowFrame, artLibrary.uiRow, true);
            }
            else
            {
                AudioManager.Instance?.PlaySfx("ui_denied");
            }
            Refresh();
        }

        private static BoardConfig FindBoard(BoardConfig[] boards, BoardType type)
        {
            if (boards == null) return null;
            for (int i = 0; i < boards.Length; i++)
            {
                if (boards[i] != null && boards[i].boardType == type) return boards[i];
            }
            return null;
        }
    }
}
