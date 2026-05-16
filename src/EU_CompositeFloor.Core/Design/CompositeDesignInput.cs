using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Design
{
    public sealed class CompositeDesignInput
    {
        public string ProfileName { get; set; }
        public EuropeanProfileFamily? ProfileFamily { get; set; }
        public CompositeDesignMode Mode { get; set; } = CompositeDesignMode.DesignComposite;

        public double SpanMm { get; set; } = 6000.0;
        public double EffectiveSlabWidthMm { get; set; } = 2500.0;
        public double ConcreteSlabThicknessMm { get; set; } = 160.0;
        public double DeckThicknessMm { get; set; }
        public double RibDepthMm { get; set; } = 65.0;

        public string SteelGrade { get; set; } = "S275";
        public string ConcreteGrade { get; set; } = "C30/37";
        public double ConcreteStrengthMpa { get; set; } = 30.0;

        public double ShearStudDiameterMm { get; set; } = 19.0;
        public double ShearStudSpacingMm { get; set; } = 200.0;
        public double StudUltimateStrengthMpa { get; set; } = 450.0;

        public double AppliedMomentKnm { get; set; }
        public double AppliedShearKn { get; set; }
        public double AppliedDeflectionMm { get; set; }
        public double CamberMm { get; set; }

        public bool UseCompositeAction { get; set; } = true;

        /// <summary>When true, span/depth (L/h) is excluded from utilisation and pick-best.</summary>
        public bool SuppressSpanDepthCheck { get; set; }

        public double PartialFactorGammaM0 { get; set; } = 1.0;
        public double PartialFactorGammaC { get; set; } = 1.5;
        public double PartialFactorGammaV { get; set; } = 1.25;
    }
}
