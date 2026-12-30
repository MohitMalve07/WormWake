using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WormWake
{
    /// <summary>
    /// Orchestrates the Phase 1-2 surfing & core reward loop in FixedUpdate (1/60s):
    /// Wake dew, Flow scarf, Slam chains, Named Tricks, Golden Hour, Worm Ride relics,
    /// Oasis earned healing, and the optional 0-60s First-Run onboarding sequence.
    /// </summary>
    public class GrayBoxRunController : MonoBehaviour
    {
        [SerializeField] private GameStateManager stateManager;
        [SerializeField] private DuneTerrainSystem terrain;
        [SerializeField] private DuneSandRenderer sandRenderer;
        [SerializeField] private TaviController tavi;
        [SerializeField] private MabelController mabel;
        [SerializeField] private GrayBoxEntitySpawner entitySpawner;
        [SerializeField] private SurfCameraController cameraController;
        [SerializeField] private FlowScarfRenderer scarfRenderer;
        [SerializeField] private DewFieldManager dewField;
        [SerializeField] private SpriteRenderer oasisMarker;
        [SerializeField] private SpriteRenderer goldenHourFlare;
        [SerializeField] private GameObject teethShadowOverlay;
        [SerializeField] private GameObject wormRideBarRoot;
        [SerializeField] private Image wormRideBarFill;
        [SerializeField] private TextMeshProUGUI hudTopText;
        [SerializeField] private TextMeshProUGUI hudBannerText;
        [SerializeField] private TextMeshProUGUI calloutText;
        [SerializeField] private bool autoStartRun = true;

        private readonly FlowAndRewardSimulation _rewards = new FlowAndRewardSimulation();
        private readonly EncounterScheduler _scheduler = new EncounterScheduler();
        private readonly FirstRunDirector _firstRunDirector = new FirstRunDirector();

        private RunProgressionModifiers _progMods;
        private RunKiteModifiers _kiteMods;
        private IGeneratorRng _activeRng = UnityGeneratorRng.Shared;
        private WakeZone _lastWakeZone = WakeZone.Safe;
        private float _runTime;
        private float _wakeEruptionTimer;
        private float _hudRefreshTimer;
        private float _calloutTimer;
        private bool _runInitialized;
        private bool _eventsBound;

        public bool AutoStartRun
        {
            get => autoStartRun;
            set => autoStartRun = value;
        }

        public FlowAndRewardSimulation Rewards => _rewards;
        public EncounterScheduler Scheduler => _scheduler;
        public FirstRunDirector FirstRunDirector => _firstRunDirector;
        public FlowScarfRenderer ScarfRenderer => scarfRenderer;
        public DewFieldManager DewField => dewField;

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
            GameObject teethShadow,
            GameObject rideBarRoot,
            Image rideBarFill,
            TextMeshProUGUI callout)
        {
            scarfRenderer = scarf;
            dewField = dew;
            oasisMarker = oasis;
            goldenHourFlare = flare;
            teethShadowOverlay = teethShadow;
            wormRideBarRoot = rideBarRoot;
            wormRideBarFill = rideBarFill;
            calloutText = callout;
        }

        private void OnEnable()
        {
            BindEvents();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        private void BindEvents()
        {
            if (_eventsBound) return;
            _eventsBound = true;

            if (tavi != null)
            {
                tavi.Simulation.OnLandingResolved += HandleLandingResolved;
                tavi.Simulation.OnSlam += HandleSlam;
                tavi.Simulation.OnWormRideStarted += HandleWormRideStarted;
                tavi.Simulation.OnWormRideExited += HandleWormRideExited;
                tavi.Simulation.OnExpressDuneCleared += HandleExpressDuneCleared;
                tavi.Simulation.OnCanteensChanged += HandleCanteensChanged;
            }

            if (entitySpawner != null)
            {
                entitySpawner.OnThreaderPassed += HandleThreaderPassed;
                entitySpawner.OnScuttleSliced += HandleScuttleSliced;
            }

            if (terrain != null)
            {
                terrain.OnDuneAdded += HandleDuneAddedForDew;
            }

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
                tavi.Simulation.OnWormRideStarted -= HandleWormRideStarted;
                tavi.Simulation.OnWormRideExited -= HandleWormRideExited;
                tavi.Simulation.OnExpressDuneCleared -= HandleExpressDuneCleared;
                tavi.Simulation.OnCanteensChanged -= HandleCanteensChanged;
            }

            if (entitySpawner != null)
            {
                entitySpawner.OnThreaderPassed -= HandleThreaderPassed;
                entitySpawner.OnScuttleSliced -= HandleScuttleSliced;
            }

            if (terrain != null)
            {
                terrain.OnDuneAdded -= HandleDuneAddedForDew;
            }

            _rewards.OnFlowChanged -= HandleFlowChanged;
            _rewards.OnTrickAwarded -= HandleTrickAwarded;
            _rewards.OnGoldenHourStateChanged -= HandleGoldenHourChanged;
            _firstRunDirector.OnBeatTriggered -= HandleOnboardingBeat;
        }

        private void Start()
        {
            if (stateManager == null) stateManager = GameStateManager.Instance;
            BindEvents();
            if (autoStartRun && !_runInitialized)
            {
                StartNewRun();
            }
        }

        public void StartNewRun(int? seed = null)
        {
            StartNewRun(seed, enableFirstRunOnboarding: false);
        }

        public void StartNewRun(int? seed, bool enableFirstRunOnboarding)
        {
            if (stateManager == null) stateManager = GameStateManager.Instance;
            var tuning = stateManager != null ? stateManager.Tuning : null;
            if (tuning == null || terrain == null || tavi == null || mabel == null) return;

            BindEvents();

            _activeRng = seed.HasValue
                ? (IGeneratorRng)new SeededGeneratorRng(seed.Value)
                : UnityGeneratorRng.Shared;

            _progMods = RunProgressionModifiers.Compute(tuning, null, null);
            _kiteMods = RunKiteModifiers.Build(null);

            _rewards.Reset(tuning);
            _scheduler.ResetFromDefaultSchedule(tuning);
            _runTime = 0f;
            _wakeEruptionTimer = 0f;
            _calloutTimer = 0f;
            _lastWakeZone = WakeZone.Safe;

            if (entitySpawner != null)
            {
                entitySpawner.ResetSpawner(_activeRng);
                entitySpawner.SuppressProceduralSpawns = enableFirstRunOnboarding;
            }

            if (dewField != null) dewField.ResetField();
            terrain.ResetTerrain(_activeRng, 800f);

            const float startX = 12f;
            tavi.ResetForRun(startX, terrain.Heightfield, tuning, _progMods, _kiteMods);
            mabel.ResetForRun(startX, tuning, _progMods, _kiteMods);
            mabel.SetVisibleRelicCount(0);
            mabel.Simulation.IsDormantForOnboarding = enableFirstRunOnboarding;

            if (scarfRenderer != null)
            {
                scarfRenderer.ResetScarf(tavi.WorldX - 4f, tavi.WorldY + 14f, FlowStage.Still);
            }

            if (oasisMarker != null) oasisMarker.enabled = false;
            if (goldenHourFlare != null) goldenHourFlare.enabled = false;
            if (teethShadowOverlay != null) teethShadowOverlay.SetActive(false);
            if (wormRideBarRoot != null) wormRideBarRoot.SetActive(false);
            if (calloutText != null) calloutText.text = string.Empty;
            if (hudBannerText != null) hudBannerText.text = string.Empty;

            _firstRunDirector.Reset(enableFirstRunOnboarding);

            if (cameraController != null) cameraController.SnapImmediately();
            if (sandRenderer != null) sandRenderer.RebuildMesh();

            _runInitialized = true;
            stateManager.SetState(GameState.Playing);
            GameEvents.RaiseRunStarted(seed.HasValue);
            UpdateHudText();
        }

        private void Update()
        {
            if (_calloutTimer > 0f)
            {
                _calloutTimer -= Time.unscaledDeltaTime;
                if (_calloutTimer <= 0f && calloutText != null)
                {
                    calloutText.text = string.Empty;
                }
            }

            if (stateManager == null || stateManager.CurrentState != GameState.Results) return;

            bool restartPressed = false;
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                restartPressed = true;
            }
            var ptr = Pointer.current;
            if (ptr != null && ptr.press.wasPressedThisFrame)
            {
                restartPressed = true;
            }

            if (restartPressed) StartNewRun();
        }

        private void FixedUpdate()
        {
            if (stateManager == null || stateManager.CurrentState != GameState.Playing) return;
            StepFixed(Time.fixedDeltaTime);
        }

        public void StepFixed(float dt)
        {
            if (stateManager == null || stateManager.Tuning == null || terrain == null || tavi == null || mabel == null)
                return;

            var tuning = stateManager.Tuning;
            _runTime += dt;

            terrain.EnsureGeneratedAhead(tavi.WorldX, 520f);
            terrain.PruneBehind(tavi.WorldX - 320f);

            _firstRunDirector.Step(dt);

            // Golden Hour cadence & Mabel slowdown.
            _rewards.StepGoldenHour(dt, tuning);
            mabel.Simulation.IsGoldenHourWatching = _rewards.IsGoldenHourActive;
            if (entitySpawner != null) entitySpawner.IsGoldenHourActive = _rewards.IsGoldenHourActive;

            tavi.StepSimulation(dt, terrain.Heightfield, mabel.ArchSurface, tuning, _progMods, _kiteMods);

            // Mabel step with First-Run free sneeze protection before first Worm Ride.
            mabel.Simulation.Step(dt, tavi.WorldX, tavi.Speed, terrain.Heightfield, tuning, _progMods, _kiteMods);
            if (mabel.Simulation.CanBiteTavi(tavi.WorldX))
            {
                if (_firstRunDirector.IsFirstRunProtected)
                {
                    tavi.Simulation.ApplyFreeSneeze(tuning);
                    mabel.Simulation.NotifyFreeSneezeCompleted(tavi.WorldX, tuning, _kiteMods);
                    ShowCallout("SNEEZED FREE!", 1.4f);
                }
                else if (tavi.Simulation.ApplyMabelBite(tuning))
                {
                    _rewards.HandleHit(tuning);
                    mabel.Simulation.NotifyBiteCompleted(tavi.WorldX, tuning, _kiteMods);
                    ShowCallout("CHOMP!", 1.1f);
                }
            }
            mabel.SyncVisual(terrain.Heightfield);

            // Wake dew & zone effects.
            WakeZone currentZone = mabel.Simulation.CurrentWakeZone;
            if (currentZone != _lastWakeZone)
            {
                _rewards.EvaluateToothFairyTransition(_lastWakeZone, currentZone, tavi.Simulation.Canteens, tuning, _kiteMods, _runTime);
                _lastWakeZone = currentZone;
                if (teethShadowOverlay != null)
                {
                    teethShadowOverlay.SetActive(currentZone == WakeZone.Teeth && !mabel.Simulation.IsArchRideable);
                }
            }

            int wakeDew = _rewards.StepWake(dt, currentZone, tuning, _kiteMods);
            if (wakeDew > 0 && dewField != null)
            {
                _wakeEruptionTimer -= dt;
                if (_wakeEruptionTimer <= 0f)
                {
                    _wakeEruptionTimer = currentZone == WakeZone.Teeth ? 0.14f : 0.38f;
                    float ex = tavi.WorldX - _activeRng.Range(10f, 34f);
                    dewField.SpawnWakeEruption(ex, terrain.Heightfield.GetHeight(ex), _activeRng);
                }
            }

            // Worm Ride relic spawning & dive bar.
            if (tavi.Mode == TaviRideMode.WormRide)
            {
                _rewards.StepWormRideRelics(dt, tuning);
                mabel.SetVisibleRelicCount(_rewards.UnsavedWormRideRelics.Count);
                if (wormRideBarRoot != null) wormRideBarRoot.SetActive(true);
                if (wormRideBarFill != null)
                {
                    float frac = Mathf.Clamp01(mabel.Simulation.RideTimeRemaining / Mathf.Max(0.1f, mabel.Simulation.RideDuration));
                    wormRideBarFill.fillAmount = frac;
                    wormRideBarFill.color = mabel.Simulation.RideTimeRemaining <= 1.5f
                        ? MiragePalette.HotMagenta
                        : MiragePalette.DewCyan;
                }
            }
            else if (wormRideBarRoot != null && wormRideBarRoot.activeSelf)
            {
                wormRideBarRoot.SetActive(false);
            }

            // Enemies, scarf slicing, and dew pickups.
            if (entitySpawner != null)
            {
                entitySpawner.CheckInteractions(tavi, tuning, _kiteMods);
                if (_rewards.Stage >= FlowStage.Gale && scarfRenderer != null)
                {
                    entitySpawner.CheckGaleScarfSlice(scarfRenderer);
                }
            }

            if (dewField != null)
            {
                dewField.StepAndCollect(dt, tavi, _rewards.Stage, _progMods, out int collectedBaseDew);
                if (collectedBaseDew > 0)
                {
                    _rewards.AwardPickupDew(collectedBaseDew, _kiteMods);
                }
            }

            // Keep Flow scarf position updated during physics steps too (for deterministic PlayMode tests).
            if (scarfRenderer != null)
            {
                scarfRenderer.SampleNeckPosition(tavi.WorldX - 4f, tavi.WorldY + 14f);
            }

            // Scheduled Oases (earned healing gate: 5 clean moves or slams).
            int distM = Mathf.Max(0, Mathf.RoundToInt(tavi.WorldX));
            if (_scheduler.IsDue(distM))
            {
                var ev = _scheduler.Begin();
                if (ev.Type == EncounterType.Oasis || ev.Type == EncounterType.KiteOasis)
                {
                    TriggerOasis(tavi.WorldX + 18f, tuning);
                }
                _scheduler.End(distM);
            }

            // Game Over check.
            if (!tavi.IsAlive)
            {
                stateManager.SetState(GameState.Results);
                GameEvents.RaiseRunEnded(distM, _rewards.RunDew, _rewards.SavedRunRelics.Count);
                if (hudBannerText != null)
                {
                    hudBannerText.text = $"CHOMPED AT {distM} M\nDEW {_rewards.RunDew}   RELICS {_rewards.SavedRunRelics.Count}\nTAP / SPACE TO RIDE AGAIN";
                }
                UpdateHudText();
                return;
            }

            _hudRefreshTimer -= dt;
            if (_hudRefreshTimer <= 0f)
            {
                _hudRefreshTimer = 0.1f;
                UpdateHudText();
            }
        }

        private void TriggerOasis(float worldX, GameTuningConfig tuning)
        {
            if (oasisMarker != null && terrain != null)
            {
                oasisMarker.sprite = PixelSpriteFactory.GetOasisSprite();
                oasisMarker.enabled = true;
                oasisMarker.transform.position = WorldScale.MetersToWorld(
                    WorldScale.SnapMetersToPixel(worldX),
                    WorldScale.SnapMetersToPixel(terrain.Heightfield.GetHeight(worldX)),
                    0f);
            }

            bool healed = _rewards.TryOasisHeal(tavi.Simulation, tuning);
            ShowCallout(healed ? "OASIS! +1 CANTEEN" : "OASIS", 1.5f);
        }

        private void HandleLandingResolved(LandingOutcome outcome)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            switch (outcome)
            {
                case LandingOutcome.Clean:
                    _rewards.RegisterCleanMove(tuning);
                    break;
                case LandingOutcome.Plain:
                    _rewards.HandlePlainLanding();
                    break;
                case LandingOutcome.FacePlant:
                    _rewards.HandleFacePlant(tuning, _kiteMods);
                    ShowCallout("FACE PLANT!", 0.9f);
                    break;
            }
        }

        private void HandleSlam(int chainIndex)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            _rewards.AwardSlam(chainIndex, mabel.Simulation.CurrentWakeZone, tuning, _kiteMods);

            if (_rewards.Stage == FlowStage.Storm && entitySpawner != null)
            {
                float radius = 36f + _progMods.SlamSplashBonusMeters + _kiteMods.SlamAoERadiusMeters;
                entitySpawner.ApplyStormSlamShockwave(tavi.WorldX, tavi.WorldY, radius);
            }
        }

        private void HandleWormRideStarted()
        {
            _rewards.BeginWormRide();
            mabel.SetVisibleRelicCount(0);
            ShowCallout("WORM RIDE!", 1.2f);
        }

        private void HandleWormRideExited(bool safe)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            if (safe)
            {
                int saved = _rewards.CompleteWormRideSafe(mabel.Simulation.RideTimeRemaining, tuning, _kiteMods);
                _firstRunDirector.NotifyFirstWormRideCompleted();
                ShowCallout(saved > 0 ? $"SAVED {saved} RELIC{(saved == 1 ? "" : "S")}!" : "NICE JUMP!", 1.3f);
            }
            else
            {
                int lost = _rewards.FailWormRideDive();
                _firstRunDirector.NotifyFirstWormRideCompleted();
                ShowCallout(lost > 0 ? $"LOST {lost} RELIC{(lost == 1 ? "" : "S")}!" : "TOO LATE!", 1.3f);
            }
            mabel.SetVisibleRelicCount(0);
        }

        private void HandleExpressDuneCleared()
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            _rewards.AwardTrick(TrickType.Express, tuning, _kiteMods);
        }

        private void HandleCanteensChanged(int current, int max)
        {
            if (current < max && tavi != null && tavi.Simulation.InvulnerabilityTimer > 0f)
            {
                var tuning = stateManager != null ? stateManager.Tuning : null;
                _rewards.HandleHit(tuning);
            }
        }

        private void HandleThreaderPassed()
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            _rewards.AwardTrick(TrickType.Threader, tuning, _kiteMods);
        }

        private void HandleScuttleSliced()
        {
            _rewards.AwardPickupDew(2, _kiteMods);
            ShowCallout("SLICE!", 0.7f);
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
            ShowCallout($"{trick.ToString().ToUpperInvariant()}! +{dew}", 1.2f);
            GameEvents.RaiseTrickAwarded(trick, dew);
        }

        private void HandleGoldenHourChanged(bool active)
        {
            if (goldenHourFlare != null) goldenHourFlare.enabled = active;
            if (active && entitySpawner != null)
            {
                entitySpawner.ConvertAheadPricklersToScuttles(tavi.WorldX, 220f);
                ShowCallout("GOLDEN HOUR!", 1.8f);
            }
        }

        private void HandleOnboardingBeat(OnboardingBeatKind kind, string message)
        {
            var tuning = stateManager != null ? stateManager.Tuning : null;
            if (!string.IsNullOrEmpty(message)) ShowCallout(message, 2.2f);
            if (terrain == null || tavi == null || tuning == null) return;

            switch (kind)
            {
                case OnboardingBeatKind.SpawnSingleScuttle:
                    if (entitySpawner != null)
                    {
                        float x = tavi.WorldX + 120f;
                        entitySpawner.SpawnDirect(EnemyType.Scuttle, x, terrain.Heightfield.GetHeight(x) + 6f);
                    }
                    break;
                case OnboardingBeatKind.SpawnDoubleScuttleWithDew:
                    if (entitySpawner != null)
                    {
                        float x1 = tavi.WorldX + 115f;
                        float x2 = x1 + 64f;
                        entitySpawner.SpawnDirect(EnemyType.Scuttle, x1, terrain.Heightfield.GetHeight(x1) + 6f);
                        entitySpawner.SpawnDirect(EnemyType.Scuttle, x2, terrain.Heightfield.GetHeight(x2) + 6f);
                        if (dewField != null)
                        {
                            dewField.SpawnDew((x1 + x2) * 0.5f, terrain.Heightfield.GetHeight((x1 + x2) * 0.5f) + 28f);
                        }
                    }
                    break;
                case OnboardingBeatKind.WakeMabel:
                    mabel.Simulation.IsDormantForOnboarding = false;
                    mabel.Simulation.NotifyFreeSneezeCompleted(tavi.WorldX, tuning, _kiteMods);
                    break;
                case OnboardingBeatKind.TriggerOasis:
                    TriggerOasis(tavi.WorldX + 110f, tuning);
                    break;
                case OnboardingBeatKind.TriggerEasyWormRide:
                    mabel.Simulation.ForceEasyOnboardingLunge(tavi.WorldX, terrain.Heightfield, tuning, _progMods, _kiteMods);
                    break;
                case OnboardingBeatKind.SpawnFirstPrickler:
                    if (entitySpawner != null)
                    {
                        entitySpawner.SuppressProceduralSpawns = false;
                        float px = tavi.WorldX + 145f;
                        entitySpawner.SpawnDirect(EnemyType.Prickler, px, terrain.Heightfield.GetHeight(px) + 4f);
                    }
                    break;
                case OnboardingBeatKind.CompleteTutorial:
                    if (entitySpawner != null) entitySpawner.SuppressProceduralSpawns = false;
                    break;
            }
        }

        private void ShowCallout(string text, float duration)
        {
            if (calloutText == null) return;
            calloutText.text = text;
            _calloutTimer = duration;
        }

        private void UpdateHudText()
        {
            if (hudTopText == null || tavi == null || mabel == null) return;

            int distM = Mathf.Max(0, Mathf.RoundToInt(tavi.WorldX));
            int mabelDist = Mathf.RoundToInt(mabel.Simulation.DistanceToTavi);
            string zone = mabel.Simulation.CurrentWakeZone.ToString().ToUpperInvariant();
            string flowName = _rewards.Stage.ToString().ToUpperInvariant();

            hudTopText.text =
                $"CAN {tavi.Simulation.Canteens}/{tavi.Simulation.MaxCanteens}  DEW {_rewards.RunDew}  REL {_rewards.SavedRunRelics.Count}\n" +
                $"DIST {distM}M  {flowName} x{_rewards.FlowMultiplier}  {zone} {mabelDist}M";
        }
    }
}
