using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using LaptopTesterPro.UI;
using Serilog;

namespace LaptopTesterPro.UI.ViewModels;

public partial class BatteryTestViewModel : ObservableObject, IDisposable
{
    private readonly IBatteryTestService? _batteryService;
    private readonly IExpertAdvisorService? _expertAdvisor;
    private readonly IAIAdvisorService? _aiAdvisor;
    private readonly ILocalizationService? _localization;
    private readonly IReportService? _reportService;
    private readonly ISettingsService? _settingsService;
    private readonly IDialogService? _dialogService;
    private CancellationTokenSource? _cts;
    private int _isStartingStress;
    private volatile bool _deactivated;
    private bool _disposed;

    // Typical stress-test power draw assumption (W) for initial estimates
    private const double STRESS_TEST_TYPICAL_POWER_W = 17.5;

    private string L(string key) => _localization?.Get(key) ?? key;
    // Rebuilds code-built text when the language changes (P2-04).
    private LocalizedTextTracker? _texts;
    private LocalizedTextTracker Texts => _texts ??= new LocalizedTextTracker(_localization);

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void RunOnUi(Action action)
    {
        if (_disposed) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() =>
            {
                if (!_disposed) action();
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            action();
        }
    }

    [ObservableProperty]
    private bool _isTesting;

    [ObservableProperty]
    private bool _isStressTesting;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private int _currentCharge;

    [ObservableProperty]
    private string _chargingStatus = "";

    [ObservableProperty]
    private double _designCapacity;

    [ObservableProperty]
    private double _currentCapacity;

    [ObservableProperty]
    private int _healthPercent;

    [ObservableProperty]
    private string _healthStatus = "";

    /// <summary>
    /// Non-localized health status key for XAML DataTrigger matching.
    /// Always returns: "Excellent", "Good", "Fair", "Poor", or "Replace".
    /// </summary>
    [ObservableProperty]
    private string _healthStatusKey = "";

    [ObservableProperty]
    private int _cycleCount;

