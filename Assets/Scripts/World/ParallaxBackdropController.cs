using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Renders the Art Bible p. 8 4-layer Goldsand Sea parallax stack:
    /// static sky, static sun (+ Golden Hour flare), far mesas (8%), near mesas (20%), dust (60%).
    /// Zero Night Ink outlines on any background layer.
    /// A new look fades in over the old one, layer by layer, while both scroll together.
    /// </summary>
    [DefaultExecutionOrder(50)] // After the camera has moved, or its edge would show past the sky.
    public class ParallaxBackdropController : MonoBehaviour
    {
        private const float TileWidthM = 216f;
        private const float FarScrollFactor = 0.08f;
        private const float NearScrollFactor = 0.20f;
        private const float DustScrollFactor = 0.60f;

        [SerializeField] private Camera targetCamera;
        [SerializeField] private ArtLibrary artLibrary;
        [SerializeField] private SpriteRenderer skyRenderer;
        [SerializeField] private SpriteRenderer sunRenderer;
        [SerializeField] private SpriteRenderer goldenHourFlare;
        [SerializeField] private SpriteRenderer[] farMesaTiles = new SpriteRenderer[2];
        [SerializeField] private SpriteRenderer[] nearMesaTiles = new SpriteRenderer[2];
        [SerializeField] private SpriteRenderer[] dustTiles = new SpriteRenderer[2];
        private SpriteRenderer _skyIn;
        private SpriteRenderer[] _farIn, _nearIn, _dustIn;
        private RegionId _activeRegion = RegionId.GoldsandSea;
        private bool _sunriseMode;
        private bool _blending;
        private Color _fromTopColor = MiragePalette.HighBlue;
        private Color _topColor = MiragePalette.HighBlue;

        public SpriteRenderer GoldenHourFlare => goldenHourFlare;
        public RegionId ActiveRegion => _activeRegion;
        public bool IsSunriseMode => _sunriseMode;
        public bool IsBlending => _blending;

        /// <summary>Without immediate, the old look stays until <see cref="SetBlend"/> moves it.</summary>
        public void SetRegion(RegionId region, bool immediate = true)
        {
            _activeRegion = region;
            _sunriseMode = false;
            ApplyArt(immediate);
        }

        public void SetSunriseMode(bool active, bool immediate = true)
        {
            _sunriseMode = active;
            ApplyArt(immediate);
        }

        /// <summary>0 shows the old look, 1 the new one.</summary>
        public void SetBlend(float t)
        {
            if (!_blending) return;
            float sky = RegionProgressionRules.LayerBlend(t, RegionProgressionRules.SkyBlendStart);
            SetAlpha(_skyIn, sky); // The old sky stays solid underneath, so nothing can show through.
            BlendPair(farMesaTiles, _farIn, RegionProgressionRules.LayerBlend(t, RegionProgressionRules.FarBlendStart));
            BlendPair(nearMesaTiles, _nearIn, RegionProgressionRules.LayerBlend(t, RegionProgressionRules.NearBlendStart));
            BlendPair(dustTiles, _dustIn, RegionProgressionRules.LayerBlend(t, RegionProgressionRules.GroundBlendStart));
            // Phones taller than the sky show this color above it. Sprites blend in linear space, so this must too.
            SetCameraBackground(Color.Lerp(_fromTopColor.linear, _topColor.linear, sky).gamma);
            if (t < 1f) return;

            _blending = false;
            SetCameraBackground(_topColor);
            Settle(skyRenderer, _skyIn);
            for (int i = 0; i < 2; i++)
            {
                Settle(farMesaTiles[i], _farIn[i]);
                Settle(nearMesaTiles[i], _nearIn[i]);
                Settle(dustTiles[i], _dustIn[i]);
            }
        }

        private static void BlendPair(SpriteRenderer[] from, SpriteRenderer[] to, float blend)
        {
            for (int i = 0; i < 2; i++)
            {
                // The new hills are solid before the old ones go, or the sky would show through both.
                SetAlpha(to[i], Mathf.Clamp01(blend * 2f));
                SetAlpha(from[i], Mathf.Clamp01(2f - blend * 2f));
            }
        }

        private static void SetAlpha(SpriteRenderer sr, float alpha) => sr.color = new Color(1f, 1f, 1f, alpha);

        private static void Settle(SpriteRenderer shown, SpriteRenderer incoming)
        {
            shown.sprite = incoming.sprite;
            SetAlpha(shown, 1f);
            incoming.enabled = false;
        }

        public void Configure(Camera cam, ArtLibrary art)
        {
            targetCamera = cam;
            artLibrary = art;
            EnsureLayers();
            ApplyArt();
        }

        private void Awake()
        {
            EnsureLayers();
            ApplyArt();
        }

        private void EnsureLayers()
        {
            if (skyRenderer == null) skyRenderer = CreateChild("Layer_Sky", -60);
            if (sunRenderer == null) sunRenderer = CreateChild("Layer_Sun", -55);
            if (goldenHourFlare == null)
            {
                goldenHourFlare = CreateChild("Layer_GoldenHourFlare", -54);
                goldenHourFlare.enabled = false;
            }
            EnsurePair(ref farMesaTiles, "Layer_MesaFar", -40);
            EnsurePair(ref nearMesaTiles, "Layer_MesaNear", -30);
            EnsurePair(ref dustTiles, "Layer_Dust", -20);
            if (_skyIn == null) _skyIn = CreateChild("Layer_Sky_In", -59);
            EnsurePair(ref _farIn, "Layer_MesaFar_In", -39);
            EnsurePair(ref _nearIn, "Layer_MesaNear_In", -29);
            EnsurePair(ref _dustIn, "Layer_Dust_In", -19);
        }

        private void EnsurePair(ref SpriteRenderer[] arr, string prefix, int order)
        {
            if (arr == null || arr.Length != 2) arr = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                if (arr[i] == null) arr[i] = CreateChild($"{prefix}_{i}", order);
            }
        }

        private SpriteRenderer CreateChild(string childName, int sortingOrder)
        {
            var existing = transform.Find(childName);
            var go = existing != null ? existing.gameObject : new GameObject(childName);
            go.transform.SetParent(transform, false);
            var sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        public Color GetActiveTopSkyColor()
        {
            if (_sunriseMode) return MiragePalette.HighBlue;
            switch (_activeRegion)
            {
                case RegionId.SaltMirror: return MiragePalette.DuskTeal;
                case RegionId.SunkenCity: return MiragePalette.MesaShade;
                case RegionId.BlackGlass: return MiragePalette.NightInk;
                default: return MiragePalette.HighBlue;
            }
        }

        private void SetCameraBackground(Color color)
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera != null) targetCamera.backgroundColor = color;
        }

        private void ApplyArt(bool immediate = true)
        {
            SetBlend(1f); // A blend still running ends first.
            _fromTopColor = _topColor;
            _topColor = GetActiveTopSkyColor();
            if (artLibrary == null)
            {
                SetCameraBackground(_topColor);
                return;
            }
            if (artLibrary.envGoldsandSun != null) sunRenderer.sprite = artLibrary.envGoldsandSun;
            if (goldenHourFlare != null)
            {
                goldenHourFlare.sprite = PixelSpriteFactory.GetGoldenHourSunFlareSprite();
                if (_sunriseMode) goldenHourFlare.enabled = true;
            }

            Sprite sky, far, near, dust;
            switch (_sunriseMode ? RegionId.GoldsandSea : _activeRegion)
            {
                case RegionId.SaltMirror:
                    sky = artLibrary.envSaltMirrorSky != null ? artLibrary.envSaltMirrorSky : artLibrary.envGoldsandSky;
                    far = artLibrary.envSaltMirrorMesaFar != null ? artLibrary.envSaltMirrorMesaFar : artLibrary.envGoldsandMesaFar;
                    near = artLibrary.envSaltMirrorMesaNear != null ? artLibrary.envSaltMirrorMesaNear : artLibrary.envGoldsandMesaNear;
                    dust = artLibrary.envSaltMirrorDust != null ? artLibrary.envSaltMirrorDust : artLibrary.envGoldsandDust;
                    break;
                case RegionId.SunkenCity:
                    sky = artLibrary.envSunkenCitySky != null ? artLibrary.envSunkenCitySky : artLibrary.envGoldsandSky;
                    far = artLibrary.envSunkenCityMesaFar != null ? artLibrary.envSunkenCityMesaFar : artLibrary.envGoldsandMesaFar;
                    near = artLibrary.envSunkenCityMesaNear != null ? artLibrary.envSunkenCityMesaNear : artLibrary.envGoldsandMesaNear;
                    dust = artLibrary.envSunkenCityDust != null ? artLibrary.envSunkenCityDust : artLibrary.envGoldsandDust;
                    break;
                case RegionId.BlackGlass:
                    sky = artLibrary.envBlackGlassSky != null ? artLibrary.envBlackGlassSky : artLibrary.envGoldsandSky;
                    far = artLibrary.envBlackGlassMesaFar != null ? artLibrary.envBlackGlassMesaFar : artLibrary.envGoldsandMesaFar;
                    near = artLibrary.envBlackGlassMesaNear != null ? artLibrary.envBlackGlassMesaNear : artLibrary.envGoldsandMesaNear;
                    dust = artLibrary.envBlackGlassDust != null ? artLibrary.envBlackGlassDust : artLibrary.envGoldsandDust;
                    break;
                default:
                    sky = artLibrary.envGoldsandSky;
                    far = artLibrary.envGoldsandMesaFar;
                    near = artLibrary.envGoldsandMesaNear;
                    dust = artLibrary.envGoldsandDust;
                    break;
            }

            Prepare(_skyIn, sky, skyRenderer);
            for (int i = 0; i < 2; i++)
            {
                Prepare(_farIn[i], far, farMesaTiles[i]);
                Prepare(_nearIn[i], near, nearMesaTiles[i]);
                Prepare(_dustIn[i], dust, dustTiles[i]);
            }
            _blending = true;
            SetBlend(immediate ? 1f : 0f);
        }

        private static void Prepare(SpriteRenderer incoming, Sprite sprite, SpriteRenderer shown)
        {
            incoming.sprite = sprite != null ? sprite : shown.sprite;
            incoming.enabled = true;
        }

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                SetCameraBackground(_topColor);
            }
            if (targetCamera == null) return;

            float camXM = WorldScale.UnitsToMeters(targetCamera.transform.position.x);
            float camYM = WorldScale.UnitsToMeters(targetCamera.transform.position.y);

            skyRenderer.transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(camXM),
                WorldScale.SnapMetersToPixel(camYM),
                12f);
            _skyIn.transform.position = skyRenderer.transform.position;

            float sunX = WorldScale.SnapMetersToPixel(camXM + 56f);
            float sunY = WorldScale.SnapMetersToPixel(camYM + 58f);
            sunRenderer.transform.position = WorldScale.MetersToWorld(sunX, sunY, 11f);
            if (goldenHourFlare != null)
            {
                goldenHourFlare.transform.position = WorldScale.MetersToWorld(sunX, sunY, 10.5f);
            }

            PlaceParallaxPair(farMesaTiles, camXM, FarScrollFactor, camYM - 64f, 10f);
            PlaceParallaxPair(_farIn, camXM, FarScrollFactor, camYM - 64f, 10f);
            PlaceParallaxPair(nearMesaTiles, camXM, NearScrollFactor, camYM - 156f, 9f);
            PlaceParallaxPair(_nearIn, camXM, NearScrollFactor, camYM - 156f, 9f);
            PlaceParallaxPair(dustTiles, camXM, DustScrollFactor, camYM - 18f, 8f);
            PlaceParallaxPair(_dustIn, camXM, DustScrollFactor, camYM - 18f, 8f);
        }

        public static void ComputeTileCenters(float camXM, float factor, float tileWidthM, out float x0, out float x1)
        {
            float offset = Mathf.Repeat(camXM * factor, tileWidthM);
            x0 = camXM - offset;
            x1 = x0 + tileWidthM;
        }

        private static void PlaceParallaxPair(SpriteRenderer[] pair, float camXM, float factor, float worldYM, float z)
        {
            if (pair == null || pair.Length < 2 || pair[0] == null || pair[1] == null) return;
            ComputeTileCenters(camXM, factor, TileWidthM, out float x0, out float x1);

            float snapY = WorldScale.SnapMetersToPixel(worldYM);
            pair[0].transform.position = WorldScale.MetersToWorld(WorldScale.SnapMetersToPixel(x0), snapY, z);
            pair[1].transform.position = WorldScale.MetersToWorld(WorldScale.SnapMetersToPixel(x1), snapY, z);
        }
    }
}
