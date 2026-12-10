using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public partial class HardwareHubView : UserControl
{
    private DeviceHubViewModel? _deviceHubVm;
    private HardwareHubViewModel? _hardwareHubVm;
    private ILocalizationService? _localization;
    private string _activeFilter = "All";

    public HardwareHubView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width);
        HardwareHubScrollViewer.SizeChanged += (_, _) =>
            ApplyResponsiveLayout(HardwareHubScrollViewer.ViewportWidth);
        ApplyFilter("All");
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _deviceHubVm = App.Services?.GetService<DeviceHubViewModel>();
            _localization = App.Services?.GetService<ILocalizationService>();
        }
        catch
        {
            // Safe fallback in design-time / isolated XAML tests
        }

        _hardwareHubVm = DataContext as HardwareHubViewModel;
        if (_deviceHubVm != null)
            DevicesSectionPanel.DataContext = _deviceHubVm;

        DetachTracking();
        if (_hardwareHubVm != null)
            _hardwareHubVm.PropertyChanged += OnHubPropertyChanged;
        if (_deviceHubVm != null)
            _deviceHubVm.PropertyChanged += OnHubPropertyChanged;

        _hardwareHubVm?.RefreshStatuses();
        _deviceHubVm?.RefreshStatuses();
        UpdateCombinedCompletionBadge();
        ApplyResponsiveLayout(HardwareHubScrollViewer.ViewportWidth > 0 ? HardwareHubScrollViewer.ViewportWidth : ActualWidth);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        DetachTracking();
    }

    private void DetachTracking()
    {
        if (_hardwareHubVm != null)
            _hardwareHubVm.PropertyChanged -= OnHubPropertyChanged;
        if (_deviceHubVm != null)
            _deviceHubVm.PropertyChanged -= OnHubPropertyChanged;
    }

    private void OnHubPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HardwareHubViewModel.TestedCount)
            or nameof(HardwareHubViewModel.CompletionSummary)
            or nameof(DeviceHubViewModel.TestedCount)
            or nameof(DeviceHubViewModel.CompletionSummary))
        {
            UpdateCombinedCompletionBadge();
        }
    }

    private void UpdateCombinedCompletionBadge()
    {
        if (_hardwareHubVm == null) return;
        if (_deviceHubVm == null)
        {
            CompletionBadgeText.Text = _hardwareHubVm.CompletionSummary;
            return;
        }

        var tested = _hardwareHubVm.TestedCount + _deviceHubVm.TestedCount;
        var total = _hardwareHubVm.TotalCount + _deviceHubVm.TotalCount;
        CompletionBadgeText.Text = _localization != null
            ? HardwareHubViewModel.FormatTestedSummary(_localization, tested, total)
            : $"{tested}/{total}";
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: string filter })
            ApplyFilter(filter);
    }

    private void ApplyFilter(string filter)
    {
        _activeFilter = filter;
        FilterAllButton.Tag = string.Equals(filter, "All", StringComparison.Ordinal);
        FilterHardwareButton.Tag = string.Equals(filter, "Hardware", StringComparison.Ordinal);
        FilterDevicesButton.Tag = string.Equals(filter, "Devices", StringComparison.Ordinal);

        HardwareSectionPanel.Visibility = filter is "All" or "Hardware" ? Visibility.Visible : Visibility.Collapsed;
        DevicesSectionPanel.Visibility = filter is "All" or "Devices" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyResponsiveLayout(double width)
    {
        var available = HardwareHubScrollViewer.ViewportWidth > 0
            ? HardwareHubScrollViewer.ViewportWidth
            : width;
        if (available <= 0) return;

        // Account for vertical scrollbar safety margin so WrapPanel never clips right edge
        var usable = Math.Max(240, available - 14);
        var cols = usable < 620 ? 1 : usable < 980 ? 2 : 3;
        const double gap = 10;
        var tileWidth = Math.Max(220, Math.Floor((usable - gap * cols) / cols));

        ResizeWrapTiles(HardwareWrapPanel, tileWidth);
        ResizeWrapTiles(DevicesWrapPanel, tileWidth);
    }

    private static void ResizeWrapTiles(WrapPanel panel, double tileWidth)
    {
        foreach (UIElement child in panel.Children)
        {
            if (child is FrameworkElement fe)
                fe.Width = tileWidth;
        }
    }

    private void OnHubTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string page })
        {
            App.Services.GetService<MainViewModel>()?.NavigateToCommand.Execute(page);
        }
    }
}
