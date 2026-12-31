using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Settings modal featuring independent Screen Shake, Hit Flashes, and Vibration toggles
    /// plus 5 audio bus sliders with deferred SliderReleaseHandler persistence.
    /// </summary>
    public class SettingsPresenter : MonoBehaviour
    {
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private SurfCameraController cameraController;
        [SerializeField] private ScreenFlashController flashController;
        [SerializeField] private ScreenRouter router;

        [SerializeField] private Button shakeToggleButton;
        [SerializeField] private TextMeshProUGUI shakeBadgeText;
        [SerializeField] private Button flashToggleButton;
        [SerializeField] private TextMeshProUGUI flashBadgeText;
        [SerializeField] private Button vibrationToggleButton;
        [SerializeField] private TextMeshProUGUI vibrationBadgeText;
        [SerializeField] private Image shakeSwitch;
        [SerializeField] private Image flashSwitch;
        [SerializeField] private Image vibrationSwitch;

        [SerializeField] private Slider masterSlider;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider ambienceSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Slider uiSlider;
        [SerializeField] private Button closeButton;

        private bool _suppressCallbacks;

        public Button ShakeToggleButton => shakeToggleButton;
        public Button FlashToggleButton => flashToggleButton;
        public Button VibrationToggleButton => vibrationToggleButton;
        public Button CloseButton => closeButton;
        public Slider MasterSlider => masterSlider;

        public void Configure(
            WormWakeProfileService profile,
            SurfCameraController cam,
            ScreenFlashController flash,
            ScreenRouter screenRouter,
            Button shakeBtn,
            TextMeshProUGUI shakeBadge,
            Button flashBtn,
            TextMeshProUGUI flashBadge,
            Button vibBtn,
            TextMeshProUGUI vibBadge,
            Slider master,
            Slider music,
            Slider ambience,
            Slider sfx,
            Slider ui,
            Button closeBtn)
        {
            profileService = profile;
            cameraController = cam;
            flashController = flash;
            router = screenRouter;
            shakeToggleButton = shakeBtn;
            shakeBadgeText = shakeBadge;
            flashToggleButton = flashBtn;
            flashBadgeText = flashBadge;
            vibrationToggleButton = vibBtn;
            vibrationBadgeText = vibBadge;
            masterSlider = master;
            musicSlider = music;
            ambienceSlider = ambience;
            sfxSlider = sfx;
            uiSlider = ui;
            closeButton = closeBtn;

            WireControls();
        }

        private void Awake() => WireControls();

        private void OnEnable()
        {
            Refresh();
        }

        private void OnDisable()
        {
            if (profileService != null) profileService.FlushVolumesIfDirty();
        }

        private void WireControls()
        {
            if (shakeToggleButton != null)
            {
                shakeToggleButton.onClick.RemoveAllListeners();
                shakeToggleButton.onClick.AddListener(() =>
                {
                    if (profileService == null) return;
                    bool next = !profileService.Data.screenShakeEnabled;
                    profileService.SetScreenShake(next);
                    if (cameraController != null) cameraController.ScreenShakeEnabled = next;
                    Refresh();
                });
            }

            if (flashToggleButton != null)
            {
                flashToggleButton.onClick.RemoveAllListeners();
                flashToggleButton.onClick.AddListener(() =>
                {
                    if (profileService == null) return;
                    bool next = !profileService.Data.flashesEnabled;
                    profileService.SetFlashes(next);
                    if (flashController != null) flashController.FlashesEnabled = next;
                    Refresh();
                });
            }

            if (vibrationToggleButton != null)
            {
                vibrationToggleButton.onClick.RemoveAllListeners();
                vibrationToggleButton.onClick.AddListener(() =>
                {
                    if (profileService == null) return;
                    bool next = !profileService.Data.vibrationEnabled;
                    profileService.SetVibration(next);
                    Refresh();
                });
            }

            WireSlider(masterSlider, AudioBus.Master);
            WireSlider(musicSlider, AudioBus.Music);
            WireSlider(ambienceSlider, AudioBus.Ambience);
            WireSlider(sfxSlider, AudioBus.Sfx);
            WireSlider(uiSlider, AudioBus.Ui);

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => router?.CloseModal());
            }
        }

        private void WireSlider(Slider slider, AudioBus bus)
        {
            if (slider == null) return;
            var releaser = SliderReleaseHandler.Attach(slider, () => profileService?.FlushVolumesIfDirty());
            slider.onValueChanged.RemoveAllListeners();
            slider.onValueChanged.AddListener(v =>
            {
                // The bar is 100 art pixels long: whole percents keep its end on the pixel grid.
                v = Mathf.Round(v * 100f) / 100f;
                slider.SetValueWithoutNotify(v);
                if (_suppressCallbacks || profileService == null) return;
                profileService.SetBusVolume(bus, v);
                releaser?.NotifyDirty();
            });
        }

        public void Refresh()
        {
            if (profileService == null) return;
            var d = profileService.Data;

            ApplyBadge(shakeBadgeText, shakeSwitch, d.screenShakeEnabled);
            ApplyBadge(flashBadgeText, flashSwitch, d.flashesEnabled);
            ApplyBadge(vibrationBadgeText, vibrationSwitch, d.vibrationEnabled);

            _suppressCallbacks = true;
            if (masterSlider != null) masterSlider.value = d.masterVolume;
            if (musicSlider != null) musicSlider.value = d.musicVolume;
            if (ambienceSlider != null) ambienceSlider.value = d.ambienceVolume;
            if (sfxSlider != null) sfxSlider.value = d.sfxVolume;
            if (uiSlider != null) uiSlider.value = d.uiVolume;
            _suppressCallbacks = false;
        }

        private void ApplyBadge(TextMeshProUGUI label, Image lever, bool isOn)
        {
            if (artLibrary != null) UiKit.SetFrame(lever, artLibrary.uiToggle, isOn);
            if (label == null) return;
            label.text = isOn ? "ON" : "OFF";
            label.color = isOn ? MiragePalette.DewCyan : MiragePalette.Linen;
        }
    }
}
