using System.Windows.Media;

namespace EU_CompositeFloor.App.Models
{
    public sealed class PlanBeamItem
    {
        public string SectionName { get; set; }
        public double X1 { get; set; }
        public double Z1 { get; set; }
        public double X2 { get; set; }
        public double Z2 { get; set; }
        public bool IsSelected { get; set; }
        public Brush Stroke { get; set; }
        public double StrokeThickness { get; set; } = 1.5;
    }
}
