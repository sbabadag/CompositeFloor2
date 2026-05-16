using System;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Converts Robot bar force/deflection components to design units.
    /// RSA reports bar moments in N·m (help) or N·mm (some API builds); this class auto-detects the scale.
    /// </summary>
    public static class RobotResultUnits
    {
        /// <summary>Shear force component (N) → kN.</summary>
        public static double ToShearKn(double forceNewtons)
        {
            return Math.Abs(forceNewtons) < 1e-9 ? 0.0 : forceNewtons / 1000.0;
        }

        /// <summary>Bending moment (Robot MY/MX/MZ) → kN·m.</summary>
        public static double ToMomentKnm(double robotMoment)
        {
            var abs = Math.Abs(robotMoment);
            if (abs < 1e-9)
            {
                return 0.0;
            }

            // Large values: legacy SDK samples and some builds use N·mm (e.g. 16.34 kN·m → 16_340_000).
            if (abs >= 1_000_000.0)
            {
                return robotMoment / 1e6;
            }

            // Typical RSA bar diagrams: N·m (e.g. 8.82 kN·m → 8820, 284 kN·m → 284_000).
            if (abs >= 50.0)
            {
                return robotMoment / 1000.0;
            }

            // Already in kN·m.
            return robotMoment;
        }

        /// <summary>
        /// Bar deflections are usually in metres; values already in millimetres are passed through.
        /// </summary>
        public static double ToDeflectionMm(double robotDeflection)
        {
            if (Math.Abs(robotDeflection) < 1e-9)
            {
                return 0.0;
            }

            return Math.Abs(robotDeflection) <= 0.5 ? robotDeflection * 1000.0 : robotDeflection;
        }
    }
}
