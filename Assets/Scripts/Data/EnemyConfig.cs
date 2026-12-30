using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Enemy Config", fileName = "EnemyConfig")]
    public class EnemyConfig : ScriptableObject
    {
        public EnemyType enemyType;
        public string displayName;
        public Vector2Int pixelSize;
        public bool canBeSlammed = true;
        public float warningFlashSeconds = 0.3f;
        public float hitSquashRatio = 0.25f;
        public int dewStealAmount;
        public int slamBonusDew;
        public int damageCanteens = 1;
    }
}
