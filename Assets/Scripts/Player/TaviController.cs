using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// MonoBehaviour wrapper around TaviSurfSimulation driving final Pixel-Core art:
    /// separate upright Tavi body (5 poses), discrete 5-tilt board, and Pip mood/shooting animations.
    /// Falls back cleanly to PixelSpriteFactory if ArtLibrary is unassigned.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TaviController : MonoBehaviour
    {
        [SerializeField] private OneThumbInputHandler inputHandler;
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private int sortingOrder = 20;

        private readonly TaviSurfSimulation _simulation = new TaviSurfSimulation();
        private SpriteRenderer _fallbackRenderer;
        private Sprite[] _fallbackTiltSprites;

        private SpriteRenderer _boardRenderer;
        private PixelSpriteAnimator _taviAnimator;
        private PixelSpriteAnimator _pipAnimator;
        private BoardType _boardType;

        private float _cheerTimer;
        private float _hurtTimer;
        private float _pipShootTimer;
        private bool _mabelNear;
        private float _squatTimer;
        private int _squatPixels;
        private int _shownTilt = 2;
        private float _tiltTimer;

        public TaviSurfSimulation Simulation => _simulation;
        public OneThumbInputHandler InputHandler => inputHandler;
        public ArtLibrary ArtLibrary => artLibrary;

        public float WorldX => _simulation.X;
        public float WorldY => _simulation.Y;
        public float Speed => _simulation.Speed;
        public bool IsAlive => _simulation.IsAlive;
        public TaviRideMode Mode => _simulation.Mode;
        public float LastLean { get; private set; }

        private void Awake()
        {
            _fallbackRenderer = GetComponent<SpriteRenderer>();
            if (inputHandler == null) inputHandler = GetComponent<OneThumbInputHandler>();
            EnsureRig();

            _simulation.OnLandingResolved += HandleLandingResolved;
            _simulation.OnSlam += HandleSlam;
            _simulation.OnCanteensChanged += HandleCanteensChanged;
            _simulation.OnDamaged += HandleDamaged;
        }

        private void OnDestroy()
        {
            _simulation.OnLandingResolved -= HandleLandingResolved;
            _simulation.OnSlam -= HandleSlam;
            _simulation.OnCanteensChanged -= HandleCanteensChanged;
            _simulation.OnDamaged -= HandleDamaged;
        }

        public void SetInputHandler(OneThumbInputHandler handler) => inputHandler = handler;

        public void SetArtLibrary(ArtLibrary art)
        {
            artLibrary = art;
            EnsureRig();
            SyncVisual();
        }

        public void SetBoardStyle(BoardType boardType)
        {
            _boardType = boardType;
            SyncVisual();
        }

        public void TriggerCheer(float duration = 0.85f) => _cheerTimer = Mathf.Max(_cheerTimer, duration);
        public void TriggerHurt(float duration = 0.35f) => _hurtTimer = Mathf.Max(_hurtTimer, duration);
        public void TriggerPipShoot(float duration = 0.25f) => _pipShootTimer = Mathf.Max(_pipShootTimer, duration);
        /// <summary>Knees give way for a moment as the board meets the sand.</summary>
        public void Squat(float impact01)
        {
            _squatPixels = impact01 > 0.5f ? 2 : 1;
            _squatTimer = 0.1f;
        }

        public void SetMabelNear(bool near) => _mabelNear = near;

        private bool HasFinalArt =>
            artLibrary != null
            && artLibrary.taviRiding != null && artLibrary.taviRiding.Length > 0
            && artLibrary.boardTilts != null && artLibrary.boardTilts.Length >= 25;

        private void EnsureRig()
        {
            if (_fallbackRenderer == null) _fallbackRenderer = GetComponent<SpriteRenderer>();
            _fallbackRenderer.sortingOrder = sortingOrder;

            if (!HasFinalArt) return;

            if (_boardRenderer == null)
            {
                var boardGo = FindOrCreateChild("BoardVisual");
                _boardRenderer = EnsureComponent<SpriteRenderer>(boardGo);
                _boardRenderer.sortingOrder = sortingOrder;
                boardGo.transform.localPosition = Vector3.zero;
            }

            if (_taviAnimator == null)
            {
                var bodyGo = FindOrCreateChild("TaviBody");
                var bodySr = EnsureComponent<SpriteRenderer>(bodyGo);
                bodySr.sortingOrder = sortingOrder + 2;
                _taviAnimator = EnsureComponent<PixelSpriteAnimator>(bodyGo);
                bodyGo.transform.localPosition = WorldScale.MetersToWorld(2f, 3f, 0f);
            }

            if (_pipAnimator == null)
            {
                var pipGo = FindOrCreateChild("PipVisual");
                var pipSr = EnsureComponent<SpriteRenderer>(pipGo);
                pipSr.sortingOrder = sortingOrder + 1;
                _pipAnimator = EnsureComponent<PixelSpriteAnimator>(pipGo);
                pipGo.transform.localPosition = WorldScale.MetersToWorld(-10f, 3f, 0f);
            }
        }

        private GameObject FindOrCreateChild(string childName)
        {
            var t = transform.Find(childName);
            if (t != null) return t.gameObject;
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go;
        }

        private static T EnsureComponent<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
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
            _cheerTimer = 0f;
            _hurtTimer = 0f;
            _pipShootTimer = 0f;
            _mabelNear = false;
            _squatTimer = 0f;
            _shownTilt = _simulation.BoardTiltIndex;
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
            if (_cheerTimer > 0f) _cheerTimer = Mathf.Max(0f, _cheerTimer - dt);
            if (_hurtTimer > 0f) _hurtTimer = Mathf.Max(0f, _hurtTimer - dt);
            if (_pipShootTimer > 0f) _pipShootTimer = Mathf.Max(0f, _pipShootTimer - dt);

            if (_squatTimer > 0f) _squatTimer -= dt;

            InputFrame input = inputHandler != null ? inputHandler.ConsumeFixedFrame() : default;
            LastLean = input.SlideX;
            _simulation.Step(dt, input, terrain, mabelArch, tuning, progMods, kiteMods);
            StepShownTilt(dt);
            SyncVisual();
        }

        /// <summary>The board swings through every tilt on its way instead of jumping, say from nose down to flat.</summary>
        private void StepShownTilt(float dt)
        {
            _tiltTimer -= dt;
            if (_tiltTimer > 0f || _shownTilt == _simulation.BoardTiltIndex) return;
            _shownTilt += _shownTilt < _simulation.BoardTiltIndex ? 1 : -1;
            _tiltTimer = 0.03f;
        }

        public void SyncVisual()
        {
            if (_fallbackRenderer == null) _fallbackRenderer = GetComponent<SpriteRenderer>();
            transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(_simulation.X),
                WorldScale.SnapMetersToPixel(_simulation.Y),
                0f);
            transform.rotation = Quaternion.identity;

            // Binary visibility blink during i-frames (no alpha fade per Art Bible).
            bool visible = !(_simulation.InvulnerabilityTimer > 0f
                && (Mathf.FloorToInt(_simulation.InvulnerabilityTimer * 14f) % 2 == 0));

            if (HasFinalArt)
            {
                EnsureRig();
                _fallbackRenderer.enabled = false;

                bool stuck = _simulation.Mode == TaviRideMode.FacePlantStuck;
                int tilt = Mathf.Clamp(_shownTilt, 0, 4);

                _boardRenderer.enabled = visible && !stuck;
                _boardRenderer.sprite = artLibrary.boardTilts[(int)_boardType * 5 + tilt];
                _boardRenderer.transform.localPosition = WorldScale.MetersToWorld(0f, 1f, 0f);

                // Boots and paws stand on the board. Pip sits near the tail, which moves down and up with the tilt.
                const float deckY = 3f;
                _taviAnimator.Renderer.enabled = visible;
                _taviAnimator.transform.localPosition = WorldScale.MetersToWorld(2f, stuck ? -3f : deckY - (_squatTimer > 0f ? _squatPixels : 0), 0f);

                Sprite[] taviFrames = ResolveTaviFrames(stuck);
                _taviAnimator.Play(taviFrames, fps: 10f, loop: true);

                if (artLibrary.pipIdle != null && artLibrary.pipIdle.Length > 0)
                {
                    _pipAnimator.Renderer.enabled = visible && !stuck;
                    _pipAnimator.transform.localPosition = WorldScale.MetersToWorld(-10f, deckY + tilt - 2, 0f);
                    Sprite[] pipFrames = _pipShootTimer > 0f && artLibrary.pipShooting?.Length > 0
                        ? artLibrary.pipShooting
                        : (_mabelNear && artLibrary.pipScared?.Length > 0 ? artLibrary.pipScared : artLibrary.pipIdle);
                    _pipAnimator.Play(pipFrames, fps: 8f, loop: true);
                }
            }
            else
            {
                if (_fallbackTiltSprites == null || _fallbackTiltSprites.Length != 5)
                    _fallbackTiltSprites = PixelSpriteFactory.GetTaviTiltSprites();
                int tilt = Mathf.Clamp(_simulation.BoardTiltIndex, 0, 4);
                _fallbackRenderer.sprite = _fallbackTiltSprites[tilt];
                _fallbackRenderer.enabled = visible;
            }
        }

        private Sprite[] ResolveTaviFrames(bool stuck)
        {
            if (stuck && artLibrary.taviStuck?.Length > 0) return artLibrary.taviStuck;
            if (_hurtTimer > 0f && artLibrary.taviHurt?.Length > 0) return artLibrary.taviHurt;
            if (_cheerTimer > 0f && artLibrary.taviCheering?.Length > 0) return artLibrary.taviCheering;
            if ((_simulation.IsDiving || _simulation.IsTucked) && artLibrary.taviDiving?.Length > 0)
                return artLibrary.taviDiving;
            return artLibrary.taviRiding;
        }

        private static void HandleLandingResolved(LandingOutcome outcome) => GameEvents.RaiseLandingResolved(outcome);
        private static void HandleSlam(int chainIndex) => GameEvents.RaiseSlam(chainIndex, chainIndex * 2);

        private void HandleCanteensChanged(int current, int max)
        {
            GameEvents.RaiseCanteensChanged(current, max);
        }

        private void HandleDamaged() => TriggerHurt();
    }
}
