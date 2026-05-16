using System.Globalization;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Robot
{
    public static class RobotResultFormatter
    {
        private static readonly CultureInfo Eu = CultureInfo.GetCultureInfo("fr-FR");

        public static string ForceKn(double valueKn) => $"{valueKn:F0} kN";

        public static string MomentKnm(double valueKnm) => $"{valueKnm:F0} kN·m";

        public static string DeflectionMm(double valueMm) => $"{valueMm:F0} mm";

        public static string PositionM(double valueM) => $"{valueM.ToString("F2", Eu)} m";

        public static string LengthM(double valueM) => $"{valueM.ToString("F2", Eu)} m";
    }
}
