using System;
using System.Collections.Generic;
using UnityEngine;

namespace WormWake
{
    [Serializable]
    public struct DuneSegment
    {
        public int index;
        public string chunkId;
        public float startX;
        public float crestX;
        public float endX;
        public float startY;
        public float crestY;
        public float endY;
        public bool isCrackedRoofEligible;
        public bool isOpeningRunway;
    }

    /// <summary>
    /// Pure C# C1-continuous analytic dune heightfield built from non-mirrored authored chunks.
    /// Every crest and valley has exact zero derivative so adjacent dunes stitch seamlessly.
    /// </summary>
    public class DuneHeightfield
    {
        private readonly List<DuneSegment> _segments = new List<DuneSegment>(64);
        private DuneChunkConfig[] _chunks;
        private IGeneratorRng _rng;
        private int _lastChunkIndex = -1;
        private int _nextDuneIndex;
        private float _generatedEndX;
        private float _generatedEndY;

        public event Action<DuneSegment> OnDuneAdded;

        /// <summary>
        /// Low, soft dunes to learn on, the authored ones at 2,500 m, and steeper ones up to 8,000 m. Steeper dunes throw
        /// higher and leave less downhill to land on. Depends on distance alone, so a Daily Route is the same for everyone.
        /// </summary>
        public static float HeightScaleAt(float traveledMeters) =>
            Mathf.Lerp(0.78f, 1f, traveledMeters / 2500f) + Mathf.Lerp(0f, 0.2f, (traveledMeters - 2500f) / 5500f);

        public IReadOnlyList<DuneSegment> ActiveSegments => _segments;
        public float GeneratedEndX => _generatedEndX;
        public int LastChunkIndex => _lastChunkIndex;

        public void Initialize(DuneChunkConfig[] chunks, IGeneratorRng rng = null, float initialAheadMeters = 800f)
        {
            _segments.Clear();
            _chunks = chunks;
            _rng = rng ?? UnityGeneratorRng.Shared;
            _lastChunkIndex = -1;
            _nextDuneIndex = 0;

            // Opening runway gives Tavi a smooth downhill start and solid sand behind for Mabel.
            var runwayBack = new DuneSegment
            {
                index = _nextDuneIndex++,
                chunkId = "OPENING_RUNWAY",
                startX = -260f,
                crestX = 0f,
                endX = 140f,
                startY = 0f,
                crestY = 26f,
                endY = 0f,
                isCrackedRoofEligible = false,
                isOpeningRunway = true
            };
            _segments.Add(runwayBack);
            _generatedEndX = runwayBack.endX;
            _generatedEndY = runwayBack.endY;
            OnDuneAdded?.Invoke(runwayBack);

            EnsureGeneratedAhead(0f, initialAheadMeters);
        }

        public void EnsureGeneratedAhead(float worldX, float aheadMeters = 520f)
        {
            if (_chunks == null || _chunks.Length == 0) return;

            float targetX = worldX + aheadMeters;
            while (_generatedEndX < targetX)
            {
                AppendNextChunk();
            }
        }

        public void PruneBehind(float minKeepX)
        {
            int removeCount = 0;
            while (removeCount < _segments.Count - 1 && _segments[removeCount].endX < minKeepX)
            {
                removeCount++;
            }

            if (removeCount > 0)
            {
                _segments.RemoveRange(0, removeCount);
            }
        }

        public float GetHeight(float xMeters)
        {
            if (_segments.Count == 0) return 0f;
            if (xMeters <= _segments[0].startX) return _segments[0].startY;
            if (xMeters >= _segments[_segments.Count - 1].endX) return _segments[_segments.Count - 1].endY;

            var seg = FindSegment(xMeters);
            return EvaluateHeight(seg, xMeters);
        }

        public float GetSlope(float xMeters)
        {
            if (_segments.Count == 0) return 0f;
            if (xMeters <= _segments[0].startX || xMeters >= _segments[_segments.Count - 1].endX) return 0f;

            var seg = FindSegment(xMeters);
            return EvaluateSlope(seg, xMeters);
        }

        public float GetSlopeAngleDeg(float xMeters)
        {
            return Mathf.Atan(GetSlope(xMeters)) * Mathf.Rad2Deg;
        }

        public bool TryGetSegmentAt(float xMeters, out DuneSegment segment)
        {
            if (_segments.Count == 0 || xMeters < _segments[0].startX || xMeters > _segments[_segments.Count - 1].endX)
            {
                segment = default;
                return false;
            }

            segment = FindSegment(xMeters);
            return true;
        }

