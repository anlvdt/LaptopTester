using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using LaptopTesterPro.UI.ViewModels;
using Serilog;

namespace LaptopTesterPro.UI.Views;

public partial class BatteryTestView : UserControl
{
    private BatteryStressWidget? _stressWidget;
    private INotifyPropertyChanged? _subscribedVm;

    public BatteryTestView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SubscribeToViewModel();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnVmPropertyChanged;
            _subscribedVm = null;
        }

        _stressWidget?.ForceClose();
        _stressWidget = null;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        SubscribeToViewModel();
    }

    private void SubscribeToViewModel()
    {
        if (_subscribedVm != null)
        {
            _subscribedVm.PropertyChanged -= OnVmPropertyChanged;
            _subscribedVm = null;
        }

        if (IsLoaded && DataContext is INotifyPropertyChanged vm)
        {
            vm.PropertyChanged += OnVmPropertyChanged;
            _subscribedVm = vm;
        }
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BatteryTestViewModel.IsStressWidgetVisible))
            return;

        if (sender is not BatteryTestViewModel vm) return;

        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;

        _ = Dispatcher.BeginInvoke(() =>
        {
            try
            {
                if (!IsLoaded) return;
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
