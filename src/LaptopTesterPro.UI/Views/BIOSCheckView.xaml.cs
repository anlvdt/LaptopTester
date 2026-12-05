using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;

namespace LaptopTesterPro.UI.Views;

public partial class BIOSCheckView : UserControl
{
    public BIOSCheckView()
    {
        InitializeComponent();
    }

    private void OnBiosOk(object sender, RoutedEventArgs e)
    {
        if (DataContext is BIOSCheckViewModel vm)
        {
            vm.SetBiosOk();
        }
        BtnOk.IsEnabled = false;
        BtnFail.IsEnabled = false;
    }

    private void OnBiosFail(object sender, RoutedEventArgs e)
    {
        if (DataContext is BIOSCheckViewModel vm)
        {
            vm.SetBiosFail();
        }
        BtnOk.IsEnabled = false;
        BtnFail.IsEnabled = false;
    }
}
