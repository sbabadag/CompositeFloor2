using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Design
{
    public static class EuropeanProfileClassifier
    {
        private static readonly Dictionary<EuropeanProfileFamily, Regex> FamilyPatterns =
            new Dictionary<EuropeanProfileFamily, Regex>
            {
                { EuropeanProfileFamily.IPE, new Regex(@"^IPE\s*\d+", RegexOptions.IgnoreCase | RegexOptions.Compiled) },
                { EuropeanProfileFamily.HEA, new Regex(@"^HEA\s*\d+", RegexOptions.IgnoreCase | RegexOptions.Compiled) },
                { EuropeanProfileFamily.HEB, new Regex(@"^HEB\s*\d+", RegexOptions.IgnoreCase | RegexOptions.Compiled) }
            };

        public static EuropeanProfileFamily? ClassifyProfile(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName))
            {
                return null;
            }

            var normalized = profileName.Trim();
            foreach (var pair in FamilyPatterns)
            {
                if (pair.Value.IsMatch(normalized))
                {
                    return pair.Key;
                }
            }

            return null;
        }

        public static bool IsAllowedEuropeanProfile(string profileName) =>
            ClassifyProfile(profileName).HasValue;
    }
}
