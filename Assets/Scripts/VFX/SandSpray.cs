using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Loose grains thrown up by the board: a trail while it rides, a burst when it leaves or meets the sand.
    /// Whole pixels in the sand's own color, no fades. One mesh, no allocations per frame.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SandSpray : MonoBehaviour
    {
        private const int MaxGrains = 128;
        private const float GrainGravity = 240f;

        private struct Grain { public float X, Y, Vx, Vy, Life; public int Size; }

        private readonly Grain[] _grains = new Grain[MaxGrains];
        private readonly Vector3[] _vertices = new Vector3[MaxGrains * 4];
        private readonly Color[] _colors = new Color[MaxGrains * 4];
        private Mesh _mesh;
        private int _next;
        private float _trailOwed;

        public int LiveCount { get; private set; }

        public static SandSpray Create(Material spriteMaterial)
        {
            var spray = new GameObject("SandSpray").AddComponent<SandSpray>();
            var meshRenderer = spray.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = spriteMaterial;
            meshRenderer.sortingOrder = 19;

            var triangles = new int[MaxGrains * 6];
            for (int q = 0; q < MaxGrains; q++)
            {
                int v = q * 4, t = q * 6;
                triangles[t] = v;
                triangles[t + 1] = triangles[t + 4] = v + 2;
                triangles[t + 2] = triangles[t + 3] = v + 1;
                triangles[t + 5] = v + 3;
            }
            spray._mesh = new Mesh { name = "WormWake_SandSpray", vertices = spray._vertices, triangles = triangles };
            spray._mesh.MarkDynamic();
            spray.GetComponent<MeshFilter>().sharedMesh = spray._mesh;
            return spray;
        }

        private void OnDestroy()
        {
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }

        /// <summary>power 0..1 sets how many grains fly and how high.</summary>
        public void Burst(float x, float y, float rideSpeed, float slope, float power)
        {
            int count = Mathf.RoundToInt(Mathf.Lerp(8f, 36f, power));
            for (int i = 0; i < count; i++)
            {
                float side = Random.Range(-1f, 1f);
                Throw(x + side * 12f, y, rideSpeed * 0.6f + side * Mathf.Lerp(20f, 60f, power), slope, Random.Range(25f, Mathf.Lerp(50f, 115f, power)));
            }
        }

        /// <summary>Grains off the tail of the board. More and higher the faster it goes.</summary>
        public void Trail(float dt, float x, float y, float rideSpeed, float slope, float power)
        {
            _trailOwed += Mathf.Clamp01(power) * 90f * dt;
            for (; _trailOwed >= 1f; _trailOwed--)
                Throw(x - 14f, y - 14f * slope, rideSpeed * Random.Range(0.35f, 0.7f), slope, Random.Range(20f, Mathf.Lerp(40f, 80f, power)));
        }

        public void Clear()
        {
            System.Array.Clear(_grains, 0, MaxGrains);
            _trailOwed = 0f;
        }

        // Up is measured from the slope, or grains thrown on a climb would dig straight back in.
        private void Throw(float x, float y, float vx, float slope, float up)
        {
            _grains[_next] = new Grain { X = x, Y = y + 1f, Vx = vx, Vy = vx * slope + up, Life = 0.7f, Size = Random.Range(1, 4) };
            _next = (_next + 1) % MaxGrains;
        }

        public void Step(float dt, DuneHeightfield terrain, Color light, Color dark)
        {
            LiveCount = 0;
            for (int i = 0; i < MaxGrains; i++)
            {
                ref Grain g = ref _grains[i];
                if (g.Life > 0f)
                {
                    g.Life -= dt;
                    g.Vy -= GrainGravity * dt;
                    g.X += g.Vx * dt;
                    g.Y += g.Vy * dt;
                    if (g.Y < terrain.GetHeight(g.X)) g.Life = 0f;
                }

                int v = i * 4;
                float size = g.Life > 0f ? g.Size : 0f;
                if (size > 0f) LiveCount++;
                float x = WorldScale.SnapMetersToPixel(g.X), y = WorldScale.SnapMetersToPixel(g.Y);
                _vertices[v] = WorldScale.MetersToWorld(x, y, 0f);
                _vertices[v + 1] = WorldScale.MetersToWorld(x + size, y, 0f);
                _vertices[v + 2] = WorldScale.MetersToWorld(x, y + size, 0f);
                _vertices[v + 3] = WorldScale.MetersToWorld(x + size, y + size, 0f);
                _colors[v] = _colors[v + 1] = _colors[v + 2] = _colors[v + 3] = i % 3 == 0 ? dark : light;
            }
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();
        }
    }
}
