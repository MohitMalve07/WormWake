using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Board Config", fileName = "BoardConfig")]
    public class BoardConfig : ScriptableObject
    {
        public BoardType boardType;
        public string displayName;
        [TextArea] public string description;
        public float gravityScale = 1f;
        public float slamPowerScale = 1f;
        public float speedAccelScale = 1f;
        public float cleanBonusMultiplier = 1f;
        public float cleanAngleDeltaDeg;
        public float teethDistanceOverrideMeters;
        public int startingCanteensDelta;
        public int maxCanteensCap;
        public string unlockDescription;
    }
}
