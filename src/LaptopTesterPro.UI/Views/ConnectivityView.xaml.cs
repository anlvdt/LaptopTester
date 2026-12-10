using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class ConnectivityView : UserControl
{
    private bool _autoTriggered;

    public ConnectivityView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_autoTriggered) return;
        _autoTriggered = true;
        if (DataContext is ConnectivityViewModel vm && !vm.HasScannedOnce &&
            !vm.HasWiFi && !vm.HasBluetooth && !vm.HasEthernet && !vm.IsScanning)
        {
            try { _ = vm.ScanAllCommand.ExecuteAsync(null); } catch { }
        }
    }
}
