namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Built-in composite floor load combinations for section optimisation (EN 1990 style).
    /// Design never reads RSA combination results — only basic load cases (G, Q) are taken from Robot.
    /// </summary>
    public sealed class CompositeFloorCombinationDefinition
    {
        public const string PluginUlsFilterName = "CF: 1.35G+1.50Q";

        public string DisplayName { get; set; } = PluginUlsFilterName;

        /// <summary>ULS factor on permanent (G).</summary>
        public double GammaG { get; set; } = 1.35;

        /// <summary>ULS factor on variable (Q).</summary>
        public double GammaQ { get; set; } = 1.50;

        /// <summary>Serviceability factor on G for deflection envelope.</summary>
        public double DeflectionGammaG { get; set; } = 1.0;

        /// <summary>Serviceability factor on Q for deflection envelope.</summary>
        public double DeflectionGammaQ { get; set; } = 1.0;

        public static CompositeFloorCombinationDefinition DefaultUls() => new CompositeFloorCombinationDefinition();
    }
}