    // Display property for cycle count (shows "N/A" when 0)
    public string CycleCountDisplay => CycleCount > 0 ? CycleCount.ToString() : "N/A";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCharging))]
    [NotifyPropertyChangedFor(nameof(TimeLabel))]
    [NotifyPropertyChangedFor(nameof(ShowSecondaryOriginWarning))]
    private bool _isAbnormalBattery;

    public bool ShowSecondaryOriginWarning => HasBatteryOriginWarning && !IsAbnormalBattery && !IsZeroChargePending;

    // Property to check if charging (for warning banner and time label)
    // Check using localization keys to avoid hardcoded locale-specific strings
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSecondaryOriginWarning))]
    private bool _isZeroChargePending;

    public bool IsCharging => !IsAbnormalBattery
                           && (ChargingStatus == (_localization?.Get("battery.charging") ?? "Charging")
                               || (ChargingStatus.Contains("Charging", StringComparison.OrdinalIgnoreCase)
                                   && !ChargingStatus.Contains("Not ", StringComparison.OrdinalIgnoreCase))
                               || (ChargingStatus.Contains("sạc", StringComparison.OrdinalIgnoreCase)
                                   && !ChargingStatus.Contains("Không", StringComparison.OrdinalIgnoreCase)));

    // Dynamic label for time - "Time to full" when charging, "Time remaining" when discharging
    public string TimeLabel => IsCharging ? 
        (_localization?.Get("battery.timeToFull") ?? "Time to full") : 
        (_localization?.Get("battery.timeRemaining") ?? "Time remaining");

    partial void OnCycleCountChanged(int value) => OnPropertyChanged(nameof(CycleCountDisplay));
    partial void OnChargingStatusChanged(string value) 
    {
        OnPropertyChanged(nameof(IsCharging));
        OnPropertyChanged(nameof(TimeLabel));
    }

    [ObservableProperty]
    private string _estimatedTime = "";

    [ObservableProperty]
    private double _voltage;

    [ObservableProperty]
    private double _wattage;

    // Display property for wattage (shows "—" when 0W)
    public string WattageDisplay => Wattage > 0.01 ? $"{Wattage:F1}W" : "—";

    partial void OnWattageChanged(double value) => OnPropertyChanged(nameof(WattageDisplay));

    [ObservableProperty]
    private string _batteryType = "";

    [ObservableProperty]
    private string _manufacturer = "";

    [ObservableProperty]
    private string? _batteryOriginWarning;

    public bool HasBatteryOriginWarning => !string.IsNullOrEmpty(BatteryOriginWarning);
    
    partial void OnBatteryOriginWarningChanged(string? value)
    {
        OnPropertyChanged(nameof(HasBatteryOriginWarning));
        OnPropertyChanged(nameof(ShowSecondaryOriginWarning));
    }

    [ObservableProperty]
    private string _statusMessage = "";

    // Expert Advisor
    [ObservableProperty]
    private BatteryAssessment? _batteryAssessment;

    // AI vs Expert Advice visibility
    public bool IsAiConfigured => _aiAdvisor?.IsConfigured ?? false;
    public bool ShowExpertAdvice => true; // Always show expert advice regardless of AI config

    // AI Advisor
    [ObservableProperty]
    private string _aiAdvice = "";

    [ObservableProperty]
    private bool _hasAiAdvice;

    [ObservableProperty]
    private bool _isAiAnalyzing;

    [ObservableProperty]
    private List<AiAdviceSection> _aiSections = new();

    public bool HasAiSections => AiSections?.Count > 0;

    partial void OnAiSectionsChanged(List<AiAdviceSection> value) => OnPropertyChanged(nameof(HasAiSections));


    // Stress Test Properties
    [ObservableProperty]
    private bool _enableCpuLoad = true;

    [ObservableProperty]
    private bool _enableMemoryLoad = true;

    [ObservableProperty]
    private bool _enableBrowserTest = false;

    [ObservableProperty]
    private bool _enableOfficeTest = false;

    [ObservableProperty]
    private bool _enableYouTubeTest = false;

    [ObservableProperty]
    private int _cpuLoadPercent = 50;

    [ObservableProperty]
    private string _stressTestElapsed = "00:00:00";

    [ObservableProperty]
    private int _stressTestDrainedPercent;

    [ObservableProperty]
    private double _stressTestAvgWattage;

    [ObservableProperty]
    private string _stressTestEstimatedRuntime = "";

    [ObservableProperty]
    private string _stressTestEstimatedRemaining = "";

    [ObservableProperty]
    private string _stressTestCurrentTask = "";

    [ObservableProperty]
    private BatteryStressTestProgress? _stressTestProgress;

    // Test Result Properties (shown in separate box after test completes)
    [ObservableProperty]
    private bool _hasTestResult = false;

    [ObservableProperty]
    private string _testResultTime = "";

    [ObservableProperty]
    private string _testResultRuntime = "--";

    [ObservableProperty]
    private double _testResultAvgWattage;

    [ObservableProperty]
    private string _testResultSummary = "";

    /// <summary>
    /// Status key for test result card styling: "Good", "Warning", or "Poor".
    /// </summary>
    [ObservableProperty]
    private string _testResultStatusKey = "Good";

    /// <summary>
    /// Active workloads display string for the floating widget.
    /// </summary>
    [ObservableProperty]
    private string _stressTestWorkloads = "";

    [ObservableProperty]
    private bool _showChecklist = true; // Always show checklist by default

    // Installed Apps Detection
    [ObservableProperty]
    private bool _hasBrowser = false;

    [ObservableProperty]
    private bool _hasOffice = false;

    [ObservableProperty]
    private string _detectedBrowsers = "";

    [ObservableProperty]
    private string _detectedOfficeApps = "";

    // Auto-config status
    [ObservableProperty]
    private string _autoConfigStatus = "";

    [ObservableProperty]
    private bool _isAutoConfiguring = false;

    [ObservableProperty]
    private bool _isVirtualMachine = false;

    [ObservableProperty]
    private string _vmWarningMessage = "";

    /// <summary>
    /// Signals the View to show/hide the floating stress test widget (MVVM-compliant).
    /// </summary>
    [ObservableProperty]
    private bool _isStressWidgetVisible = false;

    // Checklist items from laptop_battery_test by Duy Luân
    public ObservableCollection<ChecklistItem> ChecklistItems { get; } = new();

    public ObservableCollection<BatteryDrainPoint> DrainHistory { get; } = new();
    public ObservableCollection<BatteryStressLogEntry> StressTestLog { get; } = new();

    public BatteryTestViewModel() : this(null, null, null, null, null, null, null) { }

    public BatteryTestViewModel(IBatteryTestService? batteryService, IExpertAdvisorService? expertAdvisor = null, 
        ILocalizationService? localization = null, IAIAdvisorService? aiAdvisor = null,
        IReportService? reportService = null,
        IDialogService? dialogService = null, ISettingsService? settingsService = null)
    {
        _batteryService = batteryService;
        _expertAdvisor = expertAdvisor;
        _localization = localization;
        _aiAdvisor = aiAdvisor;
        _reportService = reportService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        
        // Initialize with localized strings
        Texts.Set(nameof(ChargingStatus), () => L("battery.loading"), v => ChargingStatus = v);
        Texts.Set(nameof(HealthStatus), () => L("battery.loading"), v => HealthStatus = v);
        Texts.Set(nameof(EstimatedTime), () => L("battery.calculating"), v => EstimatedTime = v);
        Texts.Set(nameof(BatteryType), () => L("battery.loading"), v => BatteryType = v);
        Manufacturer = L("battery.loading");
        Texts.Set(nameof(StatusMessage), () => L("battery.startPrompt"), v => StatusMessage = v);
        StressTestEstimatedRuntime = "";
        StressTestEstimatedRemaining = "";
        
        // Check for VM
        CheckVirtualMachine();
        
        // Initialize checklist with automation info
        foreach (var item in BatteryTestChecklist.Items)
        {
            ChecklistItems.Add(new ChecklistItem 
            { 
                Text = _localization?.Get(item.TextKey) ?? item.TextKey, 
                IsChecked = false,
                CanAutomate = item.CanAutomate,
                Key = item.Key
            });
        }
        
        // Detect installed apps
        DetectInstalledApps();
        
        // Auto-load previous stress test results (survives reboot/battery death)
        LoadPreviousStressTestResult();
        
        // Auto-run full battery analysis on startup (Expert + AI)
        _ = RunBatteryTestAsync();
    }

    private void CheckVirtualMachine()
    {
        IsVirtualMachine = VmDetectionService.IsVirtualMachine;
        VmWarningMessage = VmDetectionService.WarningMessage;
    }

    private void DetectInstalledApps()
    {
        if (_batteryService == null)
        {
            HasBrowser = false;
            HasOffice = false;
            Texts.Set(nameof(DetectedBrowsers), () => L("error.batteryService"), v => DetectedBrowsers = v);
            Texts.Set(nameof(DetectedOfficeApps), () => L("error.batteryService"), v => DetectedOfficeApps = v);
            EnableBrowserTest = false;
            EnableOfficeTest = false;
            EnableYouTubeTest = false;
            return;
        }

        var apps = _batteryService.DetectInstalledApps();
        HasBrowser = apps.HasBrowser;
        HasOffice = apps.HasOffice;
        Texts.Set(nameof(DetectedBrowsers), () => apps.Browsers.Count > 0 ? string.Join(", ", apps.Browsers) : L("battery.notFound"), v => DetectedBrowsers = v);
        Texts.Set(nameof(DetectedOfficeApps), () => apps.OfficeApps.Count > 0 ? string.Join(", ", apps.OfficeApps) : L("battery.notFound"), v => DetectedOfficeApps = v);
        
        // Auto-enable if apps are available
        EnableBrowserTest = apps.HasBrowser;
        EnableOfficeTest = apps.HasOffice;
        EnableYouTubeTest = apps.HasBrowser;
    }

    private async Task LoadBatteryInfoAsync()
    {
        IsLoading = true;

        try
        {
            if (_batteryService == null)
            {
                Texts.Set(nameof(StatusMessage), () => L("error.batteryService"), v => StatusMessage = v);
                IsLoading = false;
                return;
            }

            var info = await _batteryService.GetBatteryInfoAsync();
            UpdateFromBatteryInfo(info);
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => $"{L("common.error")}: {ex.Message}", v => StatusMessage = v);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private BatteryDetailInfo? _lastBatteryDetail;
    private BatteryReportData? _cachedBatteryReport;
    private DateTime _cachedBatteryReportUtc = DateTime.MinValue;
    private static readonly TimeSpan BatteryReportCacheTtl = TimeSpan.FromSeconds(60);

    private void UpdateFromBatteryInfo(BatteryDetailInfo info)
    {
        _lastBatteryDetail = info;
        // WMI often returns 255 / negative / absurd values on VMs or missing batteries
        var rawCharge = info.ChargePercent;
        var rawHealth = (int)info.HealthPercent;
        var chargeValid = rawCharge is >= 0 and <= 100;
        var healthValid = rawHealth is >= 0 and <= 100;
        var capacityValid = info.DesignCapacityMWh > 0 && info.FullChargeCapacityMWh > 0;

        CurrentCharge = chargeValid ? rawCharge : 0;
        Texts.Set(nameof(ChargingStatus), () => info.Status, v => ChargingStatus = v);
        DesignCapacity = info.DesignCapacityMWh / 1000.0;
        CurrentCapacity = info.FullChargeCapacityMWh / 1000.0;

        Voltage = info.VoltageV;
        Wattage = info.CurrentRateW;
        Texts.Set(nameof(BatteryType), () => info.Chemistry, v => BatteryType = v);
        Manufacturer = info.Manufacturer;

        var infoCharging = string.Equals(info.Status, _localization?.Get("battery.charging") ?? "Charging", StringComparison.OrdinalIgnoreCase)
            || info.Status.Contains("Charging", StringComparison.OrdinalIgnoreCase)
            || info.Status.Contains("sạc", StringComparison.OrdinalIgnoreCase);
        var isAbnormal = info.IsAbnormal || BatteryTestService.IsAbnormalBatteryState(CurrentCharge, infoCharging, Voltage);
        IsAbnormalBattery = isAbnormal;
        IsZeroChargePending = chargeValid && !isAbnormal && BatteryTestService.IsZeroChargePending(CurrentCharge, infoCharging, Voltage);

        // Distinguish genuine no-battery (desktop/VM 0/0/0V without abnormal flags) from a dead/corrupted-EEPROM battery
        bool noBattery = info.DesignCapacityMWh == 0
                         && info.FullChargeCapacityMWh == 0
                         && info.VoltageV == 0
                         && !info.IsAbnormal
                         && !IsZeroChargePending;

        if (noBattery)
        {
            HealthPercent = 0;
            HealthStatusKey = "Unavailable";
            Texts.Set(nameof(HealthStatus), () => L("battery.healthUnavailable"), v => HealthStatus = v);
            Texts.Set(nameof(ChargingStatus), () => L("quickTest.battery.noBattery"), v => ChargingStatus = v);
        }
        else if (isAbnormal)
        {
            HealthPercent = 0;
            HealthStatusKey = "Poor";
            Texts.Set(nameof(HealthStatus), () => L("battery.abnormalStatus"), v => HealthStatus = v);
            Texts.Set(nameof(ChargingStatus), () => L("battery.notCharging"), v => ChargingStatus = v);
        }
        else if (IsZeroChargePending)
        {
            HealthPercent = (healthValid && capacityValid) ? rawHealth : 0;
            HealthStatusKey = "Pending";
            Texts.Set(nameof(HealthStatus),
                () => (healthValid && capacityValid) ? GetHealthStatus(HealthPercent) : L("battery.healthUnavailable"),
                v => HealthStatus = v);
        }
        else if (!healthValid || !capacityValid || (VmDetectionService.IsVirtualMachine && !capacityValid))
        {
            HealthPercent = 0;
            HealthStatusKey = "Unavailable";
            Texts.Set(nameof(HealthStatus), () => L("battery.healthUnavailable"), v => HealthStatus = v);
            if (info.DesignCapacityMWh == 0 && info.FullChargeCapacityMWh == 0 && info.VoltageV == 0)
                Texts.Set(nameof(ChargingStatus), () => L("quickTest.battery.noBattery"), v => ChargingStatus = v);
        }
        else
        {
            HealthPercent = rawHealth;
            HealthStatusKey = GetHealthStatusKey(HealthPercent);
            Texts.Set(nameof(HealthStatus), () => GetHealthStatus(HealthPercent), v => HealthStatus = v);
        }
        CycleCount = info.CycleCount;
        var isFullyCharged = info.ChargePercent >= 100 && 
            (info.Status.Contains("sạc", StringComparison.OrdinalIgnoreCase) || 
             info.Status.Contains("Charging", StringComparison.OrdinalIgnoreCase));
        Texts.Set(nameof(EstimatedTime), () => info.EstimatedRuntime?.ToString(@"h\:mm") 
            ?? (isFullyCharged
            ? L("battery.fullyCharged")
            : "N/A"), v => EstimatedTime = v);
        // Check feature gate for Recell Detection / Abnormal State Warning
        // Origin/recell heuristics are meaningful only when Windows reports a
        // real battery with usable capacity data. VMs and desktops otherwise
        // surface a false "suspicious battery" warning from Unknown/zero fields.
        if (!noBattery && (capacityValid || isAbnormal || IsZeroChargePending) && !string.IsNullOrEmpty(info.BatteryOriginWarning))
        {
            BatteryOriginWarning = info.BatteryOriginWarning;
        }
        else
        {
            BatteryOriginWarning = null;
        }
    }

    /// <summary>Re-check battery status when navigating back from a temporary 0%-on-AC pending verdict.</summary>
    public void Activate()
    {
        if (IsZeroChargePending && !IsTesting && !IsStressTesting && !IsLoading)
        {
            _ = RunBatteryTestAsync();
        }
    }

    [RelayCommand]
    private async Task RunBatteryTestAsync()
    {
        if (IsTesting || IsStressTesting) return;
        IsTesting = true;
        Texts.Set(nameof(StatusMessage), () => L("battery.testing"), v => StatusMessage = v);

        try
        {
            await LoadBatteryInfoAsync();

            if (string.Equals(HealthStatusKey, "Unavailable", StringComparison.Ordinal))
            {
                BatteryAssessment = null;
                Texts.Set(nameof(StatusMessage), () => CurrentCapacity <= 0 && DesignCapacity <= 0
                    ? L("quickTest.battery.noBattery")
                    : L("battery.healthUnavailable"), v => StatusMessage = v);
                TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Skipped, StatusMessage);
                return;
            }

            // Captured in LoadBatteryInfoAsync: re-reading the clock here could flip pending→abnormal mid-run.
            var isAbnormal = IsAbnormalBattery;

            // Generate Expert Assessment
            if (isAbnormal)
            {
                var abnormalWarning = BatteryOriginWarning;
                string AbnormalReason() => abnormalWarning?.Split('\n')[0] ?? L("battery.abnormalStatus");
                var abnormalReason = AbnormalReason();
                BatteryAssessment = new BatteryAssessment(
                    DesignCapacityWh: DesignCapacity,
                    CurrentCapacityWh: CurrentCapacity,
                    HealthPercent: 0,
                    CycleCount: CycleCount,
                    Chemistry: BatteryType,
                    Tier: BatteryTier.Critical,
                    UseCases: new List<string>(),
                    Warnings: new List<string> { abnormalReason },
                    Recommendation: L("battery.abnormalRecommendation"),
                    EstimatedLifespan: L("battery.abnormalStatus"),
                    ShouldReplace: true);
                Texts.Set(nameof(StatusMessage), AbnormalReason, v => StatusMessage = v);
            }
            else if (_expertAdvisor != null)
            {
                BatteryAssessment = _expertAdvisor.AnalyzeBattery(
                    (int)(DesignCapacity * 1000),
                    (int)(CurrentCapacity * 1000),
                    CycleCount,
                    BatteryType
                );
                var (designMwh, currentMwh, cycles, chemistry) = ((int)(DesignCapacity * 1000), (int)(CurrentCapacity * 1000), CycleCount, BatteryType);
                var advisor = _expertAdvisor;
                Texts.Set(nameof(StatusMessage), () =>
                {
                    // Re-run the (pure) advisor so the recommendation follows the current language.
                    BatteryAssessment = advisor.AnalyzeBattery(designMwh, currentMwh, cycles, chemistry);
                    return string.Format(L("battery.healthResult"), HealthPercent, BatteryAssessment.Recommendation);
                }, v => StatusMessage = v);
            }
            else
            {
                Texts.Set(nameof(StatusMessage), () => string.Format(L("battery.healthResult"), HealthPercent, HealthStatus), v => StatusMessage = v);
            }

            // Update TestResultsStore — abnormal 0%/low-voltage overrides green Passed status
            TestStatus status;
            string details;
            if (isAbnormal)
            {
                status = TestStatus.Failed;
                details = $"{CurrentCharge}% · {Voltage:F2}V · {L("battery.abnormalStatus")}";
            }
            else if (IsZeroChargePending)
            {
                // Single 0%-on-AC reading: not proof of a dead pack yet — ask for a re-check.
                status = TestStatus.Warning;
                details = string.Format(L("battery.zeroChargePending"), BatteryTestService.ZeroChargeMinutesRemaining());
                Texts.Set(nameof(StatusMessage), () => string.Format(L("battery.zeroChargePending"), BatteryTestService.ZeroChargeMinutesRemaining()), v => StatusMessage = v);
            }
            else
            {
                status = HealthPercent >= 80 ? TestStatus.Passed
                       : HealthPercent >= 60 ? TestStatus.Warning
                       : TestStatus.Failed;
                details = string.Format(L("battery.healthDetails"), HealthPercent, HealthStatus);
            }
            CrossVerificationResult? batteryCrossVerify = null;
            if (_lastBatteryDetail != null)
            {
                BatteryReportData? reportData = _cachedBatteryReport;
                if (_batteryService != null &&
                    (reportData == null || DateTime.UtcNow - _cachedBatteryReportUtc > BatteryReportCacheTtl))
                {
                    try
                    {
                        using var reportCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                        reportData = await _batteryService.ParseBatteryReportAsync(reportCts.Token);
                        if (_disposed) return;
                        if (reportData != null)
                        {
                            _cachedBatteryReport = reportData;
                            _cachedBatteryReportUtc = DateTime.UtcNow;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Debug(ex, "[BatteryTestViewModel] ParseBatteryReportAsync unavailable for cross-verification");
                    }
                }

                bool? ntPowerCharging = (_batteryService as BatteryTestService)?.GetNtPowerCharging();
                batteryCrossVerify = PerTestCrossVerifier.VerifyBattery(_lastBatteryDetail, reportData, ntPowerCharging);
                TestResultsStore.Instance.UpdateContext(ctx =>
                {
                    ctx.BatteryDetail = _lastBatteryDetail;
                    ctx.IsOnAcPower = _lastBatteryDetail.IsOnAcOrCharging;
                });
            }
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, status, details, TestSource.Manual, batteryCrossVerify);

            // Get AI Advice asynchronously
            _ = GetAiAdviceAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[BatteryTestViewModel] RunBatteryTestAsync failed");
            Texts.Set(nameof(StatusMessage), () => $"{L("common.error")}: {ex.Message}", v => StatusMessage = v);
        }
        finally
        {
            IsTesting = false;
        }
    }
    
    private async Task GetAiAdviceAsync()
    {
        if (_aiAdvisor == null)
        {
            AiAdvice = L("ai.serviceNotAvailable");
            HasAiAdvice = false;
            return;
        }
        
        if (!_aiAdvisor.IsConfigured)
        {
            AiAdvice = L("ai.notConfigured");
            HasAiAdvice = false;
            return;
        }

        IsAiAnalyzing = true;
        AiAdvice = L("ai.analyzing");
        AiSections = new List<AiAdviceSection>();

        try
        {
            var result = await _aiAdvisor.AnalyzeBatteryAsync(
                DesignCapacity, CurrentCapacity, CycleCount, HealthPercent, BatteryType);

            if (result.Success)
            {
                AiAdvice = result.RawResponse;
                AiSections = ParseAiSections(result.RawResponse);
                HasAiAdvice = true;
            }
            else
            {
                AiAdvice = $"{L("common.error")}: {result.ErrorMessage}";
                HasAiAdvice = false;
            }
        }
        catch (Exception ex)
        {
            AiAdvice = $"{L("common.error")}: {ex.Message}";
            HasAiAdvice = false;
        }
        finally
        {
            IsAiAnalyzing = false;
        }
    }

    [RelayCommand]
    private void InspectBatteryOrigin()
    {
    }

    private static List<AiAdviceSection> ParseAiSections(string rawResponse)
    {
        return AiResponseParser.Parse(rawResponse)
            .Select(s => new AiAdviceSection
            {
                Icon = s.Icon,
                Title = s.Title,
                Content = s.Content,
                IconColor = s.IconColor
            }).ToList();
    }

    [RelayCommand]
    private async Task RunDrainTestAsync()
    {
        if (_disposed || IsTesting || IsStressTesting || Volatile.Read(ref _isStartingStress) != 0) return;
        if (_batteryService == null)
        {
            Texts.Set(nameof(StatusMessage), () => L("error.batteryService"), v => StatusMessage = v);
            return;
        }

        _deactivated = false;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);
        IsTesting = true;
        DrainHistory.Clear();
        Texts.Set(nameof(StatusMessage), () => L("battery.drainMonitoring"), v => StatusMessage = v);

        try
        {
            await _batteryService.StartDrainTestAsync(reading =>
            {
                RunOnUi(() =>
                {
                    CurrentCharge = reading.ChargePercent;
                    Wattage = reading.WattageW;
                    DrainHistory.Add(new BatteryDrainPoint(reading.Time, reading.ChargePercent, reading.WattageW));

                    // Keep only last 60 readings (1 minute)
                    while (DrainHistory.Count > 60)
                    {
                        DrainHistory.RemoveAt(0);
                    }
                });
            }, cts.Token);
        }
        catch (OperationCanceledException)
        {
            Texts.Set(nameof(StatusMessage), () => L("battery.drainTestStopped"), v => StatusMessage = v);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[BatteryTestViewModel] Drain test failed");
            Texts.Set(nameof(StatusMessage), () => $"{L("common.error")}: {ex.Message}", v => StatusMessage = v);
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsTesting = false;
            RunOnUi(() =>
            {
                if (DrainHistory.Count > 0)
                {
                    var avgWattage = DrainHistory.Average(d => d.Wattage);
                    Texts.Set(nameof(StatusMessage), () => string.Format(L("battery.drainTestComplete"), avgWattage.ToString("F1")), v => StatusMessage = v);
                }
            });
        }
    }

    [RelayCommand]
    private void StopDrainTest()
    {
        CancelSafe(Volatile.Read(ref _cts));
    }


    [RelayCommand]
    private void ToggleChecklist()
    {
        ShowChecklist = !ShowChecklist;
    }

    [RelayCommand]
    private void CheckAllItems()
    {
        var allChecked = ChecklistItems.All(x => x.IsChecked);
        foreach (var item in ChecklistItems)
        {
            item.IsChecked = !allChecked;
        }
    }

    [RelayCommand]
    private async Task AutoConfigureAsync()
    {
        if (_disposed || IsAutoConfiguring) return;
        IsAutoConfiguring = true;
        Texts.Set(nameof(StatusMessage), () => "⚙️ " + L("battery.autoConfiguring"), v => StatusMessage = v);

        try
        {
            if (_batteryService == null)
            {
                Texts.Set(nameof(StatusMessage), () => L("error.batteryService"), v => StatusMessage = v);
                Texts.Set(nameof(AutoConfigStatus), () => "", v => AutoConfigStatus = v);
                return;
            }

            var result = await _batteryService.AutoConfigureForTestAsync();
            if (_disposed) return;
            
            // Update checklist based on result
            foreach (var item in ChecklistItems)
            {
                switch (item.Key)
                {
                    case "PowerPlan":
                        item.IsChecked = result.PowerPlan.Contains("Balance", StringComparison.OrdinalIgnoreCase) 
                                      || result.PowerPlan.Contains("Cân bằng", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "Brightness":
                        item.IsChecked = result.BrightnessSet;
                        break;
                    case "AutoOff":
                    case "AutoDim":
                        item.IsChecked = true; // Disabled via powercfg
                        break;
                    case "WiFi":
                        item.IsChecked = result.WiFiConnected;
                        break;
                    case "Bluetooth":
                        item.IsChecked = result.BluetoothEnabled;
                        break;
                    case "BatterySaver":
                        item.IsChecked = true; // Already configured
                        break;
                    case "Volume":
                        item.IsChecked = result.VolumeSet;
                        break;
                    case "Charge100":
                        item.IsChecked = result.CurrentBatteryPercent >= 95;
                        break;
                }
            }

            // Build status message
            var autoItems = new List<string>();
            if (result.BrightnessSet) autoItems.Add("brightness 75%");
            if (result.VolumeSet) autoItems.Add("volume 0%");
            autoItems.Add("power plan");
            autoItems.Add("auto-off disabled");
            
            // Build manual items list with specific messages for WiFi/Bluetooth
            var manualMessages = new List<string>();
            if (!result.WiFiConnected)
                manualMessages.Add(L("battery.wifiNotConnected"));
            if (!result.BluetoothEnabled)
                manualMessages.Add(L("battery.bluetoothNotEnabled"));
            if (result.CurrentBatteryPercent < 95)
                manualMessages.Add(L("battery.needCharge100"));
            
            Texts.Set(nameof(AutoConfigStatus), () => "✅ " + string.Format(L("battery.autoConfigDone"), string.Join(", ", autoItems)), v => AutoConfigStatus = v);
            
            if (manualMessages.Count > 0)
            {
                Texts.Set(nameof(StatusMessage), () => result.IsOnBattery 
                    ? $"⚠️ {string.Join(" | ", manualMessages)}"
                    : $"⚠️ {L("battery.pluggedIn").Split('|')[0].Trim()} | {string.Join(" | ", manualMessages)}", v => StatusMessage = v);
            }
            else
            {
                Texts.Set(nameof(StatusMessage), () => result.IsOnBattery 
                    ? "✅ " + string.Format(L("battery.readyToTest"), result.CurrentBatteryPercent)
                    : "⚠️ " + string.Format(L("battery.pluggedIn"), result.CurrentBatteryPercent), v => StatusMessage = v);
            }
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => $"❌ {L("common.error")}: {ex.Message}", v => StatusMessage = v);
            Texts.Set(nameof(AutoConfigStatus), () => "", v => AutoConfigStatus = v);
        }
        finally
        {
            IsAutoConfiguring = false;
        }
    }

    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalHours >= 1)
            return $"{(int)ts.TotalHours}h {ts.Minutes}m";
        return $"{ts.Minutes}m {ts.Seconds}s";
    }

    [RelayCommand]
    private async Task RefreshInfoAsync()
    {
        if (IsTesting || IsStressTesting) return;
        await LoadBatteryInfoAsync();
        Texts.Set(nameof(StatusMessage), () => L("battery.refreshed"), v => StatusMessage = v);
    }

    [RelayCommand]
    private void ClearHistory()
    {
        DrainHistory.Clear();
        Texts.Set(nameof(StatusMessage), () => L("battery.historyCleared"), v => StatusMessage = v);
    }

    /// <summary>
    /// Returns the localized health status text for display.
    /// </summary>
    private string GetHealthStatus(int healthPercent) => healthPercent switch
    {
        < 0 or > 100 => L("battery.healthUnavailable"),
        >= 90 => L("battery.healthExcellent"),
        >= 80 => L("battery.healthGood"),
        >= 60 => L("battery.healthFair"),
        >= 40 => L("battery.healthPoor"),
        _ => L("battery.healthReplace")
    };

    /// <summary>
    /// Returns a non-localized key for XAML DataTrigger matching.
    /// Must match the Value attributes in BatteryTestView.xaml DataTriggers.
    /// </summary>
    private static string GetHealthStatusKey(int healthPercent) => healthPercent switch
    {
        < 0 or > 100 => "Unavailable",
        >= 90 => "Excellent",
        >= 80 => "Good",
        >= 60 => "Fair",
        >= 40 => "Poor",
        _ => "Replace"
    };

    private void LoadPreviousStressTestResult()
    {
        try
        {
            var saved = BatteryTestService.LoadLastStressTestResult();
            if (saved == null || saved.DrainedPercent <= 0) return;

            // Populate the test result card with saved data
            HasTestResult = true;
            TestResultTime = saved.StartTime.ToString("dd/MM/yyyy HH:mm");
            TestResultRuntime = saved.FormatEstimatedRuntime();
            TestResultAvgWattage = saved.AverageWattage;
            
            var elapsedStr = saved.FormatElapsed();
            var statusLabel = saved.IsCompleted ? "✅" : "⚠️";
            TestResultSummary = $"{statusLabel} " + string.Format(
                L("battery.testResultSummary"),
                saved.DrainedPercent, elapsedStr, saved.AverageWattage.ToString("F1"), saved.FormatEstimatedRuntime());
            
            // Also populate the running stats so the user sees them
            StressTestElapsed = elapsedStr;
            StressTestDrainedPercent = saved.DrainedPercent;
            StressTestAvgWattage = saved.AverageWattage;
            StressTestEstimatedRuntime = saved.FormatEstimatedRuntime();
            
            Texts.Set(nameof(StatusMessage), () => $"📋 {L("battery.previousResult")} {saved.StartTime:dd/MM HH:mm}", v => StatusMessage = v);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[BatteryTestViewModel] Failed to load previous stress test result");
        }
    }


    private void ShowInfoDialog(string message, string title, System.Windows.MessageBoxImage icon = System.Windows.MessageBoxImage.Information)
    {
        if (_dialogService != null)
        {
            _dialogService.ShowInfoDialog(title, message, icon);
            return;
        }
        // Fallback
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;

        void Show()
        {
            var mainWindow = System.Windows.Application.Current?.MainWindow;
            var owner = mainWindow is { IsLoaded: true } ? mainWindow : null;
            Views.InfoDialog.ShowDialog(title, message, icon, owner);
        }

        if (dispatcher.CheckAccess()) Show();
        else dispatcher.Invoke(Show);
    }

    public void Deactivate()
    {
        _deactivated = true;
        CancelSafe(Volatile.Read(ref _cts));
        IsStressWidgetVisible = false;
    }

    public void Dispose()
    {
        _texts?.Dispose();
        if (_disposed) return;
        _disposed = true;
        _deactivated = true;
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        IsStressWidgetVisible = false;
        GC.SuppressFinalize(this);
    }
}
