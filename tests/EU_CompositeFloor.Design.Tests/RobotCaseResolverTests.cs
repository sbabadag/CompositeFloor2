using System.Collections.Generic;
using EU_CompositeFloor.Core.Models;
using EU_CompositeFloor.Core.Robot;
using Xunit;

namespace EU_CompositeFloor.Design.Tests
{
    public sealed class RobotCaseResolverTests
    {
        [Fact]
        public void ResolveForDesign_All_ExcludesRobotCombinations()
        {
            var all = new List<RobotCaseInfo>
            {
                new RobotCaseInfo { Name = "DL1", Kind = RobotCaseKind.LoadCase },
                new RobotCaseInfo { Name = "ULS1", Kind = RobotCaseKind.Combination },
                new RobotCaseInfo { Name = "LL1", Kind = RobotCaseKind.LoadCase }
            };

            var resolved = RobotCaseResolver.ResolveForDesign(all, "All");

            Assert.Equal(2, resolved.Count);
            Assert.DoesNotContain(resolved, c => c.Name == "ULS1");
        }

        [Fact]
        public void ResolveForEnvelope_All_IncludesEveryCase()
        {
            var all = new List<RobotCaseInfo>
            {
                new RobotCaseInfo { Name = "DL1", Kind = RobotCaseKind.LoadCase },
                new RobotCaseInfo { Name = "ULS1", Kind = RobotCaseKind.Combination }
            };

            var resolved = RobotCaseResolver.ResolveForEnvelope(all, "All");

            Assert.Equal(2, resolved.Count);
        }
    }
}
