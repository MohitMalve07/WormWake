using System;
using UnityEngine;

namespace WormWake
{
    [Serializable]
    public struct DuneSpec
    {
        public float widthMeters;
        public float heightMeters;
        public float valleyOffsetMeters;
        public bool isCrackedRoofEligible;
    }

    [CreateAssetMenu(menuName = "WormWake/Dune Chunk Config", fileName = "DuneChunkConfig")]
    public class DuneChunkConfig : ScriptableObject
    {
        public string chunkId;
        public DuneSpec[] dunes;
    }
}
