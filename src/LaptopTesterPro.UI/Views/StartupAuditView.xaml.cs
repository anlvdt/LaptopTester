using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class StartupAuditView : UserControl
{
    private bool _autoTriggered;

    public StartupAuditView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_autoTriggered) return;
        _autoTriggered = true;
        if (DataContext is StartupAuditViewModel vm && !vm.HasResult && !vm.IsBusy)
        {
            try { _ = vm.AnalyzeCommand.ExecuteAsync(null); } catch { }
        }
    }
}
