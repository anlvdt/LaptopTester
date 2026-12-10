using System.Windows;
using System.Windows.Controls;

namespace LaptopTesterPro.UI.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width);
        Loaded += (_, _) => ApplyResponsiveLayout(ActualWidth);
    }

    private void ApplyResponsiveLayout(double width)
    {
        if (width <= 0) return;

        var singleCol = width < 720;
        IntentGrid.Columns = singleCol ? 1 : 3;
        IntentBuyUsedButton.Margin = singleCol ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 8, 0);
        IntentHealthButton.Margin = singleCol ? new Thickness(0, 0, 0, 8) : new Thickness(4, 0, 4, 0);
        IntentProToolsButton.Margin = singleCol ? new Thickness(0) : new Thickness(8, 0, 0, 0);

        var showSingleRecommend = singleCol || WorkflowCardButton.Visibility != Visibility.Visible;
        RecommendedGrid.Columns = showSingleRecommend ? 1 : 2;
        LiveSummaryCardButton.Margin = showSingleRecommend ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 8, 0);
        WorkflowCardButton.Margin = showSingleRecommend ? new Thickness(0) : new Thickness(8, 0, 0, 0);

        var stackHeader = width < 860;
        Grid.SetRow(HeaderActions, stackHeader ? 1 : 0);
        Grid.SetColumn(HeaderActions, stackHeader ? 0 : 1);
        HeaderActions.HorizontalAlignment = stackHeader
            ? HorizontalAlignment.Left
            : HorizontalAlignment.Right;
        HeaderActions.Margin = stackHeader
            ? new Thickness(0, 10, 0, 0)
            : new Thickness(0);

        var stacked = width < 960;
        if (stacked)
        {
            SystemInfoColumn.Width = new GridLength(1, GridUnitType.Star);
            IntroColumn.Width = new GridLength(0);
            IntroStackRow.Height = GridLength.Auto;
            Grid.SetRow(AppIntroCard, 1);
            Grid.SetColumn(AppIntroCard, 0);
            SystemInfoCard.Margin = new Thickness(0);
            AppIntroCard.Margin = new Thickness(0, 12, 0, 0);
        }
        else
        {
            SystemInfoColumn.Width = new GridLength(0.95, GridUnitType.Star);
            IntroColumn.Width = new GridLength(1.05, GridUnitType.Star);
            IntroStackRow.Height = new GridLength(0);
            Grid.SetRow(AppIntroCard, 0);
            Grid.SetColumn(AppIntroCard, 1);
            SystemInfoCard.Margin = new Thickness(0, 0, 8, 0);
            AppIntroCard.Margin = new Thickness(8, 0, 0, 0);
        }
    }
}
