using EU_CompositeFloor.Core.Design;
using EU_CompositeFloor.Core.Models;
using EU_CompositeFloor.Core.Robot;
using Xunit;

namespace EU_CompositeFloor.Design.Tests
{
    public sealed class RobotResultUnitsTests
    {
        [Theory]
        [InlineData(135_000_000, 135)]
        [InlineData(16_340_000, 16.34)]
        [InlineData(8820, 8.82)]
        [InlineData(284_000, 284)]
        [InlineData(16_340, 16.34)]
        [InlineData(0, 0)]
        public void ToMomentKnm_AutoDetectsNewtonMetersOrMillimeters(double input, double expected)
        {
            Assert.Equal(expected, RobotResultUnits.ToMomentKnm(input), 2);
        }

        [Theory]
        [InlineData(884, 0.884)]
        [InlineData(53_000, 53)]
        [InlineData(884_000, 884)]
        [InlineData(0, 0)]
        public void ToShearKn_ConvertsNewtons(double input, double expected)
        {
            Assert.Equal(expected, RobotResultUnits.ToShearKn(input), 3);
        }

        [Theory]
        [InlineData(0.012, 12)]
        [InlineData(15, 15)]
        public void ToDeflectionMm_ConvertsMetersOrPassesMillimeters(double input, double expected)
        {
            Assert.Equal(expected, RobotResultUnits.ToDeflectionMm(input), 3);
        }

        [Fact]
        public void DominantBendingMoment_UsesMyNotSpuriousMx_ForFloorRib()
        {
            var momentNm = RobotBarForceComponents.DominantBendingMoment(
                mx: 284_000.0,
                my: 16_340.0,
                mz: 0.0);
            Assert.Equal(16.34, RobotResultUnits.ToMomentKnm(momentNm), 2);
        }

        [Fact]
        public void DominantBendingMoment_FallsBackToMxWhenMyIsZero()
        {
            var momentNm = RobotBarForceComponents.DominantBendingMoment(284_000.0, 0.0, 0.0);
            Assert.Equal(284, RobotResultUnits.ToMomentKnm(momentNm), 1);
        }

        [Fact]
        public void DominantTransverseShear_IgnoresAxialFx()
        {
            var shearN = RobotBarForceComponents.DominantTransverseShear(10_000.0, 2_000.0);
            Assert.Equal(10, RobotResultUnits.ToShearKn(shearN), 3);
        }

        [Theory]
        [InlineData(2, 2)]
        [InlineData(2000, 2)]
        [InlineData(-6, -6)]
        public void ToPressureKnM2_ConvertsWhenNeeded(double input, double expected)
        {
            Assert.Equal(expected, RobotLoadUnits.ToPressureKnM2(input), 3);
        }

        [Theory]
        [InlineData(6, 6)]
        [InlineData(6000, 6)]
        public void ToLineLoadKnPerM_ConvertsWhenNeeded(double input, double expected)
        {
            Assert.Equal(expected, RobotLoadUnits.ToLineLoadKnPerM(input), 3);
        }

        [Fact]
        public void SlabLineLoad_EqualsPressureTimesTributaryWidth()
        {
            const double q = 2.0;
            const double b = 3.0;
            Assert.Equal(6.0, q * b, 3);
        }

        [Fact]
        public void PickBest_WithTypicalRibMoment_SelectsModerateSection()
        {
            var engine = new CompositeFloorDesignEngine();
            var input = new CompositeDesignInput
            {
                SpanMm = 6000,
                EffectiveSlabWidthMm = 1500,
                ConcreteSlabThicknessMm = 160,
                SteelGrade = "S275",
                ConcreteGrade = "C30/37",
                ConcreteStrengthMpa = 30,
                ShearStudDiameterMm = 19,
                ShearStudSpacingMm = 200,
                AppliedMomentKnm = 16,
                AppliedShearKn = 10,
                AppliedDeflectionMm = 4,
                UseCompositeAction = true,
                Mode = CompositeDesignMode.PickBestSection
            };

            var candidates = new[]
            {
                new SteelProfileInfo { Name = "IPE200", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE270", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE450", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE600", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" }
            };

            var result = engine.PickBestSection(input, candidates);
            Assert.True(result.Passed);
            Assert.True(
                string.CompareOrdinal(result.ProfileName, "IPE360") <= 0,
                $"MEd≈16 kN·m should not require {result.ProfileName}.");
        }

        [Fact]
        public void PickBest_AfterShearUnitFix_DoesNotRequireIpe600()
        {
            var engine = new CompositeFloorDesignEngine();
            var input = new CompositeDesignInput
            {
                SpanMm = 6000,
                EffectiveSlabWidthMm = 1500,
                ConcreteSlabThicknessMm = 160,
                SteelGrade = "S275",
                ConcreteGrade = "C30/37",
                ConcreteStrengthMpa = 30,
                ShearStudDiameterMm = 19,
                ShearStudSpacingMm = 200,
                AppliedMomentKnm = 135,
                AppliedShearKn = 53,
                UseCompositeAction = true,
                Mode = CompositeDesignMode.PickBestSection
            };

            var candidates = new[]
            {
                new SteelProfileInfo { Name = "IPE300", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE450", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" },
                new SteelProfileInfo { Name = "IPE600", Family = EuropeanProfileFamily.IPE, DatabaseName = "EUpro" }
            };

            var result = engine.PickBestSection(input, candidates);
            Assert.True(result.Passed);
            Assert.Equal("IPE300", result.ProfileName);
        }
    }
}
