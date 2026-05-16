using EU_CompositeFloor.Core.Models;
using EU_CompositeFloor.Core.Robot;
using Xunit;

namespace EU_CompositeFloor.Design.Tests
{
    public sealed class BarMemberClassifierTests
    {
        [Fact]
        public void InnerSubBeam_CompositeMemberType()
        {
            var topology = new BarTopologyIndex();
            topology.Bars[30] = FloorBar(30, 2, 4, definitionName: RobotCompositeMemberMarker.CompositeMemberTypeName);
            AddIncident(topology, 2, 30);
            AddIncident(topology, 4, 30);

            Assert.Equal(BarMemberRole.InnerSubBeam, BarMemberClassifierService.ClassifyBar(30, topology));
        }

        [Fact]
        public void FrameBeam_IsGirderStructuralType()
        {
            var topology = new BarTopologyIndex();
            topology.Bars[10] = FloorBar(10, 1, 2, isGirder: true);
            topology.Bars[40] = ColumnBar(40, 1, 5);
            AddIncident(topology, 1, 10);
            AddIncident(topology, 1, 40);
            AddIncident(topology, 2, 10);

            Assert.Equal(BarMemberRole.FrameBeam, BarMemberClassifierService.ClassifyBar(10, topology));
        }

        [Fact]
        public void Other_FloorBeamWithoutCompositeMemberType()
        {
            var topology = new BarTopologyIndex();
            topology.Bars[10] = FloorBar(10, 1, 2);
            AddIncident(topology, 1, 10);
            AddIncident(topology, 2, 10);

            Assert.Equal(BarMemberRole.Other, BarMemberClassifierService.ClassifyBar(10, topology));
        }

        [Fact]
        public void InnerSubBeam_NervurDefinitionName()
        {
            var topology = new BarTopologyIndex();
            topology.Bars[10] = FloorBar(10, 1, 2, definitionName: "NERVUR");
            AddIncident(topology, 1, 10);
            AddIncident(topology, 2, 10);

            Assert.Equal(BarMemberRole.InnerSubBeam, BarMemberClassifierService.ClassifyBar(10, topology));
        }

        [Fact]
        public void InnerSubBeam_ShortLabelKeyWithNervurDefinition()
        {
            var topology = new BarTopologyIndex();
            topology.Bars[10] = FloorBar(10, 1, 2, labelKey: "S5", definitionName: "NERVUR");
            AddIncident(topology, 1, 10);
            AddIncident(topology, 2, 10);

            Assert.Equal(BarMemberRole.InnerSubBeam, BarMemberClassifierService.ClassifyBar(10, topology));
        }

        [Theory]
        [InlineData("composite")]
        [InlineData("Composite")]
        [InlineData(" COMPOSITE ")]
        [InlineData("nervur")]
        [InlineData("NERVUR")]
        [InlineData("Steel NERVUR EC3")]
        public void CompositeMarker_AcceptsMemberTypeLabel(string label)
        {
            Assert.True(RobotCompositeMemberMarker.IsMarked(label));
        }

        [Fact]
        public void CompositeMarker_AcceptsResolvedMemberType()
        {
            var resolved = ResolvedMemberType.FromLabelKey("S5")
                .WithDefinitionName("NERVUR");

            Assert.True(RobotCompositeMemberMarker.IsMarked(resolved));
        }

        [Theory]
        [InlineData("beam")]
        [InlineData("ANA_KIRIS")]
        [InlineData("composite_extra")]
        [InlineData("")]
        public void CompositeMarker_RejectsNonMatchingNames(string label)
        {
            Assert.False(RobotCompositeMemberMarker.IsMarked(label));
        }

        private static BarGeometry FloorBar(
            int number,
            int n1,
            int n2,
            bool isGirder = false,
            string labelKey = null,
            string definitionName = null)
        {
            var resolved = ResolvedMemberType.FromLabelKey(labelKey ?? definitionName ?? "beam");
            if (!string.IsNullOrWhiteSpace(definitionName))
            {
                resolved = resolved.WithDefinitionName(definitionName);
            }

            return new BarGeometry
            {
                BarNumber = number,
                StartNode = n1,
                EndNode = n2,
                IsFloorBeam = true,
                IsVertical = false,
                IsGirder = isGirder,
                MemberTypeLabelName = resolved.DisplayName,
                IsCompositeMember = RobotCompositeMemberMarker.IsMarked(resolved)
            };
        }

        private static BarGeometry ColumnBar(int number, int n1, int n2) =>
            new BarGeometry
            {
                BarNumber = number,
                StartNode = n1,
                EndNode = n2,
                IsFloorBeam = false,
                IsVertical = true,
                IsColumn = true
            };

        private static void AddIncident(BarTopologyIndex topology, int node, int bar)
        {
            if (!topology.NodeBars.TryGetValue(node, out var set))
            {
                set = new System.Collections.Generic.HashSet<int>();
                topology.NodeBars[node] = set;
            }

            set.Add(bar);
        }
    }
}
