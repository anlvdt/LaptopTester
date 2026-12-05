using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;
using Serilog;

namespace LaptopTesterPro.UI.Views;

public partial class ReportView : UserControl
{
    public ReportView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Loaded += (_, _) => ScheduleResponsiveLayout(ActualWidth);
        SizeChanged += (_, e) => ScheduleResponsiveLayout(e.NewSize.Width);
        ReportContentScrollViewer.SizeChanged += (_, e) => ScheduleResponsiveLayout(e.NewSize.Width);
    }

    private void ScheduleResponsiveLayout(double fallbackWidth)
    {
        Dispatcher.BeginInvoke(() => ApplyResponsiveLayout(fallbackWidth),
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ApplyResponsiveLayout(double width)
    {
        var availableWidth = ReportContentScrollViewer.ViewportWidth > 0
            ? ReportContentScrollViewer.ViewportWidth
            : width;
        if (availableWidth <= 0) return;

        ReportStatsGrid.Columns = availableWidth >= 1080 ? 5 : availableWidth >= 620 ? 3 : 2;
        ApplyHeaderLayout(availableWidth);

        if (availableWidth >= 760)
        {
            ReportPrimaryColumn.Width = new GridLength(1, GridUnitType.Star);
            ReportSecondaryColumn.Width = new GridLength(1, GridUnitType.Star);
            ReportActionColumn.Width = new GridLength(0);

            Place(HardwareResultsCard, row: 0, column: 0);
            Place(DeviceResultsCard, row: 0, column: 1);
            Place(ReportActionsCard, row: 1, column: 0, columnSpan: 2);
            HardwareResultsCard.Margin = new Thickness(0, 0, 6, 0);
            DeviceResultsCard.Margin = new Thickness(6, 0, 0, 0);
            ReportActionsCard.Margin = new Thickness(0, 12, 0, 0);
            HardwareResultsCard.VerticalAlignment = VerticalAlignment.Top;
            DeviceResultsCard.VerticalAlignment = VerticalAlignment.Top;
            ApplyActionLayout(availableWidth);
            return;
        }

        ReportPrimaryColumn.Width = new GridLength(1, GridUnitType.Star);
        ReportSecondaryColumn.Width = new GridLength(0);
        ReportActionColumn.Width = new GridLength(0);

        Place(HardwareResultsCard, row: 0, column: 0);
        Place(DeviceResultsCard, row: 1, column: 0);
        Place(ReportActionsCard, row: 2, column: 0);
        HardwareResultsCard.Margin = new Thickness(0, 0, 0, 12);
        DeviceResultsCard.Margin = new Thickness(0, 0, 0, 12);
        ReportActionsCard.Margin = new Thickness(0);
        HardwareResultsCard.VerticalAlignment = VerticalAlignment.Top;
        DeviceResultsCard.VerticalAlignment = VerticalAlignment.Top;
        ApplyActionLayout(availableWidth);
    }

    private void ApplyActionLayout(double availableWidth)
    {
        if (availableWidth >= 1180)
        {
            ReportExportColumn.Width = new GridLength(1.4, GridUnitType.Star);
            ReportOptionsColumn.Width = new GridLength(1.15, GridUnitType.Star);
            ReportRatingColumn.Width = new GridLength(0.65, GridUnitType.Star);
            Place(ReportExportGroup, row: 1, column: 0);
            Place(ReportOptionsGroup, row: 1, column: 1);
            Place(OverallRatingCard, row: 1, column: 2);
            ReportExportGroup.Margin = new Thickness(0, 0, 16, 0);
            ReportOptionsGroup.Margin = new Thickness(0, 0, 16, 0);
            OverallRatingCard.Margin = new Thickness(0);
            return;
        }

        if (availableWidth >= 760)
        {
            ReportExportColumn.Width = new GridLength(1, GridUnitType.Star);
            ReportOptionsColumn.Width = new GridLength(1, GridUnitType.Star);
            ReportRatingColumn.Width = new GridLength(0);
            Place(ReportExportGroup, row: 1, column: 0);
            Place(ReportOptionsGroup, row: 1, column: 1);
            Place(OverallRatingCard, row: 2, column: 0, columnSpan: 2);
            ReportExportGroup.Margin = new Thickness(0, 0, 12, 0);
            ReportOptionsGroup.Margin = new Thickness(0);
            OverallRatingCard.Margin = new Thickness(0, 12, 0, 0);
            return;
        }

        ReportExportColumn.Width = new GridLength(1, GridUnitType.Star);
        ReportOptionsColumn.Width = new GridLength(0);
        ReportRatingColumn.Width = new GridLength(0);
        Place(ReportExportGroup, row: 1, column: 0);
        Place(ReportOptionsGroup, row: 2, column: 0);
        Place(OverallRatingCard, row: 3, column: 0);
        ReportExportGroup.Margin = new Thickness(0, 0, 0, 12);
        ReportOptionsGroup.Margin = new Thickness(0, 0, 0, 12);
        OverallRatingCard.Margin = new Thickness(0);
    }

    private void ApplyHeaderLayout(double availableWidth)
    {
        if (availableWidth >= 860)
        {
            Place(ReportHeaderTitle, row: 0, column: 0);
            Place(ReportSourceFilter, row: 0, column: 1);
            Place(ReportMachineBadge, row: 0, column: 2);
            ReportHeaderTitle.Margin = new Thickness(0);
            ReportSourceFilter.Margin = new Thickness(0, 0, 12, 0);
            ReportMachineBadge.Margin = new Thickness(0);
            return;
        }

        Place(ReportHeaderTitle, row: 0, column: 0, columnSpan: 3);
        ReportHeaderTitle.Margin = new Thickness(0, 0, 0, 12);
        Place(ReportSourceFilter, row: 1, column: 0);

        if (availableWidth >= 620)
        {
            Place(ReportMachineBadge, row: 1, column: 1, columnSpan: 2);
            ReportSourceFilter.Margin = new Thickness(0, 0, 12, 0);
            ReportMachineBadge.Margin = new Thickness(0);
        }
        else
        {
            Place(ReportMachineBadge, row: 2, column: 0, columnSpan: 3);
            ReportSourceFilter.Margin = new Thickness(0, 0, 0, 8);
            ReportMachineBadge.Margin = new Thickness(0);
        }
    }

    private static void Place(FrameworkElement element, int row, int column, int rowSpan = 1, int columnSpan = 1)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        Grid.SetRowSpan(element, rowSpan);
        Grid.SetColumnSpan(element, columnSpan);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            // Refresh data from TestResultsStore each time view is shown
            if (DataContext is ReportViewModel vm)
            {
                await vm.RefreshFromStoreAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[ReportView] Failed to refresh report on load");
        }
    }
}
