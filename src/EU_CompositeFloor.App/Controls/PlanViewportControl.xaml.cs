using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using EU_CompositeFloor.App.Models;
using EU_CompositeFloor.App.ViewModels;

namespace EU_CompositeFloor.App.Controls
{
    public partial class PlanViewportControl : UserControl
    {
        public PlanViewportControl()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            Loaded += (_, __) => RedrawBeams();
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is DesignShellViewModel oldVm)
            {
                oldVm.PlanBeams.CollectionChanged -= (_, __) => RedrawBeams();
            }

            if (e.NewValue is DesignShellViewModel newVm)
            {
                newVm.PlanBeams.CollectionChanged += (_, __) => RedrawBeams();
            }

            RedrawBeams();
        }

        private void RedrawBeams()
        {
            if (PlanCanvas == null || !(DataContext is DesignShellViewModel vm))
            {
                return;
            }

            for (var i = PlanCanvas.Children.Count - 1; i >= 0; i--)
            {
                if (PlanCanvas.Children[i] is Line || PlanCanvas.Children[i] is TextBlock)
                {
                    PlanCanvas.Children.RemoveAt(i);
                }
            }

            var y = 55.0;
            foreach (var beam in vm.PlanBeams)
            {
                var line = new Line
                {
                    X1 = 80,
                    Y1 = y,
                    X2 = 600,
                    Y2 = y,
                    Stroke = beam.Stroke ?? Brushes.Gray,
                    StrokeThickness = beam.StrokeThickness
                };
                PlanCanvas.Children.Add(line);

                var label = new TextBlock
                {
                    Text = beam.SectionName,
                    FontSize = 10,
                    Foreground = Brushes.DimGray
                };
                Canvas.SetLeft(label, 310);
                Canvas.SetTop(label, y - 14);
                PlanCanvas.Children.Add(label);

                y += 38;
            }
        }

        private void PlanCanvas_OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!(DataContext is DesignShellViewModel vm))
            {
                return;
            }

            var pos = e.GetPosition(PlanCanvas);
            vm.CursorPosition = $"x = {pos.X / 40:F2} m   z = {pos.Y / 40:F2} m";
        }
    }
}
