using System;
using System.Collections.Generic;
using System.Linq;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Resolves RSA dead/live load cases for plugin G+Q combinations.
    /// </summary>
    public static class CompositeFloorCombinationResolver
    {
        public sealed class ResolvedCases
        {
            public RobotCaseInfo Permanent { get; set; }
            public RobotCaseInfo Variable { get; set; }
            public string Description { get; set; }
        }

        public static ResolvedCases Resolve(
            IReadOnlyList<RobotCaseInfo> allCases,
            IReadOnlyList<CompositeFloorLoadMapping> mappings,
            CompositeFloorCombinationDefinition definition)
        {
            if (allCases == null || allCases.Count == 0)
            {
                throw new RobotResultsException("No load cases found in the Robot model.");
            }

            var loadCases = allCases
                .Where(c => c.Kind == RobotCaseKind.LoadCase)
                .ToList();

            var permanent = ResolveMappedCase(loadCases, mappings, isPermanent: true)
                ?? AutoDetectPermanent(loadCases);
            var variable = ResolveMappedCase(loadCases, mappings, isPermanent: false)
                ?? AutoDetectVariable(loadCases);

            if (permanent == null && variable == null)
            {
                throw new RobotResultsException(
                    "Could not resolve dead/live load cases for the plugin combination. " +
                    "Map Dead (D) and Live (L) on Cases and combinations, or define DL1/LL1 in Robot.");
            }

            var def = definition ?? CompositeFloorCombinationDefinition.DefaultUls();
            var gName = permanent?.Name ?? "—";
            var qName = variable?.Name ?? "—";
            var desc = permanent != null && variable != null
                ? $"{def.GammaG:0.##}·{gName} + {def.GammaQ:0.##}·{qName}"
                : permanent != null
                    ? $"{def.GammaG:0.##}·{gName}"
                    : $"{def.GammaQ:0.##}·{qName}";

            return new ResolvedCases
            {
                Permanent = permanent,
                Variable = variable,
                Description = desc
            };
        }

        private static RobotCaseInfo ResolveMappedCase(
            IList<RobotCaseInfo> loadCases,
            IReadOnlyList<CompositeFloorLoadMapping> mappings,
            bool isPermanent)
        {
            if (mappings == null || mappings.Count == 0)
            {
                return null;
            }

            foreach (var map in mappings)
            {
                if (!MatchesNature(map, isPermanent))
                {
                    continue;
                }

                var rsaName = map.RsaLoadCase?.Trim();
                if (string.IsNullOrEmpty(rsaName))
                {
                    continue;
                }

                var match = loadCases.FirstOrDefault(c =>
                    string.Equals(c.Name, rsaName, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        private static bool MatchesNature(CompositeFloorLoadMapping map, bool isPermanent)
        {
            var nature = (map.Nature ?? string.Empty).ToUpperInvariant();
            var name = (map.Name ?? string.Empty).ToUpperInvariant();

            if (isPermanent)
            {
                return nature.Contains("DEAD") ||
                       nature.Contains("PERMANENT") ||
                       name.Contains("DEAD") ||
                       name.Contains("(D)");
            }

            return nature.Contains("LIVE") ||
                   nature.Contains("VARIABLE") ||
                   nature.Contains("IMPOSED") ||
                   name.Contains("LIVE") ||
                   name.Contains("(L)");
        }

        private static RobotCaseInfo AutoDetectPermanent(IList<RobotCaseInfo> loadCases) =>
            loadCases.FirstOrDefault(c => NameLooksPermanent(c.Name));

        private static RobotCaseInfo AutoDetectVariable(IList<RobotCaseInfo> loadCases) =>
            loadCases.FirstOrDefault(c => NameLooksVariable(c.Name));

        private static bool NameLooksPermanent(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            var u = name.ToUpperInvariant();
            if (u.Contains("LIVE") || u.Contains("LL") || u.Contains("SNOW") || u.Contains("WIND") || u.Contains("SEISM"))
            {
                return false;
            }

            return u.Contains("DL") || u.Contains("DEAD") || u.Contains("G") || u.Contains("PERM") || u.Contains("SW");
        }

        private static bool NameLooksVariable(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            var u = name.ToUpperInvariant();
            return u.Contains("LL") || u.Contains("LIVE") || u.Contains("IMPOSED") || u.Contains("VAR");
        }
    }
}
