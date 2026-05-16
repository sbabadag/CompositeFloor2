namespace EU_CompositeFloor.Core.Models
{
    public enum RobotCaseKind
    {
        LoadCase,
        Combination
    }

    public sealed class RobotCaseInfo
    {
        public int Number { get; set; }
        public string Name { get; set; }
        public RobotCaseKind Kind { get; set; }

        public string DisplayName => $"{Name} ({Kind})";
    }
}
