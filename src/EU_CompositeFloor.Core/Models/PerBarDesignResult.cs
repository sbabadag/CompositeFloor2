using EU_CompositeFloor.Core.Design;

namespace EU_CompositeFloor.Core.Models
{
    public sealed class PerBarDesignResult
    {
        public int BarNumber { get; set; }
        public string SpanLabel { get; set; }
        public BarMemberRole Role { get; set; }
        public bool WasDesigned { get; set; }
        public string SkippedReason { get; set; }
        public CompositeDesignResult DesignResult { get; set; }
        public CompositeDesignInput DesignInput { get; set; }
    }
}
