using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Conversion helpers between WormWake gameplay meters (1 m = 1 virtual px on 216x384)
    /// and Unity world units (16 pixels per unit).
    /// </summary>
    public static class WorldScale
    {
        public const float PixelsPerUnit = 16f;
        public const float UnitsPerMeter = 1f / PixelsPerUnit;
        public const float RefWidthMeters = 216f;
        public const float RefHeightMeters = 384f;
        /// <summary>Screens that are no whole multiple of 216 px show a little more world, up to this. Wider ones get side bars.</summary>
        public const float MaxViewWidthMeters = 260f;

        /// <summary>
        /// Traveled meters counted per world meter ridden. Everything the player reads or that waits for a distance
        /// (counter, records, oases, regions, bosses, difficulty, Mabel's visits) goes through <see cref="ToTraveled"/>.
        /// Physics and everything on screen stay in world meters.
        /// </summary>
        public const float TraveledPerWorldMeter = 0.6f;

        public static float ToTraveled(float worldX) => worldX * TraveledPerWorldMeter;

        public static float TraveledToWorldX(float traveledMeters) => traveledMeters / TraveledPerWorldMeter;

        public static int TraveledMeters(float worldX) => Mathf.Max(0, Mathf.RoundToInt(ToTraveled(worldX)));

        public static float MetersToUnits(float meters) => meters * UnitsPerMeter;

        public static float UnitsToMeters(float units) => units * PixelsPerUnit;

        public static Vector3 MetersToWorld(float xMeters, float yMeters, float z = 0f)
        {
            return new Vector3(xMeters * UnitsPerMeter, yMeters * UnitsPerMeter, z);
        }

        public static float SnapMetersToPixel(float meters) => Mathf.Round(meters);

        public static float SnapUnitsToPixel(float units)
        {
            return Mathf.Round(units * PixelsPerUnit) * UnitsPerMeter;
        }
    }
}
