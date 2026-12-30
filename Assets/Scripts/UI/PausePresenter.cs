using UnityEngine;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Pause modal with single Cyan RESUME button plus Deep Plum utility actions.
    /// </summary>
    public class PausePresenter : MonoBehaviour
    {
        [SerializeField] private ScreenRouter router;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button lastWellButton;

        public Button ResumeButton => resumeButton;
        public Button RestartButton => restartButton;
        public Button SettingsButton => settingsButton;
        public Button LastWellButton => lastWellButton;

        public void Configure(
            ScreenRouter screenRouter,
            Button resumeBtn,
            Button restartBtn,
            Button settingsBtn,
            Button lastWellBtn)
        {
            router = screenRouter;
            resumeButton = resumeBtn;
            restartButton = restartBtn;
            settingsButton = settingsBtn;
            lastWellButton = lastWellBtn;
            WireButtons();
        }

        private void Awake() => WireButtons();

        private void WireButtons()
        {
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveAllListeners();
                resumeButton.onClick.AddListener(() => router?.RequestResume());
            }
            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(() => router?.RequestStartRun());
            }
            if (settingsButton != null)
            {
                settingsButton.onClick.RemoveAllListeners();
                settingsButton.onClick.AddListener(() => router?.OpenModal(UiModalKind.Settings));
            }
            if (lastWellButton != null)
            {
                lastWellButton.onClick.RemoveAllListeners();
                lastWellButton.onClick.AddListener(() => router?.RequestReturnToLastWell());
            }
        }
    }
}
