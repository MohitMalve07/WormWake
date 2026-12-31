using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Loose grains thrown up by the board: a trail while it rides, a burst when it leaves or meets the sand.
    /// With momentum, some grains turn cyan and thin wind lines rush through the sky.
    /// Whole pixels, no fades. One mesh, no allocations per frame.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SandSpray : MonoBehaviour
    {
        private const int MaxGrains = 192;
        private const float GrainGravity = 240f;
        private const float PuffSeconds = 0.1f;
        private const float FadeSeconds = 0.2f;
        private const float BehindMeters = 130f;

        private static readonly Color WindColor = MiragePalette.BoneWhite, LitColor = MiragePalette.DewCyan, LitFadeColor = MiragePalette.WellBlue;

        private struct Grain { public float X, Y, Vx, Vy, Life; public int Size; public bool Lit, Wind; }

        private struct Puff { public float X, Y, Vx, Power, Owed; public int Left; public bool OnSand; }

        private readonly Grain[] _grains = new Grain[MaxGrains];
        private readonly Vector3[] _vertices = new Vector3[MaxGrains * 4];
        private readonly Color[] _colors = new Color[MaxGrains * 4];
        private Mesh _mesh;
        private readonly Puff[] _puffs = new Puff[6];
        private int _next, _nextPuff;
        private float _trailOwed, _windOwed, _trailPower, _boardX;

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

        /// <summary>power 0..1 sets how many grains fly and how high. They leave over a few frames, from a spot that keeps moving at rideSpeed.</summary>
        public void Burst(float x, float y, float rideSpeed, float power, bool onSand = true)
        {
            _puffs[_nextPuff] = new Puff { X = x, Y = y, Vx = rideSpeed, Power = power, Left = Mathf.RoundToInt(Mathf.Lerp(8f, 24f, power)), OnSand = onSand };
            _nextPuff = (_nextPuff + 1) % _puffs.Length;
        }

        private void StepPuffs(float dt, DuneHeightfield terrain)
        {
            for (int p = 0; p < _puffs.Length; p++)
            {
                ref Puff puff = ref _puffs[p];
                if (puff.Left <= 0) continue;
                puff.X += puff.Vx * dt;
                float y = puff.OnSand ? terrain.GetHeight(puff.X) : puff.Y, slope = puff.OnSand ? terrain.GetSlope(puff.X) : 0f;
                puff.Owed += Mathf.Lerp(8f, 24f, puff.Power) / PuffSeconds * dt;
                for (; puff.Owed >= 1f && puff.Left > 0; puff.Owed--, puff.Left--)
                {
                    float side = Random.Range(-1f, 1f);
                    Throw(puff.X + side * 12f, y + side * 12f * slope, puff.Vx * 0.6f + side * Mathf.Lerp(20f, 60f, puff.Power), slope, Random.Range(25f, Mathf.Lerp(50f, 115f, puff.Power)));
                }
            }
        }

        /// <summary>Grains off the tail of the board. More and higher the faster it goes; momentum adds more, partly cyan.</summary>
        public void Trail(float dt, float x, float y, float rideSpeed, float slope, float power, float momentum = 0f)
        {
            _boardX = x;
            // Swells and dies down instead of switching on and off.
            _trailPower = Mathf.MoveTowards(_trailPower, Mathf.Clamp01(power), 6f * dt);
            power = _trailPower;
            _trailOwed += power * (90f + 60f * momentum) * dt;
            for (; _trailOwed >= 1f; _trailOwed--)
                Throw(x - 14f, y - 14f * slope, rideSpeed * Random.Range(0.35f, 0.7f), slope, Random.Range(20f, Mathf.Lerp(40f, 80f, power)), Random.value < 0.35f * momentum);
        }

        /// <summary>One-pixel lines rushing past in the sky, well above the ride so they never hide a threat on the sand.</summary>
        public void Wind(float dt, float aheadX, float y, float rideSpeed, float momentum)
        {
            _windOwed += Mathf.InverseLerp(0.3f, 1f, momentum) * 9f * dt;
            for (; _windOwed >= 1f; _windOwed--)
                Add(new Grain { X = aheadX, Y = y + Random.Range(45f, 170f), Vx = -0.5f * rideSpeed, Life = 4f, Size = Random.Range(10, 26), Wind = true });
        }

        public void Clear()
        {
            System.Array.Clear(_grains, 0, MaxGrains);
            System.Array.Clear(_puffs, 0, _puffs.Length);
            _trailOwed = _windOwed = _trailPower = 0f;
        }

        // Up is measured from the slope, or grains thrown on a climb would dig straight back in.
        private void Throw(float x, float y, float vx, float slope, float up, bool lit = false) =>
            Add(new Grain { X = x, Y = y + 1f, Vx = vx, Vy = vx * slope + up, Life = Random.Range(0.45f, 0.85f), Size = Random.Range(1, 4), Lit = lit });

        private void Add(Grain grain)
        {
            _grains[_next] = grain;
            _next = (_next + 1) % MaxGrains;
        }

        public void Step(float dt, DuneHeightfield terrain, Color light, Color dark)
        {
            LiveCount = 0;
            StepPuffs(dt, terrain);
            for (int i = 0; i < MaxGrains; i++)
            {
                ref Grain g = ref _grains[i];
                if (g.Life > 0f)
                {
                    g.Life -= dt;
                    if (!g.Wind) g.Vy -= GrainGravity * dt;
                    g.X += g.Vx * dt;
                    g.Y += g.Vy * dt;
                    // A wind line is gone once it has left the picture, a grain once it is back in the sand.
                    if (g.Wind ? g.X + g.Size < _boardX - BehindMeters : g.Y < terrain.GetHeight(g.X)) g.Life = 0f;
                }

                int v = i * 4;
                bool fading = g.Life < FadeSeconds;
                float size = g.Life <= 0f ? 0f : fading ? Mathf.Min(g.Size, Mathf.Ceil(g.Life / FadeSeconds * (g.Wind ? g.Size : 2f))) : g.Size;
                float tall = g.Wind ? Mathf.Min(1f, size) : size;
                if (size > 0f) LiveCount++;
                float x = WorldScale.SnapMetersToPixel(g.X), y = WorldScale.SnapMetersToPixel(g.Y);
                _vertices[v] = WorldScale.MetersToWorld(x, y, 0f);
                _vertices[v + 1] = WorldScale.MetersToWorld(x + size, y, 0f);
                _vertices[v + 2] = WorldScale.MetersToWorld(x, y + tall, 0f);
                _vertices[v + 3] = WorldScale.MetersToWorld(x + size, y + tall, 0f);
                _colors[v] = _colors[v + 1] = _colors[v + 2] = _colors[v + 3] = g.Wind ? WindColor : g.Lit ? fading ? LitFadeColor : LitColor : fading || i % 3 == 0 ? dark : light;
            }
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();
        }
    }
}
