using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class ChargerTestViewModel : ObservableObject, IDisposable
{
    private readonly IChargerTestService _chargerService;
    private readonly ILocalizationService _loc;

    private DispatcherTimer? _autoTimer;
    private DispatcherTimer? _testTimer;
    private DateTime _testStartTime;
    private readonly List<double> _wattageReadings = new();
    private double _batteryCapacityWh;

    // For percentage-based power estimation
    private int _lastBatteryPercent = -1;
    private DateTime _lastPercentChangeTime;
    private double _estimatedWattageFromPercent;
    private int _pollBusy;
    private bool _disposed;

    // === Observable Properties ===

    [ObservableProperty] private int _batteryPercent;
    [ObservableProperty] private bool _hasBattery;
    [ObservableProperty] private string _batteryStatusText = "--";
    [ObservableProperty] private bool _isCharging;
    [ObservableProperty] private string _chargingStatusText = "";
    [ObservableProperty] private string _chargingStatusColor = "TextMuted"; // Resource key

    [ObservableProperty] private string _currentWattageText = "-- W";
    [ObservableProperty] private string _currentVoltageText = "-- V";

    [ObservableProperty] private string _avgWattageText = "-- W";
    [ObservableProperty] private string _maxWattageText = "-- W";
    [ObservableProperty] private string _testDurationText = "--:--";
    [ObservableProperty] private string _sampleCountText = "0";

    [ObservableProperty] private string _adapterAssessmentText = "";
    [ObservableProperty] private string _adapterAssessmentColor = "TextMuted";

    [ObservableProperty] private string _statusText = "";

    [ObservableProperty] private bool _isTesting;
    [ObservableProperty] private bool _isStartButtonVisible = true;
    [ObservableProperty] private bool _isStopButtonVisible;

    public ChargerTestViewModel(IChargerTestService chargerService, ILocalizationService localizationService)
    {
        _chargerService = chargerService;
        _loc = localizationService;

        StatusText = _loc.Get("charger.subtitle") ?? "";
        AdapterAssessmentText = _loc.Get("charger.needData") ?? "";
        ChargingStatusText = _loc.Get("charger.notPlugged") ?? "";

        // Offload initial WMI battery capacity & power status probes off the UI thread
        _ = InitializePowerStatusAsync();

        // Auto-update every 2 seconds (poll WMI off UI thread)
        _autoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _autoTimer.Tick += async (_, _) => await PollPowerStatusAsync();
        _autoTimer.Start();
    }

    private string L(string key) => _loc.Get(key) ?? key;

    private async Task InitializePowerStatusAsync()
    {
        if (_disposed) return;

        try
        {
            var (capacityWh, power) = await Task.Run(() =>
            {
                var capacity = _chargerService.GetBatteryCapacityWh();
                var status = _chargerService.GetPowerStatus();
                return (capacity, status);
            });

            if (_disposed) return;
            _batteryCapacityWh = capacityWh;

            await RunOnUiAsync(() => ApplyPowerStatus(power));
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Charger] Initial power status unavailable");
        }
    }

    private async Task RunOnUiAsync(Action action)
    {
        if (_disposed) return;

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            await dispatcher.InvokeAsync(() =>
            {
                if (!_disposed) action();
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            action();
        }
    }

    private async Task PollPowerStatusAsync()
    {
        if (_disposed || Interlocked.CompareExchange(ref _pollBusy, 1, 0) != 0)
            return;

        try
        {
            var power = await Task.Run(() => _chargerService.GetPowerStatus());
            if (_disposed) return;

            await RunOnUiAsync(() => ApplyPowerStatus(power));
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Charger] Async power status unavailable");
        }
        finally
        {
            Interlocked.Exchange(ref _pollBusy, 0);
        }
    }

    private void ApplyPowerStatus(ChargerPowerStatus power)
    {
        try
        {
            HasBattery = power.HasBattery;
            BatteryPercent = power.BatteryPercent;
            BatteryStatusText = power.HasBattery ? $"{power.BatteryPercent}%" : L("charger.noBattery");
            IsCharging = power.IsCharging;

            if (!power.HasBattery)
            {
                IsCharging = false;
                ChargingStatusText = L("charger.noBattery");
                ChargingStatusColor = "TextMuted";
                CurrentWattageText = "-- W";
                CurrentVoltageText = "-- V";
                StatusText = L("charger.noBatteryDetails");
                if (IsTesting)
                {
                    IsTesting = false;
                    _testTimer?.Stop();
                    _testTimer = null;
                    if (!_disposed) _autoTimer?.Start();
                    IsStartButtonVisible = true;
                    IsStopButtonVisible = false;
                }
                return;
            }

            if (power.IsCharging)
            {
                ChargingStatusText = L("dashboard.charging");
                ChargingStatusColor = "Success";
            }
            else
            {
                ChargingStatusText = L("charger.notPlugged");
                ChargingStatusColor = "TextMuted";
            }

            var wattage = power.WattageW;
            var voltage = power.VoltageV;

            // If WMI doesn't return data, estimate from battery % change
            if (wattage == 0 && power.IsCharging && IsTesting)
            {
                wattage = _chargerService.EstimateWattageFromPercentChange(
                    power.BatteryPercent, _batteryCapacityWh,
                    ref _lastBatteryPercent, ref _lastPercentChangeTime, ref _estimatedWattageFromPercent);
            }

            if (wattage > 0)
            {
                CurrentWattageText = $"{wattage:F1} W";
                CurrentVoltageText = voltage > 0 ? $"{voltage:F1} V" : "-- V";

                if (IsTesting)
                {
                    _wattageReadings.Add(wattage);
                    UpdateTestResults();
                }
            }
            else
            {
                CurrentWattageText = "-- W";
                CurrentVoltageText = voltage > 0 ? $"{voltage:F1} V" : "-- V";

                if (IsTesting && _wattageReadings.Count == 0)
                {
                    StatusText = L("charger.waitingData");
                }
            }
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Charger] ApplyPowerStatus failed"); }
    }

    private void UpdateTestResults()
    {
        if (_wattageReadings.Count == 0) return;

        var elapsed = DateTime.Now - _testStartTime;
        var avgWattage = _wattageReadings.Average();
        var maxWattage = _wattageReadings.Max();

        AvgWattageText = $"{avgWattage:F1} W";
        MaxWattageText = $"{maxWattage:F1} W";
        TestDurationText = $"{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
        SampleCountText = _wattageReadings.Count.ToString();
    }

    [RelayCommand]
    private async Task StartTestAsync()
    {
        if (_disposed || IsTesting) return;

        var power = await Task.Run(() => _chargerService.GetPowerStatus());
        if (_disposed || IsTesting) return;

        ApplyPowerStatus(power);
        if (!power.HasBattery)
        {
            StatusText = L("charger.noBatteryDetails");
            return;
        }
        if (!power.IsCharging)
        {
            // View layer should display the dialog — ViewModel just provides the info
            StatusText = L("charger.plugFirst");
            return;
        }

        _autoTimer?.Stop();
        IsTesting = true;
        IsStartButtonVisible = false;
        IsStopButtonVisible = true;
        _testStartTime = DateTime.Now;
        _wattageReadings.Clear();

        // Reset percent tracking
        _lastBatteryPercent = power.BatteryPercent;
        _lastPercentChangeTime = DateTime.Now;
        _estimatedWattageFromPercent = 0;

        StatusText = L("charger.measuring");

        _testTimer?.Stop();
        _testTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _testTimer.Tick += async (_, _) => await PollPowerStatusAsync();
        _testTimer.Start();
    }

    [RelayCommand]
    private void StopTest()
    {
        IsTesting = false;
        _testTimer?.Stop();
        _testTimer = null;
        if (!_disposed)
            _autoTimer?.Start();

        IsStartButtonVisible = true;
        IsStopButtonVisible = false;
        StatusText = L("charger.stopped");

        UpdateTestResults();
        RunAssessment();
    }

    private void RunAssessment()
    {
        var assessment = _chargerService.AssessAdapter(_wattageReadings);

        var text = string.Format(L(assessment.AssessmentKey), assessment.MaxWattage.ToString("F0"));
        if (assessment.IsUnstable)
        {
            text += "\n" + L("charger.unstable");
        }

        AdapterAssessmentText = text;
        AdapterAssessmentColor = assessment.AssessmentColor;

        TestStatus? storeStatus = assessment.AssessmentColor switch
        {
            "Success" => TestStatus.Passed,
            "Warning" => TestStatus.Warning,
            "Error" => TestStatus.Failed,
            _ => null
        };
        if (storeStatus.HasValue)
        {
            var summary = text.Replace("\r\n", " — ").Replace("\n", " — ");
            TestResultsStore.Instance.UpdateResult(TestNames.Charger, storeStatus.Value, summary, TestSource.Manual);
        }
    }

    public void Deactivate()
    {
        _autoTimer?.Stop();
        _testTimer?.Stop();
        _testTimer = null;
        if (IsTesting)
        {
            IsTesting = false;
            IsStartButtonVisible = true;
            IsStopButtonVisible = false;
        }
    }

    public void Activate()
    {
        if (_disposed || IsTesting) return;
        _autoTimer?.Start();
        _ = PollPowerStatusAsync();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _autoTimer?.Stop();
        _autoTimer = null;
        _testTimer?.Stop();
        _testTimer = null;
        IsTesting = false;
    }
}
