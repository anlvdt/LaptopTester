using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public partial class HardwareHubView : UserControl
{
    public HardwareHubView()
    {
        InitializeComponent();
        SizeChanged += (_, _) =>
        {
            var cols = ActualWidth < 700 ? 1 : ActualWidth < 1000 ? 2 : 3;
            HubGrid1.Columns = cols;
            HubGrid2.Columns = cols;
            HubGrid3.Columns = cols;
        };
    }

    private void OnHubTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string page })
        {
            App.Services.GetService<MainViewModel>()?.NavigateToCommand.Execute(page);
        }
    }
}
