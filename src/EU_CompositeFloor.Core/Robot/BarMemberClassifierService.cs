using System;
using System.Collections.Generic;
using EU_CompositeFloor.Core.Com;
using EU_CompositeFloor.Core.Models;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Classifies bars for composite design using RSA member type label "composite".
    /// </summary>
    public sealed class BarMemberClassifierService
    {
        private readonly RobotConnectionService _connection;

        public BarMemberClassifierService(RobotConnectionService connection)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        }

        public void Classify(
            IList<SelectedBarInfo> bars,
            bool designOnlyInnerSubBeams = true,
            bool designAllSelectedBeams = false)
        {
            if (bars == null || bars.Count == 0)
            {
                return;
            }

            _connection.EnsureConnected();

            using (var scope = new ComScope())
            {
                var project = scope.Track(_connection.Application.Project);
                var structure = scope.Track(project.Structure);
                var barsServer = scope.Track(structure.Bars);
                var nodesServer = scope.Track(structure.Nodes);
                var labelsServer = scope.Track(structure.Labels);
                var dimMembers = project.DimServer?.MembersService as IRDimMembers;
                var memberTypes = RobotMemberTypeReader.Build(labelsServer, dimMembers, barsServer, scope);
                var topology = BarTopologyIndex.Build(
                    barsServer,
                    nodesServer,
                    labelsServer,
                    dimMembers,
                    memberTypes,
                    scope);

                foreach (var bar in bars)
                {
                    IRobotBar robotBar = null;
                    try
                    {
                        robotBar = barsServer.Get(bar.Number) as IRobotBar;
                        var liveMemberType = memberTypes.Resolve(
                            robotBar,
                            bar.Number,
                            labelsServer,
                            dimMembers);

                        var role = ClassifyBar(bar.Number, topology);
                        if (RobotCompositeMemberMarker.IsMarked(liveMemberType))
                        {
                            role = BarMemberRole.InnerSubBeam;
                        }

                        bar.Role = role;
                        bar.IsDesignable = !designOnlyInnerSubBeams ||
                                           role == BarMemberRole.InnerSubBeam ||
                                           (designAllSelectedBeams && IsSelectedBeamDesignable(topology, bar.Number));
                        bar.RoleDescription = DescribeRole(role, topology, bar.Number, liveMemberType.DisplayName);
                    }
                    finally
                    {
                        ComReleaseHelper.Release(robotBar);
                    }
                }
            }
        }

        private static bool IsSelectedBeamDesignable(BarTopologyIndex topology, int barNumber)
        {
            if (!topology.Bars.TryGetValue(barNumber, out var geom))
            {
                return false;
            }

            return !geom.IsColumn && !geom.IsVertical && !geom.IsSlabOrWall;
        }

        internal static BarMemberRole ClassifyBar(int barNumber, BarTopologyIndex topology)
        {
            if (!topology.Bars.TryGetValue(barNumber, out var geom))
            {
                return BarMemberRole.Unknown;
            }

            if (geom.IsColumn)
            {
                return BarMemberRole.Column;
            }

            if (geom.IsSlabOrWall)
            {
                return BarMemberRole.Other;
            }

            if (geom.IsCompositeMember)
            {
                return BarMemberRole.InnerSubBeam;
            }

            if (geom.IsVertical)
            {
                return BarMemberRole.Column;
            }

            if (!geom.IsFloorBeam)
            {
                return BarMemberRole.Other;
            }

            if (geom.IsGirder)
            {
                return BarMemberRole.FrameBeam;
            }

            return BarMemberRole.Other;
        }

        internal static string DescribeRole(BarMemberRole role)
        {
            return DescribeRole(role, null, 0, null);
        }

        internal static string DescribeRole(
            BarMemberRole role,
            BarTopologyIndex topology,
            int barNumber,
            string liveMemberTypeName = null)
        {
            string memberType = liveMemberTypeName;
            if (string.IsNullOrWhiteSpace(memberType) &&
                topology != null &&
                topology.Bars.TryGetValue(barNumber, out var geom) &&
                !string.IsNullOrWhiteSpace(geom.MemberTypeLabelName))
            {
                memberType = geom.MemberTypeLabelName;
            }

            switch (role)
            {
                case BarMemberRole.InnerSubBeam:
                    return string.IsNullOrWhiteSpace(memberType)
                        ? "Composite member (composite design)"
                        : $"Composite member ({memberType})";
                case BarMemberRole.FrameBeam:
                    return "Frame / girder — design in RSA";
                case BarMemberRole.Column:
                    return "Column / vertical member — design in RSA";
                case BarMemberRole.Other:
                    return string.IsNullOrWhiteSpace(memberType)
                        ? $"Not composite — Robot type not read (expected {RobotCompositeMemberMarker.DescribeAcceptedTypes()})"
                        : $"Not composite — Robot type: {memberType}";
                default:
                    return "Unknown member type";
            }
        }
    }

    internal sealed class BarTopologyIndex
    {
        private const double VerticalityRatio = 0.75;
        private const double FloorBeamPlanRatio = 0.85;

        public Dictionary<int, BarGeometry> Bars { get; } = new Dictionary<int, BarGeometry>();
        public Dictionary<int, HashSet<int>> NodeBars { get; } = new Dictionary<int, HashSet<int>>();

        public static BarTopologyIndex Build(
            IRobotBarServer barsServer,
            IRobotNodeServer nodesServer,
            IRobotLabelServer labelsServer,
            IRDimMembers dimMembers,
            RobotMemberTypeReader memberTypes,
            ComScope scope)
        {
            var index = new BarTopologyIndex();
            IRobotNumbersArray allBars = null;
            try
            {
                allBars = barsServer.GetAll() as IRobotNumbersArray;
                if (allBars == null || allBars.Count == 0)
                {
                    return index;
                }

                scope.Track(allBars);

                for (var i = 1; i <= allBars.Count; i++)
                {
                    var barNumber = allBars.Get(i);
                    IRobotBar bar = null;
                    try
                    {
                        bar = barsServer.Get(barNumber) as IRobotBar;
                        if (bar == null || bar.StartNode <= 0 || bar.EndNode <= 0)
                        {
                            continue;
                        }

                        if (!TryGetNode(nodesServer, bar.StartNode, out var x1, out var y1, out var z1) ||
                            !TryGetNode(nodesServer, bar.EndNode, out var x2, out var y2, out var z2))
                        {
                            continue;
                        }

                        var dx = x2 - x1;
                        var dy = y2 - y1;
                        var dz = z2 - z1;
                        var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        if (length < 1e-6)
                        {
                            continue;
                        }

                        var verticalRatio = Math.Abs(dz) / length;
                        var planRatio = Math.Sqrt(dx * dx + dy * dy) / length;
                        var structuralType = barsServer.GetStructuralType(barNumber);
                        var memberType = memberTypes?.Resolve(bar, barNumber, labelsServer, dimMembers)
                            ?? ResolvedMemberType.Empty;
                        var geom = new BarGeometry
                        {
                            BarNumber = barNumber,
                            StartNode = bar.StartNode,
                            EndNode = bar.EndNode,
                            LengthM = length,
                            StructuralType = structuralType,
                            MemberTypeLabelName = memberType.DisplayName,
                            IsCompositeMember = RobotCompositeMemberMarker.IsMarked(memberType),
                            IsVertical = verticalRatio >= VerticalityRatio,
                            IsFloorBeam = planRatio >= FloorBeamPlanRatio || verticalRatio <= 0.35,
                            IsColumn = structuralType == IRobotObjectStructuralType.I_OST_COLUMN,
                            IsGirder = structuralType == IRobotObjectStructuralType.I_OST_GIRDER,
                            IsSlabOrWall = structuralType == IRobotObjectStructuralType.I_OST_SLAB ||
                                           structuralType == IRobotObjectStructuralType.I_OST_WALL
                        };

                        index.Bars[barNumber] = geom;
                        AddIncident(index.NodeBars, bar.StartNode, barNumber);
                        AddIncident(index.NodeBars, bar.EndNode, barNumber);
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

            return index;
        }

        private static bool TryGetNode(
            IRobotNodeServer nodesServer,
            int nodeNumber,
            out double x,
            out double y,
            out double z)
        {
            x = y = z = 0;
            IRobotNode node = null;
            try
            {
                node = nodesServer.Get(nodeNumber) as IRobotNode;
                if (node == null)
                {
                    return false;
                }

                x = node.X;
                y = node.Y;
                z = node.Z;
                return true;
            }
            finally
            {
                ComReleaseHelper.Release(node);
            }
        }

        private static void AddIncident(IDictionary<int, HashSet<int>> map, int nodeNumber, int barNumber)
        {
            if (!map.TryGetValue(nodeNumber, out var set))
            {
                set = new HashSet<int>();
                map[nodeNumber] = set;
            }

            set.Add(barNumber);
        }
    }

    internal sealed class BarGeometry
    {
        public int BarNumber { get; set; }
        public int StartNode { get; set; }
        public int EndNode { get; set; }
        public double LengthM { get; set; }
        public IRobotObjectStructuralType StructuralType { get; set; }
        public string MemberTypeLabelName { get; set; }
        public bool IsCompositeMember { get; set; }
        public bool IsVertical { get; set; }
        public bool IsFloorBeam { get; set; }
        public bool IsColumn { get; set; }
        public bool IsGirder { get; set; }
        public bool IsSlabOrWall { get; set; }
    }
}
