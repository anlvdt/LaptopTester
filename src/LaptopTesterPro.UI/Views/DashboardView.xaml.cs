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
        RecommendedGrid.Columns = singleCol ? 1 : 3;
        IntentBuyUsedButton.Margin = singleCol ? new Thickness(0, 0, 0, 10) : new Thickness(0, 0, 10, 0);
        IntentHealthButton.Margin = singleCol ? new Thickness(0, 0, 0, 10) : new Thickness(5, 0, 5, 0);
        IntentFullButton.Margin = singleCol ? new Thickness(0) : new Thickness(10, 0, 0, 0);
    }
}
