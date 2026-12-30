using System;
using UnityEngine;

namespace WormWake
{
    public enum MabelBossPhase
    {
        Inactive,
        Active,
        Befriended
    }

    /// <summary>
    /// Pure C# simulation for Boss 3: Mabel Herself (12,000 m, GDD p. 9).
    /// Ride her back across 3 Worm Rides and pull out her 3 old magenta thorns (1 per ride).
    /// Pulling the 3rd thorn triggers the Friend Twist Ending (sunrise + Museum Thorn Wing + desert loop).
    /// </summary>
    public class MabelBossSimulation
    {
        public const int RequiredThorns = 3;

        public MabelBossPhase Phase { get; private set; } = MabelBossPhase.Inactive;
        public int ThornsPulled { get; private set; }
        public int ThornsRemaining => Mathf.Max(0, RequiredThorns - ThornsPulled);
        public bool IsActive => Phase == MabelBossPhase.Active;
        public float HealthNormalized => 1f - Mathf.Clamp01(ThornsPulled / (float)RequiredThorns);
        public bool ThornPulledThisRide { get; private set; }

        public event Action<int, int> OnThornPulled;
        public event Action OnMabelBefriended;

        public void Reset()
        {
            Phase = MabelBossPhase.Inactive;
            ThornsPulled = 0;
            ThornPulledThisRide = false;
        }

        public void StartEncounter()
        {
            Phase = MabelBossPhase.Active;
            ThornsPulled = 0;
            ThornPulledThisRide = false;
        }

        public void NotifyWormRideStarted()
        {
            ThornPulledThisRide = false;
        }

        public bool TryPullThornDuringWormRide()
        {
            if (!IsActive || ThornPulledThisRide) return false;
            ThornPulledThisRide = true;
            ThornsPulled = Mathf.Min(RequiredThorns, ThornsPulled + 1);
            OnThornPulled?.Invoke(ThornsPulled, RequiredThorns);

            if (ThornsPulled >= RequiredThorns)
            {
                Phase = MabelBossPhase.Befriended;
                OnMabelBefriended?.Invoke();
            }
            return true;
        }
    }
}
