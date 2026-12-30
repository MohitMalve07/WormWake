using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Kite Config", fileName = "KiteConfig")]
    public class KiteConfig : ScriptableObject
    {
        public KiteType kiteType;
        public string displayName;
        [TextArea] public string description;
        public string unlockShelfId;
    }
}
