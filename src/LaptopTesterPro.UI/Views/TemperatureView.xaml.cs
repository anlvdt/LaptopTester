using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class TemperatureView : UserControl
{
    private bool _autoTriggered;

    public TemperatureView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_autoTriggered) return;
        _autoTriggered = true;
        if (DataContext is TemperatureViewModel vm && vm.Readings.Count == 0 && !vm.IsMonitoring)
        {
            try { _ = vm.RefreshOnceCommand.ExecuteAsync(null); } catch { }
        }
    }
}
