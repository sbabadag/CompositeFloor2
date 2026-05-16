using System.Linq;
using EU_CompositeFloor.Core.Design;
using EU_CompositeFloor.Core.Models;
using Xunit;

namespace EU_CompositeFloor.Design.Tests
{
    public sealed class CompositeFloorDesignEngineTests
    {
        private readonly CompositeFloorDesignEngine _engine = new CompositeFloorDesignEngine();

        [Fact]
        public void Design_Ipe450_Composite_ReturnsPositiveResistance()
        {
            var input = CreateBaseInput();
            input.ProfileName = "IPE450";
            input.ProfileFamily = EuropeanProfileFamily.IPE;
            input.UseCompositeAction = true;

            var result = _engine.Design(input);

            Assert.Equal("IPE450", result.ProfileName);
            Assert.True(result.MomentResistanceKnm > 0);
            Assert.True(result.DegreeOfShearConnection > 0);
            Assert.True(result.DesignMoment09Knm > 0);
        }

        [Fact]
        public void Design_WhenMomentExceedsCapacity_FailsBending()
        {
            var input = CreateBaseInput();
            input.ProfileName = "IPE200";
            input.ProfileFamily = EuropeanProfileFamily.IPE;
            input.AppliedMomentKnm = 5000;

            var result = _engine.Design(input);

            Assert.False(result.Passed);
            Assert.Contains("Bending resistance", result.Failures);
            Assert.True(result.UtilizationMoment > 1.0);
        }

        [Fact]
        public void PickBestSection_SelectsPassingProfile()
        {
            var input = CreateBaseInput();
            input.Mode = CompositeDesignMode.PickBestSection;
            input.AppliedMomentKnm = 350;

            var candidates = new[]
            {
                new SteelProfileInfo { Name = "IPE200", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE450", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE600", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" }
            };

            var result = _engine.PickBestSection(input, candidates);

            Assert.True(result.Passed);
            Assert.Equal("IPE450", result.ProfileName);
        }

        [Fact]
        public void PickBestSection_WithZeroForces_DoesNotPassTinySection()
        {
            var input = CreateBaseInput();
            input.Mode = CompositeDesignMode.PickBestSection;
            input.AppliedMomentKnm = 0;
            input.AppliedShearKn = 0;
            input.AppliedDeflectionMm = 0;

            var candidates = new[]
            {
                new SteelProfileInfo { Name = "IPE200", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE600", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" }
            };

            var result = _engine.PickBestSection(input, candidates);

            Assert.False(result.Passed);
            Assert.Contains(result.Failures, f => f.IndexOf("No applied forces", System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [Fact]
        public void PickBestSection_WhenSpanDepthSuppressed_SelectsLighterSection()
        {
            var input = CreateBaseInput();
            input.Mode = CompositeDesignMode.PickBestSection;
            input.SpanMm = 6000;
            input.AppliedMomentKnm = 12.69;
            input.AppliedShearKn = 25;
            input.AppliedDeflectionMm = 8;
            input.SuppressSpanDepthCheck = true;

            var candidates = new[]
            {
                new SteelProfileInfo { Name = "IPE200", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE240", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE270", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" }
            };

            var result = _engine.PickBestSection(input, candidates);

            Assert.True(result.Passed);
            Assert.Equal("IPE200", result.ProfileName);
            Assert.Equal(0, result.UtilizationSpanDepth);
        }

        [Fact]
        public void PickBestSection_ForTypicalFloorSpan_PrefersSmallestPassing()
        {
            var input = CreateBaseInput();
            input.Mode = CompositeDesignMode.PickBestSection;
            input.SpanMm = 6000;
            input.AppliedMomentKnm = 180;
            input.AppliedShearKn = 80;
            input.AppliedDeflectionMm = 12;

            var candidates = new[]
            {
                new SteelProfileInfo { Name = "IPE200", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE300", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE360", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE450", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE600", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" }
            };

            var result = _engine.PickBestSection(input, candidates);

            Assert.True(result.Passed);
            Assert.True(
                string.CompareOrdinal(result.ProfileName, "IPE450") <= 0,
                $"Expected IPE300–IPE450 range for 6 m / M=180 kN·m, got {result.ProfileName}.");
        }

        [Theory]
        [InlineData("IPE 300", EuropeanProfileFamily.IPE)]
        [InlineData("HEA260", EuropeanProfileFamily.HEA)]
        [InlineData("HEB400", EuropeanProfileFamily.HEB)]
        [InlineData("W8X67", null)]
        public void Classifier_RecognizesEuropeanFamilies(string name, EuropeanProfileFamily? expected)
        {
            Assert.Equal(expected, EuropeanProfileClassifier.ClassifyProfile(name));
        }

        [Fact]
        public void Parser_ReadsEuropeanNumericFormats()
        {
            Assert.Equal(6000, DesignValueParser.ParseLengthToMm("6,00 m"), 1);
            Assert.Equal(142, DesignValueParser.ParseMomentToKnm("142 kN·m"), 1);
            Assert.Equal(30, DesignValueParser.ParseStrengthMpa("C30/37"), 1);
        }

        private static CompositeDesignInput CreateBaseInput()
        {
            return new CompositeDesignInput
            {
                SpanMm = 6000,
                EffectiveSlabWidthMm = 1500,
                ConcreteSlabThicknessMm = 160,
                DeckThicknessMm = 0,
                RibDepthMm = 65,
                SteelGrade = "S275",
                ConcreteGrade = "C30/37",
                ConcreteStrengthMpa = 30,
                ShearStudDiameterMm = 19,
                ShearStudSpacingMm = 200,
                AppliedMomentKnm = 280,
                AppliedShearKn = 120,
                AppliedDeflectionMm = 8,
                UseCompositeAction = true,
                Mode = CompositeDesignMode.DesignComposite
            };
        }
    }
}
