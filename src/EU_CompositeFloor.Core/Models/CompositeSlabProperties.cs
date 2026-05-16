namespace EU_CompositeFloor.Core.Models
{
    public sealed class CompositeSlabProperties
    {
        public string ConcreteGrade { get; set; } = "C30/37";
        public double EffectiveSlabWidthMm { get; set; } = 2500.0;
        public double SlabThicknessMm { get; set; } = 150.0;
        public double ShearStudDiameterMm { get; set; } = 19.0;
        public double ShearStudSpacingMm { get; set; } = 200.0;
    }
}
