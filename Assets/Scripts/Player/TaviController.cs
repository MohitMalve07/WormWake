using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// MonoBehaviour wrapper around TaviSurfSimulation rendering discrete 5-tilt Mirage 32 sprites
    /// snapped to whole virtual pixels (never freely rotated or scaled).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TaviController : MonoBehaviour
    {
        [SerializeField] private OneThumbInputHandler inputHandler;
        [SerializeField] private int sortingOrder = 20;

        private readonly TaviSurfSimulation _simulation = new TaviSurfSimulation();
        private SpriteRenderer _spriteRenderer;
        private Sprite[] _tiltSprites;

        public TaviSurfSimulation Simulation => _simulation;
        public OneThumbInputHandler InputHandler => inputHandler;

        public float WorldX => _simulation.X;
        public float WorldY => _simulation.Y;
        public float Speed => _simulation.Speed;
        public bool IsAlive => _simulation.IsAlive;
        public TaviRideMode Mode => _simulation.Mode;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            if (inputHandler == null) inputHandler = GetComponent<OneThumbInputHandler>();
            _spriteRenderer.sortingOrder = sortingOrder;
            _tiltSprites = PixelSpriteFactory.GetTaviTiltSprites();

            _simulation.OnLandingResolved += HandleLandingResolved;
            _simulation.OnSlam += HandleSlam;
            _simulation.OnCanteensChanged += HandleCanteensChanged;
        }

        private void OnDestroy()
        {
            _simulation.OnLandingResolved -= HandleLandingResolved;
            _simulation.OnSlam -= HandleSlam;
            _simulation.OnCanteensChanged -= HandleCanteensChanged;
        }

        public void SetInputHandler(OneThumbInputHandler handler)
        {
            inputHandler = handler;
        }

        public void ResetForRun(
            float startX,
            DuneHeightfield terrain,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            float startY = terrain != null ? terrain.GetHeight(startX) : 0f;
            _simulation.Reset(startX, startY, tuning, progMods, kiteMods);
            if (inputHandler != null) inputHandler.ResetInput();
            SyncVisual();
        }

        public void StepSimulation(
            float dt,
            DuneHeightfield terrain,
            IMabelArchSurface mabelArch,
            GameTuningConfig tuning,
            RunProgressionModifiers progMods,
            RunKiteModifiers kiteMods)
        {
            InputFrame input = inputHandler != null ? inputHandler.ConsumeFixedFrame() : default;
            _simulation.Step(dt, input, terrain, mabelArch, tuning, progMods, kiteMods);
            SyncVisual();
        }

        public void SyncVisual()
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            if (_tiltSprites == null || _tiltSprites.Length != 5)
            {
                _tiltSprites = PixelSpriteFactory.GetTaviTiltSprites();
            }

            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(_simulation.X),
                WorldScale.SnapMetersToPixel(_simulation.Y),
                0f);
            transform.rotation = Quaternion.identity;

            int tilt = Mathf.Clamp(_simulation.BoardTiltIndex, 0, 4);
            _spriteRenderer.sprite = _tiltSprites[tilt];

            // Binary visibility blink during i-frames (no alpha transparency fade per Art Bible).
            bool blinkHidden = _simulation.InvulnerabilityTimer > 0f
                && (Mathf.FloorToInt(_simulation.InvulnerabilityTimer * 14f) % 2 == 0);
            _spriteRenderer.enabled = !blinkHidden;
        }

        private static void HandleLandingResolved(LandingOutcome outcome)
        {
            GameEvents.RaiseLandingResolved(outcome);
        }

        private static void HandleSlam(int chainIndex)
        {
            GameEvents.RaiseSlam(chainIndex, chainIndex * 2);
        }

        private static void HandleCanteensChanged(int current, int max)
        {
            GameEvents.RaiseCanteensChanged(current, max);
        }
    }
}
