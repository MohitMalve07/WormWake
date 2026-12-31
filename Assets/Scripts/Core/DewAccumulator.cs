using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Float-retaining dew accumulator so fractional multipliers (Wake rates, board bonuses,
    /// daily bonuses) never lose or double-round sub-integer dew per event or tick.
    /// </summary>
    public struct DewAccumulator
    {
        private const double FloorEpsilon = 1e-6;
        private double _fraction;

        public float PendingFraction => (float)_fraction;

        public int Add(float baseAmount, float multiplier = 1f)
        {
            if (baseAmount <= 0f || multiplier <= 0f) return 0;
            _fraction += (double)baseAmount * multiplier;
            int whole = (int)System.Math.Floor(_fraction + FloorEpsilon);
            if (whole > 0)
            {
                _fraction -= whole;
                if (_fraction < 0.0) _fraction = 0.0;
            }
            return whole;
        }

        public void Reset()
        {
            _fraction = 0.0;
        }
    }
}
