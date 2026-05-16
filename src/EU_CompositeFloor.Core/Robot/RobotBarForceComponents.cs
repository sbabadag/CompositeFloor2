using System;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Picks the governing internal force component for a bar in its local coordinate system.
    /// Robot diagram "My Moment" corresponds to <see cref="IRobotBarForceData.MY"/> (N·mm).
    /// </summary>
    internal static class RobotBarForceComponents
    {
        /// <summary>
        /// Bending for envelope along the bar: always local MY (Robot "My Moment" diagram).
        /// Do not fall back to MX/MZ at supports where MY can be zero but MX is non-zero.
        /// </summary>
        public static double FloorBeamMomentMy(IRobotBarForceData forceData) =>
            forceData?.MY ?? 0.0;

        public static double FloorBeamShear(IRobotBarForceData forceData)
        {
            if (forceData == null)
            {
                return 0.0;
            }

            return DominantTransverseShear(forceData.FY, forceData.FZ);
        }

        public static double FloorBeamDeflectionUz(IRobotBarDeflectionData deflectionData) =>
            deflectionData?.UZ ?? 0.0;

        public static double DominantBendingMoment(IRobotBarForceData forceData)
        {
            if (forceData == null)
            {
                return 0.0;
            }

            return DominantBendingMoment(forceData.MX, forceData.MY, forceData.MZ);
        }

        /// <summary>
        /// Signed MY when present; otherwise largest |M| among MX/MY/MZ (non-floor members).
        /// </summary>
        internal static double DominantBendingMoment(double mx, double my, double mz)
        {
            if (Math.Abs(my) > 1e-9)
            {
                return my;
            }

            return SelectDominant(mx, my, mz);
        }

        public static double DominantShear(IRobotBarForceData forceData)
        {
            if (forceData == null)
            {
                return 0.0;
            }

            return DominantTransverseShear(forceData.FY, forceData.FZ);
        }

        /// <summary>
        /// Transverse shear (FY/FZ). FX is usually axial and must not govern floor-beam design.
        /// </summary>
        internal static double DominantTransverseShear(double fy, double fz) =>
            SelectDominant(0.0, fy, fz);

        public static double DominantDeflection(IRobotBarDeflectionData deflectionData)
        {
            if (deflectionData == null)
            {
                return 0.0;
            }

            // Gravity floors: vertical deflection is UZ in most RSA bar orientations.
            if (Math.Abs(deflectionData.UZ) > 1e-9)
            {
                return deflectionData.UZ;
            }

            return SelectDominant(deflectionData.UX, deflectionData.UY, deflectionData.UZ);
        }

        public static double DominantReactionMoment(IRobotReactionData reactionData)
        {
            if (reactionData == null)
            {
                return 0.0;
            }

            return SelectDominant(reactionData.MX, reactionData.MY, reactionData.MZ);
        }

        internal static double SelectDominant(double first, double second, double third)
        {
            if (Math.Abs(first) >= Math.Abs(second) && Math.Abs(first) >= Math.Abs(third))
            {
                return first;
            }

            if (Math.Abs(second) >= Math.Abs(third))
            {
                return second;
            }

            return third;
        }
    }
}
