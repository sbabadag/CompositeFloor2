using System;
using System.Collections.Generic;
using EU_CompositeFloor.Core.Com;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Maps structural bar numbers to RSA dimensioning member type names (e.g. NERVUR).
    /// </summary>
    internal sealed class RobotDimBarMemberIndex
    {
        private readonly Dictionary<int, string> _barToTypeName;

        public RobotDimBarMemberIndex(Dictionary<int, string> barToTypeName)
        {
            _barToTypeName = barToTypeName ?? new Dictionary<int, string>();
        }

        public static RobotDimBarMemberIndex Build(
            IRDimMembers dimMembers,
            IRobotBarServer barsServer,
            ComScope scope)
        {
            var map = new Dictionary<int, string>();
            if (dimMembers == null || barsServer == null || dimMembers.Count <= 0)
            {
                return new RobotDimBarMemberIndex(map);
            }

            var membersByKey = IndexDimMemberNames(dimMembers);
            var definitionNames = IndexDefinitionNames(dimMembers.DefDataService as IRDimMembDefDataSrv);

            IRobotNumbersArray allBars = null;
            try
            {
                allBars = barsServer.GetAll() as IRobotNumbersArray;
                if (allBars == null || allBars.Count == 0)
                {
                    return new RobotDimBarMemberIndex(map);
                }

                scope.Track(allBars);

                for (var i = 1; i <= allBars.Count; i++)
                {
                    var barNumber = allBars.Get(i);
                    IRobotBar bar = null;
                    try
                    {
                        bar = barsServer.Get(barNumber) as IRobotBar;
                        if (bar == null)
                        {
                            continue;
                        }

                        var typeName = ResolveBarMemberTypeName(
                            bar,
                            barNumber,
                            dimMembers,
                            membersByKey,
                            definitionNames);
                        if (!string.IsNullOrWhiteSpace(typeName))
                        {
                            map[barNumber] = typeName;
                        }
                    }
                    finally
                    {
                        ComReleaseHelper.Release(bar);
                    }
                }
            }
            finally
            {
                ComReleaseHelper.Release(allBars);
            }

            return new RobotDimBarMemberIndex(map);
        }

        public bool TryGetMemberTypeName(int barNumber, out string memberTypeName)
        {
            return _barToTypeName.TryGetValue(barNumber, out memberTypeName);
        }

        private static Dictionary<int, string> IndexDimMemberNames(IRDimMembers dimMembers)
        {
            var membersByKey = new Dictionary<int, string>();
            for (var index = 1; index <= dimMembers.Count; index++)
            {
                IRDimMember member = null;
                try
                {
                    member = dimMembers.Get(index) as IRDimMember;
                    if (member == null)
                    {
                        continue;
                    }

                    var typeName = DescribeDimMember(member, null);
                    if (string.IsNullOrWhiteSpace(typeName))
                    {
                        continue;
                    }

                    membersByKey[index] = typeName;
                    if (member.UsrNo > 0)
                    {
                        membersByKey[member.UsrNo] = typeName;
                    }
                }
                catch
                {
                    // Skip invalid dim member entries.
                }
                finally
                {
                    ComReleaseHelper.Release(member);
                }
            }

            return membersByKey;
        }

        private static HashSet<string> IndexDefinitionNames(IRDimMembDefDataSrv defDataService)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (defDataService == null || defDataService.Count <= 0)
            {
                return names;
            }

            for (var i = 1; i <= defDataService.Count; i++)
            {
                try
                {
                    var name = defDataService.Name(i);
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        names.Add(name.Trim());
                    }
                }
                catch
                {
                    // Skip invalid definition index.
                }
            }

            return names;
        }

        private static string ResolveBarMemberTypeName(
            IRobotBar bar,
            int barNumber,
            IRDimMembers dimMembers,
            IReadOnlyDictionary<int, string> membersByKey,
            HashSet<string> definitionNames)
        {
            var candidates = new List<int>();

            try
            {
                var byBar = dimMembers.GetUserNo(barNumber);
                if (byBar > 0)
                {
                    candidates.Add(byBar);
                }
            }
            catch
            {
                // Bar-number lookup not supported in this model.
            }

            if (bar.UserId > 0)
            {
                candidates.Add(bar.UserId);
            }

            candidates.Add(barNumber);

            foreach (var key in candidates)
            {
                if (membersByKey.TryGetValue(key, out var typeName))
                {
                    return typeName;
                }

                IRDimMember direct = null;
                try
                {
                    direct = dimMembers.Get(key) as IRDimMember;
                    typeName = DescribeDimMember(direct, definitionNames);
                    if (!string.IsNullOrWhiteSpace(typeName))
                    {
                        return typeName;
                    }
                }
                catch
                {
                    // Try next key.
                }
                finally
                {
                    ComReleaseHelper.Release(direct);
                }
            }

            return string.Empty;
        }

        private static string DescribeDimMember(IRDimMember member, HashSet<string> definitionNames)
        {
            if (member == null)
            {
                return string.Empty;
            }

            var defDataName = member.DefDataName?.Trim();
            if (!string.IsNullOrWhiteSpace(defDataName))
            {
                return defDataName;
            }

            var name = member.Name?.Trim();
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (definitionNames == null || definitionNames.Count == 0 || definitionNames.Contains(name))
                {
                    return name;
                }
            }

            return name ?? string.Empty;
        }
    }
}
