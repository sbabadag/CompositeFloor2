namespace EU_CompositeFloor.Core.Models
{
    /// <summary>
    /// A line or area load record from RSA applied to (or tributary to) a bar.
    /// </summary>
    public sealed class RobotBarLineLoadDetail
    {
        public int Index { get; set; }
        public string CaseName { get; set; }
        public string Category { get; set; }
        public string Source { get; set; }
        public double StartPositionRel { get; set; }
        public double EndPositionRel { get; set; }
        public double StartOffsetM { get; set; }
        public double EndOffsetM { get; set; }
        public double StartForceKnPerM { get; set; }
        public double EndForceKnPerM { get; set; }
        public bool IsAreaLoad { get; set; }
        public double AreaPressureKnM2 { get; set; }
        public double? TributaryWidthM { get; set; }
    }
}
