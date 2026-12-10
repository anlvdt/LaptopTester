using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class LicenseCheckView : UserControl
{
    private bool _autoTriggered;

    public LicenseCheckView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_autoTriggered) return;
        _autoTriggered = true;
        if (DataContext is LicenseCheckViewModel vm && !vm.HasResult && !vm.IsChecking)
        {
            try { _ = vm.CheckLicenseCommand.ExecuteAsync(null); } catch { }
        }
    }
}
