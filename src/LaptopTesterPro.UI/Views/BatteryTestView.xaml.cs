using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;
using Serilog;

namespace LaptopTesterPro.UI.Views;

public partial class BatteryTestView : UserControl
{
    private BatteryStressWidget? _stressWidget;

    public BatteryTestView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Unloaded += OnUnloaded;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is INotifyPropertyChanged vm)
            vm.PropertyChanged -= OnVmPropertyChanged;
        _stressWidget?.Close();
        _stressWidget = null;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is INotifyPropertyChanged oldVm)
            oldVm.PropertyChanged -= OnVmPropertyChanged;
        if (e.NewValue is INotifyPropertyChanged newVm)
            newVm.PropertyChanged += OnVmPropertyChanged;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BatteryTestViewModel.IsStressWidgetVisible))
            return;

        if (sender is not BatteryTestViewModel vm) return;

        Dispatcher.Invoke(() =>
        {
            try
            {
                if (vm.IsStressWidgetVisible)
                {
                    _stressWidget ??= new BatteryStressWidget();
                    _stressWidget.DataContext = vm;
                    _stressWidget.Show();
                }
                else
                {
                    _stressWidget?.Hide();
                }
            }
            catch (System.Exception ex)
            {
                // Widget is optional — log and continue
                Log.Warning(ex, "[BatteryTestView] Widget lifecycle error");
            }
        });
    }
}