        private void AppendNextChunk()
        {
            int chosenIndex = PickChunkIndex();
            var chunk = _chunks[chosenIndex];
            if (chunk == null || chunk.dunes == null || chunk.dunes.Length == 0)
            {
                // Safety fallback avoids infinite loop if an empty chunk asset slips in.
                var fallback = new DuneSegment
                {
                    index = _nextDuneIndex++,
                    chunkId = "FALLBACK",
                    startX = _generatedEndX,
                    crestX = _generatedEndX + 60f,
                    endX = _generatedEndX + 125f,
                    startY = _generatedEndY,
                    crestY = _generatedEndY + 30f,
                    endY = 0f,
                    isCrackedRoofEligible = false,
                    isOpeningRunway = false
                };
                _segments.Add(fallback);
                _generatedEndX = fallback.endX;
                _generatedEndY = fallback.endY;
                OnDuneAdded?.Invoke(fallback);
                return;
            }

            _lastChunkIndex = chosenIndex;
            string id = string.IsNullOrEmpty(chunk.chunkId) ? chunk.name : chunk.chunkId;

            for (int i = 0; i < chunk.dunes.Length; i++)
            {
                var spec = chunk.dunes[i];
                float width = Mathf.Max(40f, spec.widthMeters);
                float riseW = width * 0.44f;
                float startY = _generatedEndY;
                // Keep valley elevations softly bounded around y = 0 so framing stays consistent.
                float endY = Mathf.Clamp(spec.valleyOffsetMeters, -8f, 12f);
                float crestY = Mathf.Max(startY, endY) + Mathf.Max(12f, spec.heightMeters * HeightScaleAt(WorldScale.ToTraveled(_generatedEndX)));

                var seg = new DuneSegment
                {
                    index = _nextDuneIndex++,
                    chunkId = id,
                    startX = _generatedEndX,
                    crestX = _generatedEndX + riseW,
                    endX = _generatedEndX + width,
                    startY = startY,
                    crestY = crestY,
                    endY = endY,
                    isCrackedRoofEligible = spec.isCrackedRoofEligible,
                    isOpeningRunway = false
                };

                _segments.Add(seg);
                _generatedEndX = seg.endX;
                _generatedEndY = seg.endY;
                OnDuneAdded?.Invoke(seg);
            }
        }

        private int PickChunkIndex()
        {
            if (_chunks.Length == 1) return 0;

            int candidate = _rng.Range(0, _chunks.Length);
            if (candidate == _lastChunkIndex)
            {
                int offset = _rng.Range(1, _chunks.Length);
                candidate = (_lastChunkIndex + offset) % _chunks.Length;
            }
            return candidate;
        }

        private DuneSegment FindSegment(float xMeters)
        {
            int low = 0;
            int high = _segments.Count - 1;
            while (low <= high)
            {
                int mid = (low + high) >> 1;
                var seg = _segments[mid];
                if (xMeters < seg.startX)
                {
                    high = mid - 1;
                }
                else if (xMeters > seg.endX)
                {
                    low = mid + 1;
                }
                else
                {
                    return seg;
                }
            }

            int clamped = Mathf.Clamp(low, 0, _segments.Count - 1);
            return _segments[clamped];
        }

        private static float EvaluateHeight(in DuneSegment seg, float x)
        {
            if (x <= seg.crestX)
            {
                float riseW = Mathf.Max(0.001f, seg.crestX - seg.startX);
                float t = Mathf.Clamp01((x - seg.startX) / riseW);
                return seg.startY + (seg.crestY - seg.startY) * 0.5f * (1f - Mathf.Cos(Mathf.PI * t));
            }
            else
            {
                float fallW = Mathf.Max(0.001f, seg.endX - seg.crestX);
                float t = Mathf.Clamp01((x - seg.crestX) / fallW);
                return seg.endY + (seg.crestY - seg.endY) * 0.5f * (1f + Mathf.Cos(Mathf.PI * t));
            }
        }

        private static float EvaluateSlope(in DuneSegment seg, float x)
        {
            if (x <= seg.crestX)
            {
                float riseW = Mathf.Max(0.001f, seg.crestX - seg.startX);
                float t = Mathf.Clamp01((x - seg.startX) / riseW);
                return (seg.crestY - seg.startY) * 0.5f * Mathf.PI * Mathf.Sin(Mathf.PI * t) / riseW;
            }
            else
            {
                float fallW = Mathf.Max(0.001f, seg.endX - seg.crestX);
                float t = Mathf.Clamp01((x - seg.crestX) / fallW);
                return -(seg.crestY - seg.endY) * 0.5f * Mathf.PI * Mathf.Sin(Mathf.PI * t) / fallW;
            }
        }
    }

    /// <summary>
    /// Scene wrapper owning the procedural DuneHeightfield and exposing dune creation events.
    /// </summary>
    public class DuneTerrainSystem : MonoBehaviour
    {
        [SerializeField] private DuneChunkConfig[] duneChunks;

        private readonly DuneHeightfield _heightfield = new DuneHeightfield();
        private bool _initialized;

        public DuneHeightfield Heightfield => _heightfield;
        public DuneChunkConfig[] DuneChunks => duneChunks;

        public event Action<DuneSegment> OnDuneAdded
        {
            add => _heightfield.OnDuneAdded += value;
            remove => _heightfield.OnDuneAdded -= value;
        }

        private void Awake()
        {
            if (!_initialized && duneChunks != null && duneChunks.Length > 0)
            {
                ResetTerrain(UnityGeneratorRng.Shared);
            }
        }

        public void SetChunks(DuneChunkConfig[] chunks)
        {
            duneChunks = chunks;
        }

        public void ResetTerrain(IGeneratorRng rng = null, float initialAheadMeters = 800f)
        {
            _initialized = true;
            _heightfield.Initialize(duneChunks, rng, initialAheadMeters);
        }

        public void EnsureGeneratedAhead(float worldX, float aheadMeters = 520f)
        {
            _heightfield.EnsureGeneratedAhead(worldX, aheadMeters);
        }

        public void PruneBehind(float minKeepX)
        {
            _heightfield.PruneBehind(minKeepX);
        }

        public float GetHeight(float xMeters) => _heightfield.GetHeight(xMeters);
        public float GetSlope(float xMeters) => _heightfield.GetSlope(xMeters);
        public float GetSlopeAngleDeg(float xMeters) => _heightfield.GetSlopeAngleDeg(xMeters);
    }
}
