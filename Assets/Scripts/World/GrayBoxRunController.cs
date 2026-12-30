using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WormWake
{
    /// <summary>
    /// Orchestrates the Phase 1 gray-box surfing loop in FixedUpdate (1/60s)
    /// and updates the minimal top-strip debug HUD leaving the bottom quarter clear.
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
        [SerializeField] private TextMeshProUGUI hudTopText;
        [SerializeField] private TextMeshProUGUI hudBannerText;
        [SerializeField] private bool autoStartRun = true;

        private RunProgressionModifiers _progMods;
        private RunKiteModifiers _kiteMods;
        private float _hudRefreshTimer;
        private bool _runInitialized;

        public bool AutoStartRun
        {
            get => autoStartRun;
            set => autoStartRun = value;
        }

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

        private void Start()
        {
            if (stateManager == null) stateManager = GameStateManager.Instance;
            if (autoStartRun && !_runInitialized)
            {
                StartNewRun();
            }
        }

        public void StartNewRun(int? seed = null)
        {
            if (stateManager == null) stateManager = GameStateManager.Instance;
            var tuning = stateManager != null ? stateManager.Tuning : null;
            if (tuning == null || terrain == null || tavi == null || mabel == null) return;

            IGeneratorRng rng = seed.HasValue
                ? (IGeneratorRng)new SeededGeneratorRng(seed.Value)
                : UnityGeneratorRng.Shared;

            _progMods = RunProgressionModifiers.Compute(tuning, null, null);
            _kiteMods = RunKiteModifiers.Build(null);

            if (entitySpawner != null) entitySpawner.ResetSpawner(rng);
            terrain.ResetTerrain(rng, 800f);

            const float startX = 12f;
            tavi.ResetForRun(startX, terrain.Heightfield, tuning, _progMods, _kiteMods);
            mabel.ResetForRun(startX, tuning, _progMods, _kiteMods);

            if (cameraController != null) cameraController.SnapImmediately();
            if (sandRenderer != null) sandRenderer.RebuildMesh();

            _runInitialized = true;
            stateManager.SetState(GameState.Playing);
            GameEvents.RaiseRunStarted(seed.HasValue);

            if (hudBannerText != null) hudBannerText.text = string.Empty;
            UpdateHudText();
        }

        private void Update()
        {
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
            terrain.EnsureGeneratedAhead(tavi.WorldX, 520f);
            terrain.PruneBehind(tavi.WorldX - 320f);

            tavi.StepSimulation(dt, terrain.Heightfield, mabel.ArchSurface, tuning, _progMods, _kiteMods);
            mabel.StepSimulation(dt, tavi, terrain.Heightfield, tuning, _progMods, _kiteMods);

            if (entitySpawner != null)
            {
                entitySpawner.CheckInteractions(tavi, tuning, _kiteMods);
            }

            if (!tavi.IsAlive)
            {
                stateManager.SetState(GameState.Results);
                GameEvents.RaiseRunEnded(Mathf.Max(0, Mathf.RoundToInt(tavi.WorldX)), 0, 0);
                if (hudBannerText != null)
                {
                    hudBannerText.text = $"CHOMPED AT {Mathf.Max(0, Mathf.RoundToInt(tavi.WorldX))} M\nTAP / SPACE TO RIDE AGAIN";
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

        private void UpdateHudText()
        {
            if (hudTopText == null || tavi == null || mabel == null) return;

            int distM = Mathf.Max(0, Mathf.RoundToInt(tavi.WorldX));
            int spd = Mathf.RoundToInt(tavi.Speed);
            int mabelDist = Mathf.RoundToInt(mabel.Simulation.DistanceToTavi);
            string zone = mabel.Simulation.CurrentWakeZone.ToString().ToUpperInvariant();
            string mode = tavi.Mode == TaviRideMode.WormRide
                ? $"WORM RIDE ({mabel.Simulation.RideTimeRemaining:0.0}S)"
                : tavi.Mode == TaviRideMode.FacePlantStuck
                    ? "STUCK"
                    : tavi.Mode == TaviRideMode.Airborne
                        ? "AIR"
                        : "DUNE";

            hudTopText.text = $"DIST {distM}M   SPD {spd}   CAN {tavi.Simulation.Canteens}/{tavi.Simulation.MaxCanteens}\n{mode}   MABEL {mabelDist}M ({zone})";
        }
    }
}
