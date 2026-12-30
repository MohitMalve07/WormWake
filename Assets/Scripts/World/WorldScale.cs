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
