namespace EU_CompositeFloor.Core.Models
{
    public sealed class SteelProfileInfo
    {
        public string Name { get; set; }
        public EuropeanProfileFamily Family { get; set; }
        public string DatabaseName { get; set; }
        public string DisplayName => $"{Family} {Name} ({DatabaseName})";
    }
}
