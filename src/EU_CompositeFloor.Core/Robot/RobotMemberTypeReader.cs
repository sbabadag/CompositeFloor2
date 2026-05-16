using System;
using System.Collections.Generic;
using EU_CompositeFloor.Core.Com;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Resolves RSA member type from DimServer, member type labels, and all bar labels.
    /// </summary>
    internal sealed class RobotMemberTypeReader
    {
        private readonly Dictionary<string, ResolvedMemberType> _byLabelKey;
        private readonly RobotDimBarMemberIndex _dimBarIndex;

        private RobotMemberTypeReader(
            Dictionary<string, ResolvedMemberType> byLabelKey,
            RobotDimBarMemberIndex dimBarIndex)
        {
            _byLabelKey = byLabelKey ?? new Dictionary<string, ResolvedMemberType>(StringComparer.OrdinalIgnoreCase);
            _dimBarIndex = dimBarIndex ?? new RobotDimBarMemberIndex(new Dictionary<int, string>());
        }

        public static RobotMemberTypeReader Build(
            IRobotLabelServer labelsServer,
            IRDimMembers dimMembers,
            IRobotBarServer barsServer,
            ComScope scope)
        {
            var index = new Dictionary<string, ResolvedMemberType>(StringComparer.OrdinalIgnoreCase);
            IndexMemberTypeLabels(labelsServer, scope, index);
            IndexDimMemberDefinitions(dimMembers, index);

            var dimBarIndex = RobotDimBarMemberIndex.Build(dimMembers, barsServer, scope);
            return new RobotMemberTypeReader(index, dimBarIndex);
        }

        public ResolvedMemberType Resolve(
            IRobotBar bar,
            int barNumber,
            IRobotLabelServer labelsServer,
            IRDimMembers dimMembers)
        {
            if (bar == null)
            {
                return ResolvedMemberType.Empty;
            }

            var resolved = ResolvedMemberType.Empty;

            if (_dimBarIndex.TryGetMemberTypeName(barNumber, out var dimTypeName))
            {
                resolved = resolved.WithDefinitionName(dimTypeName);
            }

            resolved = resolved.Merge(ResolveDimMemberName(bar, barNumber, dimMembers));
            resolved = resolved.Merge(ResolveMemberTypeLabel(bar, labelsServer));
            resolved = resolved.Merge(ResolveAnyBarLabels(bar, labelsServer));
            return resolved.Merge(ResolvedMemberType.FromBarName(bar.Name));
        }

        private ResolvedMemberType ResolveDimMemberName(IRobotBar bar, int barNumber, IRDimMembers dimMembers)
        {
            if (dimMembers == null)
            {
                return ResolvedMemberType.Empty;
            }

            var resolved = ResolvedMemberType.Empty;
            var dimMemberName = TryResolveDimMemberName(bar, barNumber, dimMembers);
            if (!string.IsNullOrWhiteSpace(dimMemberName))
            {
                resolved = resolved.WithDefinitionName(dimMemberName);
            }

            return resolved;
        }

        private ResolvedMemberType ResolveMemberTypeLabel(IRobotBar bar, IRobotLabelServer labelsServer)
        {
            var resolved = ResolvedMemberType.Empty;
            var assignedKey = SafeGetLabelName(bar);

            if (!string.IsNullOrWhiteSpace(assignedKey))
            {
                resolved = resolved.Merge(Lookup(assignedKey));
            }

            IRobotLabel label = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(assignedKey) && labelsServer != null)
                {
                    label = labelsServer.Get(IRobotLabelType.I_LT_MEMBER_TYPE, assignedKey) as IRobotLabel;
                }

                label = label ?? bar.GetLabel(IRobotLabelType.I_LT_MEMBER_TYPE) as IRobotLabel;
                if (label != null)
                {
                    var key = string.IsNullOrWhiteSpace(assignedKey)
                        ? label.Name?.Trim() ?? string.Empty
                        : assignedKey;
                    resolved = resolved.Merge(ExtractFromLabel(label, key));
                }
            }
            catch
            {
                // Label not assigned on this bar.
            }
            finally
            {
                ComReleaseHelper.Release(label);
            }

            if (labelsServer != null)
            {
                foreach (var labelKey in _byLabelKey.Keys)
                {
                    try
                    {
                        if (labelsServer.Exist(IRobotLabelType.I_LT_MEMBER_TYPE, labelKey) == 0)
                        {
                            continue;
                        }

                        if (bar.HasLabel(IRobotLabelType.I_LT_MEMBER_TYPE) != 0 &&
                            string.Equals(SafeGetLabelName(bar), labelKey, StringComparison.OrdinalIgnoreCase))
                        {
                            resolved = resolved.Merge(Lookup(labelKey));
                        }
                    }
                    catch
                    {
                        // Ignore per-label failures.
                    }
                }
            }

            return resolved;
        }

        private static ResolvedMemberType ResolveAnyBarLabels(IRobotBar bar, IRobotLabelServer labelsServer)
        {
            var resolved = ResolvedMemberType.Empty;
            if (bar == null)
            {
                return resolved;
            }

            foreach (IRobotLabelType labelType in Enum.GetValues(typeof(IRobotLabelType)))
            {
                if (labelType == IRobotLabelType.I_LT_COUNT || labelType == IRobotLabelType.I_LT_UNKNOWN)
                {
                    continue;
                }

                try
                {
                    if (bar.HasLabel(labelType) == 0)
                    {
                        continue;
                    }

                    var labelName = bar.GetLabelName(labelType);
                    if (!string.IsNullOrWhiteSpace(labelName))
                    {
                        resolved = resolved.Merge(ResolvedMemberType.FromLabelKey(labelName.Trim()));
                    }

                    if (labelType == IRobotLabelType.I_LT_MEMBER_TYPE)
                    {
                        continue;
                    }

                    IRobotLabel label = null;
                    try
                    {
                        label = bar.GetLabel(labelType) as IRobotLabel;
                        if (label?.Data is IRDimMemberType dimMemberType &&
                            !string.IsNullOrWhiteSpace(dimMemberType.Name))
                        {
                            resolved = resolved.WithDefinitionName(dimMemberType.Name.Trim());
                        }
                        else if (!string.IsNullOrWhiteSpace(label?.Name))
                        {
                            resolved = resolved.WithName(label.Name.Trim());
                        }
                    }
                    finally
                    {
                        ComReleaseHelper.Release(label);
                    }
                }
                catch
                {
                    // Skip unsupported label types for this bar.
                }
            }

            return resolved;
        }

        private static void IndexMemberTypeLabels(
            IRobotLabelServer labelsServer,
            ComScope scope,
            IDictionary<string, ResolvedMemberType> index)
        {
            if (labelsServer == null)
            {
                return;
            }

            IRobotNamesArray names = null;
            try
            {
                names = labelsServer.GetAvailableNames(IRobotLabelType.I_LT_MEMBER_TYPE) as IRobotNamesArray;
                if (names == null || names.Count == 0)
                {
                    return;
                }

                scope.Track(names);

                for (var i = 1; i <= names.Count; i++)
                {
                    var labelKey = names.Get(i);
                    if (string.IsNullOrWhiteSpace(labelKey))
                    {
                        continue;
                    }

                    var resolved = ResolveLabelDefinition(labelsServer, labelKey.Trim());
                    index[labelKey.Trim()] = resolved;

                    if (!string.IsNullOrWhiteSpace(resolved.DefinitionName))
                    {
                        index[resolved.DefinitionName] = resolved;
                    }

                    if (!string.IsNullOrWhiteSpace(resolved.LabelName))
                    {
                        index[resolved.LabelName] = resolved;
                    }
                }
            }
            finally
            {
                ComReleaseHelper.Release(names);
            }
        }

        private static void IndexDimMemberDefinitions(
            IRDimMembers dimMembers,
            IDictionary<string, ResolvedMemberType> index)
        {
            if (dimMembers == null || dimMembers.Count <= 0)
            {
                return;
            }

            for (var i = 1; i <= dimMembers.Count; i++)
            {
                IRDimMember member = null;
                try
                {
                    member = dimMembers.Get(i) as IRDimMember;
                    if (member == null)
                    {
                        continue;
                    }

                    AddDimMemberName(index, member.Name);
                    AddDimMemberName(index, member.DefDataName);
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

            var defDataService = dimMembers.DefDataService as IRDimMembDefDataSrv;
            if (defDataService == null || defDataService.Count <= 0)
            {
                return;
            }

            for (var i = 1; i <= defDataService.Count; i++)
            {
                try
                {
                    AddDimMemberName(index, defDataService.Name(i));
                }
                catch
                {
                    // Skip invalid definition index.
                }
            }
        }

        private static void AddDimMemberName(IDictionary<string, ResolvedMemberType> index, string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            var trimmed = name.Trim();
            index[trimmed] = ResolvedMemberType.FromLabelKey(trimmed).WithDefinitionName(trimmed);
        }

        private ResolvedMemberType Lookup(string assignedKey)
        {
            if (string.IsNullOrWhiteSpace(assignedKey))
            {
                return ResolvedMemberType.Empty;
            }

            return _byLabelKey.TryGetValue(assignedKey, out var cached)
                ? cached
                : ResolvedMemberType.FromLabelKey(assignedKey);
        }

        private static ResolvedMemberType ResolveLabelDefinition(IRobotLabelServer labelsServer, string labelKey)
        {
            IRobotLabel label = null;
            try
            {
                label = labelsServer.Get(IRobotLabelType.I_LT_MEMBER_TYPE, labelKey) as IRobotLabel;
                return label == null
                    ? ResolvedMemberType.FromLabelKey(labelKey)
                    : ExtractFromLabel(label, labelKey);
            }
            finally
            {
                ComReleaseHelper.Release(label);
            }
        }

        private static ResolvedMemberType ExtractFromLabel(IRobotLabel label, string labelKey)
        {
            var result = ResolvedMemberType.FromLabelKey(labelKey);
            if (label == null)
            {
                return result;
            }

            if (!string.IsNullOrWhiteSpace(label.Name))
            {
                result = result.WithName(label.Name.Trim());
            }

            var dimMemberType = label.Data as IRDimMemberType;
            if (dimMemberType != null && !string.IsNullOrWhiteSpace(dimMemberType.Name))
            {
                result = result.WithDefinitionName(dimMemberType.Name.Trim());
            }

            return result;
        }

        private static string TryResolveDimMemberName(IRobotBar bar, int barNumber, IRDimMembers dimMembers)
        {
            if (dimMembers == null)
            {
                return string.Empty;
            }

            var candidates = new List<int>();
            if (bar.UserId > 0)
            {
                candidates.Add(bar.UserId);
            }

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
                // Not all models expose bar-number lookup.
            }

            candidates.Add(barNumber);

            foreach (var key in candidates)
            {
                IRDimMember member = null;
                try
                {
                    member = dimMembers.Get(key) as IRDimMember;
                    var name = DescribeDimMemberQuick(member);
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        return name;
                    }
                }
                catch
                {
                    // Try next candidate id.
                }
                finally
                {
                    ComReleaseHelper.Release(member);
                }
            }

            return string.Empty;
        }

        private static string DescribeDimMemberQuick(IRDimMember member)
        {
            if (member == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(member.DefDataName))
            {
                return member.DefDataName.Trim();
            }

            return member.Name?.Trim() ?? string.Empty;
        }

        private static string SafeGetLabelName(IRobotBar bar)
        {
            try
            {
                return bar.GetLabelName(IRobotLabelType.I_LT_MEMBER_TYPE)?.Trim() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    internal sealed class ResolvedMemberType
    {
        public static ResolvedMemberType Empty { get; } = new ResolvedMemberType();

        public string LabelKey { get; private set; }
        public string LabelName { get; private set; }
        public string DefinitionName { get; private set; }
        public string BarName { get; private set; }

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(DefinitionName))
                {
                    return DefinitionName;
                }

                if (!string.IsNullOrWhiteSpace(LabelName) &&
                    !string.Equals(LabelName, LabelKey, StringComparison.OrdinalIgnoreCase))
                {
                    return LabelName;
                }

                if (!string.IsNullOrWhiteSpace(LabelKey))
                {
                    return LabelKey;
                }

                return BarName ?? string.Empty;
            }
        }

        public IEnumerable<string> AllNames()
        {
            if (!string.IsNullOrWhiteSpace(LabelKey))
            {
                yield return LabelKey;
            }

            if (!string.IsNullOrWhiteSpace(LabelName))
            {
                yield return LabelName;
            }

            if (!string.IsNullOrWhiteSpace(DefinitionName))
            {
                yield return DefinitionName;
            }

            if (!string.IsNullOrWhiteSpace(BarName))
            {
                yield return BarName;
            }
        }

        public static ResolvedMemberType FromLabelKey(string labelKey) =>
            new ResolvedMemberType { LabelKey = labelKey ?? string.Empty };

        public static ResolvedMemberType FromBarName(string barName) =>
            string.IsNullOrWhiteSpace(barName)
                ? Empty
                : new ResolvedMemberType { BarName = barName.Trim() };

        public ResolvedMemberType WithName(string labelName)
        {
            LabelName = labelName;
            return this;
        }

        public ResolvedMemberType WithDefinitionName(string definitionName)
        {
            DefinitionName = definitionName;
            return this;
        }

        public ResolvedMemberType Merge(ResolvedMemberType other)
        {
            if (other == null)
            {
                return this;
            }

            if (string.IsNullOrWhiteSpace(LabelKey))
            {
                LabelKey = other.LabelKey;
            }

            if (string.IsNullOrWhiteSpace(LabelName))
            {
                LabelName = other.LabelName;
            }

            if (string.IsNullOrWhiteSpace(DefinitionName))
            {
                DefinitionName = other.DefinitionName;
            }

            if (string.IsNullOrWhiteSpace(BarName))
            {
                BarName = other.BarName;
            }

            return this;
        }
    }
}
