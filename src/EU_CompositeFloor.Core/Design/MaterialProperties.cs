namespace EU_CompositeFloor.Core.Design
{
    public sealed class MaterialProperties
    {
        public double SteelYieldStrengthMpa { get; set; }
        public double SteelModulusMpa { get; set; } = 210000.0;
        public double ConcreteCylinderStrengthMpa { get; set; }
        public double ConcreteDesignStrengthMpa { get; set; }
        public double ConcreteModulusMpa { get; set; }
    }
}
