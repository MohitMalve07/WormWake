using UnityEngine;
using UnityEngine.InputSystem;

namespace WormWake
{
    public enum UiModalKind
    {
        None,
        Settings,
        Museum,
        Upgrades,
        Boards,
        Daily
    }

    /// <summary>
    /// Thin screen coordinator separating MainMenu, HUD, Pause, Results, and Last Well sub-modals.
    /// Zero gameplay logic lives here.
    /// </summary>
    public class ScreenRouter : MonoBehaviour
    {
        [SerializeField] private GameStateManager stateManager;
        [SerializeField] private GrayBoxRunController runController;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private SurfCameraController cameraController;
        [SerializeField] private ScreenFlashController flashController;
        [SerializeField] private ToastService toastService;

        [SerializeField] private LastWellMenuPresenter mainMenu;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private PausePresenter pause;
        [SerializeField] private ResultsPresenter results;
        [SerializeField] private SettingsPresenter settings;
        [SerializeField] private LastWellSubPanelsPresenter subPanels;
        [SerializeField] private TickleRevivePresenter tickleRevive;
        [Tooltip("Night Ink dither between the world and any open window.")]
        [SerializeField] private GameObject backdropDim;

        private UiModalKind _activeModal = UiModalKind.None;
        private bool _eventsBound;

        public UiModalKind ActiveModal => _activeModal;
        public LastWellMenuPresenter MainMenu => mainMenu;
        public HudPresenter Hud => hud;
        public PausePresenter Pause => pause;
        public ResultsPresenter Results => results;
        public SettingsPresenter Settings => settings;
        public LastWellSubPanelsPresenter SubPanels => subPanels;
        public TickleRevivePresenter TickleRevive => tickleRevive;

        public void ConfigureTickleRevive(TickleRevivePresenter presenter)
        {
            tickleRevive = presenter;
        }

        public bool CanShowTickleRevive() => tickleRevive != null;

        public void ShowTickleRevive(int savedRelics, string disclosure, System.Action onAccept, System.Action onDecline)
        {
            if (tickleRevive == null)
            {
                onDecline?.Invoke();
                return;
            }
            tickleRevive.Show(savedRelics, disclosure, onAccept, onDecline);
        }

        public void Configure(
            GameStateManager gm,
            GrayBoxRunController run,
            WormWakeProfileService profile,
            SurfCameraController cam,
            ScreenFlashController flash,
            ToastService toast,
            LastWellMenuPresenter menu,
            HudPresenter hudView,
            PausePresenter pauseView,
            ResultsPresenter resultsView,
            SettingsPresenter settingsView,
            LastWellSubPanelsPresenter subPanelsView)
        {
            stateManager = gm;
            runController = run;
            profileService = profile;
            cameraController = cam;
            flashController = flash;
            toastService = toast;
            mainMenu = menu;
            hud = hudView;
            pause = pauseView;
            results = resultsView;
            settings = settingsView;
            subPanels = subPanelsView;
        }

