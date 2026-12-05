using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;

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
        
        _batteryCapacityWh = _chargerService.GetBatteryCapacityWh();
        UpdatePowerStatus();
        
        // Auto-update every 2 seconds
        _autoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _autoTimer.Tick += (_, _) => UpdatePowerStatus();
        _autoTimer.Start();
    }
    
    private string L(string key) => _loc.Get(key) ?? key;

    private void UpdatePowerStatus()
    {
        try
        {
            var power = _chargerService.GetPowerStatus();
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
        catch (Exception ex) { Serilog.Log.Debug(ex, "[Charger] Power status unavailable"); }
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
    private void StartTest()
    {
        var power = _chargerService.GetPowerStatus();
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

        _testTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _testTimer.Tick += (_, _) => UpdatePowerStatus();
        _testTimer.Start();
    }

    [RelayCommand]
    private void StopTest()
    {
        IsTesting = false;
        _testTimer?.Stop();
        _testTimer = null;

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
    }

    public void Dispose()
    {
        _autoTimer?.Stop();
        _autoTimer = null;
        _testTimer?.Stop();
        _testTimer = null;
        IsTesting = false;
    }
}
