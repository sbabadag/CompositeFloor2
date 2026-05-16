using System;

namespace EU_CompositeFloor.Core.Robot
{
    public static class RobotLoadUnits
    {
        /// <summary>
        /// Robot bar line loads are typically entered in kN/m; older models may use N/m.
        /// </summary>
        public static double ToLineLoadKnPerM(double raw)
        {
            if (Math.Abs(raw) > 500.0)
            {
                return raw / 1000.0;
            }

            return raw;
        }

        /// <summary>
        /// Uniform surface loads are typically kN/m²; values above ~50 are treated as N/m².
        /// </summary>
        public static double ToPressureKnM2(double raw)
        {
            if (Math.Abs(raw) > 50.0)
            {
                return raw / 1000.0;
            }

            return raw;
        }
    }
}
