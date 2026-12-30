using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Museum Shelf Config", fileName = "MuseumShelfConfig")]
    public class MuseumShelfConfig : ScriptableObject
    {
        public string shelfId;
        public string title;
        public RelicConfig[] relics;
        public string rewardDescription;
        public string rewardId;
        public int completionDewBonus = 100;
        public string townPropId;
    }
}
