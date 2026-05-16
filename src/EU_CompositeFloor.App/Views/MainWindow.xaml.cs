using System.ComponentModel;
using System.Windows;
using EU_CompositeFloor.App.ViewModels;

namespace EU_CompositeFloor.App.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            Closing += OnClosing;
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (DataContext is DesignShellViewModel viewModel)
            {
                viewModel.Dispose();
            }
        }
    }
}
