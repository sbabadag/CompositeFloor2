using System;
using System.Collections.Generic;
using System.Linq;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Selects which RSA cases to envelope for results and design.
    /// </summary>
    internal static class RobotCaseResolver
    {
        /// <summary>
        /// For display / envelope preview: all cases when filter is All.
        /// </summary>
        public static List<RobotCaseInfo> ResolveForEnvelope(
            IReadOnlyList<RobotCaseInfo> all,
            string caseFilter)
        {
            return Resolve(all, caseFilter, preferCombinationsWhenAll: false);
        }

        /// <summary>
        /// Legacy API — design uses plugin combinations only; this excludes RSA combinations when filter is All.
        /// </summary>
        public static List<RobotCaseInfo> ResolveForDesign(
            IReadOnlyList<RobotCaseInfo> all,
            string caseFilter)
        {
            return Resolve(all, caseFilter, preferCombinationsWhenAll: false)
                .Where(c => c.Kind != RobotCaseKind.Combination)
                .ToList();
        }

        private static List<RobotCaseInfo> Resolve(
            IReadOnlyList<RobotCaseInfo> all,
            string caseFilter,
            bool preferCombinationsWhenAll)
        {
            var cases = all ?? Array.Empty<RobotCaseInfo>();
            if (cases.Count == 0)
            {
                return new List<RobotCaseInfo>();
            }

            if (!string.IsNullOrWhiteSpace(caseFilter) &&
                caseFilter.Equals(
                    CompositeFloorCombinationDefinition.PluginUlsFilterName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return new List<RobotCaseInfo>();
            }

            if (!string.IsNullOrWhiteSpace(caseFilter) &&
                !caseFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                var match = cases
                    .Where(c =>
                        string.Equals(c.Name, caseFilter, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrWhiteSpace(c.Name) &&
                         c.Name.IndexOf(caseFilter, StringComparison.OrdinalIgnoreCase) >= 0))
                    .ToList();

                return match.Count > 0 ? match : cases.Take(1).ToList();
            }

            if (preferCombinationsWhenAll)
            {
                var combinations = cases
                    .Where(c => c.Kind == RobotCaseKind.Combination)
                    .ToList();
                if (combinations.Count > 0)
                {
                    return combinations;
                }

                return cases
                    .Where(c => c.Kind == RobotCaseKind.LoadCase)
                    .ToList();
            }

            return cases.ToList();
        }
    }
}
