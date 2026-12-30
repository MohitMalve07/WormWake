using UnityEngine;

namespace WormWake
{
    [CreateAssetMenu(menuName = "WormWake/Bounty Config", fileName = "BountyConfig")]
    public class BountyConfig : ScriptableObject
    {
        public string bountyId;
        public string description;
        public bool isStyleBounty;
        public int targetCount = 1;
        public int dewReward = 50;
        public int minBestDistance;
    }
}
