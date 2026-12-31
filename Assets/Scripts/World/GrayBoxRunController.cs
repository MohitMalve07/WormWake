using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Orchestrates WormWake's complete Goldsand Sea playable loop (Phases 1-4):
    /// C1 dunes, one-thumb surfing, Wake/Flow/Chains/Tricks, final Pixel-Core art,
    /// 4-layer parallax, 14 fps VFX pool, Pip auto-combat, Snatcher, and Toll Crab boss.
    /// </summary>
    public class GrayBoxRunController : MonoBehaviour
    {
        [SerializeField] private GameStateManager stateManager;
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private DuneTerrainSystem terrain;
        [SerializeField] private DuneSandRenderer sandRenderer;
        [SerializeField] private TaviController tavi;
        [SerializeField] private MabelController mabel;
        [SerializeField] private GrayBoxEntitySpawner entitySpawner;
        [SerializeField] private SurfCameraController cameraController;
        [SerializeField] private FlowScarfRenderer scarfRenderer;
        [SerializeField] private DewFieldManager dewField;
        [SerializeField] private VfxManager vfxManager;
        [SerializeField] private PipCombatSystem pipCombat;
        [SerializeField] private TollCrabController tollCrab;
        [SerializeField] private SpriteRenderer oasisMarker;
        [SerializeField] private GameObject oasisGroupRoot;
        [SerializeField] private SpriteRenderer goldenHourFlare;
        [SerializeField] private GameObject wormRideBarRoot;
        [SerializeField] private Image wormRideBarFill;
        [SerializeField] private GameObject bossBarRoot;
        [SerializeField] private Image bossBarFill;
        [SerializeField] private TextMeshProUGUI bossNameText;
        [SerializeField] private Image dangerEdgeMark;
        [SerializeField] private GameObject hitFlashBorder;
        [SerializeField] private TextMeshProUGUI hudTopText;
        [SerializeField] private TextMeshProUGUI hudBannerText;
        [SerializeField] private TextMeshProUGUI calloutText;
        [SerializeField] private WormWakeProfileService profileService;
        [SerializeField] private HudPresenter hudPresenter;
        [SerializeField] private ScreenFlashController flashController;
        [SerializeField] private ToastService toastService;
        [SerializeField] private FloatingTextManager floatingText;
        [SerializeField] private ScreenRouter screenRouter;
        [SerializeField] private BestRunFlagMarker bestRunFlag;
        [SerializeField] private RewardedAdManager adManager;
        [SerializeField] private KiteBaronController kiteBaron;
        [SerializeField] private ParallaxBackdropController parallaxBackdrop;
        [SerializeField] private RegionConfig[] regionConfigs;
        [SerializeField] private bool autoStartRun = true;

        private static readonly string[] MabelThornBarLabels =
        {
            "MABEL THORNS (0)",
            "MABEL THORNS (1)",
            "MABEL THORNS (2)",
            "MABEL THORNS (3)"
        };
        private static readonly string[] SlamChainLabels =
        {
            "SLAM!",
            "SLAM!",
            "SLAM X2!",
            "SLAM X3!",
            "SLAM X4!",
            "SLAM X5!",
            "SLAM X6!",
            "SLAM X7!",
            "SLAM X8!"
        };

        private readonly FlowAndRewardSimulation _rewards = new FlowAndRewardSimulation();
        private readonly EncounterScheduler _scheduler = new EncounterScheduler();
        private readonly FirstRunDirector _firstRunDirector = new FirstRunDirector();
        private const float SlamSplashMeters = 18f;
        private const float HeavySlamSplashMeters = 40f;
        private readonly MabelBossSimulation _mabelBoss = new MabelBossSimulation();

        private RunProgressionModifiers _progMods;
        private IGeneratorRng _activeRng = UnityGeneratorRng.Shared;
        private WakeZone _lastWakeZone = WakeZone.Safe;
        private float _runTime;
        private float _wakeEruptionTimer;
        private float _hudRefreshTimer;
        private float _calloutTimer;
        private float _hitstopTimer;
        private float _teethHapticTimer;
        private int _hitFlashFrames;
        private bool _defeatedTollCrab;
        private string _deathCause = "BITE";
        private bool _runInitialized;
        private bool _eventsBound;
        private bool _isDailyRoute;
        private DailyRouteSpec _activeDailySpec;
        private int _scheduleStartMeters;
        private bool _tickleOfferedThisRun;
        private bool _awaitingTickleDecision;
        private LandingMarker _landingMarker;
        private float _brakeDustTimer;
        private SandSpray _spray;
        private float _stepOwed;
        private bool _rideWarned;
        private RegionId _activeRegion = RegionId.GoldsandSea;
        private const float MabelShadowMeters = 90f;
        private bool _wasBurrowing;
        private bool _mabelAnnounced;
        private float _shadowFront = -120f, _shadowBack = -120f;
        private const float NoBlend = -1f;
        private float _blendTimer = NoBlend;
        private float _thermalVentCooldown = 4.5f;
        private int _regionLoopCount;
        private bool _mabelBefriendedThisRun;
        private float _secSafe;
        private float _secRumble;
        private float _secTeeth;
        private int _mabelLunges;
        private int _wormRidesStarted;
        private int _wormRidesSafe;
        private int _wormRidesFailed;
        private MabelState _prevMabelState;
        private string _fightCue;
        private bool _snapWasLanding;

        public RunSummaryData LastRunSummary { get; private set; }
        public RunTelemetryRecord LastTelemetryRecord { get; private set; }
        public RegionId ActiveRegion => _activeRegion;
        public int RegionLoopCount => _regionLoopCount;
        public bool MabelBefriendedThisRun => _mabelBefriendedThisRun;
        public KiteBaronController KiteBaron => kiteBaron;
        public MabelBossSimulation MabelBoss => _mabelBoss;
        public bool IsDailyRouteRun => _isDailyRoute;
        public DailyRouteSpec ActiveDailySpec => _activeDailySpec;
        public bool AwaitingTickleDecision => _awaitingTickleDecision;
        public event System.Action<RunSummaryData> OnRunSummaryReady;

        public bool AutoStartRun { get => autoStartRun; set => autoStartRun = value; }
        public bool FlashesEnabled
        {
            get => flashController != null ? flashController.FlashesEnabled : _legacyFlashesEnabled;
            set
            {
                _legacyFlashesEnabled = value;
                if (flashController != null) flashController.FlashesEnabled = value;
            }
        }
        private bool _legacyFlashesEnabled = true;

        public FlowAndRewardSimulation Rewards => _rewards;
        public EncounterScheduler Scheduler => _scheduler;
        public FirstRunDirector FirstRunDirector => _firstRunDirector;
        public FlowScarfRenderer ScarfRenderer => scarfRenderer;
        public DewFieldManager DewField => dewField;
        public VfxManager Vfx => vfxManager;
        public PipCombatSystem PipCombat => pipCombat;
        public TollCrabController TollCrab => tollCrab;

        public void Configure(
            GameStateManager gm,
            DuneTerrainSystem terrainSys,
            DuneSandRenderer sand,
            TaviController taviCtrl,
            MabelController mabelCtrl,
            GrayBoxEntitySpawner spawner,
            SurfCameraController camCtrl,
            TextMeshProUGUI topText,
            TextMeshProUGUI bannerText)
        {
            stateManager = gm;
            terrain = terrainSys;
            sandRenderer = sand;
            tavi = taviCtrl;
            mabel = mabelCtrl;
            entitySpawner = spawner;
            cameraController = camCtrl;
            hudTopText = topText;
            hudBannerText = bannerText;
        }

        public void ConfigurePhase2(
            FlowScarfRenderer scarf,
            DewFieldManager dew,
            SpriteRenderer oasis,
            SpriteRenderer flare,
            GameObject rideBarRoot,
            Image rideBarFill,
            TextMeshProUGUI callout)
        {
            scarfRenderer = scarf;
            dewField = dew;
            oasisMarker = oasis;
            goldenHourFlare = flare;
            wormRideBarRoot = rideBarRoot;
            wormRideBarFill = rideBarFill;
            calloutText = callout;
        }

        public void ConfigurePhase4(
            ArtLibrary art,
            VfxManager vfx,
            PipCombatSystem pip,
            TollCrabController boss,
            GameObject oasisRoot,
            GameObject bBarRoot,
            Image bBarFill,
            TextMeshProUGUI bNameText,
            Image dangerImg,
            GameObject hitBorder)
        {
            artLibrary = art;
            vfxManager = vfx;
            pipCombat = pip;
            tollCrab = boss;
            oasisGroupRoot = oasisRoot;
            bossBarRoot = bBarRoot;
            bossBarFill = bBarFill;
            bossNameText = bNameText;
            dangerEdgeMark = dangerImg;
            hitFlashBorder = hitBorder;
        }

        public void ConfigurePhase5(
            WormWakeProfileService profile,
            HudPresenter hud,
            ScreenFlashController flash,
            ToastService toast,
            FloatingTextManager floating,
            ScreenRouter router)
        {
            profileService = profile;
            hudPresenter = hud;
            flashController = flash;
            toastService = toast;
            floatingText = floating;
            screenRouter = router;
        }

        public void ConfigurePhase7(BestRunFlagMarker flag, RewardedAdManager ads)
        {
            bestRunFlag = flag;
            adManager = ads;
        }

        public void ConfigurePhase8(KiteBaronController baron, ParallaxBackdropController parallax, RegionConfig[] regions)
        {
            kiteBaron = baron;
            parallaxBackdrop = parallax;
            regionConfigs = regions;
        }

        public void TransitionToRegion(RegionId targetRegion, bool immediate = false)
        {
            _activeRegion = targetRegion;
            if (entitySpawner != null)
            {
                entitySpawner.ActiveRegion = targetRegion;
                entitySpawner.RegionStartMeters = tavi != null ? WorldScale.ToTraveled(tavi.WorldX) : 0f;
                entitySpawner.RegionLoopCount = _regionLoopCount;
            }
            if (parallaxBackdrop != null) parallaxBackdrop.SetRegion(targetRegion, immediate);
            if (sandRenderer != null) sandRenderer.SetRegion(FindRegionConfig(targetRegion), immediate);
            _blendTimer = immediate ? NoBlend : 0f;
            if (goldenHourFlare != null) goldenHourFlare.enabled = _rewards.IsGoldenHourActive; // The sunrise ends here.

            if (tavi != null)
            {
                var targetCfg = FindRegionConfig(targetRegion);
                tavi.Simulation.IsSlickSaltSurface = targetCfg != null && targetCfg.isSlickSalt;
                tavi.Simulation.IsDualRoadRegion = targetCfg != null && targetCfg.hasDualRoads;
                tavi.Simulation.IsOnUpperRooftop = targetCfg != null && targetCfg.hasDualRoads;
            }

            if (mabel != null)
            {
                // A new day in the desert: the friendly face lasts as long as the sunrise.
                mabel.IsFriendMood = false;
                mabel.ThornsLeft = MabelBossSimulation.RequiredThorns;
            }

            GameEvents.RaiseRegionChanged(targetRegion);
            string label = targetRegion == RegionId.SaltMirror ? "SALT MIRROR"
                : (targetRegion == RegionId.SunkenCity ? "SUNKEN CITY"
                : (targetRegion == RegionId.BlackGlass ? "BLACK GLASS" : "GOLDSAND SEA"));
            if (toastService != null) toastService.Enqueue(label, "NEW REGION", MiragePalette.SunCream, 1.8f);
            else ShowCallout(label, 1.8f);
        }

        private RegionConfig FindRegionConfig(RegionId id)
        {
            if (regionConfigs == null) return null;
            for (int i = 0; i < regionConfigs.Length; i++)
            {
                if (regionConfigs[i] != null && regionConfigs[i].regionId == id) return regionConfigs[i];
            }
            return null;
        }

        private void OnEnable() => BindEvents();
        private void OnDisable() => UnbindEvents();

        private void BindEvents()
        {
            if (_eventsBound) return;
            _eventsBound = true;

            if (tavi != null)
            {
                tavi.Simulation.OnLandingResolved += HandleLandingResolved;
                tavi.Simulation.OnSlam += HandleSlam;
                tavi.Simulation.OnGustTriggered += HandleGustTriggered;
                tavi.Simulation.OnDiveStarted += HandleDiveStarted;
                tavi.Simulation.OnTakeOff += HandleTakeOff;
                tavi.Simulation.OnTucked += HandleTucked;
                tavi.Simulation.OnWormRideStarted += HandleWormRideStarted;
                tavi.Simulation.OnWormRideExited += HandleWormRideExited;
                tavi.Simulation.OnExpressDuneCleared += HandleExpressDuneCleared;
                tavi.Simulation.OnDamaged += HandleDamaged;
                tavi.Simulation.OnCrackedRoofBroken += HandleCrackedRoofBroken;
            }

            if (entitySpawner != null)
            {
                entitySpawner.OnThreaderPassed += HandleThreaderPassed;
                entitySpawner.OnScuttleSliced += HandleScuttleSliced;
                entitySpawner.OnSnatcherStoleDew += HandleSnatcherStoleDew;
                entitySpawner.OnSnatcherSlammed += HandleSnatcherSlammed;
            }

            if (pipCombat != null) pipCombat.OnEnemyKilledByPip += HandleEnemyKilledByPip;
            if (tollCrab != null)
            {
                tollCrab.OnBossDefeated += HandleTollCrabDefeated;
                tollCrab.OnBossLeft += HandleBossLeft;
            }
            if (kiteBaron != null)
            {
                kiteBaron.OnBossDefeated += HandleKiteBaronDefeated;
                kiteBaron.OnBossLeft += HandleBossLeft;
            }
            _mabelBoss.OnThornPulled += HandleThornPulled;
            _mabelBoss.OnMabelBefriended += HandleMabelBefriended;
            _mabelBoss.OnLeft += HandleMabelLeft;
            if (terrain != null) terrain.OnDuneAdded += HandleDuneAddedForDew;

            _rewards.OnFlowChanged += HandleFlowChanged;
            _rewards.OnTrickAwarded += HandleTrickAwarded;
            _rewards.OnGoldenHourStateChanged += HandleGoldenHourChanged;
            _firstRunDirector.OnBeatTriggered += HandleOnboardingBeat;
        }

        private void UnbindEvents()
        {
            if (!_eventsBound) return;
            _eventsBound = false;

            if (tavi != null)
            {
                tavi.Simulation.OnLandingResolved -= HandleLandingResolved;
                tavi.Simulation.OnSlam -= HandleSlam;
                tavi.Simulation.OnGustTriggered -= HandleGustTriggered;
                tavi.Simulation.OnDiveStarted -= HandleDiveStarted;
                tavi.Simulation.OnTakeOff -= HandleTakeOff;
                tavi.Simulation.OnTucked -= HandleTucked;
                tavi.Simulation.OnWormRideStarted -= HandleWormRideStarted;
                tavi.Simulation.OnWormRideExited -= HandleWormRideExited;
                tavi.Simulation.OnExpressDuneCleared -= HandleExpressDuneCleared;
                tavi.Simulation.OnDamaged -= HandleDamaged;
                tavi.Simulation.OnCrackedRoofBroken -= HandleCrackedRoofBroken;
            }

            if (entitySpawner != null)
            {
                entitySpawner.OnThreaderPassed -= HandleThreaderPassed;
                entitySpawner.OnScuttleSliced -= HandleScuttleSliced;
                entitySpawner.OnSnatcherStoleDew -= HandleSnatcherStoleDew;
                entitySpawner.OnSnatcherSlammed -= HandleSnatcherSlammed;
            }

            if (pipCombat != null) pipCombat.OnEnemyKilledByPip -= HandleEnemyKilledByPip;
            if (tollCrab != null)
            {
                tollCrab.OnBossDefeated -= HandleTollCrabDefeated;
                tollCrab.OnBossLeft -= HandleBossLeft;
            }
            if (kiteBaron != null)
            {
                kiteBaron.OnBossDefeated -= HandleKiteBaronDefeated;
                kiteBaron.OnBossLeft -= HandleBossLeft;
            }
            _mabelBoss.OnThornPulled -= HandleThornPulled;
            _mabelBoss.OnMabelBefriended -= HandleMabelBefriended;
            _mabelBoss.OnLeft -= HandleMabelLeft;
            if (terrain != null) terrain.OnDuneAdded -= HandleDuneAddedForDew;

            _rewards.OnFlowChanged -= HandleFlowChanged;
            _rewards.OnTrickAwarded -= HandleTrickAwarded;
            _rewards.OnGoldenHourStateChanged -= HandleGoldenHourChanged;
            _firstRunDirector.OnBeatTriggered -= HandleOnboardingBeat;
        }

        private void Start()
        {
            if (stateManager == null) stateManager = GameStateManager.Instance;
            BindEvents();
            if (autoStartRun && !_runInitialized) StartNewRun();
        }

        public void StartNewRun(int? seed = null) => StartRunInternal(seed, enableFirstRunOnboarding: false, isDaily: false, dailySpec: default);

        public void StartNewRun(int? seed, bool enableFirstRunOnboarding) =>
            StartRunInternal(seed, enableFirstRunOnboarding, isDaily: false, dailySpec: default);

        public void StartDailyRouteRun(DailyRouteSpec spec) =>
            StartRunInternal(spec.Seed, enableFirstRunOnboarding: false, isDaily: true, dailySpec: spec);

        private void StartRunInternal(int? seed, bool enableFirstRunOnboarding, bool isDaily, DailyRouteSpec dailySpec)
        {
            if (stateManager == null) stateManager = GameStateManager.Instance;
            var tuning = stateManager != null ? stateManager.Tuning : null;
            if (tuning == null || terrain == null || tavi == null || mabel == null) return;

            BindEvents();

            _isDailyRoute = isDaily;
            _activeDailySpec = dailySpec;
            _scheduleStartMeters = 0;
            _tickleOfferedThisRun = false;
            _awaitingTickleDecision = false;

            _activeRng = seed.HasValue
                ? (IGeneratorRng)new SeededGeneratorRng(seed.Value)
                : UnityGeneratorRng.Shared;

            BoardConfig equippedBoard = profileService != null ? profileService.GetEquippedBoard() : null;
            _progMods = RunProgressionModifiers.Compute(tuning, equippedBoard, profileService != null ? profileService.Data : null);
            if (_isDailyRoute)
            {
                if (dailySpec.Twist == DailyTwistType.LowGravityFloat) _progMods.GravityScale *= 0.82f;
                else if (dailySpec.Twist == DailyTwistType.TailwindAllDay) _progMods.ExtraGusts = 1;
                else if (dailySpec.Twist == DailyTwistType.HeavySlamParty) _progMods.SlamSplashBonusMeters += HeavySlamSplashMeters - SlamSplashMeters;
            }

            _rewards.Reset(tuning);
            if (profileService != null && profileService.AllRelics != null && profileService.AllRelics.Length > 0)
            {
                _rewards.ConfigureRelicPool(
                    profileService.AllRelics,
                    profileService.Data.collectedRelicIds,
                    profileService.Data.mabelWantedCategory);
            }
            if (_isDailyRoute)
            {
                if (dailySpec.Twist == DailyTwistType.TeethDoubleDew) _rewards.DailyTeethDewMultiplier = 2f;
                else if (dailySpec.Twist == DailyTwistType.SwiftMabel) _rewards.DailyDewMultiplier = 1.25f;
                else if (dailySpec.Twist == DailyTwistType.GoldenHourRush)
                {
                    _rewards.StepGoldenHour(tuning.goldenHourIntervalSeconds * 0.5f, tuning);
                }
            }

            _scheduler.ResetFromDefaultSchedule(tuning);
            _runTime = 0f;
            _wakeEruptionTimer = 0f;
            _calloutTimer = 0f;
            _hitstopTimer = 0f;
            _teethHapticTimer = 0f;
            _hitFlashFrames = 0;
            _defeatedTollCrab = false;
            _deathCause = "BITE";
            _lastWakeZone = WakeZone.Safe;

            if (entitySpawner != null)
            {
                entitySpawner.ResetSpawner(_activeRng);
                if (_isDailyRoute) entitySpawner.UseDailyRoute(dailySpec.Seed, tuning);
                entitySpawner.SuppressProceduralSpawns = enableFirstRunOnboarding;
            }
            if (dewField != null) dewField.ResetField();
            if (pipCombat != null) pipCombat.ResetSystem();
            if (tollCrab != null) tollCrab.ResetBoss();
            if (kiteBaron != null) kiteBaron.ResetBoss();
            _mabelBoss.Reset();
            _regionLoopCount = 0;
            _mabelBefriendedThisRun = false;
            _secSafe = 0f;
            _secRumble = 0f;
            _secTeeth = 0f;
            _mabelLunges = 0;
            _wormRidesStarted = 0;
            _wormRidesSafe = 0;
            _wormRidesFailed = 0;
            _prevMabelState = MabelState.Stalking;
            _fightCue = null;
            _snapWasLanding = false;
            _thermalVentCooldown = 4.5f;
            _activeRegion = RegionId.GoldsandSea;
            _blendTimer = NoBlend;
            if (parallaxBackdrop != null) parallaxBackdrop.SetRegion(RegionId.GoldsandSea);
            if (sandRenderer != null)
            {
                sandRenderer.SetRegion(FindRegionConfig(RegionId.GoldsandSea));
                sandRenderer.ShadowFrontX = sandRenderer.ShadowBackX = float.NegativeInfinity;
                _shadowFront = _shadowBack = -120f;
                _mabelAnnounced = false;
            }
            if (entitySpawner != null)
            {
                entitySpawner.ActiveRegion = RegionId.GoldsandSea;
                entitySpawner.RegionStartMeters = 0f;
                entitySpawner.RegionLoopCount = 0;
            }

            terrain.ResetTerrain(_activeRng, 800f);

            const float startX = 12f;
            tavi.SetBoardStyle(equippedBoard != null ? equippedBoard.boardType : BoardType.MabelsScale);
            tavi.ResetForRun(startX, terrain.Heightfield, tuning, _progMods);
            mabel.ResetForRun(startX, tuning, _progMods);
            mabel.Simulation.SetBossLungeCadence(false);
            tavi.Simulation.IsDualRoadRegion = false;
            if (_isDailyRoute)
            {
                if (dailySpec.Twist == DailyTwistType.TeethDoubleDew) mabel.Simulation.ApplyDailyHeadOffset(45f);
                else if (dailySpec.Twist == DailyTwistType.SwiftMabel) mabel.Simulation.DailySpeedBonus = 11f;
            }
            mabel.SetVisibleRelicCount(0);
            mabel.Simulation.IsDormantForOnboarding = enableFirstRunOnboarding;
            if (enableFirstRunOnboarding) mabel.Simulation.RampStartMeters = float.MaxValue; // Her starting pace until the tutorial ends.

            if (bestRunFlag != null)
            {
                int targetBest = profileService != null
                    ? (_isDailyRoute ? profileService.Data.dailyBestDistance : profileService.Data.bestDistanceMeters)
                    : 0;
                bestRunFlag.SetTarget(targetBest, terrain.Heightfield);
            }

            if (_spray != null) _spray.Clear();
            if (scarfRenderer != null) scarfRenderer.ResetScarf(tavi.WorldX - 4f, tavi.WorldY + 14f, FlowStage.Still);
            if (oasisMarker != null) oasisMarker.enabled = false;
            if (oasisGroupRoot != null) oasisGroupRoot.SetActive(false);
            if (goldenHourFlare != null) goldenHourFlare.enabled = false;
            if (wormRideBarRoot != null) wormRideBarRoot.SetActive(false);
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
            if (dangerEdgeMark != null) dangerEdgeMark.enabled = false;
            if (hitFlashBorder != null) hitFlashBorder.SetActive(false);
            if (flashController != null) flashController.ResetOverlays();
            if (floatingText != null) floatingText.ClearAll();
            if (hudPresenter != null) hudPresenter.ResetForNewRun();
            if (calloutText != null) calloutText.text = string.Empty;
            if (hudBannerText != null) hudBannerText.text = string.Empty;

            _firstRunDirector.Reset(enableFirstRunOnboarding);

            if (cameraController != null) cameraController.SnapImmediately();
            if (sandRenderer != null) sandRenderer.RebuildMesh();

            _runInitialized = true;
            Time.timeScale = 1f;
            stateManager.SetState(GameState.Playing);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetMusicMode(AudioMusicMode.Gameplay);
                AudioManager.Instance.SetAdaptiveState(WakeZone.Safe, FlowStage.Still, false);
            }
            GameEvents.RaiseRunStarted(_isDailyRoute);
            if (_isDailyRoute && !string.IsNullOrEmpty(dailySpec.TwistTitle))
            {
                ShowCallout($"DAILY: {dailySpec.TwistTitle}", 2.0f);
            }
            UpdateHudText();
        }

        private void Update()
        {
            StepRun();
            if (_hitFlashFrames > 0)
            {
                _hitFlashFrames--;
                if (_hitFlashFrames == 0 && hitFlashBorder != null)
                    hitFlashBorder.SetActive(false);
            }

            if (_calloutTimer > 0f)
            {
                _calloutTimer -= Time.unscaledDeltaTime;
                if (_calloutTimer <= 0f)
                {
                    if (calloutText != null) calloutText.text = string.Empty;
                    if (hudPresenter != null) hudPresenter.SetCallout(string.Empty);
                }
            }

            if (screenRouter != null) return;
            if (stateManager == null || stateManager.CurrentState != GameState.Results) return;

            bool restartPressed = false;
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                restartPressed = true;
            var ptr = Pointer.current;
            if (ptr != null && ptr.press.wasPressedThisFrame)
                restartPressed = true;

            if (restartPressed) StartNewRun();
        }

        /// <summary>
        /// Whole steps to run for this frame. A frame close to a whole number of steps gets exactly that many: FixedUpdate
        /// would drift between none and two at 60 fps, which looks like a stutter.
        /// </summary>
        public static int StepsForFrame(float frameSeconds, float stepSeconds, ref float owed)
        {
            const int maxCatchUp = 4;
            float steps = frameSeconds / stepSeconds;
            int whole = Mathf.RoundToInt(steps);
            if (whole >= 1 && Mathf.Abs(steps - whole) <= 0.1f) return Mathf.Min(whole, maxCatchUp);
            owed += frameSeconds;
            int run = Mathf.FloorToInt(owed / stepSeconds + 0.001f);
            owed = run > maxCatchUp ? 0f : Mathf.Max(0f, owed - run * stepSeconds);
            return Mathf.Min(run, maxCatchUp);
        }

        private void StepRun()
        {
            if (_awaitingTickleDecision || stateManager == null || stateManager.CurrentState != GameState.Playing)
            {
                _stepOwed = 0f;
                AudioManager.Instance?.SetGlide(0f, 1f); // The revive prompt counts as playing.
                return;
            }
            int steps = StepsForFrame(Time.deltaTime, Time.fixedDeltaTime, ref _stepOwed);
            for (int i = 0; i < steps && stateManager.CurrentState == GameState.Playing; i++) StepFixed(Time.fixedDeltaTime);
        }

        public void StepFixed(float dt)
        {
            if (_awaitingTickleDecision) return;
            if (stateManager == null || stateManager.Tuning == null || terrain == null || tavi == null || mabel == null)
                return;

            // Brief 0.05 s slam hitstop (keeps Time.timeScale intact).
            if (_hitstopTimer > 0f)
            {
                _hitstopTimer = Mathf.Max(0f, _hitstopTimer - dt);
                return;
            }

            var tuning = stateManager.Tuning;
            _runTime += dt;

            // Only a boss keeps the queue running from one step to the next.
            if (entitySpawner != null)
            {
                entitySpawner.BossOnStage = _scheduler.IsRunning || _mabelBoss.IsActive;
                entitySpawner.BossSendsScuttles = !_mabelBoss.IsActive;
            }
            terrain.EnsureGeneratedAhead(tavi.WorldX, 520f);
            terrain.PruneBehind(tavi.WorldX - 320f);

            _firstRunDirector.Step(dt);
            tavi.Simulation.NeverTires = _firstRunDirector.IsActive;

            _rewards.StepGoldenHour(dt, tuning);
            // No truce in her own fight.
            bool golden = _rewards.IsGoldenHourActive && !_mabelBoss.IsActive;
            mabel.Simulation.IsGoldenHourWatching = golden;
            if (entitySpawner != null) entitySpawner.IsGoldenHourActive = golden;

            // One clock for the whole view, so sky, hills, dust and sand change together.
            if (_blendTimer >= 0f)
            {
                _blendTimer += dt;
                float t = Mathf.Clamp01(_blendTimer / RegionProgressionRules.TransitionDurationSeconds);
                if (parallaxBackdrop != null) parallaxBackdrop.SetBlend(t);
                if (sandRenderer != null) sandRenderer.SetBlend(t);
                if (t >= 1f) _blendTimer = NoBlend;
            }

            // Black Glass thermal vents: telegraph then launch Tavi high from valleys.
            if (_activeRegion == RegionId.BlackGlass && tavi.Mode == TaviRideMode.GroundedDune && !_scheduler.IsRunning && !_mabelBoss.IsActive)
            {
                _thermalVentCooldown -= dt;
                if (_thermalVentCooldown <= 0f)
                {
                    _thermalVentCooldown = 7f;
                    tavi.Simulation.ApplyThermalVentLaunch(168f);
                    if (vfxManager != null) vfxManager.PlayCleanLanding(tavi.transform, tavi.WorldX, tavi.WorldY);
                    AudioManager.Instance?.PlaySfx("surf_gust");
                    ShowCallout("THERMAL VENT!", 1.1f);
                }
            }

            tavi.StepSimulation(dt, terrain.Heightfield, mabel.ArchSurface, tuning, _progMods);
            StepBoardFeel(dt);

            if (tavi.Simulation.IsBraking && _spray != null)
            {
                _brakeDustTimer -= dt;
                if (_brakeDustTimer <= 0f)
                {
                    _brakeDustTimer = 0.1f;
                    _spray.Burst(tavi.WorldX + 10f, tavi.WorldY, tavi.Speed, 0.1f);
                }
            }

            // Mabel step with First-Run free sneeze protection before first Worm Ride.
            mabel.Simulation.HoldLunges = _firstRunDirector.IsFirstRunProtected;
            mabel.Simulation.HoldVisits = _scheduler.IsRunning
                || _scheduler.NextBossDistance - WorldScale.TraveledMeters(tavi.WorldX) < MabelSimulation.VisitLengthMeters;
            bool archWasUp = mabel.Simulation.IsArchRideable;
            mabel.Simulation.Step(dt, tavi.WorldX, tavi.Speed, terrain.Heightfield, tuning, _progMods);
            // Missed her: take "LAND ON MABEL'S BACK!" down until she leaps again.
            if (archWasUp && !mabel.Simulation.IsArchRideable && _firstRunDirector.IsFirstRunProtected && hudPresenter != null)
                hudPresenter.ClearOnboardingCue();
            if (mabel.Simulation.CanBiteTavi(tavi.WorldX, tavi.WorldY - terrain.Heightfield.GetHeight(tavi.WorldX)))
            {
                if (_firstRunDirector.IsFirstRunProtected)
                {
                    tavi.Simulation.ApplyFreeSneeze(tuning);
                    mabel.TriggerSneezeAnim();
                    mabel.Simulation.NotifyFreeSneezeCompleted(tavi.WorldX, tuning);
                    AudioManager.Instance?.PlaySfx("mabel_sneeze");
                    ShowCallout("SNEEZED FREE!", 1.4f);
                }
                else if (tavi.Simulation.ApplyMabelBite(tuning))
                {
                    mabel.TriggerBiteAnim();
                    mabel.Simulation.NotifyBiteCompleted(tavi.WorldX, tuning);
                    if (vfxManager != null) vfxManager.PlayBite(tavi.transform, tavi.WorldX, tavi.WorldY + 12f);
                    AudioManager.Instance?.PlaySfx("mabel_bite");
                    ShowCallout("CHOMP!", 1.1f);
                }
            }
            if (_mabelBoss.IsActive) StepMabelFight(dt, tuning);
            mabel.TickVisualTimers(dt);
            mabel.SyncVisual(terrain.Heightfield);

            // Pip ears mood + auto-combat.
            WakeZone currentZone = mabel.Simulation.CurrentWakeZone;
            // She keeps him close in her fight, so being near her earns nothing there.
            WakeZone earnedZone = _mabelBoss.IsActive ? WakeZone.Safe : currentZone;
            if (currentZone == WakeZone.Teeth) _secTeeth += dt;
            else if (currentZone == WakeZone.Rumble) _secRumble += dt;
            else _secSafe += dt;

            MabelState curMabelState = mabel.Simulation.State;
            if (curMabelState != _prevMabelState)
            {
                // Every phase has its own voice: far growl, roar, sand breaking, sand closing.
                if (curMabelState == MabelState.Arching && _prevMabelState == MabelState.Lunging)
                {
                    _mabelLunges++;
                    AudioManager.Instance?.PlaySfx("combat_slam", 0.6f, 0.7f);
                    if (_spray != null) _spray.Burst(mabel.Simulation.ArchStartX, 0f, tavi.Speed, 1f);
                    if (cameraController != null) cameraController.AddShake(0.2f);
                }
                else if (curMabelState == MabelState.Lunging) AudioManager.Instance?.PlaySfx("mabel_lunge");
                else if (curMabelState != MabelState.Riding && (_prevMabelState == MabelState.Arching || _prevMabelState == MabelState.Riding) && !mabel.Simulation.IsArchRideable)
                {
                    AudioManager.Instance?.PlaySfx("surf_faceplant", 0.65f, 0.5f);
                    if (_spray != null) _spray.Burst(mabel.Simulation.ArchEndX, 0f, tavi.Speed, 0.8f);
                }
            }
            _prevMabelState = curMabelState;
            // Once per visit, before she is in the picture. Slow riders let her creep up without a hunt.
            bool nearing = curMabelState == MabelState.Hunting
                || (curMabelState == MabelState.Stalking && !mabel.Simulation.IsBossLungeCadence && mabel.Simulation.DistanceToTavi < MabelSimulation.SightMeters + 15f);
            if (nearing && !_mabelAnnounced)
            {
                _mabelAnnounced = true;
                ShowCallout("MABEL IS COMING!", 1.4f);
                AudioManager.Instance?.PlaySfx("mabel_lunge", 0.65f, 0.55f);
            }
            else if (curMabelState == MabelState.Stalking && mabel.Simulation.DistanceToTavi > 180f) _mabelAnnounced = false;
            // The ground trembles by a pixel while she passes underneath.
            if (mabel.Simulation.IsBurrowing && cameraController != null) cameraController.AddShake(0.12f);
            if (mabel.Simulation.IsBurrowing && !_wasBurrowing && _spray != null)
                _spray.Burst(mabel.Simulation.HeadX + MabelSimulation.BoilAheadMeters, 0f, tavi.Speed, 0.8f);
            _wasBurrowing = mabel.Simulation.IsBurrowing;

            tavi.SetMabelNear(currentZone != WakeZone.Safe);
            if (pipCombat != null && entitySpawner != null)
            {
                pipCombat.Step(dt, tavi, entitySpawner);
            }

            if (earnedZone != _lastWakeZone)
            {
                if (!_mabelBoss.IsActive) _rewards.EvaluateToothFairyTransition(_lastWakeZone, earnedZone, tavi.Simulation.Canteens, tuning, _runTime);
                _lastWakeZone = earnedZone;
            }

            // Her shadow slides along the sand with her, and lies over Tavi once her teeth are close.
            if (sandRenderer != null)
            {
                StepMabelShadow(dt);
            }

            if (currentZone == WakeZone.Teeth && !mabel.Simulation.IsArchRideable)
            {
                _teethHapticTimer -= dt;
                if (_teethHapticTimer <= 0f)
                {
                    _teethHapticTimer = 1f;
                    MobileHaptics.TeethPulse();
                }
            }
            else
            {
                _teethHapticTimer = 0f;
            }

            int wakeDew = _rewards.StepWake(dt, earnedZone, tuning);
            if (wakeDew > 0 && dewField != null)
            {
                _wakeEruptionTimer -= dt;
                if (_wakeEruptionTimer <= 0f)
                {
                    _wakeEruptionTimer = currentZone == WakeZone.Teeth ? 0.14f : 0.38f;
                    // Looks only, so it must not draw from the route's seed.
                    float ex = tavi.WorldX - UnityGeneratorRng.Shared.Range(10f, 34f);
                    dewField.SpawnWakeEruption(ex, terrain.Heightfield.GetHeight(ex), UnityGeneratorRng.Shared);
                }
            }

            // Worm Ride relics & countdown bar.
            if (tavi.Mode == TaviRideMode.WormRide)
            {
                _rewards.StepWormRideRelics(dt, tuning);
                mabel.SetVisibleRelicCount(_rewards.UnsavedWormRideRelics.Count);
                float frac = Mathf.Clamp01(mabel.Simulation.RideTimeRemaining / Mathf.Max(0.1f, mabel.Simulation.RideDuration));
                bool urgent = mabel.Simulation.RideTimeRemaining <= 1.5f;
                // First ride: show the way off once two relics are in. Later rides: only when time runs out.
                if (!_rideWarned && !_mabelBoss.IsActive && (urgent || (_firstRunDirector.IsFirstRunProtected && _rewards.UnsavedWormRideRelics.Count >= 2)))
                {
                    _rideWarned = true;
                    if (hudPresenter != null) hudPresenter.ShowOnboardingCue("SWIPE UP TO JUMP OFF!", GestureHint.SwipeUp);
                }
                if (hudPresenter != null)
                {
                    hudPresenter.UpdateWormRideBar(true, frac, urgent);
                }
                else
                {
                    if (wormRideBarRoot != null) wormRideBarRoot.SetActive(true);
                    if (wormRideBarFill != null)
                    {
                        wormRideBarFill.fillAmount = frac;
                        wormRideBarFill.color = urgent ? MiragePalette.HotMagenta : MiragePalette.DewCyan;
                    }
                }
            }
            else if (hudPresenter != null)
            {
                hudPresenter.UpdateWormRideBar(false, 0f, false);
            }
            else if (wormRideBarRoot != null && wormRideBarRoot.activeSelf)
            {
                wormRideBarRoot.SetActive(false);
            }

            // Entities, animations, scarf slice, right-edge danger mark.
            if (entitySpawner != null)
            {
                entitySpawner.StepEntities(dt, tavi.WorldX);
                entitySpawner.CheckInteractions(tavi, tuning, _progMods);
                if (_rewards.Stage >= FlowStage.Gale && scarfRenderer != null)
                    entitySpawner.CheckGaleScarfSlice(scarfRenderer);

                float camRightX = tavi.WorldX + tuning.lookAheadMeters;
                bool warn = entitySpawner.HasImminentRightEdgeDanger(camRightX, tavi.Speed, tuning.dangerEdgeMarkSeconds, out _);
                if (hudPresenter != null) hudPresenter.SetDangerMarkVisible(warn, _runTime);
                else if (dangerEdgeMark != null) dangerEdgeMark.enabled = warn;
            }

            if (tavi.Simulation.IsCommittedDive) PraiseLesson(OnboardingTask.Dive);
            if (_landingMarker == null) _landingMarker = new GameObject("LandingMarker").AddComponent<LandingMarker>();
            _landingMarker.Sync(tavi.Simulation, terrain.Heightfield, entitySpawner, tuning, _progMods, tavi.LastLean, mabel.Simulation);

            // Boss 1: The Toll Crab / Boss 2: The Kite Baron / Boss 3: Mabel 3-Thorn.
            bool showingBoss = false;
            if (tollCrab != null && tollCrab.Simulation.Phase != TollCrabPhase.Inactive)
            {
                tollCrab.StepBoss(dt, tavi, terrain.Heightfield, tuning, entitySpawner, vfxManager, cameraController);
                bool showBar = tollCrab.Simulation.IsActive;
                ShowFightCue(tollCrab.Simulation.IsClawVulnerable ? "DIVE ON THE CLAW!" : null, GestureHint.None);
                showingBoss = showBar;
                if (hudPresenter != null)
                {
                    hudPresenter.UpdateBossBar(showBar, tollCrab.Simulation.HealthNormalized, showBar ? "THE TOLL CRAB" : string.Empty);
                }
                else
                {
                    if (bossBarRoot != null) bossBarRoot.SetActive(showBar);
                    if (showBar && bossBarFill != null) bossBarFill.fillAmount = tollCrab.Simulation.HealthNormalized;
                    if (showBar && bossNameText != null) bossNameText.text = "THE TOLL CRAB";
                }
            }
            else if (kiteBaron != null && kiteBaron.Simulation.Phase != KiteBaronPhase.Inactive)
            {
                kiteBaron.StepBoss(dt, tavi, terrain.Heightfield, tuning, entitySpawner, vfxManager, cameraController);
                bool showBar = kiteBaron.Simulation.IsActive;
                ShowFightCue(kiteBaron.Simulation.Phase == KiteBaronPhase.SwoopWarning ? "SWOOP! STAY LOW!"
                    : kiteBaron.Simulation.IsKnotVulnerable ? "DIVE ON HIS KITE!" : null, GestureHint.None);
                showingBoss = showBar;
                if (hudPresenter != null)
                    hudPresenter.UpdateBossBar(showBar, kiteBaron.Simulation.HealthNormalized, showBar ? "THE KITE BARON" : string.Empty);
            }
            else if (_mabelBoss.IsActive)
            {
                showingBoss = true;
                if (hudPresenter != null)
                {
                    int rem = Mathf.Clamp(_mabelBoss.ThornsRemaining, 0, MabelThornBarLabels.Length - 1);
                    hudPresenter.UpdateBossBar(true, _mabelBoss.HealthNormalized, MabelThornBarLabels[rem]);
                }
            }

            if (!showingBoss)
            {
                if (hudPresenter != null) hudPresenter.UpdateBossBar(false, 0f, string.Empty);
                else if (bossBarRoot != null && bossBarRoot.activeSelf) bossBarRoot.SetActive(false);
            }

            if (dewField != null)
            {
                dewField.StepAndCollect(dt, tavi, _rewards.Stage, _progMods, out int collectedBaseDew);
                if (collectedBaseDew > 0)
                {
                    _rewards.AwardPickupDew(collectedBaseDew);
                    AudioManager.Instance?.PlaySfx("pickup_dew");
                    if (vfxManager != null) vfxManager.PlayDew(tavi.transform, tavi.WorldX, tavi.WorldY + 12f);
                }
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetAdaptiveState(currentZone, _rewards.Stage, tavi.Mode == TaviRideMode.WormRide);
            }

            if (scarfRenderer != null)
                scarfRenderer.SampleNeckPosition(tavi.WorldX - 4f, tavi.WorldY + 14f);

            if (bestRunFlag != null && bestRunFlag.CheckAndStep(tavi.WorldX, terrain.Heightfield))
            {
                AudioManager.Instance?.PlaySfx("pickup_relic");
                MobileHaptics.RelicSaved();
                if (toastService != null) toastService.Enqueue("NEW BEST!", $"{bestRunFlag.TargetMeters}M PASSED", MiragePalette.SunCream, 1.5f);
                else ShowCallout("NEW BEST!", 1.5f);
            }

            // Scheduled encounters: oases, regions and bosses.
            int distM = WorldScale.TraveledMeters(tavi.WorldX);
            // Mabel's leap is an event too: the rest waits until it is over, and a boss waits until she is gone.
            if (!_firstRunDirector.IsActive && _scheduler.IsDue(distM) && !mabel.Simulation.IsBodyOut
                && !(_scheduler.Next.Type == EncounterType.Boss && mabel.Simulation.IsVisiting))
            {
                var ev = _scheduler.Begin();
                // A boss is the whole show, so empty the road before it comes into view.
                if (entitySpawner != null && ev.Type == EncounterType.Boss) entitySpawner.ClearRoad(tavi.WorldX + GrayBoxEntitySpawner.BeyondScreenMeters);
                if (ev.Type == EncounterType.Oasis)
                {
                    TriggerOasis(tavi.WorldX + 18f, tuning);
                    _scheduler.End(distM);
                }
                else if (ev.Type == EncounterType.RegionTransition)
                {
                    TransitionToRegion(ev.Region, immediate: false);
                    _scheduler.End(distM);
                }
                else if (ev.Type == EncounterType.Boss && ev.Boss == BossType.TollCrab && tollCrab != null)
                {
                    toastService?.ClearQueue();
                    tollCrab.StartEncounter(tavi.WorldX, terrain.Heightfield);
                    AudioManager.Instance?.SetMusicMode(AudioMusicMode.Boss);
                    ShowCallout("THE TOLL CRAB!", 2.0f);
                }
                else if (ev.Type == EncounterType.Boss && ev.Boss == BossType.KiteBaron && kiteBaron != null)
                {
                    toastService?.ClearQueue();
                    kiteBaron.StartEncounter(tavi.WorldX, terrain.Heightfield);
                    AudioManager.Instance?.SetMusicMode(AudioMusicMode.Boss);
                    ShowCallout("THE KITE BARON!", 2.0f);
                }
                else if (ev.Type == EncounterType.Boss && ev.Boss == BossType.Mabel)
                {
                    StartMabelFight();
                }
                else
                {
                    _scheduler.End(distM);
                }
            }

            if (!tavi.IsAlive)
            {
                if (!_tickleOfferedThisRun
                    && !_firstRunDirector.IsFirstRunProtected
                    && screenRouter != null
                    && screenRouter.CanShowTickleRevive()
                    && RewardedAdManager.CanOffer(adManager, RewardedAdPlacement.Tickle))
                {
                    _tickleOfferedThisRun = true;
                    _awaitingTickleDecision = true;
                    Time.timeScale = 0f;
                    var ads = adManager != null ? adManager : RewardedAdManager.Instance;
                    string disclosure = ads != null
                        ? ads.GetUpfrontDisclosure(RewardedAdPlacement.Tickle)
                        : "WATCH AD: PIP TICKLES MABEL (+1 CANTEEN, KEEP RELICS)";
                    screenRouter.ShowTickleRevive(
                        _rewards.SavedRunRelics.Count,
                        disclosure,
                        AcceptTickleRevive,
                        DeclineTickleRevive);
                    return;
                }

                FinalizeRunToResults(distM);
                return;
            }

            if (hudPresenter != null)
            {
                hudPresenter.UpdateHud(tavi.Simulation.Canteens, tavi.Simulation.MaxCanteens, _rewards.RunDew, distM, _rewards.Stage, currentZone);
            }
            else
            {
                _hudRefreshTimer -= dt;
                if (_hudRefreshTimer <= 0f)
                {
                    _hudRefreshTimer = 0.1f;
                    UpdateHudText();
                }
            }
        }

        public void AcceptTickleRevive()
        {
            if (!_awaitingTickleDecision) return;
            var ads = adManager != null ? adManager : RewardedAdManager.Instance;
            if (ads == null || !ads.IsAdReady(RewardedAdPlacement.Tickle))
            {
                DeclineTickleRevive();
                return;
            }

            ads.ShowRewardedAd(RewardedAdPlacement.Tickle, result =>
            {
                if (result == RewardedAdResult.Completed)
                {
                    _awaitingTickleDecision = false;
                    Time.timeScale = 1f;
                    var tuning = stateManager != null ? stateManager.Tuning : null;
                    tavi.Simulation.ReviveWithTickle(tuning);
                    mabel.TriggerSneezeAnim();
                    mabel.Simulation.NotifyFreeSneezeCompleted(tavi.WorldX, tuning);
                    AudioManager.Instance?.PlaySfx("mabel_sneeze");
                    ShowCallout("TICKLE! SNEEZED FREE!", 1.5f);
                }
                else
                {
                    DeclineTickleRevive();
                }
            });
        }

        public void DeclineTickleRevive()
        {
            if (!_awaitingTickleDecision) return;
            _awaitingTickleDecision = false;
            Time.timeScale = 1f;
            int distM = tavi != null ? WorldScale.TraveledMeters(tavi.WorldX) : 0;
            FinalizeRunToResults(distM);
        }

        private void FinalizeRunToResults(int distM)
        {
            var summary = new RunSummaryData
            {
                DistanceMeters = distM,
                ScheduleStartMeters = _firstRunDirector.IsActive ? distM : _scheduleStartMeters,
                BestFlowStage = _rewards.BestFlowStage,
                SecondsInTeeth = _rewards.SecondsInTeeth,
                RelicsSaved = _rewards.SavedRunRelics.Count,
                RunDew = _rewards.RunDew,
                RunDurationSeconds = _runTime,
                DefeatedTollCrab = _defeatedTollCrab,
                BefriendedMabel = _mabelBefriendedThisRun,
                DeathCause = _deathCause,
                SavedRelicIds = _rewards.SavedRunRelics.ToArray(),
                DoubleDewClaimed = false,
                IsDailyRoute = _isDailyRoute,
                DailyTwist = _isDailyRoute ? _activeDailySpec.Twist : DailyTwistType.None,
                CleanLandingsInRun = tavi.Simulation.CleanLandingCount,
                MaxConsecutiveCleanLandings = tavi.Simulation.MaxConsecutiveCleanLandings,
                SlamsInRun = tavi.Simulation.SlamCount,
                MaxSlamChainInRun = tavi.Simulation.MaxSlamChain,
                GustSavesInRun = tavi.Simulation.GustSaveCount,
                DentalWorksInRun = _rewards.DentalWorkCount,
                ThreadersInRun = _rewards.ThreaderCount,
                MaxRelicsInSingleRide = _rewards.MaxRelicsSavedInSingleRide,
                LostWormRideRelicIds = _rewards.LastLostWormRideRelics.ToArray(),
                DigAgainClaimed = false
            };

            if (profileService != null)
            {
                profileService.RecordRunResult(ref summary);
            }

            var telemetry = RunTelemetryService.BuildRecord(
                distM,
                _runTime,
                _rewards.RunDew,
                _activeRegion,
                _isDailyRoute,
                _deathCause,
                tavi.Simulation.CleanLandingCount,
                tavi.Simulation.PlainLandingCount,
                tavi.Simulation.FacePlantCount,
                _secSafe,
                _secRumble,
                _secTeeth,
                _mabelLunges,
                _wormRidesStarted,
                _wormRidesSafe,
                _wormRidesFailed);
            LastTelemetryRecord = telemetry;
            bool optInTelemetry = profileService != null && profileService.Data.telemetryEnabled;
            RunTelemetryService.TryWriteLocalLog(in telemetry, optInTelemetry);

            LastRunSummary = summary;
            if (hudBannerText != null)
            {
                hudBannerText.text = $"CHOMPED AT {distM} M\nDEW {_rewards.RunDew}   RELICS {_rewards.SavedRunRelics.Count}\nTAP / SPACE TO RIDE AGAIN";
            }
            UpdateHudText();
            OnRunSummaryReady?.Invoke(summary);
            AudioManager.Instance?.PlaySfx("ui_results");
            if (_landingMarker != null) _landingMarker.Hide();
            stateManager.SetState(GameState.Results);
            GameEvents.RaiseRunEnded(distM, _rewards.RunDew, _rewards.SavedRunRelics.Count);
        }

        private void TriggerOasis(float worldX, GameTuningConfig tuning)
        {
            float gy = terrain != null ? terrain.Heightfield.GetHeight(worldX) : 0f;
            if (oasisGroupRoot != null)
            {
                oasisGroupRoot.SetActive(true);
                oasisGroupRoot.transform.position = WorldScale.MetersToWorld(
                    WorldScale.SnapMetersToPixel(worldX),
                    WorldScale.SnapMetersToPixel(gy),
                    1f);
            }
            else if (oasisMarker != null)
            {
                oasisMarker.sprite = PixelSpriteFactory.GetOasisSprite();
                oasisMarker.enabled = true;
                oasisMarker.transform.position = WorldScale.MetersToWorld(
                    WorldScale.SnapMetersToPixel(worldX),
                    WorldScale.SnapMetersToPixel(gy),
                    0f);
            }

            int clean = _rewards.CleanMovesSinceLastOasis, needed = tuning != null ? tuning.oasisHealMovesRequired : 5;
            bool healed = _rewards.TryOasisHeal(tavi.Simulation, tuning);
            AudioManager.Instance?.PlaySfx("world_oasis");
            ShowCallout(healed ? "OASIS! +1 CANTEEN" : clean >= needed ? "OASIS! SPEED UP!" : $"OASIS! {clean}/{needed} CLEAN", 1.5f);
        }

        private void TriggerHitFlashBorder()
        {
            if (flashController != null)
            {
                flashController.TriggerHitBorder();
                return;
            }
            if (!_legacyFlashesEnabled || hitFlashBorder == null) return;
            hitFlashBorder.SetActive(true);
            _hitFlashFrames = 1;
        }

        /// <summary>
        /// Slides in from the left edge with her, runs ahead as she burrows, and its back edge follows once she leaps.
        /// Both edges are kept as gaps to Tavi, so his speed never tears them.
        /// </summary>
        private void StepMabelShadow(float dt)
        {
            const float outOfSight = -120f;
            var sim = mabel.Simulation;
            bool cast = !sim.IsBodyOut && !sim.IsDormantForOnboarding && sim.DistanceToTavi < -outOfSight + MabelShadowMeters;
            if (cast)
            {
                if (_shadowBack > outOfSight) _shadowFront = _shadowBack = outOfSight;
                _shadowFront = Mathf.MoveTowards(_shadowFront, Mathf.Max(outOfSight, MabelShadowMeters - sim.DistanceToTavi), 320f * dt);
            }
            else if (_shadowFront > outOfSight)
            {
                _shadowBack += 400f * dt;
                if (_shadowBack >= _shadowFront) _shadowFront = _shadowBack = outOfSight;
            }
            bool any = _shadowFront > outOfSight;
            sandRenderer.ShadowFrontX = any ? tavi.WorldX + _shadowFront : float.NegativeInfinity;
            sandRenderer.ShadowBackX = _shadowBack > outOfSight ? tavi.WorldX + _shadowBack : float.NegativeInfinity;
        }

        /// <summary>Grains and hiss that follow the board, so speed, crouch and dive are felt all the time, not only at events.</summary>
        private void StepBoardFeel(float dt)
        {
            var sim = tavi.Simulation;
            bool onSand = sim.Mode == TaviRideMode.GroundedDune;
            float pace = Mathf.InverseLerp(50f, 170f, sim.Speed);
            if (onSand) AudioManager.Instance?.SetGlide(0.25f + 0.55f * pace + (sim.IsTucked ? 0.2f : 0f), 0.8f + 0.5f * pace + 0.25f * sim.Momentum);
            else AudioManager.Instance?.SetGlide(sim.IsCommittedDive ? 0.35f : 0f, 1.5f);

            if (sandRenderer == null) return;
            if (_spray == null) _spray = SandSpray.Create(sandRenderer.Material);
            _spray.Trail(dt, sim.X, sim.Y, sim.Speed, SlopeHere, !onSand ? 0f : sim.IsTucked ? pace + 0.3f : pace, sim.Momentum);
            _spray.Wind(dt, sim.X + WorldScale.RefWidthMeters, sim.Y, sim.Speed, sim.Momentum);
            if (hudPresenter != null) hudPresenter.SetMomentum(sim.Momentum);
            _spray.Step(dt, terrain.Heightfield, sandRenderer.CrestColor, sandRenderer.FaceColor);
        }

        private float SlopeHere => terrain.Heightfield.GetSlope(tavi.WorldX);

        private void HandleTakeOff()
        {
            if (_spray != null) _spray.Burst(tavi.WorldX - 8f, tavi.WorldY, tavi.Speed, 0.4f * Mathf.InverseLerp(60f, 170f, tavi.Speed));
        }

        private void HandleTucked()
        {
            MobileHaptics.UiTap();
            if (_spray != null) _spray.Burst(tavi.WorldX - 8f, tavi.WorldY, tavi.Speed, 0.3f);
        }

        private void HandleLandingResolved(LandingOutcome outcome)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            float impact = Mathf.InverseLerp(10f, 130f, tavi.Simulation.LandingImpact);
            tavi.Squat(impact);
            // A clean landing always throws sand; the closer to the slope, the more.
            float burst = outcome == LandingOutcome.Clean ? 0.4f + 0.6f * tavi.Simulation.LandingFit : impact * 0.7f;
            if (_spray != null) _spray.Burst(tavi.WorldX, tavi.WorldY, tavi.Speed, burst);
            switch (outcome)
            {
                case LandingOutcome.Clean:
                    _rewards.RegisterCleanMove(tuning);
                    PraiseLesson(OnboardingTask.CleanLanding);
                    if (vfxManager != null) vfxManager.PlayCleanLanding(tavi.transform, tavi.WorldX, tavi.WorldY);
                    if (cameraController != null) cameraController.PulseCleanStretch(tavi.Simulation.Momentum);
                    MobileHaptics.CleanLanding();
                    AudioManager.Instance?.PlayCleanLanding(_rewards.CleanMoves);
                    int streak = tavi.Simulation.CurrentConsecutiveCleanLandings;
                    bool milestone = streak > 0 && streak % 5 == 0;
                    if (floatingText != null)
                        floatingText.Spawn(streak < 2 ? "CLEAN!" : $"CLEAN X{streak}!", new Vector2(-40f, 10f), milestone ? MiragePalette.DewGlint : MiragePalette.DewCyan, milestone ? 20f : 16f, milestone ? 0.9f : 0.55f, 8f); // The free strip between the callouts and the birds.
                    if (milestone)
                    {
                        tavi.TriggerCheer();
                        AudioManager.Instance?.PlaySfx("world_trick");
                    }
                    break;
                case LandingOutcome.Plain:
                    _rewards.HandlePlainLanding();
                    if (cameraController != null) cameraController.DipOnLanding(impact);
                    MobileHaptics.Landing(impact);
                    AudioManager.Instance?.PlaySfx("surf_plain", Mathf.Lerp(1.1f, 0.9f, impact), Mathf.Lerp(0.35f, 1f, impact));
                    break;
                case LandingOutcome.FacePlant:
                    _rewards.HandleFacePlant(tuning);
                    if (vfxManager != null) vfxManager.PlayFacePlant(tavi.WorldX, tavi.WorldY);
                    if (cameraController != null) cameraController.AddShake(0.15f);
                    MobileHaptics.FacePlant();
                    AudioManager.Instance?.PlaySfx("surf_faceplant");
                    AudioManager.Instance?.TriggerFacePlantDuck(0.3f);
                    ShowCallout("FACE PLANT!", 0.9f);
                    break;
            }
        }

        private void HandleSlam(int chainIndex)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            _rewards.AwardSlam(chainIndex, mabel.Simulation.CurrentWakeZone, tuning);

            if (vfxManager != null) vfxManager.PlaySlam(tavi.WorldX, tavi.WorldY + 6f);
            if (cameraController != null) cameraController.AddShake(tuning != null ? tuning.slamShakeStrength : 0.24f);
            MobileHaptics.Slam();
            AudioManager.Instance?.PlaySlam(chainIndex);
            if (floatingText != null && !_mabelBoss.IsActive && _calloutTimer <= 0f) // Both use the same strip.
            {
                string slamLabel = chainIndex >= 0 && chainIndex < SlamChainLabels.Length
                    ? SlamChainLabels[chainIndex]
                    : $"SLAM X{chainIndex}!";
                floatingText.Spawn(slamLabel, new Vector2(0f, 52f), MiragePalette.DewGlint, 18f, 0.65f, 36f);
            }
            _hitstopTimer = tuning != null ? tuning.slamHitstopSeconds : 0.05f;

            if (entitySpawner != null)
            {
                if (_rewards.Stage == FlowStage.Storm || _progMods.SlamSplashBonusMeters > 0f || _progMods.SlamPowerScale > 1.05f)
                {
                    float baseSplash = _rewards.Stage == FlowStage.Storm ? 36f : SlamSplashMeters;
                    float radius = (baseSplash + _progMods.SlamSplashBonusMeters) * Mathf.Max(1f, _progMods.SlamPowerScale);
                    entitySpawner.ApplyStormSlamShockwave(tavi.WorldX, tavi.WorldY, radius);
                }
            }
        }

        private void HandleDiveStarted()
        {
            MobileHaptics.UiTap();
        }

        private void PraiseLesson(OnboardingTask done)
        {
            if (!_firstRunDirector.NotifyDid(done)) return;
            if (hudPresenter != null) hudPresenter.ClearOnboardingCue();
            ShowCallout("NICE!", 0.8f);
        }

        private void HandleGustTriggered()
        {
            AudioManager.Instance?.PlaySfx("surf_gust");
            MobileHaptics.UiTap();
            if (_spray != null) _spray.Burst(tavi.WorldX, tavi.WorldY, tavi.Speed, 0.3f, onSand: tavi.Mode == TaviRideMode.GroundedDune);
            PraiseLesson(OnboardingTask.SwipeUp);
            if (entitySpawner != null && tavi != null)
            {
                var enemies = entitySpawner.ActiveEntities;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (e != null && !e.IsConsumed && e.Type == EnemyType.Prickler && Mathf.Abs(e.WorldX - tavi.WorldX) <= 55f)
                    {
                        tavi.Simulation.RegisterGustSave();
                        break;
                    }
                }
            }
        }

        private void HandleWormRideStarted()
        {
            _wormRidesStarted++;
            _rewards.BeginWormRide();
            mabel.SetVisibleRelicCount(0);
            _rideWarned = false;
            tavi.Simulation.ThrowClearOnMabelDive = _firstRunDirector.IsFirstRunProtected;
            if (_firstRunDirector.IsFirstRunProtected && hudPresenter != null) hudPresenter.ShowOnboardingCue("GRAB HER RELICS!");
            if (vfxManager != null) vfxManager.PlayWormRide(tavi.transform, tavi.WorldX, tavi.WorldY + 12f);
            MobileHaptics.WormRide();
            AudioManager.Instance?.PlaySfx("mabel_wormride_start");
            if (!_mabelBoss.IsActive) ShowCallout("WORM RIDE!", 1.2f);
        }

        private void HandleWormRideExited(bool safe)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            if (hudPresenter != null) hudPresenter.ClearOnboardingCue();
            if (safe)
            {
                _wormRidesSafe++;
                int saved = _rewards.CompleteWormRideSafe(mabel.Simulation.RideTimeRemaining, tuning);
                _firstRunDirector.NotifyFirstWormRideCompleted();
                if (!_mabelBoss.IsActive) tavi.TriggerCheer();
                if (saved > 0)
                {
                    MobileHaptics.RelicSaved();
                    AudioManager.Instance?.PlaySfx("pickup_relic", 0.92f + ((saved % 5) * 0.05f));
                }
                if (saved > 0 || !_mabelBoss.IsActive) ShowCallout(saved > 0 ? $"SAVED {saved} RELIC{(saved == 1 ? "" : "S")}!" : "NICE JUMP!", 1.3f);
            }
            else
            {
                _wormRidesFailed++;
                int lost = _rewards.FailWormRideDive();
                _firstRunDirector.NotifyFirstWormRideCompleted();
                ShowCallout(lost > 0 ? $"LOST {lost} RELIC{(lost == 1 ? "" : "S")}!" : "TOO LATE!", 1.3f);
            }
            mabel.SetVisibleRelicCount(0);
        }

        private void HandleExpressDuneCleared() => _rewards.AwardTrick(TrickType.Express, stateManager?.Tuning);

        private void HandleDamaged()
        {
            _deathCause = tavi.Simulation.LastDamageSource;
            _rewards.HandleHit(stateManager?.Tuning);
            TriggerHitFlashBorder();
            if (cameraController != null) cameraController.AddShake(_deathCause == "BITE" ? 0.35f : 0.28f);
            MobileHaptics.Bite();
            if (_deathCause != "BITE") AudioManager.Instance?.PlaySfx("combat_prickler_hit");
        }

        private void HandleThreaderPassed() => _rewards.AwardTrick(TrickType.Threader, stateManager?.Tuning);

        private void HandleScuttleSliced()
        {
            _rewards.AwardPickupDew(2);
            if (vfxManager != null) vfxManager.PlayDew(tavi.transform, tavi.WorldX + 14f, tavi.WorldY + 10f); // A light cut, not a slam.
            AudioManager.Instance?.PlaySfx("combat_scarf_slice");
            ShowCallout("SLICE!", 0.7f);
        }

        private void HandleSnatcherStoleDew(int amount)
        {
            int stolen = _rewards.StealDew(amount);
            AudioManager.Instance?.PlaySfx("combat_snatcher_steal");
            ShowCallout(stolen > 0 ? $"STOLEN -{stolen} DEW!" : "YOINK!", 1.0f);
        }

        private void HandleSnatcherSlammed(int rewardDew)
        {
            _rewards.AwardPickupDew(rewardDew);
            AudioManager.Instance?.PlaySfx("combat_snatcher_slam");
            ShowCallout($"+{rewardDew} DEW!", 1.1f);
        }

        private void HandleEnemyKilledByPip(int baseDew)
        {
            _rewards.AwardPickupDew(baseDew);
        }

        private void HandleCrackedRoofBroken()
        {
            _rewards.AwardPickupDew(10);
            if (cameraController != null) cameraController.AddShake(0.22f);
            AudioManager.Instance?.PlaySfx("combat_slam");
            ShowCallout("ROOF BREAK! +10 DEW", 1.1f);
        }

        private void HandleKiteBaronDefeated()
        {
            tavi.Simulation.RefillCanteen(1);
            tavi.TriggerCheer(1.4f);
            TriggerOasis(tavi.WorldX + 120f, stateManager?.Tuning);
            _scheduler.End(WorldScale.TraveledMeters(tavi.WorldX));
            AudioManager.Instance?.PlaySfx("boss_tollcrab_defeat");
            AudioManager.Instance?.SetMusicMode(AudioMusicMode.Gameplay);
            if (toastService != null) toastService.ClearQueue(); // The win comes before small bounty cards.
            if (toastService != null) toastService.Enqueue("KITE POPPED!", "+1 CANTEEN", MiragePalette.SunCream, 2.0f);
            ShowCallout("KITE POPPED! +1 CANTEEN", 2.4f);
        }

        /// <summary>Boss 3. Also the way in for tests.</summary>
        public void StartMabelFight()
        {
            toastService?.ClearQueue();
            mabel.IsFriendMood = false;
            mabel.ThornsLeft = MabelBossSimulation.RequiredThorns;
            _mabelBoss.StartEncounter(mabel.Simulation);
            AudioManager.Instance?.SetMusicMode(AudioMusicMode.Boss);
            AudioManager.Instance?.PlaySfx("mabel_lunge", 0.65f);
            ShowCallout(_mabelBefriendedThisRun ? "MABEL HAS NEW THORNS!" : "MABEL! KNOCK OUT 3 THORNS!", 2.6f);
        }

        private void StepMabelFight(float dt, GameTuningConfig tuning)
        {
            var sim = mabel.Simulation;
            if (_snapWasLanding && !sim.IsSnapLanding && !sim.IsSnapSpent)
            {
                AudioManager.Instance?.PlaySfx("mabel_bite", 1.25f, 0.45f);
                if (floatingText != null) floatingText.Spawn("DODGED!", new Vector2(-40f, 10f), MiragePalette.DewCyan, 16f, 0.55f, 8f);
            }
            _snapWasLanding = sim.IsSnapLanding;

            _mabelBoss.Step(dt, tavi.Simulation, sim, tuning);
            if (!_mabelBoss.IsActive) return;
            var (cue, hint) = FightCue(sim);
            ShowFightCue(cue, hint);
        }

        /// <summary>One line at a time: the move that is right now.</summary>
        private static (string, GestureHint) FightCue(MabelSimulation sim)
        {
            if (sim.State == MabelState.Snapping && sim.SnapIn > 0f)
                return sim.IsHighSnap ? ("HIGH BITE! STAY LOW!", GestureHint.None) : ("LOW BITE! JUMP!", GestureHint.SwipeUp);
            if (!sim.IsThornUp) return (null, GestureHint.None);
            if (sim.State == MabelState.Riding) return ("JUMP UP!", GestureHint.SwipeUp);
            return sim.IsHopping ? ("DIVE ON THE THORN!", GestureHint.Tap) : ("LAND ON HER BACK!", GestureHint.None);
        }

        private void ShowFightCue(string cue, GestureHint hint)
        {
            if (cue == _fightCue) return;
            _fightCue = cue;
            if (hudPresenter != null) hudPresenter.ShowOnboardingCue(cue, hint);
            // Each bite growls first: deep for the low one, shrill for the high one.
            if (cue != null && mabel.Simulation.State == MabelState.Snapping) AudioManager.Instance?.PlaySfx("mabel_lunge", mabel.Simulation.IsHighSnap ? 1.3f : 0.9f, 0.7f);
        }

        private void HandleThornPulled(int pulled, int total)
        {
            mabel.ThornsLeft = total - pulled;
            mabel.KnockOutThorn(tavi.Simulation.Vx);
            AudioManager.Instance?.PlaySfx("boss_tollcrab_crack", 0.9f + 0.15f * pulled);
            if (cameraController != null) cameraController.AddShake(0.35f);
            if (_spray != null) _spray.Burst(tavi.WorldX, tavi.WorldY, tavi.Speed, 0.8f, onSand: false);
            tavi.TriggerCheer();
            if (pulled < total) ShowCallout("THORN OUT!", 1.8f);
        }

        /// <summary>Not beaten in time: no reward, but the road goes on.</summary>
        private void HandleMabelLeft()
        {
            ShowFightCue(null, GestureHint.None);
            StartNextLoop();
            ShowCallout("SHE GOT AWAY!", 1.8f);
        }

        private void StartNextLoop()
        {
            _regionLoopCount++;
            if (entitySpawner != null) entitySpawner.RegionLoopCount = _regionLoopCount;
            _scheduler.ScheduleNextLoop(WorldScale.TraveledMeters(tavi.WorldX), stateManager?.Tuning);
            AudioManager.Instance?.SetMusicMode(AudioMusicMode.Gameplay);
        }

        private void HandleMabelBefriended()
        {
            _mabelBefriendedThisRun = true;
            ShowFightCue(null, GestureHint.None);
            StartNextLoop();
            mabel.IsFriendMood = true;
            if (parallaxBackdrop != null) parallaxBackdrop.SetSunriseMode(true, immediate: false);
            _blendTimer = 0f;
            tavi.Simulation.RefillCanteen(1);
            tavi.TriggerCheer(2.2f);
            TriggerOasis(tavi.WorldX + 140f, stateManager?.Tuning);
            AudioManager.Instance?.PlaySfx("world_golden_hour");

            if (profileService != null)
            {
                profileService.RecordMabelBefriended(_regionLoopCount);
            }

            if (toastService != null) toastService.ClearQueue(); // The win comes before small bounty cards.
            if (toastService != null) toastService.Enqueue("MABEL IS YOUR FRIEND!", "THORN WING UNLOCKED", MiragePalette.SunCream, 3.0f);
            ShowCallout("MABEL IS YOUR FRIEND!", 3.0f);
        }

        /// <summary>An unbeaten boss leaves with no reward, so the event queue can carry on.</summary>
        private void HandleBossLeft()
        {
            ShowFightCue(null, GestureHint.None);
            _scheduler.End(WorldScale.TraveledMeters(tavi.WorldX));
            AudioManager.Instance?.SetMusicMode(AudioMusicMode.Gameplay);
            ShowCallout("IT GOT AWAY!", 1.8f);
        }

        private void HandleTollCrabDefeated()
        {
            _defeatedTollCrab = true;
            tavi.Simulation.RefillCanteen(1);
            tavi.TriggerCheer(1.4f);
            TriggerOasis(tavi.WorldX + 120f, stateManager?.Tuning);
            _scheduler.End(WorldScale.TraveledMeters(tavi.WorldX));
            AudioManager.Instance?.PlaySfx("boss_tollcrab_defeat");
            AudioManager.Instance?.SetMusicMode(AudioMusicMode.Gameplay);
            if (toastService != null) toastService.ClearQueue(); // The win comes before small bounty cards.
            if (toastService != null) toastService.Enqueue("TOWER CRACKED!", "+1 CANTEEN", MiragePalette.SunCream, 2.0f);
            ShowCallout("TOWER CRACKED! +1 CANTEEN", 2.4f);
        }

        private void HandleDuneAddedForDew(DuneSegment seg)
        {
            if (!_rewards.IsGoldenHourActive || dewField == null || terrain == null || seg.isOpeningRunway) return;
            dewField.SpawnCrestArc(seg, terrain.Heightfield, 5);
        }

        private void HandleFlowChanged(FlowStage stage, int cleanCount)
        {
            if (scarfRenderer != null) scarfRenderer.SetFlowStage(stage);
            GameEvents.RaiseFlowChanged(stage, cleanCount);
        }

        private void HandleTrickAwarded(TrickType trick, int dew)
        {
            if (trick == TrickType.AirMail) tavi.TriggerCheer();
            AudioManager.Instance?.PlaySfx("world_trick");
            string title = $"{trick.ToString().ToUpperInvariant()}! +{dew}";
            if (toastService != null) toastService.Enqueue(title, string.Empty, MiragePalette.DewGlint, 1.15f);
            if (!_mabelBoss.IsActive) ShowCallout(title, 1.2f);
            GameEvents.RaiseTrickAwarded(trick, dew);
        }

        private void HandleGoldenHourChanged(bool active)
        {
            if (goldenHourFlare != null) goldenHourFlare.enabled = active;
            if (active) AudioManager.Instance?.PlaySfx("world_golden_hour");
            if (active && entitySpawner != null)
            {
                entitySpawner.ConvertAheadPricklersToScuttles(tavi.WorldX, 220f);
                ShowCallout("GOLDEN HOUR!", 1.8f);
            }
        }

        private void HandleOnboardingBeat(OnboardingBeatKind kind, string message)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            // Already on her back, or she is still up: no second lunge, and leave the ride's own sign alone.
            if (kind == OnboardingBeatKind.TriggerEasyWormRide && mabel != null && mabel.Simulation.IsVisiting) return;
            if (!string.IsNullOrEmpty(message))
            {
                if (hudPresenter != null) hudPresenter.ShowOnboardingCue(message, _firstRunDirector.CurrentHint);
                else ShowCallout(message, 2.2f);
            }
            if (terrain == null || tavi == null || tuning == null) return;

            switch (kind)
            {
                case OnboardingBeatKind.SpawnSingleScuttle:
                    if (entitySpawner != null)
                    {
                        float x = tavi.WorldX + 120f;
                        entitySpawner.SpawnDirect(EnemyType.Scuttle, x, terrain.Heightfield.GetHeight(x));
                    }
                    break;
                case OnboardingBeatKind.SpawnDoubleScuttleWithDew:
                    if (entitySpawner != null)
                    {
                        float x1 = tavi.WorldX + 115f;
                        float x2 = x1 + 64f;
                        entitySpawner.SpawnDirect(EnemyType.Scuttle, x1, terrain.Heightfield.GetHeight(x1));
                        entitySpawner.SpawnDirect(EnemyType.Scuttle, x2, terrain.Heightfield.GetHeight(x2));
                        if (dewField != null)
                            dewField.SpawnDew((x1 + x2) * 0.5f, terrain.Heightfield.GetHeight((x1 + x2) * 0.5f) + 28f);
                    }
                    break;
                case OnboardingBeatKind.WakeMabel:
                    mabel.Simulation.IsDormantForOnboarding = false;
                    mabel.Simulation.NotifyFreeSneezeCompleted(tavi.WorldX, tuning);
                    break;
                case OnboardingBeatKind.TriggerOasis:
                    TriggerOasis(tavi.WorldX + 110f, tuning);
                    break;
                case OnboardingBeatKind.TriggerEasyWormRide:
                    mabel.Simulation.SummonLunge(tavi.WorldX, easy: true);
                    break;
                case OnboardingBeatKind.SpawnFirstPrickler:
                    if (entitySpawner != null)
                    {
                        entitySpawner.SuppressProceduralSpawns = false;
                        entitySpawner.StartDifficultyAt(tavi.WorldX + 145f);
                        float px = tavi.WorldX + 145f;
                        entitySpawner.SpawnDirect(EnemyType.Prickler, px, terrain.Heightfield.GetHeight(px));
                    }
                    break;
                case OnboardingBeatKind.CompleteTutorial:
                    if (entitySpawner != null) entitySpawner.SuppressProceduralSpawns = false;
                    // Oases, regions and bosses start counting here, not back at 0 m.
                    _scheduleStartMeters = WorldScale.TraveledMeters(tavi.WorldX);
                    _scheduler.ResetFromDefaultSchedule(tuning, _scheduleStartMeters);
                    // The tutorial's own meters must not count as progress, or a beginner lands in the hard part.
                    mabel.Simulation.RampStartMeters = _scheduleStartMeters;
                    if (hudPresenter != null) hudPresenter.ClearOnboardingCue();
                    if (profileService != null) profileService.MarkTutorialCompleted();
                    break;
            }
        }

        private void ShowCallout(string text, float duration)
        {
            if (hudPresenter != null) hudPresenter.SetCallout(text);
            if (calloutText != null) calloutText.text = text;
            _calloutTimer = duration;
        }

        private void UpdateHudText()
        {
            if (tavi == null || mabel == null) return;

            int distM = WorldScale.TraveledMeters(tavi.WorldX);
            if (hudPresenter != null)
            {
                hudPresenter.UpdateHud(tavi.Simulation.Canteens, tavi.Simulation.MaxCanteens, _rewards.RunDew, distM, _rewards.Stage, mabel.Simulation.CurrentWakeZone);
                return;
            }

            if (hudTopText == null) return;
            int mabelDist = Mathf.RoundToInt(mabel.Simulation.DistanceToTavi);
            string zone = mabel.Simulation.CurrentWakeZone.ToString().ToUpperInvariant();
            string flowName = _rewards.Stage.ToString().ToUpperInvariant();

            hudTopText.text =
                $"CAN {tavi.Simulation.Canteens}/{tavi.Simulation.MaxCanteens}  DEW {_rewards.RunDew}  REL {_rewards.SavedRunRelics.Count}\n" +
                $"DIST {distM}M  {flowName} x{_rewards.FlowMultiplier}  {zone} {mabelDist}M";
        }
    }
}
