namespace WormWake
{
    /// <summary>
    /// Contract for Mabel's moving arch surface so Tavi's surfing physics remain decoupled
    /// from Mabel's visuals and easily unit-tested in EditMode.
    /// </summary>
    public interface IMabelArchSurface
    {
        bool IsArchRideable { get; }
        bool HasDiveTimerExpired { get; }
        float RideTimeRemaining { get; }
        float RideDuration { get; }
        float ArchStartX { get; }
        float ArchEndX { get; }
        float ArchPeakY { get; }

        bool TrySampleArch(float worldX, out float archY, out float archSlope);
        void NotifyTaviLandedOnArch();
        void NotifyTaviExitedSafely();
        void NotifyTaviFailedDive();
    }
}
