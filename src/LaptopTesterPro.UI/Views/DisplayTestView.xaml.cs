using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LaptopTesterPro.UI.Views;

public partial class DisplayTestView : UserControl
{
    private readonly ILocalizationService? _loc;
    private string L(string key) => _loc?.Get(key) ?? key;

    public DisplayTestView()
    {
        _loc = App.Services.GetService<ILocalizationService>();
        InitializeComponent();
    }

    private void OnColorTestClick(object sender, RoutedEventArgs e)
    {
        var window = new FullScreenTestWindow(deadPixelMode: false);
        window.Owner = Window.GetWindow(this);
        window.ShowDialog();
        ApplyFullScreenResult(window);
    }

    private void OnDeadPixelTestClick(object sender, RoutedEventArgs e)
    {
        var window = new FullScreenTestWindow(deadPixelMode: true);
        window.Owner = Window.GetWindow(this);
        window.ShowDialog();

        var deadPixels = window.GetDeadPixelCount();
        if (DataContext is DisplayTestViewModel vm
            && window.Result != FullScreenTestWindow.DisplayTestResult.Skipped)
        {
            vm.DeadPixelCount = deadPixels;
            if (deadPixels > 0)
            {
                vm.StatusMessage = string.Format(L("display.deadPixelsFound"), deadPixels);
            }
            else
            {
                vm.StatusMessage = L("display.noDeadPixels");
            }
        }

        ApplyFullScreenResult(window);
    }

    private void OnGradientTestClick(object sender, RoutedEventArgs e)
    {
        var window = new FullScreenTestWindow(deadPixelMode: false, gradientMode: true);
        window.Owner = Window.GetWindow(this);
        window.ShowDialog();
        ApplyFullScreenResult(window);
    }

    private void ApplyFullScreenResult(FullScreenTestWindow window)
    {
        if (DataContext is not DisplayTestViewModel vm) return;

        switch (window.Result)
        {
            case FullScreenTestWindow.DisplayTestResult.Passed:
                vm.ConfirmPassedCommand.Execute(null);
                break;
            case FullScreenTestWindow.DisplayTestResult.Failed:
                vm.ConfirmFailedCommand.Execute(null);
                break;
            case FullScreenTestWindow.DisplayTestResult.Skipped:
                vm.SkipTestCommand.Execute(null);
                break;
        }
    }
}
