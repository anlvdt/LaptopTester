using System.Windows;
using System.Windows.Controls;

namespace LaptopTesterPro.UI.Views;

public partial class GuidedCheckView : UserControl
{
    public GuidedCheckView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width);
        Loaded += (_, _) => ApplyResponsiveLayout(ActualWidth);
    }

    private void ApplyResponsiveLayout(double width)
    {
        if (width <= 0) return;

        var singleCol = width < 720;
        PresetGrid.Columns = singleCol ? 1 : 3;
        PresetBuyUsedButton.Margin = singleCol ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 8, 0);
        PresetHealthButton.Margin = singleCol ? new Thickness(0, 0, 0, 8) : new Thickness(4, 0, 4, 0);
        PresetFullButton.Margin = singleCol ? new Thickness(0) : new Thickness(8, 0, 0, 0);
    }
}
