using System.Collections.Generic;
using EU_CompositeFloor.Core.Models;
using EU_CompositeFloor.Core.Robot;
using Xunit;

namespace EU_CompositeFloor.Design.Tests
{
    public sealed class CompositeFloorCombinationTests
    {
        [Fact]
        public void Resolver_UsesMappedDeadAndLiveCases()
        {
            var cases = new List<RobotCaseInfo>
            {
                new RobotCaseInfo { Name = "DL1", Kind = RobotCaseKind.LoadCase, Number = 1 },
                new RobotCaseInfo { Name = "LL1", Kind = RobotCaseKind.LoadCase, Number = 2 },
                new RobotCaseInfo { Name = "ULS1", Kind = RobotCaseKind.Combination, Number = 3 }
            };

            var mappings = new List<CompositeFloorLoadMapping>
            {
                new CompositeFloorLoadMapping { Name = "Dead (D)", Nature = "Dead", RsaLoadCase = "DL1" },
                new CompositeFloorLoadMapping { Name = "Live (L)", Nature = "Live", RsaLoadCase = "LL1" }
            };

            var resolved = CompositeFloorCombinationResolver.Resolve(
                cases,
                mappings,
                CompositeFloorCombinationDefinition.DefaultUls());

            Assert.Equal("DL1", resolved.Permanent.Name);
            Assert.Equal("LL1", resolved.Variable.Name);
            Assert.Contains("DL1", resolved.Description);
            Assert.Contains("LL1", resolved.Description);
        }

        [Fact]
        public void Combiner_AppliesGammaGAndGammaQAtEachStation()
        {
            var positions = new[] { 0.0, 3.0, 6.0 };
            var mG = new[] { 5.0, 8.0, 5.0 };
            var mQ = new[] { 3.0, 4.0, 3.0 };
            var zero = new[] { 0.0, 0.0, 0.0 };

            var combined = CompositeFloorForceCombiner.Combine(
                mG,
                mQ,
                zero,
                zero,
                zero,
                zero,
                positions,
                gammaG: 1.35,
                gammaQ: 1.50,
                deflectionGammaG: 1.0,
                deflectionGammaQ: 1.0);

            Assert.Equal(16.8, combined.MmaxKnm, 1);
            Assert.Equal(11.25, combined.MminKnm, 2);
        }

        [Fact]
        public void IsPluginCombinationFilter_OnlyMatchesCfComboName()
        {
            Assert.False(RobotResultsService.IsPluginCombinationFilter("All"));
            Assert.True(RobotResultsService.IsPluginCombinationFilter(
                CompositeFloorCombinationDefinition.PluginUlsFilterName));
            Assert.False(RobotResultsService.IsPluginCombinationFilter("LL1"));
        }

        [Fact]
        public void ResolveForDesign_NeverReturnsRobotCombinations()
        {
            var all = new List<RobotCaseInfo>
            {
                new RobotCaseInfo { Name = "DL1", Kind = RobotCaseKind.LoadCase },
                new RobotCaseInfo { Name = "ULS1", Kind = RobotCaseKind.Combination },
                new RobotCaseInfo { Name = "LL1", Kind = RobotCaseKind.LoadCase }
            };

            var resolved = RobotCaseResolver.ResolveForDesign(all, "All");

            Assert.Equal(2, resolved.Count);
            Assert.All(resolved, c => Assert.Equal(RobotCaseKind.LoadCase, c.Kind));
        }
    }
}
