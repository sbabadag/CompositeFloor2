namespace EU_CompositeFloor.Core.Models
{
    /// <summary>
    /// Envelope of internal forces and deflection along a bar for one analysis case (or all cases).
    /// </summary>
    public sealed class BarForceEnvelope
    {
        public int BarNumber { get; set; }
        public string SpanLabel { get; set; }
        public string CaseName { get; set; }
        public int StartNode { get; set; }
        public int EndNode { get; set; }
        public double LengthM { get; set; }

        public double VminKn { get; set; }
        public double VmaxKn { get; set; }
        public double MminKnm { get; set; }
        public double MmaxKnm { get; set; }
        public double DeltaMinMm { get; set; }
        public double DeltaMaxMm { get; set; }

        public double VminPositionM { get; set; }
        public double VmaxPositionM { get; set; }
        public double MminPositionM { get; set; }
        public double MmaxPositionM { get; set; }
        public double DeltaMinPositionM { get; set; }
        public double DeltaMaxPositionM { get; set; }
    }
}
