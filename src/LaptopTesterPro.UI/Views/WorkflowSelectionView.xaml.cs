using System.Windows;
using System.Windows.Controls;

namespace LaptopTesterPro.UI.Views;

public partial class WorkflowSelectionView : UserControl
{
    public WorkflowSelectionView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width);
        Loaded += (_, _) => ApplyResponsiveLayout(ActualWidth);
    }

    private void ApplyResponsiveLayout(double width)
    {
        if (width <= 0) return;

        var singleColumn = width < 860;
        WorkflowCardsGrid.Columns = singleColumn ? 1 : 2;

        if (singleColumn)
        {
            BuyUsedCard.Margin = new Thickness(0, 0, 0, 10);
            PeriodicCard.Margin = new Thickness(0, 0, 0, 10);
            FullCard.Margin = new Thickness(0, 0, 0, 10);
            ShopCheckoutCard.Margin = new Thickness(0);
        }
        else
        {
            BuyUsedCard.Margin = new Thickness(0, 0, 8, 12);
            PeriodicCard.Margin = new Thickness(8, 0, 0, 12);
            FullCard.Margin = new Thickness(0, 0, 8, 0);
            ShopCheckoutCard.Margin = new Thickness(8, 0, 0, 0);
        }
    }
}
