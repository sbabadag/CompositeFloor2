namespace EU_CompositeFloor.Core.Models
{
    public sealed class NodeReactionSummary
    {
        public int NodeNumber { get; set; }
        public string CaseName { get; set; }
        public double RzKn { get; set; }
        public double MyKnm { get; set; }
    }
}
