using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public partial class DeviceHubView : UserControl
{
    public DeviceHubView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width);
        Loaded += (_, _) => ApplyResponsiveLayout(ActualWidth);
        DeviceHubScrollViewer.SizeChanged += (_, _) =>
            ApplyResponsiveLayout(DeviceHubScrollViewer.ViewportWidth);
    }

    private void ApplyResponsiveLayout(double width)
    {
        var availableWidth = DeviceHubScrollViewer.ViewportWidth > 0
            ? DeviceHubScrollViewer.ViewportWidth
            : width;
        if (availableWidth <= 0) return;

        var columns = availableWidth < 820 ? 1 : availableWidth < 1400 ? 2 : 3;
        var totalGap = 12 * (columns - 1);
        var columnWidth = Math.Max(240, Math.Floor((availableWidth - totalGap) / columns));

        DeviceInputColumn.Width = columnWidth;
        DeviceMediaColumn.Width = columnWidth;
        DeviceSecurityColumn.Width = columnWidth;

        DeviceInputColumn.Margin = new Thickness(0, 0, columns > 1 ? 12 : 0, 16);
        DeviceMediaColumn.Margin = new Thickness(0, 0, columns == 3 ? 12 : 0, 16);
        DeviceSecurityColumn.Margin = new Thickness(0, 0, 0, 16);
    }

    private void OnHubTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string page })
        {
            App.Services.GetService<MainViewModel>()?.NavigateToCommand.Execute(page);
        }
    }
}
