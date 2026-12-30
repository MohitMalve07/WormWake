using UnityEngine;

namespace WormWake
{
    public enum BountyGoalType
    {
        DistanceMeters,
        CleanLandings,
        Slams,
        DewInRun,
        RelicsSaved,
        DentalWorks,
        Threaders,
        SecondsInTeeth,
        ReachGale,
        SlamChain
    }

    [CreateAssetMenu(menuName = "WormWake/Bounty Config", fileName = "BountyConfig")]
    public class BountyConfig : ScriptableObject
    {
        public string bountyId;
        public string description;
        public BountyGoalType goalType;
        public bool isStyleBounty;
        public int targetCount = 1;
        public int dewReward = 50;
        public int minBestDistance;
    }
}
