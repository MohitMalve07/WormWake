using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Relic Config", fileName = "RelicConfig")]
    public class RelicConfig : ScriptableObject
    {
        public string relicId;
        public string displayName;
        public string category;
        public int shelfIndex;
        public int rarityTier;
        [TextArea] public string oneLineJoke;
        public int duplicateDewValue = 15;
    }
}
