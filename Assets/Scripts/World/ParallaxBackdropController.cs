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

        public SpriteRenderer GoldenHourFlare => goldenHourFlare;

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

        private void ApplyArt()
        {
            if (artLibrary == null) return;
            if (artLibrary.envGoldsandSky != null) skyRenderer.sprite = artLibrary.envGoldsandSky;
            if (artLibrary.envGoldsandSun != null) sunRenderer.sprite = artLibrary.envGoldsandSun;
            if (goldenHourFlare != null) goldenHourFlare.sprite = PixelSpriteFactory.GetGoldenHourSunFlareSprite();

            SetPairSprite(farMesaTiles, artLibrary.envGoldsandMesaFar);
            SetPairSprite(nearMesaTiles, artLibrary.envGoldsandMesaNear);
            SetPairSprite(dustTiles, artLibrary.envGoldsandDust);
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
            if (targetCamera == null) targetCamera = Camera.main;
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
            PlaceParallaxPair(nearMesaTiles, camXM, NearScrollFactor, camYM - 84f, 9f);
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
