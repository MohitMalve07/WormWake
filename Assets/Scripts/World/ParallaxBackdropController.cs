using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Renders the Art Bible p. 8 4-layer Goldsand Sea parallax stack:
    /// static sky, static sun (+ Golden Hour flare), far mesas (8%), near mesas (20%), dust (60%).
    /// Zero Night Ink outlines on any background layer.
    /// </summary>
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
        private RegionId _activeRegion = RegionId.GoldsandSea;
        private bool _sunriseMode;

        public SpriteRenderer GoldenHourFlare => goldenHourFlare;
        public RegionId ActiveRegion => _activeRegion;
        public bool IsSunriseMode => _sunriseMode;

        public void SetRegion(RegionId region)
        {
            _activeRegion = region;
            _sunriseMode = false;
            ApplyArt();
        }

        public void SetSunriseMode(bool active)
        {
            _sunriseMode = active;
            ApplyArt();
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

        private void SyncCameraBackground()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera != null)
            {
                targetCamera.backgroundColor = GetActiveTopSkyColor();
            }
        }

        private void ApplyArt()
        {
            SyncCameraBackground();
            if (artLibrary == null) return;
            if (artLibrary.envGoldsandSun != null) sunRenderer.sprite = artLibrary.envGoldsandSun;
            if (goldenHourFlare != null)
            {
                goldenHourFlare.sprite = PixelSpriteFactory.GetGoldenHourSunFlareSprite();
                if (_sunriseMode) goldenHourFlare.enabled = true;
            }

            if (_sunriseMode)
            {
                if (artLibrary.envGoldsandSky != null) skyRenderer.sprite = artLibrary.envGoldsandSky;
                SetPairSprite(farMesaTiles, artLibrary.envGoldsandMesaFar);
                SetPairSprite(nearMesaTiles, artLibrary.envGoldsandMesaNear);
                SetPairSprite(dustTiles, artLibrary.envGoldsandDust);
                return;
            }

            Sprite sky, far, near, dust;
            switch (_activeRegion)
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

            if (sky != null) skyRenderer.sprite = sky;
            SetPairSprite(farMesaTiles, far);
            SetPairSprite(nearMesaTiles, near);
            SetPairSprite(dustTiles, dust);
        }

        private static void SetPairSprite(SpriteRenderer[] pair, Sprite sprite)
        {
            if (pair == null || sprite == null) return;
            for (int i = 0; i < pair.Length; i++)
            {
                if (pair[i] != null) pair[i].sprite = sprite;
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                SyncCameraBackground();
            }
            if (targetCamera == null) return;

            float camXM = WorldScale.UnitsToMeters(targetCamera.transform.position.x);
            float camYM = WorldScale.UnitsToMeters(targetCamera.transform.position.y);

            skyRenderer.transform.position = WorldScale.MetersToWorld(
                WorldScale.SnapMetersToPixel(camXM),
                WorldScale.SnapMetersToPixel(camYM),
                12f);

            float sunX = WorldScale.SnapMetersToPixel(camXM + 56f);
            float sunY = WorldScale.SnapMetersToPixel(camYM + 58f);
            sunRenderer.transform.position = WorldScale.MetersToWorld(sunX, sunY, 11f);
            if (goldenHourFlare != null)
            {
                goldenHourFlare.transform.position = WorldScale.MetersToWorld(sunX, sunY, 10.5f);
            }

            PlaceParallaxPair(farMesaTiles, camXM, FarScrollFactor, camYM - 64f, 10f);
            PlaceParallaxPair(nearMesaTiles, camXM, NearScrollFactor, camYM - 156f, 9f);
            PlaceParallaxPair(dustTiles, camXM, DustScrollFactor, camYM - 18f, 8f);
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
