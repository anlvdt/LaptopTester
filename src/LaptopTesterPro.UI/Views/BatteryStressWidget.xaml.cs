using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views
{
    public partial class BatteryStressWidget : Window
    {
        public BatteryStressWidget()
        {
            InitializeComponent();
            
            // Position at top-right of primary screen
            var screen = SystemParameters.WorkArea;
            Left = screen.Right - Width - 20;
            Top = 20;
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
        /// Intercept window close to use Hide() instead, so the window can be re-shown.
        /// Only truly close when the application is shutting down.
        /// </summary>
        protected override void OnClosing(CancelEventArgs e)
        {
            if (Application.Current?.ShutdownMode == ShutdownMode.OnExplicitShutdown ||
                Application.Current?.MainWindow == null ||
                !Application.Current.MainWindow.IsLoaded)
            {
                base.OnClosing(e);
                return;
            }

            // Hide instead of close so the instance can be reused
            e.Cancel = true;
            Hide();
        }
    }
}
