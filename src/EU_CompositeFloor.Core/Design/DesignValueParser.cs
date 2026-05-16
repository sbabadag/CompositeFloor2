using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EU_CompositeFloor.Core.Design
{
    public static class DesignValueParser
    {
        private static readonly Regex NumberRegex = new Regex(@"-?\d+([.,]\d+)?", RegexOptions.Compiled);

        public static double ParseLengthToMm(string text, double defaultMm = 6000.0)
        {
            var value = ParseFirstNumber(text);
            if (!value.HasValue)
            {
                return defaultMm;
            }

            if (text != null && text.IndexOf("m", StringComparison.OrdinalIgnoreCase) >= 0 &&
                text.IndexOf("mm", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return value.Value * 1000.0;
            }

            return value.Value;
        }

        public static double ParseForceToKn(string text, double defaultKn = 0.0)
        {
            var value = ParseFirstNumber(text);
            return value ?? defaultKn;
        }

        public static double ParseMomentToKnm(string text, double defaultKnm = 0.0)
        {
            var value = ParseFirstNumber(text);
            if (!value.HasValue)
            {
                return defaultKnm;
            }

            if (text != null &&
                (text.IndexOf("kN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 text.IndexOf("kNm", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return value.Value;
            }

            if (text != null &&
                (text.Contains("N·m") || text.Contains("Nm") || text.Contains("Nmm")))
            {
                return value.Value / 1000.0;
            }

            return value.Value;
        }

        public static double ParseStrengthMpa(string text, double defaultMpa = 275.0)
        {
            var value = ParseFirstNumber(text);
            return value ?? defaultMpa;
        }

        public static double? ParseFirstNumber(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var match = NumberRegex.Match(text);
            if (!match.Success)
            {
                return null;
            }

            var normalized = match.Value.Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                ? result
                : (double?)null;
        }

        public static MaterialProperties ParseMaterials(string steelGrade, string concreteGrade, double concreteStrengthMpa)
        {
            var steelFy = 275.0;
            if (!string.IsNullOrWhiteSpace(steelGrade))
            {
                var fy = ParseFirstNumber(steelGrade);
                if (fy.HasValue)
                {
                    steelFy = fy.Value;
                }
                else if (steelGrade.IndexOf("355", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    steelFy = 355.0;
                }
                else if (steelGrade.IndexOf("460", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    steelFy = 460.0;
                }
            }

            var fck = concreteStrengthMpa;
            if (!string.IsNullOrWhiteSpace(concreteGrade))
            {
                var match = Regex.Match(concreteGrade, @"C\s*(\d+)", RegexOptions.IgnoreCase);
                if (match.Success && int.TryParse(match.Groups[1].Value, out var parsed))
                {
                    fck = parsed;
                }
            }

            var fcd = fck / 1.5;
            var ecm = 22000.0 * Math.Pow(fck / 10.0, 0.3);

            return new MaterialProperties
            {
                SteelYieldStrengthMpa = steelFy,
                ConcreteCylinderStrengthMpa = fck,
                ConcreteDesignStrengthMpa = fcd,
                ConcreteModulusMpa = ecm
            };
        }
    }
}
