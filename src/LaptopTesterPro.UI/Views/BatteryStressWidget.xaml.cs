using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views
{
    public partial class BatteryStressWidget : Window
    {
        private bool _forceClosing;

        public BatteryStressWidget()
        {
            InitializeComponent();

            // Position at top-right of primary screen
            var screen = SystemParameters.WorkArea;
            Left = screen.Right - Width - 20;
            Top = 20;
        }

        /// <summary>
        /// Truly closes the widget window when its owning view unloads, avoiding hidden-window leaks.
        /// </summary>
        public void ForceClose()
        {
            _forceClosing = true;
            Close();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            // Notify ViewModel so it stays in sync
            if (DataContext is BatteryTestViewModel vm)
                vm.IsStressWidgetVisible = false;
            else
                Hide();
        }

        /// <summary>
        /// Intercept user close to use Hide() instead so the window can be re-shown.
        /// Truly closes on ForceClose() or application shutdown.
        /// </summary>
        protected override void OnClosing(CancelEventArgs e)
        {
            if (_forceClosing ||
                Application.Current?.ShutdownMode == ShutdownMode.OnExplicitShutdown ||
                Application.Current?.MainWindow == null ||
                !Application.Current.MainWindow.IsLoaded)
            {
                base.OnClosing(e);
                return;
            }

            // Hide instead of close so the instance can be reused while view is active
            e.Cancel = true;
            Hide();
        }
    }
}
