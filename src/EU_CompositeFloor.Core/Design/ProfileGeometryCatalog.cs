using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Design
{
    /// <summary>
    /// European IPE / HEA / HEB section property catalog with estimation fallback.
    /// Dimensions per EN 10365 typical values (mm, mm², mm⁴, mm³).
    /// </summary>
    public static class ProfileGeometryCatalog
    {
        private static readonly Regex ProfileNumberRegex = new Regex(@"\d+", RegexOptions.Compiled);

        private static readonly Dictionary<string, SteelSectionGeometry> Catalog =
            new Dictionary<string, SteelSectionGeometry>(StringComparer.OrdinalIgnoreCase)
            {
                // IPE
                ["IPE200"] = Geo("IPE200", 200, 100, 5.6, 8.5, 2858, 19430000, 221400),
                ["IPE220"] = Geo("IPE220", 220, 110, 5.9, 9.2, 2840, 27700000, 269000),
                ["IPE240"] = Geo("IPE240", 240, 120, 6.2, 9.8, 3190, 38900000, 334000),
                ["IPE270"] = Geo("IPE270", 270, 135, 6.6, 10.2, 3640, 57900000, 430000),
                ["IPE300"] = Geo("IPE300", 300, 150, 7.1, 10.7, 5381, 83610000, 628400),
                ["IPE330"] = Geo("IPE330", 330, 160, 7.5, 11.5, 6250, 117700000, 713000),
                ["IPE360"] = Geo("IPE360", 360, 170, 8.0, 12.7, 7273, 162700000, 1019000),
                ["IPE400"] = Geo("IPE400", 400, 180, 8.6, 13.5, 8446, 231300000, 1313000),
                ["IPE450"] = Geo("IPE450", 450, 190, 9.4, 14.6, 9882, 337400000, 1702000),
                ["IPE500"] = Geo("IPE500", 500, 200, 10.2, 16.0, 11550, 482000000, 2194000),
                ["IPE600"] = Geo("IPE600", 600, 220, 12.0, 19.0, 15600, 920800000, 3512000),
                // HEA
                ["HEA200"] = Geo("HEA200", 190, 200, 6.5, 10.0, 5383, 36920000, 429500),
                ["HEA300"] = Geo("HEA300", 290, 300, 8.5, 14.0, 11250, 182600000, 1386000),
                ["HEA400"] = Geo("HEA400", 390, 300, 11.5, 19.0, 15900, 450700000, 2567000),
                ["HEA500"] = Geo("HEA500", 490, 300, 12.0, 23.0, 19750, 869800000, 4285000),
                ["HEA600"] = Geo("HEA600", 590, 300, 13.0, 25.0, 22640, 1412000000, 6241000),
                // HEB
                ["HEB200"] = Geo("HEB200", 200, 200, 9.0, 15.0, 7810, 66680000, 769300),
                ["HEB300"] = Geo("HEB300", 300, 300, 11.0, 19.0, 14910, 251700000, 1920000),
                ["HEB400"] = Geo("HEB400", 400, 300, 13.5, 24.0, 19800, 576800000, 3279000),
                ["HEB500"] = Geo("HEB500", 500, 300, 14.0, 28.0, 23900, 1072000000, 4810000),
                ["HEB600"] = Geo("HEB600", 600, 300, 14.5, 30.0, 27000, 1710000000, 6421000)
            };

        public static IEnumerable<string> GetCatalogProfileNames() => Catalog.Keys;

        public static SteelSectionGeometry Resolve(string profileName, EuropeanProfileFamily? familyHint = null)
        {
            var key = NormalizeKey(profileName);
            if (!string.IsNullOrEmpty(key) && Catalog.TryGetValue(key, out var exact))
            {
                return Clone(exact, profileName);
            }

            var family = familyHint ?? EuropeanProfileClassifier.ClassifyProfile(profileName);
            var serial = ExtractSerialSize(profileName);
            if (family.HasValue && serial > 0)
            {
                var estimatedKey = $"{family.Value}{serial}";
                if (Catalog.TryGetValue(estimatedKey, out var near))
                {
                    return Clone(near, profileName);
                }

                return Estimate(family.Value, serial, profileName);
            }

            return Geo(profileName ?? "UNKNOWN", 300, 150, 8, 12, 8000, 100000000, 800000);
        }

        private static SteelSectionGeometry Estimate(EuropeanProfileFamily family, int serial, string name)
        {
            switch (family)
            {
                case EuropeanProfileFamily.IPE:
                    return Geo(name, serial, serial * 0.42, serial * 0.021, serial * 0.032,
                        serial * serial * 0.048, serial * serial * serial * 740, serial * serial * 3.8);
                case EuropeanProfileFamily.HEA:
                    return Geo(name, serial * 0.97, serial * 1.0, serial * 0.028, serial * 0.042,
                        serial * serial * 0.053, serial * serial * serial * 870, serial * serial * 4.4);
                case EuropeanProfileFamily.HEB:
                    return Geo(name, serial, serial * 1.0, serial * 0.038, serial * 0.065,
                        serial * serial * 0.078, serial * serial * serial * 950, serial * serial * 5.2);
                default:
                    return Geo(name, serial, serial * 0.5, serial * 0.025, serial * 0.04,
                        serial * serial * 0.05, serial * serial * serial * 800, serial * serial * 4.0);
            }
        }

        private static SteelSectionGeometry Geo(
            string name, double h, double b, double tw, double tf,
            double areaMm2, double inertiaYMm4, double plasticModulusYMm3)
        {
            return new SteelSectionGeometry
            {
                Name = name,
                HeightMm = h,
                FlangeWidthMm = b,
                WebThicknessMm = tw,
                FlangeThicknessMm = tf,
                AreaMm2 = areaMm2,
                InertiaYMm4 = inertiaYMm4,
                PlasticModulusYMm3 = plasticModulusYMm3,
                ElasticModulusYMm3 = plasticModulusYMm3 * 0.9
            };
        }

        private static SteelSectionGeometry Clone(SteelSectionGeometry source, string displayName)
        {
            return new SteelSectionGeometry
            {
                Name = displayName ?? source.Name,
                HeightMm = source.HeightMm,
                FlangeWidthMm = source.FlangeWidthMm,
                WebThicknessMm = source.WebThicknessMm,
                FlangeThicknessMm = source.FlangeThicknessMm,
                AreaMm2 = source.AreaMm2,
                InertiaYMm4 = source.InertiaYMm4,
                PlasticModulusYMm3 = source.PlasticModulusYMm3,
                ElasticModulusYMm3 = source.ElasticModulusYMm3
            };
        }

        private static string NormalizeKey(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName))
            {
                return string.Empty;
            }

            return Regex.Replace(profileName.Trim(), @"\s+", string.Empty).ToUpperInvariant();
        }

        private static int ExtractSerialSize(string profileName)
        {
            var match = ProfileNumberRegex.Match(profileName ?? string.Empty);
            return match.Success && int.TryParse(match.Value, out var size) ? size : 0;
        }
    }
}
