using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class AntiFakeView : UserControl
{
    private bool _autoTriggered;

    public AntiFakeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_autoTriggered) return;
        _autoTriggered = true;
        if (DataContext is AntiFakeViewModel vm && vm.Report == null && !vm.IsScanning)
        {
            try { _ = vm.ScanForSpoofingCommand.ExecuteAsync(null); } catch { }
        }
    }
}
