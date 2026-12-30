using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Upgrade Config", fileName = "UpgradeConfig")]
    public class UpgradeConfig : ScriptableObject
    {
        public UpgradeType upgradeType;
        public string displayName;
        public int maxLevel = 3;
        public int baseCost = 80;
        public float costMultiplier = 2f;
        public float bonusPerLevel = 1f;
        public bool unlockedAtStart;
        public string unlockDescription;

        public int GetCostForNextLevel(int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= maxLevel) return -1;
            return Mathf.RoundToInt(baseCost * Mathf.Pow(costMultiplier, currentLevel));
        }
    }
}
