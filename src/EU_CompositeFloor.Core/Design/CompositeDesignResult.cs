using System.Collections.Generic;

namespace EU_CompositeFloor.Core.Design
{
    public sealed class CompositeDesignResult
    {
        public string ProfileName { get; set; }
        public bool IsCompositeDesign { get; set; }
        public bool Passed { get; set; }

        public double AppliedMomentKnm { get; set; }
        public double AppliedShearKn { get; set; }
        public double MomentResistanceKnm { get; set; }
        public double DesignMoment09Knm { get; set; }
        public double ShearResistanceKn { get; set; }
        public double DegreeOfShearConnection { get; set; }
        public int StudsPerHalfSpan { get; set; }
        public double StudResistanceKn { get; set; }

        public double SteelTensionKn { get; set; }
        public double ConcreteCompressionKn { get; set; }
        public double SteelCompressionKn { get; set; }

        public double UtilizationMoment { get; set; }
        public double UtilizationShear { get; set; }
        public double UtilizationDeflection { get; set; }
        public double UtilizationSpanDepth { get; set; }
        public double GoverningUtilization { get; set; }

        public string GoverningCheck { get; set; }
        public string FailureMode { get; set; }
        public IList<string> Failures { get; set; } = new List<string>();

        public double CostEstimate { get; set; }
        public double EffectiveWidthMm { get; set; }
        public double ConcreteAboveDeckMm { get; set; }

        public double SectionAreaMm2 { get; set; }
        public double SectionInertiaMm4 { get; set; }
        public double SectionModulusMm3 { get; set; }
    }
}
