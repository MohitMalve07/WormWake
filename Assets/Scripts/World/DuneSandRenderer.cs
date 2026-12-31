using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Code-draws the dune surface directly from DuneTerrainSystem's height line using
    /// the active RegionConfig's 5 flat Mirage 32 sand layers. Every column is 1 art pixel wide with a flat top,
    /// so the sand sits on the same grid as the sprites. Zero heap allocations per frame.
    /// </summary>
    [DefaultExecutionOrder(50)] // After the camera has moved.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class DuneSandRenderer : MonoBehaviour
    {
        private const int Columns = (int)WorldScale.MaxViewWidthMeters + 24;
        private const int VertsPerQuad = 4;
        private const int TrisPerQuad = 6;
        private const float RightFacingSlopeThreshold = -0.18f;
        private const int DetailDepth = 72;
        private const int MaxRunsPerColumn = 20;
        // The light comes from the upper left, so the shaded face leans back under the crest.
        private const float ShadeLean = 0.75f;
        private const int ShadeHistory = 64;

        [SerializeField] private DuneTerrainSystem terrain;
        [SerializeField] private RegionConfig regionConfig;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private string sortingLayerName = "Default";
        [SerializeField] private int sortingOrder = 0;

        private Mesh _mesh;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Vector3[] _vertices;
        private Color[] _colors;
        private int[] _triangles;
        private readonly Color[] _bandColors = new Color[6];
        private readonly Color[] _fromBands = new Color[6];
        private readonly Color[] _toBands = new Color[6];
        private readonly bool[] _faceShaded = new bool[Columns + ShadeHistory];
        private readonly int[] _tops = new int[Columns + 2];
        private int _quadCount;

        /// <summary>Mabel's shadow: sand behind this point is drawn in its shaded colors.</summary>
        public float ShadowFrontX { get; set; } = float.NegativeInfinity;
        /// <summary>Where that shadow ends again.</summary>
        public float ShadowBackX { get; set; } = float.NegativeInfinity;

        /// <summary>The two lightest sand colors, for grains thrown off it.</summary>
        public Color CrestColor => _bandColors[0];
        public Color FaceColor => _bandColors[1];
        public Material Material => _meshRenderer.sharedMaterial;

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
            SetRegion(region);
        }

        /// <summary>Without immediate, the colors stay as they are until <see cref="SetBlend"/> moves them.</summary>
        public void SetRegion(RegionConfig region, bool immediate = true)
        {
            regionConfig = region;
            RefreshPalette();
            System.Array.Copy(_bandColors, _fromBands, 6);
            if (immediate) SetBlend(1f);
        }

        public void SetBlend(float t)
        {
            float blend = RegionProgressionRules.LayerBlend(t, RegionProgressionRules.GroundBlendStart);
            for (int i = 0; i < 6; i++) _bandColors[i] = Color.Lerp(_fromBands[i], _toBands[i], blend);
            if (t >= 1f) System.Array.Copy(_toBands, _fromBands, 6);
        }

        private void EnsureInitialized()
        {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            if (_mesh == null)
            {
                int quadCount = Columns * MaxRunsPerColumn;
                _vertices = new Vector3[quadCount * VertsPerQuad];
                _colors = new Color[quadCount * VertsPerQuad];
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
                _meshFilter.sharedMesh = _mesh;
                SetRegion(regionConfig);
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
        }

        private void RefreshPalette()
        {
            bool hasRegion = regionConfig != null && regionConfig.sandLayers != null && regionConfig.sandLayers.Length >= 5;
            for (int i = 0; i < 5; i++)
                _toBands[i] = Band(hasRegion ? regionConfig.sandLayers[i] : (MirageColor)((int)MirageColor.S5 - i));
            _toBands[5] = !hasRegion || regionConfig.regionId == RegionId.GoldsandSea ? Band(MirageColor.S0) : _toBands[4];
        }

        // Unity does not convert mesh vertex colors, so in linear color space the sand came out washed out.
        private static Color Band(MirageColor color) => ((Color)MiragePalette.GetColor32(color)).linear;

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
            float camLeftM = camCenterXM - (WorldScale.MaxViewWidthMeters * 0.5f);
            float camBottomM = camCenterYM - (WorldScale.RefHeightMeters * 0.5f) - 180f;
            float startXM = Mathf.Floor(camLeftM) - 12f;

            int firstColumn = (int)startXM;
            for (int i = 0; i < _faceShaded.Length; i++)
                _faceShaded[i] = (firstColumn - ShadeHistory + i < ShadowFrontX && firstColumn - ShadeHistory + i >= ShadowBackX)
                    || heightfield.GetSlope(firstColumn - ShadeHistory + i + 0.5f) < RightFacingSlopeThreshold;
            for (int i = 0; i < _tops.Length; i++)
                _tops[i] = Mathf.RoundToInt(heightfield.GetHeight(firstColumn + i - 0.5f));

            _quadCount = 0;
            for (int i = 0; i < Columns; i++)
            {
                int column = firstColumn + i;
                int top = _tops[i + 1];
                // Reach down to the lower neighbour, so the bright edge never breaks on steep sand.
                int edge = 2 + Mathf.Max(0, top - Mathf.Min(_tops[i], _tops[i + 2]) - 1);
                int waveA = Mathf.RoundToInt(Mathf.Sin(column * 0.045f) * 3f);
                int waveB = Mathf.RoundToInt(Mathf.Sin(column * 0.028f + 1.7f) * 4f);

                WriteRun(column, top, top - edge, _bandColors[0]);
                int runStart = edge, runColor = ColorIndexAt(i, column, edge, edge, waveA, waveB);
                for (int depth = edge + 1; depth < DetailDepth; depth++)
                {
                    int color = ColorIndexAt(i, column, depth, edge, waveA, waveB);
                    if (color == runColor) continue;
                    WriteRun(column, top - runStart, top - depth, _bandColors[runColor]);
                    runStart = depth;
                    runColor = color;
                }
                WriteRun(column, top - runStart, camBottomM, _bandColors[runColor]);
            }

            // Last frame's triangles may point past this frame's shorter vertex list.
            _mesh.Clear();
            _mesh.SetVertices(_vertices, 0, _quadCount * VertsPerQuad);
            _mesh.SetColors(_colors, 0, _quadCount * VertsPerQuad);
            _mesh.SetIndices(_triangles, 0, _quadCount * TrisPerQuad, MeshTopology.Triangles, 0, true);
        }

        private int ColorIndexAt(int index, int column, int depth, int edge, int waveA, int waveB)
        {
            int band = depth < edge + 4 ? 1 : depth < 26 - waveA ? 2 : depth < 58 - waveB ? 3 : 4;
            if (band == 4) return 4;

            bool shaded = _faceShaded[index + ShadeHistory - Mathf.Min(ShadeHistory, (int)(depth * ShadeLean))];
            if (shaded) return band + 1;
            // Wind ripples: short dashes that run along the lit face.
            if (band == 1) return band;
            int row = depth / 7;
            if (depth % 7 != 3) return band;
            int cell = Mathf.FloorToInt((column + row * 11) / 26f);
            int along = column + row * 11 - cell * 26;
            int hash = (cell * 73856093) ^ (row * 19349663);
            return (hash & 3) != 0 && along >= 4 && along < 9 + ((hash >> 3) & 7) ? band + 1 : band;
        }

        private void WriteRun(int column, float topM, float bottomM, Color color)
        {
            if ((_quadCount + 1) * VertsPerQuad > _vertices.Length) return;
            float x0 = column * WorldScale.UnitsPerMeter, x1 = (column + 1) * WorldScale.UnitsPerMeter;
            float y0 = Mathf.Min(bottomM, topM) * WorldScale.UnitsPerMeter, y1 = topM * WorldScale.UnitsPerMeter;

            int v = _quadCount++ * VertsPerQuad;
            _vertices[v + 0] = new Vector3(x0, y0, 0f);
            _vertices[v + 1] = new Vector3(x1, y0, 0f);
            _vertices[v + 2] = new Vector3(x0, y1, 0f);
            _vertices[v + 3] = new Vector3(x1, y1, 0f);
            _colors[v + 0] = _colors[v + 1] = _colors[v + 2] = _colors[v + 3] = color;
        }
    }
}
