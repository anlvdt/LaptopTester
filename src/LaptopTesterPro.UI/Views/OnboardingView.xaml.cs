using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class OnboardingView : UserControl
{
    public OnboardingView()
    {
        InitializeComponent();
    }

    private void StepIndicator_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string tagStr && int.TryParse(tagStr, out int step))
            GoToStep(step);
    }

    private void GoToStep(int step)
    {
        if (DataContext is OnboardingViewModel vm)
            vm.GoToStepCommand.Execute(step);
    }
}
