using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    [Serializable]
    public class UpgradeRowView
    {
        public UpgradeType type;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI metaText;
        public Button actionButton;
        public TextMeshProUGUI actionLabel;
        public Image actionIcon;
        public Image rowFrame;
        [Tooltip("Tiled level pips: one tile per level.")]
        public RectTransform pipsEmpty;
        public RectTransform pipsFull;
    }

    /// <summary>
    /// Interactive Upgrades shop modal (all 7 GDD upgrades, use-gated unlocks, doubling cost).
    /// </summary>
    public class UpgradesModalPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private ScreenRouter router;
        [SerializeField] private TextMeshProUGUI dewBankText;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private UpgradeRowView[] rows;
        [SerializeField] private Button closeButton;

        public UpgradeRowView[] Rows => rows;

        public void Configure(
            WormWakeProfileService profile,
            ScreenRouter screenRouter,
            TextMeshProUGUI bankText,
            TextMeshProUGUI status,
            UpgradeRowView[] rowViews,
            Button closeBtn)
        {
            profileService = profile;
            router = screenRouter;
            dewBankText = bankText;
            statusText = status;
            rows = rowViews;
            closeButton = closeBtn;
            Wire();
        }

        private void Awake()
        {
            Wire();
            var scroll = GetComponentInChildren<ScrollRect>(true);
            // The list may only rest on whole art pixels, or its letters break up.
            if (scroll != null) scroll.onValueChanged.AddListener(_ =>
                scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x, PixelText.Snap(scroll.content.anchoredPosition.y)));
        }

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
                UpgradeType t = row.type;
                row.actionButton.onClick.RemoveAllListeners();
                row.actionButton.onClick.AddListener(() => HandleBuyClicked(t));
            }
        }

        private void OnEnable()
        {
            if (statusText != null) statusText.text = string.Empty;
            Refresh();
        }

        public void Refresh()
        {
            var save = profileService != null ? profileService.Data : null;
            if (dewBankText != null) dewBankText.text = save != null ? save.totalDew.ToString() : "0";
            if (rows == null || profileService == null) return;

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                var cfg = profileService.FindUpgradeConfig(row.type);
                if (cfg == null) continue;

                int lv = save != null ? save.GetUpgradeLevel(cfg.upgradeType) : 0;
                bool unlocked = EconomyAndProgressionService.IsUpgradeUnlocked(save, cfg);
                bool maxed = lv >= cfg.maxLevel;
                int nextCost = cfg.GetCostForNextLevel(lv);
                bool canBuy = EconomyAndProgressionService.CanPurchaseUpgrade(save, cfg, out _, out _);

                if (row.nameText != null)
                {
                    row.nameText.text = cfg.displayName.ToUpperInvariant();
                    row.nameText.color = maxed ? MiragePalette.SunCream : MiragePalette.BoneWhite;
                }
                SetPips(row.pipsEmpty, cfg.maxLevel);
                SetPips(row.pipsFull, lv);
                if (artLibrary != null) UiKit.SetFrame(row.rowFrame, artLibrary.uiRow, maxed);
                UiKit.SetIcon(row.actionIcon, artLibrary, !unlocked ? UiIcon.Lock : maxed ? UiIcon.Star : UiIcon.Dew);
                if (row.metaText != null)
                {
                    if (!unlocked) row.metaText.text = cfg.unlockDescription.ToUpperInvariant();
                    else if (maxed) row.metaText.text = "MAXED OUT";
                    else row.metaText.text = FormatBonus(cfg);
                    row.metaText.color = !unlocked ? MiragePalette.Linen : (maxed ? MiragePalette.SunCream : MiragePalette.DewCyan);
                }

                if (row.actionButton != null) row.actionButton.interactable = canBuy;
                if (row.actionLabel != null)
                {
                    if (!unlocked) row.actionLabel.text = "LOCKED";
                    else if (maxed) row.actionLabel.text = "MAX";
                    else row.actionLabel.text = nextCost.ToString();
                }
            }
        }

        private void HandleBuyClicked(UpgradeType type)
        {
            if (profileService == null) return;
            if (profileService.TryPurchaseUpgrade(type, out PurchaseResult result, out int spent))
            {
                AudioManager.Instance?.PlaySfx("pickup_relic");
                MobileHaptics.RelicSaved();
                if (statusText != null) statusText.text = $"UPGRADED! -{spent} DEW";
                Refresh();
                var row = System.Array.Find(rows, r => r.type == type);
                if (artLibrary != null) UiKit.Blink(this, row?.rowFrame, artLibrary.uiRow, row?.actionLabel != null && row.actionLabel.text == "MAX");
                return;
            }
            else
            {
                AudioManager.Instance?.PlaySfx("ui_denied");
                if (statusText != null) statusText.text = result == PurchaseResult.InsufficientDew ? "NEED MORE DEW" : result.ToString().ToUpperInvariant();
            }
            Refresh();
        }

        private static void SetPips(RectTransform strip, int count)
        {
            if (strip == null) return;
            strip.gameObject.SetActive(count > 0);
            float tile = strip.GetComponent<Image>().sprite.rect.width * PixelText.UnitsPerPixel;
            strip.sizeDelta = new Vector2(count * tile, strip.sizeDelta.y);
        }

        private static string FormatBonus(UpgradeConfig cfg)
        {
            switch (cfg.upgradeType)
            {
                case UpgradeType.DewMagnet: return "+6M MAGNET / LV";
                case UpgradeType.PipsSlingshot: return "+10% PIP DMG / LV";
                case UpgradeType.Canteens: return "+1 CANTEEN / LV";
                case UpgradeType.SlamPower: return "WIDER SLAM / LV";
                case UpgradeType.SoftKnees: return "+2 DEG CLEAN / LV";
                case UpgradeType.GustLift: return "+10% GUST / LV";
                case UpgradeType.StickyBoots: return "+0.5S RIDE / LV";
                default: return string.Empty;
            }
        }
    }
}
