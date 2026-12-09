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
        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SubscribeToViewModel();
        ApplyResponsiveLayout(ActualWidth);
    }

    private void ApplyResponsiveLayout(double width)
    {
        if (width <= 0 || BatteryMainGrid == null) return;

        // Stack main columns on narrow viewports (< 980px); stack inner stress config below 1160px
        var stackMain = width < 980;
        if (stackMain)
        {
            BatteryLeftColumn.Width = new GridLength(1, GridUnitType.Star);
            BatteryRightColumn.Width = new GridLength(0);
            BatteryPrimaryRow.Height = new GridLength(1, GridUnitType.Star);
            BatterySecondaryRow.Height = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(BatteryRightPanel, 1);
            Grid.SetColumn(BatteryRightPanel, 0);
            BatteryLeftPanel.Margin = new Thickness(0, 0, 0, 8);
            BatteryRightPanel.Margin = new Thickness(0);
        }
        else
        {
            BatteryLeftColumn.Width = new GridLength(1, GridUnitType.Star);
            BatteryRightColumn.Width = new GridLength(1, GridUnitType.Star);
            BatteryPrimaryRow.Height = new GridLength(1, GridUnitType.Star);
            BatterySecondaryRow.Height = new GridLength(0);
            Grid.SetRow(BatteryRightPanel, 0);
            Grid.SetColumn(BatteryRightPanel, 1);
            BatteryLeftPanel.Margin = new Thickness(0, 0, 6, 0);
            BatteryRightPanel.Margin = new Thickness(6, 0, 0, 0);
        }

        // Stack inner stress config card (Detected Apps + Workload) when right panel is tight
        var stackConfig = !stackMain && width < 1160;
        if (stackConfig)
        {
            StressAppsColumn.Width = new GridLength(1, GridUnitType.Star);
            StressAppsColumn.MinWidth = 0;
            StressGapColumn.Width = new GridLength(0);
            StressWorkloadColumn.Width = new GridLength(0);
            StressConfigStackRow.Height = GridLength.Auto;
            Grid.SetRow(StressWorkloadCard, 1);
            Grid.SetColumn(StressWorkloadCard, 0);
            StressWorkloadCard.Margin = new Thickness(0, 6, 0, 0);
        }
        else
        {
            StressAppsColumn.Width = GridLength.Auto;
            StressAppsColumn.MinWidth = 120;
            StressGapColumn.Width = new GridLength(8);
            StressWorkloadColumn.Width = new GridLength(1, GridUnitType.Star);
            StressConfigStackRow.Height = new GridLength(0);
            Grid.SetRow(StressWorkloadCard, 0);
            Grid.SetColumn(StressWorkloadCard, 2);
            StressWorkloadCard.Margin = new Thickness(0);
        }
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
