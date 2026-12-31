using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Zero-GC value-diffed in-run HUD following Art Bible p. 10:
    /// - Top-left: Canteens, Dew, 3 Mabel proximity pips.
    /// - Top-right: Distance and 2x Flow multiplier + Pause button.
    /// - Upper-middle: non-blocking Onboarding Cue (preserved across Pause).
    /// - Bottom quarter: strictly clear for one-thumb play.
    /// </summary>
    public class HudPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private Image[] canteenIcons;
        [SerializeField] private TextMeshProUGUI dewText;
        [SerializeField] private Image[] mabelPips;
        [SerializeField] private TextMeshProUGUI distanceText;
        [SerializeField] private TextMeshProUGUI flowMultText;
        [SerializeField] private Button pauseButton;

        [Tooltip("Shown while a window is open: the pause button and top bars step aside for it.")]
        [SerializeField] private GameObject backdropDim;

        [SerializeField] private GameObject wormRideBarRoot;
        [SerializeField] private Image wormRideBarFill;
        [SerializeField] private GameObject bossBarRoot;
        [SerializeField] private Image bossBarFill;
        [SerializeField] private TextMeshProUGUI bossNameText;
        [SerializeField] private Image dangerEdgeMark;

        [SerializeField] private GameObject onboardingPill;
        [SerializeField] private TextMeshProUGUI onboardingText;
        [SerializeField] private TextMeshProUGUI calloutText;

        private static readonly string[] MultiplierLabels = { "X1", "X2", "X3", "X4" };

        private int _lastCanteens = -1;
        private int _lastMaxCanteens = -1;
        private int _lastDew = -1;
        private int _lastDist = -1;
        private FlowStage _lastFlow = (FlowStage)(-1);
        private WakeZone _lastZone = (WakeZone)(-1);
        private bool _lastBossVisible;
        private string _lastBossName = string.Empty;

        public bool IsBossBarVisible => bossBarRoot != null && bossBarRoot.activeSelf;
        public string ActiveOnboardingMessage => onboardingPill != null && onboardingPill.activeSelf && onboardingText != null
            ? onboardingText.text
            : string.Empty;
        public Button PauseButton => pauseButton;
        public GestureHint ActiveGestureHint => _gestureHint != null ? _gestureHint.Current : GestureHint.None;

        private GestureHintView _gestureHint;

        public void Configure(
            ArtLibrary art,
            Image[] canteens,
            TextMeshProUGUI dew,
            Image[] pips,
            TextMeshProUGUI distance,
            TextMeshProUGUI flowMult,
            Button pauseBtn,
            GameObject rideRoot,
            Image rideFill,
            GameObject bRoot,
            Image bFill,
            TextMeshProUGUI bName,
            Image danger,
            GameObject onboardRoot,
            TextMeshProUGUI onboardLabel,
            TextMeshProUGUI callout)
        {
            artLibrary = art;
            canteenIcons = canteens;
            dewText = dew;
            mabelPips = pips;
            distanceText = distance;
            flowMultText = flowMult;
            pauseButton = pauseBtn;
            wormRideBarRoot = rideRoot;
            wormRideBarFill = rideFill;
            bossBarRoot = bRoot;
            bossBarFill = bFill;
            bossNameText = bName;
            dangerEdgeMark = danger;
            onboardingPill = onboardRoot;
            onboardingText = onboardLabel;
            calloutText = callout;

            if (onboardingText != null) onboardingText.raycastTarget = false;
            if (calloutText != null) calloutText.raycastTarget = false;
        }

        public void BindPause(UnityEngine.Events.UnityAction onPause)
        {
            if (pauseButton == null) return;
            pauseButton.onClick.RemoveAllListeners();
            pauseButton.onClick.AddListener(onPause);
        }

        private void LateUpdate()
        {
            if (backdropDim == null) return;
            Vector3 scale = backdropDim.activeSelf ? Vector3.zero : Vector3.one;
            if (pauseButton != null) pauseButton.transform.localScale = scale;
            if (wormRideBarRoot != null) wormRideBarRoot.transform.localScale = scale;
            if (bossBarRoot != null) bossBarRoot.transform.localScale = scale;
        }

        public void ResetForNewRun()
        {
            _lastCanteens = -1;
            _lastMaxCanteens = -1;
            _lastDew = -1;
            _lastDist = -1;
            _lastFlow = (FlowStage)(-1);
            _lastZone = (WakeZone)(-1);
            _lastBossVisible = false;
            _lastBossName = string.Empty;

            if (wormRideBarRoot != null) wormRideBarRoot.SetActive(false);
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
            if (dangerEdgeMark != null) dangerEdgeMark.enabled = false;
            SetMomentum(0f);
            ClearOnboardingCue();
            SetCallout(string.Empty);
        }

        private const float MultHopSeconds = 0.3f;
        private static readonly Vector2 MultHome = new Vector2(-90f, -50f);
        private int _shownMult = -1;
        private float _multHop;

        /// <summary>A step up is one small hop and a glint, nothing more.</summary>
        private void Update()
        {
            if (_multHop <= 0f) return;
            _multHop = Mathf.Max(0f, _multHop - Time.unscaledDeltaTime);
            PaintMultiplier();
        }

        private void PaintMultiplier()
        {
            if (flowMultText == null) return;
            float t = 1f - _multHop / MultHopSeconds;
            flowMultText.rectTransform.anchoredPosition = MultHome + Vector2.up * PixelText.Snap(2f * PixelText.UnitsPerPixel * Mathf.Sin(Mathf.PI * t));
            flowMultText.color = _multHop > 0f ? MiragePalette.DewGlint : _shownMult > 0 ? MiragePalette.DewCyan : MiragePalette.Linen;
        }

        private const int MomentumNotches = 5;
        private Image[] _momentumNotches;
        private int _litNotches;

        /// <summary>Five notches beside the multiplier. They light up with momentum and hide when there is none.</summary>
        public void SetMomentum(float momentum)
        {
            int lit = momentum < 0.03f ? 0 : Mathf.Clamp(Mathf.CeilToInt(momentum * MomentumNotches), 1, MomentumNotches);
            if (lit == _litNotches || flowMultText == null) return;
            if (_momentumNotches == null) CreateMomentumBar();
            _litNotches = lit;
            _momentumNotches[0].transform.parent.gameObject.SetActive(lit > 0);
            for (int i = 0; i < MomentumNotches; i++)
                _momentumNotches[i].color = i >= lit ? MiragePalette.NightInk : lit == MomentumNotches ? MiragePalette.DewGlint : MiragePalette.DewCyan;
        }

        private void CreateMomentumBar()
        {
            const float px = PixelText.UnitsPerPixel;
            var frame = AddBlock("MomentumBar", flowMultText.transform.parent, new Vector2(MomentumNotches * 8f + 1f, 5f) * px);
            frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = frame.rectTransform.pivot = Vector2.one;
            frame.rectTransform.anchoredPosition = MultHome + new Vector2(-16f, -2f) * px;
            frame.color = MiragePalette.NightInk;
            _momentumNotches = new Image[MomentumNotches];
            for (int i = 0; i < MomentumNotches; i++)
            {
                var notch = AddBlock($"Notch_{i}", frame.transform, new Vector2(7f, 3f) * px);
                notch.rectTransform.anchorMin = notch.rectTransform.anchorMax = notch.rectTransform.pivot = Vector2.zero;
                notch.rectTransform.anchoredPosition = new Vector2(1f + i * 8f, 1f) * px;
                _momentumNotches[i] = notch;
            }
        }

        private static Image AddBlock(string name, Transform parent, Vector2 size)
        {
            var block = new GameObject(name).AddComponent<Image>();
            block.transform.SetParent(parent, false);
            block.rectTransform.sizeDelta = size;
            block.raycastTarget = false;
            return block;
        }

        public void UpdateHud(int canteens, int maxCanteens, int dew, int distM, FlowStage flow, WakeZone wakeZone)
        {
            if (canteens != _lastCanteens || maxCanteens != _lastMaxCanteens)
            {
                _lastCanteens = canteens;
                _lastMaxCanteens = maxCanteens;
                if (canteenIcons != null)
                {
                    for (int i = 0; i < canteenIcons.Length; i++)
                    {
                        var icon = canteenIcons[i];
                        if (icon == null) continue;
                        bool visible = i < maxCanteens;
                        icon.enabled = visible;
                        if (visible && artLibrary != null)
                        {
                            icon.sprite = i < canteens ? artLibrary.canteenFull : artLibrary.canteenEmpty;
                        }
                    }
                }
            }

            if (dew != _lastDew)
            {
                _lastDew = dew;
                if (dewText != null) dewText.SetText("{0}", dew);
            }

            if (distM != _lastDist)
            {
                _lastDist = distM;
                if (distanceText != null) distanceText.SetText("{0}M", distM);
            }

            if (flow != _lastFlow)
            {
                _lastFlow = flow;
                if (flowMultText != null)
                {
                    int idx = Mathf.Clamp((int)flow, 0, MultiplierLabels.Length - 1);
                    if (idx > _shownMult && _shownMult >= 0) _multHop = MultHopSeconds;
                    _shownMult = idx;
                    flowMultText.text = MultiplierLabels[idx];
                    PaintMultiplier();
                }
            }

            if (wakeZone != _lastZone)
            {
                _lastZone = wakeZone;
                ApplyMabelPips(wakeZone);
            }
        }

        private void ApplyMabelPips(WakeZone zone)
        {
            if (mabelPips == null || mabelPips.Length < 3) return;
            // Art Bible: 3 pips indicating Safe (1 lit), Rumble (2 lit), Teeth (3 lit).
            int litCount = zone == WakeZone.Teeth ? 3 : (zone == WakeZone.Rumble ? 2 : 1);
            int litFrame = zone == WakeZone.Teeth ? 2 : (zone == WakeZone.Rumble ? 1 : 0);

            Sprite offSprite = artLibrary != null && artLibrary.uiMabelPips?.Length > 0 ? artLibrary.uiMabelPips[0] : null;
            Sprite onSprite = artLibrary != null && artLibrary.uiMabelPips?.Length > litFrame ? artLibrary.uiMabelPips[litFrame] : null;

            for (int i = 0; i < 3; i++)
            {
                var pip = mabelPips[i];
                if (pip == null) continue;
                bool lit = i < litCount;
                if (offSprite != null && onSprite != null)
                {
                    pip.sprite = lit ? onSprite : offSprite;
                    pip.color = Color.white;
                }
                else
                {
                    pip.color = lit
                        ? (zone == WakeZone.Teeth ? MiragePalette.HotMagenta : MiragePalette.SunCream)
                        : MiragePalette.NightInk;
                }
            }
        }

        public void UpdateWormRideBar(bool active, float normalizedRemaining, bool urgent)
        {
            if (wormRideBarRoot != null && wormRideBarRoot.activeSelf != active)
            {
                wormRideBarRoot.SetActive(active);
            }
            if (!active || wormRideBarFill == null) return;

            SetFill(wormRideBarFill, normalizedRemaining);
            if (artLibrary != null && artLibrary.uiBarFill?.Length >= 2)
            {
                wormRideBarFill.sprite = urgent ? artLibrary.uiBarFill[1] : artLibrary.uiBarFill[0];
                wormRideBarFill.color = Color.white;
            }
            else
            {
                wormRideBarFill.color = urgent ? MiragePalette.HotMagenta : MiragePalette.DewCyan;
            }
        }

        // The bar's end moves in whole art pixels.
        private static void SetFill(Image bar, float amount)
        {
            float width = Mathf.Max(PixelText.UnitsPerPixel, bar.rectTransform.rect.width);
            bar.fillAmount = PixelText.Snap(Mathf.Clamp01(amount) * width) / width;
        }

        public void UpdateBossBar(bool active, float healthNormalized, string bossName)
        {
            if (active != _lastBossVisible && bossBarRoot != null)
            {
                _lastBossVisible = active;
                bossBarRoot.SetActive(active);
            }
            if (!active) return;

            if (bossBarFill != null) SetFill(bossBarFill, healthNormalized);
            if (bossNameText != null && bossName != _lastBossName)
            {
                _lastBossName = bossName ?? string.Empty;
                bossNameText.text = _lastBossName;
            }
        }

        public void SetDangerMarkVisible(bool visible, float pulseTime)
        {
            if (dangerEdgeMark == null) return;
            dangerEdgeMark.enabled = visible;
            if (visible && artLibrary != null && artLibrary.uiDangerMark?.Length >= 2)
            {
                int frame = Mathf.FloorToInt(pulseTime * 10f) & 1;
                dangerEdgeMark.sprite = artLibrary.uiDangerMark[frame];
            }
        }

        public void ShowOnboardingCue(string message, GestureHint hint = GestureHint.None)
        {
            if (onboardingPill == null || onboardingText == null) return;
            if (string.IsNullOrEmpty(message))
            {
                ClearOnboardingCue();
                return;
            }
            onboardingText.text = message.ToUpperInvariant();
            onboardingPill.SetActive(true);
            if (_gestureHint == null) _gestureHint = GestureHintView.Create((RectTransform)onboardingPill.transform);
            _gestureHint.Show(hint);
        }

        public void ClearOnboardingCue()
        {
            if (onboardingPill != null) onboardingPill.SetActive(false);
            if (_gestureHint != null) _gestureHint.Show(GestureHint.None);
            if (onboardingText != null) onboardingText.text = string.Empty;
        }

        public void SetCallout(string text)
        {
            if (calloutText != null) calloutText.text = text ?? string.Empty;
        }
    }
}
