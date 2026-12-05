using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public partial class ActiveWorkflowView : UserControl
{
    public ActiveWorkflowView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Refresh progress when view is loaded
        if (DataContext is ActiveWorkflowViewModel vm)
        {
            vm.RefreshProgress();
        }
    }

    private void NavigateToWorkflowSelection(object sender, RoutedEventArgs e)
    {
        var mainVm = App.Services.GetService<MainViewModel>();
        mainVm?.NavigateToCommand.Execute("WorkflowSelection");
    }
}
