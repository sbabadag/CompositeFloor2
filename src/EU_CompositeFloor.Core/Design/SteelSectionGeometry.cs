namespace EU_CompositeFloor.Core.Design
{
    /// <summary>
    /// Rolled I-section geometry (dimensions in mm, area mm², inertia mm⁴, modulus mm³).
    /// </summary>
    public sealed class SteelSectionGeometry
    {
        public string Name { get; set; }
        public double HeightMm { get; set; }
        public double FlangeWidthMm { get; set; }
        public double WebThicknessMm { get; set; }
        public double FlangeThicknessMm { get; set; }
        public double AreaMm2 { get; set; }
        public double InertiaYMm4 { get; set; }
        public double PlasticModulusYMm3 { get; set; }
        public double ElasticModulusYMm3 { get; set; }

        public double WebAreaMm2 => HeightMm * WebThicknessMm;
        public double ClearWebHeightMm => HeightMm - 2.0 * FlangeThicknessMm;
    }
}
