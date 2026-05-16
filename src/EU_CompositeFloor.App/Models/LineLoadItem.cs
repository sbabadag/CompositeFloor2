namespace EU_CompositeFloor.App.Models
{
    public sealed class LineLoadItem
    {
        public int Index { get; set; }
        public string StartLength { get; set; }
        public string EndLength { get; set; }
        public string StartOffset { get; set; }
        public string EndOffset { get; set; }
        public string StartForce { get; set; }
        public string EndForce { get; set; }
        public string Source { get; set; }
        public string Category { get; set; }
    }
}
