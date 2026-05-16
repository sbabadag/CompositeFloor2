using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace EU_CompositeFloor.App.ViewModels
{
    /// <summary>
    /// Shows the busy overlay, yields to WPF for rendering, then runs Robot/COM work on the UI thread.
    /// </summary>
    internal static class BusyOperationRunner
    {
        public static async Task RunAsync(
            DesignShellViewModel vm,
            string message,
            bool indeterminate,
            Action<Action<double>> work)
        {
            if (vm == null)
            {
                throw new ArgumentNullException(nameof(vm));
            }

            if (work == null)
            {
                throw new ArgumentNullException(nameof(work));
            }

            if (vm.IsBusy)
            {
                return;
            }

            vm.BeginBusy(message, indeterminate);
            try
            {
                await YieldToUiAsync().ConfigureAwait(true);
                EnsureUiThread();
                work(vm.ReportProgress);
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
            finally
            {
                vm.EndBusy();
            }
        }

        private static async Task YieldToUiAsync()
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
            {
                await Task.Delay(80).ConfigureAwait(false);
                return;
            }

            await dispatcher.InvokeAsync(
                () => { },
                DispatcherPriority.Render).Task.ConfigureAwait(true);

            await Task.Delay(40).ConfigureAwait(true);
        }

        private static void EnsureUiThread()
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                throw new InvalidOperationException("Robot operations must run on the UI thread.");
            }
        }

        private static void ShowError(Exception ex)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                MessageBox.Show(
                    ex.Message,
                    "Operation failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            dispatcher.Invoke(() => ShowError(ex));
        }
    }
}
