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
    private ChargerPowerStatus? _lastPowerStatus;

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

        Texts.Set(nameof(StatusText), () => _loc.Get("charger.subtitle") ?? "", v => StatusText = v);
        Texts.Set(nameof(AdapterAssessmentText), () => _loc.Get("charger.needData") ?? "", v => AdapterAssessmentText = v);
        Texts.Set(nameof(ChargingStatusText), () => _loc.Get("charger.notPlugged") ?? "", v => ChargingStatusText = v);

        // Offload initial WMI battery capacity & power status probes off the UI thread
        _ = InitializePowerStatusAsync();

        // Auto-update every 2 seconds (poll WMI off UI thread)
        _autoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _autoTimer.Tick += async (_, _) => await PollPowerStatusAsync();
        _autoTimer.Start();
    }

    private string L(string key) => _loc.Get(key) ?? key;
    private string LOr(string key, string fallback)
    {
        var val = L(key);
        return !string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal)
            ? val
            : fallback;
    }
    // Rebuilds code-built text when the language changes (P2-04).
    private LocalizedTextTracker? _texts;
    private LocalizedTextTracker Texts => _texts ??= new LocalizedTextTracker(_loc);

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
            _lastPowerStatus = power;
            HasBattery = power.HasBattery;
            BatteryPercent = power.BatteryPercent;
            Texts.Set(nameof(BatteryStatusText), () => power.HasBattery ? $"{power.BatteryPercent}%" : L("charger.noBattery"), v => BatteryStatusText = v);
            IsCharging = power.IsCharging;
            if (power.HasBattery)
                TestResultsStore.Instance.UpdateContext(ctx => ctx.IsOnAcPower = power.IsCharging);

            if (!power.HasBattery)
            {
                IsCharging = false;
                Texts.Set(nameof(ChargingStatusText), () => L("charger.noBattery"), v => ChargingStatusText = v);
                ChargingStatusColor = "TextMuted";
                CurrentWattageText = "-- W";
                CurrentVoltageText = "-- V";
                Texts.Set(nameof(StatusText), () => L("charger.noBatteryDetails"), v => StatusText = v);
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

            var wattage = power.WattageW;
            var voltage = power.VoltageV;

            if (power.IsCharging)
            {
                if (wattage == 0 && !power.EffectivelyCharging &&
                    (power.BatteryPercent <= 5 || (voltage > 0 && voltage < 8.5)))
                {
                    Texts.Set(nameof(ChargingStatusText), () => L("charger.acBatteryNotCharging"), v => ChargingStatusText = v);
                    ChargingStatusColor = "Warning";
                }
                else if (wattage == 0 && !power.EffectivelyCharging && power.BatteryPercent >= 80)
                {
                    Texts.Set(nameof(ChargingStatusText), () => L("charger.acBatteryFull"), v => ChargingStatusText = v);
                    ChargingStatusColor = "Success";
                }
                else if (wattage == 0 && power.IsActivelyCharging == false && power.BatteryPercent < 80)
                {
                    Texts.Set(nameof(ChargingStatusText), () => LOr("charger.noChargeOnAc", "AC connected but battery is not charging (0W)"), v => ChargingStatusText = v);
                    ChargingStatusColor = "Warning";
                }
                else
                {
                    Texts.Set(nameof(ChargingStatusText), () => L("dashboard.charging"), v => ChargingStatusText = v);
                    ChargingStatusColor = "Success";
                }
            }
            else
            {
                Texts.Set(nameof(ChargingStatusText), () => L("charger.notPlugged"), v => ChargingStatusText = v);
                ChargingStatusColor = "TextMuted";
            }

            // If WMI/NtPower doesn't return live charge rate, estimate from battery % change when charging
            if (wattage == 0 && power.IsCharging && IsTesting && power.EffectivelyCharging)
            {
                wattage = _chargerService.EstimateWattageFromPercentChange(
                    power.BatteryPercent, _batteryCapacityWh,
                    ref _lastBatteryPercent, ref _lastPercentChangeTime, ref _estimatedWattageFromPercent);
            }

            if (IsTesting)
            {
                var elapsed = DateTime.Now - _testStartTime;
                TestDurationText = $"{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
            }

            if (wattage > 0)
            {
                CurrentWattageText = $"{wattage:F1} W";
                CurrentVoltageText = voltage > 0 ? $"{voltage:F1} V" : "-- V";

                if (IsTesting)
                {
                    _wattageReadings.Add(wattage);
                    UpdateTestResults();
                    if (_wattageReadings.Count >= 5)
                        RunAssessment();
                }
            }
            else if (power.IsCharging)
            {
                CurrentWattageText = $"{0.0:F1} W";
                CurrentVoltageText = voltage > 0 ? $"{voltage:F1} V" : "-- V";

                if (IsTesting)
                {
                    _wattageReadings.Add(0.0);
                    UpdateTestResults();
                    if (_wattageReadings.Count >= 5)
                        RunAssessment();
                }

                if (!power.EffectivelyCharging &&
                    (power.BatteryPercent <= 5 || (voltage > 0 && voltage < 8.5)))
                {
                    Texts.Set(nameof(StatusText), () => string.Format(
                        L("charger.batteryNotAcceptingCharge"),
                        power.BatteryPercent,
                        CurrentVoltageText), v => StatusText = v);
                }
                else if (!power.EffectivelyCharging && power.BatteryPercent >= 80)
                {
                    Texts.Set(nameof(StatusText), () => L("charger.batteryFullHint"), v => StatusText = v);
                }
                else if (IsTesting && _wattageReadings.Count >= 5 && _wattageReadings.All(w => w <= 0.1))
                {
                    Texts.Set(nameof(StatusText), () => LOr("charger.noChargeOnAc", "AC connected but battery is not charging (0W)"), v => StatusText = v);
                }
                else if (IsTesting && _wattageReadings.All(w => w <= 0.1))
                {
                    Texts.Set(nameof(StatusText), () => L("charger.waitingData"), v => StatusText = v);
                }
            }
            else
            {
                CurrentWattageText = "-- W";
                CurrentVoltageText = voltage > 0 ? $"{voltage:F1} V" : "-- V";

                if (IsTesting && _wattageReadings.Count == 0)
                {
                    Texts.Set(nameof(StatusText), () => L("charger.waitingData"), v => StatusText = v);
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
            Texts.Set(nameof(StatusText), () => L("charger.noBatteryDetails"), v => StatusText = v);
            return;
        }
        if (!power.IsCharging)
        {
            // View layer should display the dialog — ViewModel just provides the info
            Texts.Set(nameof(StatusText), () => L("charger.plugFirst"), v => StatusText = v);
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

        Texts.Set(nameof(StatusText), () => L("charger.measuring"), v => StatusText = v);
        ApplyPowerStatus(power);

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
        Texts.Set(nameof(StatusText), () => L("charger.stopped"), v => StatusText = v);

        UpdateTestResults();
        RunAssessment();
    }

    private void RunAssessment()
    {
        bool noPowerFlow = _wattageReadings.Count == 0 || _wattageReadings.All(w => w <= 0.1);
        if (noPowerFlow && _lastPowerStatus is { IsCharging: true } last)
        {
            if (!last.EffectivelyCharging && (last.BatteryPercent <= 5 || (last.VoltageV > 0 && last.VoltageV < 8.5)))
            {
                Texts.Set(nameof(AdapterAssessmentText), () => L("charger.assessBatteryNotCharging"), v => AdapterAssessmentText = v);
                AdapterAssessmentColor = "Warning";
                TestResultsStore.Instance.UpdateResult(
                    TestNames.Charger,
                    TestStatus.Warning,
                    AdapterAssessmentText,
                    TestSource.Manual);
                return;
            }

            if (last.BatteryPercent >= 80 && (!last.EffectivelyCharging || _wattageReadings.Count >= 5))
            {
                Texts.Set(nameof(AdapterAssessmentText), () => L("charger.assessBatteryFull"), v => AdapterAssessmentText = v);
                AdapterAssessmentColor = "Warning";
                TestResultsStore.Instance.UpdateResult(
                    TestNames.Charger,
                    TestStatus.Warning,
                    AdapterAssessmentText,
                    TestSource.Manual);
                return;
            }

            if (last.BatteryPercent < 80 && (_wattageReadings.Count >= 5 || last.IsActivelyCharging == false))
            {
                Texts.Set(nameof(AdapterAssessmentText),
                    () => LOr("charger.noChargeOnAc", "AC connected but battery is not charging (0W)"),
                    v => AdapterAssessmentText = v);
                AdapterAssessmentColor = "Error";
                TestResultsStore.Instance.UpdateResult(
                    TestNames.Charger,
                    TestStatus.Failed,
                    AdapterAssessmentText,
                    TestSource.Manual);
                return;
            }
        }

        // Grade against the pack (C-rate) with the live battery %, not a cached value (P2-08).
        int? livePercent = _lastPowerStatus is { HasBattery: true } ps ? ps.BatteryPercent : null;
        var assessment = _chargerService.AssessAdapter(_wattageReadings, livePercent, _batteryCapacityWh);

        string BuildAssessmentText()
        {
            var t = string.Format(L(assessment.AssessmentKey), assessment.MaxWattage.ToString("F0"));
            return assessment.IsUnstable ? t + "\n" + L("charger.unstable") : t;
        }

        var text = BuildAssessmentText();
        Texts.Set(nameof(AdapterAssessmentText), BuildAssessmentText, v => AdapterAssessmentText = v);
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
        _texts?.Dispose();
        if (_disposed) return;
        _disposed = true;
        _autoTimer?.Stop();
        _autoTimer = null;
        _testTimer?.Stop();
        _testTimer = null;
        IsTesting = false;
    }
}
