using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Region Config", fileName = "RegionConfig")]
    public class RegionConfig : ScriptableObject
    {
        public RegionId regionId;
        public string displayName;
        public int startDistanceMeters;

        [Header("Sky Bands (Top to Bottom)")]
        public MirageColor[] skyBands = new MirageColor[4];

        [Header("Sand Layers (Top Edge to Deepest)")]
        public MirageColor[] sandLayers = new MirageColor[5];

        [Header("Parallax & Atmosphere")]
        public MirageColor farMesaColor;
        public MirageColor nearMesaColor;
        public MirageColor driftingSpeckColor;

        [Header("Region Rules")]
        public bool isSlickSalt;
        public bool hasDualRoads;
        public bool hasThermalVents;

        [Header("Featured Enemies")]
        public EnemyType[] featuredEnemies;
    }
}
