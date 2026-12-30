using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Code-draws the dune surface directly from DuneTerrainSystem's height line using
    /// the active RegionConfig's 5 flat Mirage 32 sand layers. Zero heap allocations per frame.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class DuneSandRenderer : MonoBehaviour
    {
        private const int Columns = 240;
        private const int Bands = 5;
        private const int VertsPerQuad = 4;
        private const int TrisPerQuad = 6;
        private const float RightFacingSlopeThreshold = -0.18f;

        [SerializeField] private DuneTerrainSystem terrain;
        [SerializeField] private RegionConfig regionConfig;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private string sortingLayerName = "Default";
        [SerializeField] private int sortingOrder = 0;

        private Mesh _mesh;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Vector3[] _vertices;
        private Color32[] _colors;
        private Vector2[] _uvs;
        private int[] _triangles;
        private readonly Color32[] _bandColors = new Color32[Bands + 1];

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                if (Application.isPlaying) Destroy(_mesh);
                else DestroyImmediate(_mesh);
                _mesh = null;
            }
        }

        public void Configure(DuneTerrainSystem terrainSystem, RegionConfig region, Camera cam)
        {
            terrain = terrainSystem;
            regionConfig = region;
            targetCamera = cam;
            EnsureInitialized();
            RefreshPalette();
        }

        public void SetRegion(RegionConfig region)
        {
            regionConfig = region;
            RefreshPalette();
        }

        public void SetDiscreteTransitionBands(Color32[] bands)
        {
            if (bands == null || bands.Length < 6) return;
            for (int i = 0; i < 6; i++) _bandColors[i] = bands[i];
        }

        private void EnsureInitialized()
        {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            if (_mesh == null)
            {
                int quadCount = Columns * Bands;
                _vertices = new Vector3[quadCount * VertsPerQuad];
                _colors = new Color32[quadCount * VertsPerQuad];
                _uvs = new Vector2[quadCount * VertsPerQuad];
                _triangles = new int[quadCount * TrisPerQuad];

                for (int q = 0; q < quadCount; q++)
                {
                    int v = q * VertsPerQuad;
                    int t = q * TrisPerQuad;
                    _triangles[t + 0] = v + 0;
                    _triangles[t + 1] = v + 2;
                    _triangles[t + 2] = v + 1;
                    _triangles[t + 3] = v + 1;
                    _triangles[t + 4] = v + 2;
                    _triangles[t + 5] = v + 3;
                }

                _mesh = new Mesh { name = "WormWake_DuneSandMesh" };
                _mesh.MarkDynamic();
                _mesh.vertices = _vertices;
                _mesh.colors32 = _colors;
                _mesh.uv = _uvs;
                _mesh.triangles = _triangles;
                _meshFilter.sharedMesh = _mesh;
            }

            if (_meshRenderer.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _meshRenderer.sharedMaterial = new Material(shader) { name = "WormWake_DuneSandMat" };
                }
            }

            _meshRenderer.sortingLayerName = sortingLayerName;
            _meshRenderer.sortingOrder = sortingOrder;
            RefreshPalette();
        }

        private void RefreshPalette()
        {
            if (regionConfig != null && regionConfig.sandLayers != null && regionConfig.sandLayers.Length >= 5)
            {
                for (int i = 0; i < 5; i++)
                {
                    _bandColors[i] = MiragePalette.GetColor32(regionConfig.sandLayers[i]);
                }
                _bandColors[5] = regionConfig.regionId == RegionId.GoldsandSea
                    ? MiragePalette.GetColor32(MirageColor.S0)
                    : _bandColors[4];
            }
            else
            {
                _bandColors[0] = MiragePalette.GetColor32(MirageColor.S5);
                _bandColors[1] = MiragePalette.GetColor32(MirageColor.S4);
                _bandColors[2] = MiragePalette.GetColor32(MirageColor.S3);
                _bandColors[3] = MiragePalette.GetColor32(MirageColor.S2);
                _bandColors[4] = MiragePalette.GetColor32(MirageColor.S1);
                _bandColors[5] = MiragePalette.GetColor32(MirageColor.S0);
            }
        }

        private void LateUpdate()
        {
            RebuildMesh();
        }

        public void RebuildMesh()
        {
            if (terrain == null) return;
            EnsureInitialized();

            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            var heightfield = terrain.Heightfield;
            if (heightfield.ActiveSegments.Count == 0) return;

            float camCenterXM = WorldScale.UnitsToMeters(targetCamera.transform.position.x);
            float camCenterYM = WorldScale.UnitsToMeters(targetCamera.transform.position.y);
            float camLeftM = camCenterXM - (WorldScale.RefWidthMeters * 0.5f);
            float camBottomM = camCenterYM - (WorldScale.RefHeightMeters * 0.5f) - 180f;
            float startXM = Mathf.Floor(camLeftM) - 12f;

            int quadIndex = 0;
            for (int i = 0; i < Columns; i++)
            {
                float x0 = startXM + i;
                float x1 = x0 + 1f;
                float xSample = x0 + 0.5f;

                float top0 = Mathf.Round(heightfield.GetHeight(x0));
                float top1 = Mathf.Round(heightfield.GetHeight(x1));
                float slope = heightfield.GetSlope(xSample);
                bool shadeShift = slope < RightFacingSlopeThreshold;

                float w1_0 = Mathf.Round(Mathf.Sin(x0 * 0.045f) * 3f);
                float w1_1 = Mathf.Round(Mathf.Sin(x1 * 0.045f) * 3f);
                float w2_0 = Mathf.Round(Mathf.Sin(x0 * 0.028f + 1.7f) * 4f);
                float w2_1 = Mathf.Round(Mathf.Sin(x1 * 0.028f + 1.7f) * 4f);

                float u0 = x0 * WorldScale.UnitsPerMeter;
                float u1 = x1 * WorldScale.UnitsPerMeter;

                // Band 0: Sacred unbroken bright dune edge (2 px).
                WriteQuad(quadIndex++, u0, u1, top0 - 2f, top0, top1 - 2f, top1, _bandColors[0]);

                // Band 1: Sub-edge highlight (4 px), darkened 1 step on right-facing slopes.
                Color32 c1 = shadeShift ? _bandColors[2] : _bandColors[1];
                WriteQuad(quadIndex++, u0, u1, top0 - 6f, top0 - 2f, top1 - 6f, top1 - 2f, c1);

                // Band 2: Wavy mid sand.
                Color32 c2 = shadeShift ? _bandColors[3] : _bandColors[2];
                WriteQuad(quadIndex++, u0, u1, top0 - 26f + w1_0, top0 - 6f, top1 - 26f + w1_1, top1 - 6f, c2);

                // Band 3: Wavy shaded sand.
                Color32 c3 = shadeShift ? _bandColors[4] : _bandColors[3];
                WriteQuad(quadIndex++, u0, u1, top0 - 58f + w2_0, top0 - 26f + w1_0, top1 - 58f + w2_1, top1 - 26f + w1_1, c3);

                // Band 4: Deep sand extending below the bottom of the portrait frame.
                Color32 c4 = shadeShift ? _bandColors[5] : _bandColors[4];
                WriteQuad(quadIndex++, u0, u1, camBottomM, top0 - 58f + w2_0, camBottomM, top1 - 58f + w2_1, c4);
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();
        }

        private void WriteQuad(
            int quadIndex,
            float u0,
            float u1,
            float y0BottomM,
            float y0TopM,
            float y1BottomM,
            float y1TopM,
            Color32 color)
        {
            float b0 = Mathf.Min(y0BottomM, y0TopM) * WorldScale.UnitsPerMeter;
            float t0 = y0TopM * WorldScale.UnitsPerMeter;
            float b1 = Mathf.Min(y1BottomM, y1TopM) * WorldScale.UnitsPerMeter;
            float t1 = y1TopM * WorldScale.UnitsPerMeter;

            int v = quadIndex * VertsPerQuad;
            _vertices[v + 0] = new Vector3(u0, b0, 0f);
            _vertices[v + 1] = new Vector3(u1, b1, 0f);
            _vertices[v + 2] = new Vector3(u0, t0, 0f);
            _vertices[v + 3] = new Vector3(u1, t1, 0f);

            _colors[v + 0] = color;
            _colors[v + 1] = color;
            _colors[v + 2] = color;
            _colors[v + 3] = color;
        }
    }
}
