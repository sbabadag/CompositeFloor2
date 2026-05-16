using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Identifies bars marked for composite floor design via RSA member type labels.
    /// </summary>
    internal static class RobotCompositeMemberMarker
    {
        public const string CompositeMemberTypeName = "composite";
        public const string NervurMemberTypeName = "nervur";

        private static readonly string[] DesignMemberTypeNames =
        {
            CompositeMemberTypeName,
            NervurMemberTypeName
        };

        private static readonly Regex NervurToken =
            new Regex(@"\bnervur\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex CompositeToken =
            new Regex(@"\bcomposite\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        public static bool IsMarked(string memberTypeLabelName, string barName = null)
        {
            return IsMarkedCore(memberTypeLabelName) || IsMarkedCore(barName);
        }

        public static bool IsMarked(ResolvedMemberType memberType)
        {
            if (memberType == null)
            {
                return false;
            }

            foreach (var name in memberType.AllNames())
            {
                if (IsMarkedCore(name))
                {
                    return true;
                }
            }

            return false;
        }

        public static string DescribeAcceptedTypes() =>
            string.Join("', '", DesignMemberTypeNames);

        private static bool IsMarkedCore(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            var trimmed = value.Trim();
            foreach (var designName in DesignMemberTypeNames)
            {
                if (trimmed.Equals(designName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return NervurToken.IsMatch(trimmed) || CompositeToken.IsMatch(trimmed);
        }
    }
}