        private void OnEnable()
        {
            BindEvents();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        private void Start()
        {
            if (stateManager == null) stateManager = GameStateManager.Instance;
            if (profileService != null) profileService.ApplySettingsToScene(cameraController, flashController);

            if (toastService != null)
            {
                toastService.IsBlocked = () =>
                    (stateManager != null && stateManager.CurrentState == GameState.Paused) ||
                    (hud != null && hud.IsBossBarVisible);
            }

            if (hud != null) hud.BindPause(RequestPause);

            BindEvents();
            ApplyState(stateManager != null ? stateManager.CurrentState : GameState.MainMenu);
        }

        private void BindEvents()
        {
            if (_eventsBound) return;
            _eventsBound = true;
            GameEvents.OnGameStateChanged += HandleGameStateChanged;
            if (runController != null) runController.OnRunSummaryReady += HandleRunSummaryReady;
        }

        private void UnbindEvents()
        {
            if (!_eventsBound) return;
            _eventsBound = false;
            GameEvents.OnGameStateChanged -= HandleGameStateChanged;
            if (runController != null) runController.OnRunSummaryReady -= HandleRunSummaryReady;
        }

        private void Update()
        {
            if (runController != null && runController.AwaitingTickleDecision) return;
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

            if (_activeModal != UiModalKind.None)
            {
                CloseModal();
                return;
            }

            if (stateManager == null) return;
            if (stateManager.CurrentState == GameState.Playing) RequestPause();
            else if (stateManager.CurrentState == GameState.Paused) RequestResume();
        }

        private void HandleGameStateChanged(GameState newState)
        {
            ApplyState(newState);
        }

        private void HandleRunSummaryReady(RunSummaryData summary)
        {
            if (results != null) results.Show(in summary);
            if (mainMenu != null) mainMenu.SetLastRunSummary(summary);
        }

        public void ApplyState(GameState state)
        {
            CloseModal(restoreParent: false);

            if (mainMenu != null) mainMenu.gameObject.SetActive(state == GameState.MainMenu);
            if (hud != null) hud.gameObject.SetActive(state == GameState.Playing || state == GameState.Paused);
            if (pause != null) pause.gameObject.SetActive(state == GameState.Paused);
            if (results != null) results.gameObject.SetActive(state == GameState.Results);

            if (state == GameState.MainMenu && mainMenu != null)
            {
                mainMenu.Refresh();
            }
            RefreshDim();
        }

        private void RefreshDim()
        {
            if (backdropDim == null) return;
            backdropDim.SetActive(_activeModal != UiModalKind.None
                || (pause != null && pause.gameObject.activeSelf)
                || (results != null && results.gameObject.activeSelf));
        }

        public void OpenModal(UiModalKind modal)
        {
            _activeModal = modal;
            if (modal != UiModalKind.None)
            {
                // Hide underlying parent panel so buttons like WELL/RESUME never bleed through or catch clicks.
                if (mainMenu != null) mainMenu.gameObject.SetActive(false);
                if (pause != null) pause.gameObject.SetActive(false);
                if (results != null) results.gameObject.SetActive(false);
            }

            if (settings != null) settings.gameObject.SetActive(modal == UiModalKind.Settings);
            if (subPanels != null) subPanels.ShowModal(modal);
            RefreshDim();
        }

        public void CloseModal() => CloseModal(restoreParent: true);

        private void CloseModal(bool restoreParent)
        {
            if (_activeModal == UiModalKind.Settings && profileService != null)
            {
                profileService.FlushVolumesIfDirty();
                profileService.ApplySettingsToScene(cameraController, flashController);
            }
            _activeModal = UiModalKind.None;
            if (settings != null) settings.gameObject.SetActive(false);
            if (subPanels != null) subPanels.HideAll();
            if (tickleRevive != null) tickleRevive.Hide();

            if (restoreParent && stateManager != null)
            {
                var st = stateManager.CurrentState;
                if (mainMenu != null) mainMenu.gameObject.SetActive(st == GameState.MainMenu);
                if (pause != null) pause.gameObject.SetActive(st == GameState.Paused);
                if (results != null) results.gameObject.SetActive(st == GameState.Results);
                if (st == GameState.MainMenu && mainMenu != null) mainMenu.Refresh();
            }
            RefreshDim();
        }

        public void RequestStartRun()
        {
            CloseModal();
            if (profileService != null) profileService.ApplySettingsToScene(cameraController, flashController);
            if (hud != null) hud.ResetForNewRun();
            if (toastService != null) toastService.ClearQueue();

            bool firstRun = profileService != null && profileService.NeedsTutorial;
            if (runController != null)
            {
                runController.StartNewRun(null, enableFirstRunOnboarding: firstRun);
            }
            else if (stateManager != null)
            {
                stateManager.SetState(GameState.Playing);
            }
        }

        public void RequestStartDailyRun()
        {
            if (profileService == null) return;
            profileService.EnsureDailyRolled();
            if (!profileService.ConsumeDailyRouteAttempt())
            {
                AudioManager.Instance?.PlaySfx("ui_denied");
                return;
            }

            CloseModal();
            if (profileService != null) profileService.ApplySettingsToScene(cameraController, flashController);
            if (hud != null) hud.ResetForNewRun();
            if (toastService != null) toastService.ClearQueue();

            var spec = profileService.GetDailyRouteSpec();
            if (runController != null)
            {
                runController.StartDailyRouteRun(spec);
            }
            else if (stateManager != null)
            {
                stateManager.SetState(GameState.Playing);
            }
        }

        public void RequestPause()
        {
            if (runController != null && runController.AwaitingTickleDecision) return;
            if (stateManager == null || stateManager.CurrentState != GameState.Playing) return;
            AudioManager.Instance?.PlaySfx("ui_pause");
            stateManager.SetState(GameState.Paused);
        }

        public void RequestResume()
        {
            CloseModal();
            if (stateManager == null || stateManager.CurrentState != GameState.Paused) return;
            stateManager.SetState(GameState.Playing);
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) HandleApplicationInterrupted();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) HandleApplicationInterrupted();
        }

        public void HandleApplicationInterrupted()
        {
            if (profileService != null) profileService.FlushVolumesIfDirty();
            if (runController != null && runController.AwaitingTickleDecision) return;
            if (stateManager != null && stateManager.CurrentState == GameState.Playing)
            {
                RequestPause();
            }
        }

        public void RequestReturnToLastWell()
        {
            CloseModal();
            if (toastService != null) toastService.ClearQueue();
            if (flashController != null) flashController.ResetOverlays();
            if (hud != null) hud.ClearOnboardingCue();
            if (stateManager != null) stateManager.SetState(GameState.MainMenu);
        }
    }
}
