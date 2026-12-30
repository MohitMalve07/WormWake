using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Code-drawn Flow scarf rendered as a pixel-snapped chain of 3 px blocks with a Night Ink
    /// outline backing (Art Bible pp. 4-5). Zero per-frame heap allocations.
    /// Lengths: Still 10 px (4), Breeze 22 px (8), Gale 38 px (13), Storm 58 px (20).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FlowScarfRenderer : MonoBehaviour
    {
        private const int MaxBlocks = 20;
        private const int HistoryCapacity = 64;
        private const int QuadsPerBlock = 2; // Outline backing + inner color block.
        private const int VertsPerQuad = 4;
        private const int TrisPerQuad = 6;
        private const float BlockSpacingMeters = 2.9f;

        [SerializeField] private TaviController tavi;
        [SerializeField] private int sortingOrder = 19;

        private readonly Vector2[] _history = new Vector2[HistoryCapacity];
        private readonly Vector2[] _blockPositions = new Vector2[MaxBlocks];
        private int _historyHead;
        private int _historyCount;
        private int _activeBlockCount = 4;
        private FlowStage _currentStage = FlowStage.Still;

        private Mesh _mesh;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Vector3[] _vertices;
        private Color[] _colors;
        private int[] _triangles;

        private static readonly Color OutlineColor = Linear(MirageColor.I0);
        private static readonly Color ColorGlint = Linear(MirageColor.W3);
        private static readonly Color ColorCyan = Linear(MirageColor.W2);
        private static readonly Color ColorBlue = Linear(MirageColor.W1);
        private static readonly Color ColorShadow = Linear(MirageColor.W0);
        private static readonly Color ColorLilac = Linear(MirageColor.V2);

        // Unity does not convert mesh vertex colors to linear space by itself.
        private static Color Linear(MirageColor color) => ((Color)MiragePalette.GetColor32(color)).linear;

        public int ActiveBlockCount => _activeBlockCount;

        public Vector2 GetBlockPositionMeters(int index)
        {
            if (index < 0 || index >= _activeBlockCount) return Vector2.zero;
            return _blockPositions[index];
        }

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

        public void Configure(TaviController taviController)
        {
            tavi = taviController;
            EnsureInitialized();
        }

        public void ResetScarf(float neckX, float neckY, FlowStage stage = FlowStage.Still)
        {
            EnsureInitialized();
            _currentStage = stage;
            _activeBlockCount = GetBlockCountForStage(stage);
            _historyHead = 0;
            _historyCount = 0;

            for (int i = HistoryCapacity - 1; i >= 0; i--)
            {
                PushHistory(new Vector2(neckX - i * 1.6f, neckY));
            }

            RebuildMesh();
        }

        public void SetFlowStage(FlowStage stage)
        {
            _currentStage = stage;
            _activeBlockCount = GetBlockCountForStage(stage);
        }

        public void SampleNeckPosition(float neckX, float neckY)
        {
            if (_historyCount == 0)
            {
                PushHistory(new Vector2(neckX, neckY));
                return;
            }

            Vector2 last = _history[(_historyHead - 1 + HistoryCapacity) % HistoryCapacity];
            if ((new Vector2(neckX, neckY) - last).sqrMagnitude >= 2.25f)
            {
                PushHistory(new Vector2(neckX, neckY));
            }
        }

        private void LateUpdate()
        {
            if (tavi != null)
            {
                SampleNeckPosition(tavi.WorldX - 4f, tavi.WorldY + 14f);
            }
            RebuildMesh();
        }

        public void RebuildMesh()
        {
            EnsureInitialized();
            if (_historyCount == 0) return;

            int active = Mathf.Clamp(_activeBlockCount, 1, MaxBlocks);
            // The lit part of the scarf is the lift left in the next swipe up. All dark = none until Tavi lands or slams.
            float lift = tavi == null ? 1f
                : tavi.Mode == TaviRideMode.Airborne && tavi.Simulation.GustsRemaining <= 0 ? 0f
                : tavi.Simulation.SwipeStrength;
            int lit = Mathf.CeilToInt(active * lift);
            Vector2 prevPos = _history[(_historyHead - 1 + HistoryCapacity) % HistoryCapacity];
            float accumulatedDist = 0f;
            int blockIdx = 0;

            for (int i = 0; i < active; i++)
            {
                float targetDist = i * BlockSpacingMeters;
                Vector2 sampled = prevPos;

                if (i > 0)
                {
                    float walkDist = 0f;
                    Vector2 p0 = _history[(_historyHead - 1 + HistoryCapacity) % HistoryCapacity];
                    sampled = p0;
                    for (int h = 1; h < _historyCount; h++)
                    {
                        Vector2 p1 = _history[(_historyHead - 1 - h + HistoryCapacity) % HistoryCapacity];
                        float segLen = Vector2.Distance(p0, p1);
                        if (walkDist + segLen >= targetDist && segLen > 0.001f)
                        {
                            float t = (targetDist - walkDist) / segLen;
                            sampled = Vector2.Lerp(p0, p1, t);
                            break;
                        }
                        walkDist += segLen;
                        p0 = p1;
                        sampled = p1;
                    }
                    accumulatedDist = targetDist;
                }

                // Subtle trailing flutter in whole pixels.
                float flutter = i >= 2 ? Mathf.Round(Mathf.Sin(Time.time * 12f - i * 0.8f) * (0.6f + 0.1f * (int)_currentStage)) : 0f;
                float bx = WorldScale.SnapMetersToPixel(sampled.x);
                float by = WorldScale.SnapMetersToPixel(sampled.y + flutter);
                _blockPositions[blockIdx++] = new Vector2(bx, by);
            }

            // Write quads: outline pass first (behind), inner color blocks second (in front).
            for (int i = 0; i < MaxBlocks; i++)
            {
                int outlineQuad = i;
                int fillQuad = MaxBlocks + i;

                if (i >= active)
                {
                    WriteHiddenQuad(outlineQuad);
                    WriteHiddenQuad(fillQuad);
                    continue;
                }

                Vector2 p = _blockPositions[i];
                Color fillColor = i < lit ? GetBlockColor(i, active, _currentStage) : ColorShadow;
                WriteCenteredQuad(outlineQuad, p.x, p.y, 5f, OutlineColor);
                WriteCenteredQuad(fillQuad, p.x, p.y, 3f, fillColor);
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();
        }

        private void EnsureInitialized()
        {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            if (_mesh == null)
            {
                int quadCount = MaxBlocks * QuadsPerBlock;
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

                _mesh = new Mesh { name = "WormWake_FlowScarfMesh" };
                _mesh.MarkDynamic();
                _mesh.vertices = _vertices;
                _mesh.colors = _colors;
                _mesh.triangles = _triangles;
                _meshFilter.sharedMesh = _mesh;
            }

            if (_meshRenderer.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _meshRenderer.sharedMaterial = new Material(shader) { name = "WormWake_FlowScarfMat" };
                }
            }

            _meshRenderer.sortingOrder = sortingOrder;
        }

        private void PushHistory(Vector2 pos)
        {
            _history[_historyHead] = pos;
            _historyHead = (_historyHead + 1) % HistoryCapacity;
            if (_historyCount < HistoryCapacity) _historyCount++;
        }

        private void WriteCenteredQuad(int quadIndex, float cxM, float cyM, float sizeM, Color color)
        {
            // Blocks are an odd number of pixels wide, so their center is the middle of a pixel.
            cxM += 0.5f;
            cyM += 0.5f;
            float half = sizeM * 0.5f;
            float ox = transform.position.x;
            float oy = transform.position.y;
            float x0 = (cxM - half) * WorldScale.UnitsPerMeter - ox;
            float x1 = (cxM + half) * WorldScale.UnitsPerMeter - ox;
            float y0 = (cyM - half) * WorldScale.UnitsPerMeter - oy;
            float y1 = (cyM + half) * WorldScale.UnitsPerMeter - oy;

            int v = quadIndex * VertsPerQuad;
            _vertices[v + 0] = new Vector3(x0, y0, 0f);
            _vertices[v + 1] = new Vector3(x1, y0, 0f);
            _vertices[v + 2] = new Vector3(x0, y1, 0f);
            _vertices[v + 3] = new Vector3(x1, y1, 0f);

            _colors[v + 0] = color;
            _colors[v + 1] = color;
            _colors[v + 2] = color;
            _colors[v + 3] = color;
        }

        private void WriteHiddenQuad(int quadIndex)
        {
            int v = quadIndex * VertsPerQuad;
            _vertices[v + 0] = Vector3.zero;
            _vertices[v + 1] = Vector3.zero;
            _vertices[v + 2] = Vector3.zero;
            _vertices[v + 3] = Vector3.zero;
        }

        public static int GetBlockCountForStage(FlowStage stage)
        {
            switch (stage)
            {
                case FlowStage.Breeze: return 8;
                case FlowStage.Gale: return 13;
                case FlowStage.Storm: return 20;
                default: return 4;
            }
        }

        private static Color GetBlockColor(int index, int count, FlowStage stage)
        {
            float t = count > 1 ? index / (float)(count - 1) : 0f;
            switch (stage)
            {
                case FlowStage.Still:
                    return ColorBlue;
                case FlowStage.Breeze:
                    return t < 0.5f ? ColorCyan : ColorBlue;
                case FlowStage.Gale:
                    if (t < 0.34f) return ColorCyan;
                    return t < 0.72f ? ColorBlue : ColorShadow;
                case FlowStage.Storm:
                    if (t < 0.25f) return ColorGlint;
                    if (t < 0.55f) return ColorCyan;
                    return t < 0.80f ? ColorBlue : ColorLilac;
                default:
                    return ColorBlue;
            }
        }
    }
}
