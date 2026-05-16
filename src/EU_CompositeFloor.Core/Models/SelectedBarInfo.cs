namespace EU_CompositeFloor.Core.Models
{
    public sealed class SelectedBarInfo
    {
        public int Number { get; set; }
        public string CurrentSectionName { get; set; }
        public string Label { get; set; }
        public BarMemberRole Role { get; set; } = BarMemberRole.Unknown;
        public bool IsDesignable { get; set; }
        public string RoleDescription { get; set; }

        public string DisplayName =>
            string.IsNullOrWhiteSpace(Label) ? $"Bar {Number}" : Label;
    }
}
