using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Boss Config", fileName = "BossConfig")]
    public class BossConfig : ScriptableObject
    {
        public BossType bossType;
        public string displayName;
        public int triggerDistanceMeters;
        public int requiredHits = 4;
        public float warningFlashSeconds = 0.5f;
        public float hitSquashRatio = 0.05f;
        public Vector2Int pixelSize;
    }
}
