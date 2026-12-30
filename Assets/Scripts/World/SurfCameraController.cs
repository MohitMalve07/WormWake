using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace WormWake
{
    /// <summary>
    /// Pixel-snapped portrait camera keeping 164 m look-ahead (52 px left offset) when safe,
    /// sliding toward 100 px as Mabel enters Teeth, and pulling upward during Worm Rides.
    /// Bottom quarter stays clear sand for comfortable one-thumb play.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SurfCameraController : MonoBehaviour
    {
        [SerializeField] private TaviController tavi;
        [SerializeField] private MabelController mabel;
        [SerializeField] private GameTuningConfig tuning;
        [SerializeField] private Transform skyBackdrop;

        private Camera _camera;
        private PixelPerfectCamera _pixelPerfectCamera;
        private float _currentLeftOffsetPx = 52f;
        private float _currentCamYMeters = 96f;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _pixelPerfectCamera = GetComponent<PixelPerfectCamera>();
            if (tuning != null) _currentLeftOffsetPx = tuning.taviLeftOffsetPx;
        }

        public void Configure(TaviController taviCtrl, MabelController mabelCtrl, GameTuningConfig config, Transform sky)
        {
            tavi = taviCtrl;
            mabel = mabelCtrl;
            tuning = config;
            skyBackdrop = sky;
            if (tuning != null) _currentLeftOffsetPx = tuning.taviLeftOffsetPx;
        }

        public void SnapImmediately()
        {
            if (tavi == null || tuning == null) return;
            _currentLeftOffsetPx = ComputeTargetLeftOffset();
            _currentCamYMeters = ComputeTargetCamY();
            ApplyPosition();
        }

        private void LateUpdate()
        {
            if (tavi == null || tuning == null) return;

            float targetLeft = ComputeTargetLeftOffset();
            float targetY = ComputeTargetCamY();

            float smooth = Mathf.Min(1f, Time.unscaledDeltaTime * 5f);
            _currentLeftOffsetPx = Mathf.Lerp(_currentLeftOffsetPx, targetLeft, smooth);
            _currentCamYMeters = Mathf.Lerp(_currentCamYMeters, targetY, smooth);

            ApplyPosition();
        }

        private float ComputeTargetLeftOffset()
        {
            if (mabel == null) return tuning.taviLeftOffsetPx;
            if (mabel.Simulation.IsArchRideable) return tuning.taviLeftOffsetPx;

            float dist = mabel.Simulation.DistanceToTavi;
            float t = Mathf.InverseLerp(tuning.wakeRumbleDistance, tuning.wakeTeethDistance, dist);
            return Mathf.Lerp(tuning.taviLeftOffsetPx, tuning.taviCloseOffsetPx, t);
        }

        private float ComputeTargetCamY()
        {
            // Baseline 96 m places valley floor (y = 0) at 96 px from bottom (bottom quarter clear sand).
            const float baselineY = 96f;
            float desired = baselineY;

            if (mabel != null && mabel.Simulation.IsArchRideable)
            {
                desired = Mathf.Max(baselineY, mabel.Simulation.ArchPeakY + 42f);
            }
            else if (tavi.WorldY > 62f)
            {
                desired = baselineY + (tavi.WorldY - 62f) * 0.72f;
            }

            return desired;
        }

        private void ApplyPosition()
        {
            float halfW = WorldScale.RefWidthMeters * 0.5f;
            float camXM = tavi.WorldX + (halfW - _currentLeftOffsetPx);
            Vector3 rawWorld = WorldScale.MetersToWorld(camXM, _currentCamYMeters, -10f);

            if (_pixelPerfectCamera != null)
            {
                rawWorld = _pixelPerfectCamera.RoundToPixel(rawWorld);
                rawWorld.z = -10f;
            }
            else
            {
                rawWorld.x = WorldScale.SnapUnitsToPixel(rawWorld.x);
                rawWorld.y = WorldScale.SnapUnitsToPixel(rawWorld.y);
            }

            transform.position = rawWorld;

            if (skyBackdrop != null)
            {
                skyBackdrop.position = new Vector3(rawWorld.x, rawWorld.y, 10f);
            }
        }
    }
}
