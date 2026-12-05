using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using LaptopTesterPro.UI;
using Serilog;

namespace LaptopTesterPro.UI.ViewModels;

public partial class BatteryTestViewModel : ObservableObject
{
    private readonly IBatteryTestService? _batteryService;
    private readonly IExpertAdvisorService? _expertAdvisor;
    private readonly IAIAdvisorService? _aiAdvisor;
    private readonly ILocalizationService? _localization;
    private readonly IReportService? _reportService;
    private readonly ISettingsService? _settingsService;
    private readonly IDialogService? _dialogService;
    private CancellationTokenSource? _cts;

    // Typical stress-test power draw assumption (W) for initial estimates
    private const double STRESS_TEST_TYPICAL_POWER_W = 17.5;

    private string L(string key) => _localization?.Get(key) ?? key;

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

    // Property to check if charging (for warning banner and time label)
    // Check using localization keys to avoid hardcoded locale-specific strings
    public bool IsCharging => ChargingStatus == (_localization?.Get("battery.charging") ?? "Charging")
                           || ChargingStatus.Contains("Charging", StringComparison.OrdinalIgnoreCase)
                           || ChargingStatus.Contains("sạc", StringComparison.OrdinalIgnoreCase);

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
    
    partial void OnBatteryOriginWarningChanged(string? value) => OnPropertyChanged(nameof(HasBatteryOriginWarning));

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
        ChargingStatus = L("battery.loading");
        HealthStatus = L("battery.loading");
        EstimatedTime = L("battery.calculating");
        BatteryType = L("battery.loading");
        Manufacturer = L("battery.loading");
        StatusMessage = L("battery.startPrompt");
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
            DetectedBrowsers = L("error.batteryService");
            DetectedOfficeApps = L("error.batteryService");
            EnableBrowserTest = false;
            EnableOfficeTest = false;
            EnableYouTubeTest = false;
            return;
        }

        var apps = _batteryService.DetectInstalledApps();
        HasBrowser = apps.HasBrowser;
        HasOffice = apps.HasOffice;
        DetectedBrowsers = apps.Browsers.Count > 0 ? string.Join(", ", apps.Browsers) : L("battery.notFound");
        DetectedOfficeApps = apps.OfficeApps.Count > 0 ? string.Join(", ", apps.OfficeApps) : L("battery.notFound");
        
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
                StatusMessage = L("error.batteryService");
                IsLoading = false;
                return;
            }

            var info = await _batteryService.GetBatteryInfoAsync();
            UpdateFromBatteryInfo(info);
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateFromBatteryInfo(BatteryDetailInfo info)
    {
        // WMI often returns 255 / negative / absurd values on VMs or missing batteries
        var rawCharge = info.ChargePercent;
        var rawHealth = (int)info.HealthPercent;
        var chargeValid = rawCharge is >= 0 and <= 100;
        var healthValid = rawHealth is >= 0 and <= 100;
        var capacityValid = info.DesignCapacityMWh > 0 && info.FullChargeCapacityMWh > 0;

        CurrentCharge = chargeValid ? rawCharge : 0;
        ChargingStatus = info.Status;
        DesignCapacity = info.DesignCapacityMWh / 1000.0;
        CurrentCapacity = info.FullChargeCapacityMWh / 1000.0;

        if (!healthValid || !capacityValid || VmDetectionService.IsVirtualMachine && !capacityValid)
        {
            HealthPercent = 0;
            HealthStatusKey = "Unavailable";
            HealthStatus = L("battery.healthUnavailable");
            if (!capacityValid)
                ChargingStatus = L("quickTest.battery.noBattery");
        }
        else
        {
            HealthPercent = rawHealth;
            HealthStatusKey = GetHealthStatusKey(HealthPercent);
            HealthStatus = GetHealthStatus(HealthPercent);
        }
        CycleCount = info.CycleCount;
        var isFullyCharged = info.ChargePercent >= 100 && 
            (info.Status.Contains("sạc", StringComparison.OrdinalIgnoreCase) || 
             info.Status.Contains("Charging", StringComparison.OrdinalIgnoreCase));
        EstimatedTime = info.EstimatedRuntime?.ToString(@"h\:mm") 
            ?? (isFullyCharged 
                ? L("battery.fullyCharged")
                : "N/A");
        Voltage = info.VoltageV;
        Wattage = info.CurrentRateW;
        BatteryType = info.Chemistry;
        Manufacturer = info.Manufacturer;
        // Check feature gate for Recell Detection
        // Origin/recell heuristics are meaningful only when Windows reports a
        // real battery with usable capacity data. VMs and desktops otherwise
        // surface a false "suspicious battery" warning from Unknown/zero fields.
        if (capacityValid && !string.IsNullOrEmpty(info.BatteryOriginWarning))
        {
            BatteryOriginWarning = info.BatteryOriginWarning;
        }
        else
        {
            BatteryOriginWarning = null;
        }
    }

    [RelayCommand]
    private async Task RunBatteryTestAsync()
    {
        IsTesting = true;
        StatusMessage = L("battery.testing");

        try
        {
            await LoadBatteryInfoAsync();

            if (string.Equals(HealthStatusKey, "Unavailable", StringComparison.Ordinal))
            {
                BatteryAssessment = null;
                StatusMessage = CurrentCapacity <= 0 && DesignCapacity <= 0
                    ? L("quickTest.battery.noBattery")
                    : L("battery.healthUnavailable");
                TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Skipped, StatusMessage);
                return;
            }
            
            // Generate Expert Assessment
            if (_expertAdvisor != null)
            {
                BatteryAssessment = _expertAdvisor.AnalyzeBattery(
                    (int)(DesignCapacity * 1000),
                    (int)(CurrentCapacity * 1000),
                    CycleCount,
                    BatteryType
                );
                StatusMessage = string.Format(L("battery.healthResult"), HealthPercent, BatteryAssessment.Recommendation);
            }
            else
            {
                StatusMessage = string.Format(L("battery.healthResult"), HealthPercent, HealthStatus);
            }
            
            // Update TestResultsStore — invalid / VM-without-battery → Warning, not Failed panic
            TestStatus status;
            string details;
            status = HealthPercent > 80 ? TestStatus.Passed
                   : HealthPercent > 60 ? TestStatus.Warning
                   : TestStatus.Failed;
            details = string.Format(L("battery.healthDetails"), HealthPercent, HealthStatus);
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, status, details);
            
            // Get AI Advice asynchronously
            _ = GetAiAdviceAsync();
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

    private List<AiAdviceSection> ParseAiSections(string rawResponse)
    {
        var sections = new List<AiAdviceSection>();
        if (string.IsNullOrWhiteSpace(rawResponse)) return sections;

        var sectionPatterns = new Dictionary<string, (string Icon, string Title, string Color)>
        {
            // Vietnamese patterns
            { "[TINH TRANG]", ("\uE73E", "TÌNH TRẠNG", "Success") },
            { "[TÌNH TRẠNG]", ("\uE73E", "TÌNH TRẠNG", "Success") },
            { "[TUOI THO CON LAI]", ("\uE823", "TUỔI THỌ CÒN LẠI", "Info") },
            { "[TUỔI THỌ CÒN LẠI]", ("\uE823", "TUỔI THỌ CÒN LẠI", "Info") },
            { "[THOI LUONG SU DUNG]", ("\uE121", "THỜI LƯỢNG SỬ DỤNG", "Info") },
            { "[THỜI LƯỢNG SỬ DỤNG]", ("\uE121", "THỜI LƯỢNG SỬ DỤNG", "Info") },
            { "[CHI PHI THAY PIN]", ("\uE8C7", "CHI PHÍ THAY PIN", "Warning") },
            { "[LUU Y]", ("\uE7BA", "LƯU Ý", "Warning") },
            { "[LƯU Ý]", ("\uE7BA", "LƯU Ý", "Warning") },
            { "[KHUYEN NGHI]", ("\uE7C1", "KHUYẾN NGHỊ", "Success") },
            { "[KHUYẾN NGHỊ]", ("\uE7C1", "KHUYẾN NGHỊ", "Success") },
            // English patterns
            { "[STATUS]", ("\uE73E", "STATUS", "Success") },
            { "[CONDITION]", ("\uE73E", "CONDITION", "Success") },
            { "[REMAINING LIFESPAN]", ("\uE823", "REMAINING LIFESPAN", "Info") },
            { "[BATTERY LIFE]", ("\uE121", "BATTERY LIFE", "Info") },
            { "[REPLACEMENT COST]", ("\uE8C7", "REPLACEMENT COST", "Warning") },
            { "[NOTE]", ("\uE7BA", "NOTE", "Warning") },
            { "[WARNING]", ("\uE7BA", "WARNING", "Warning") },
            { "[RECOMMENDATION]", ("\uE7C1", "RECOMMENDATION", "Success") },
        };

        var lines = rawResponse.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        AiAdviceSection? currentSection = null;
        var contentBuilder = new System.Text.StringBuilder();

        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmedLine)) continue;

            bool isNewSection = false;
            foreach (var pattern in sectionPatterns)
            {
                if (trimmedLine.ToUpper().Contains(pattern.Key))
                {
                    if (currentSection != null)
                    {
                        currentSection.Content = contentBuilder.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(currentSection.Content))
                            sections.Add(currentSection);
                    }

                    currentSection = new AiAdviceSection
                    {
                        Icon = pattern.Value.Icon,
                        Title = pattern.Value.Title,
                        IconColor = pattern.Value.Color
                    };
                    contentBuilder.Clear();
                    isNewSection = true;
                    break;
                }
            }

            if (!isNewSection && currentSection != null)
            {
                var cleanLine = trimmedLine.Replace("**", "").Replace("*", "").TrimStart('-', ' ');
                if (!string.IsNullOrWhiteSpace(cleanLine))
                    contentBuilder.AppendLine(cleanLine);
            }
        }

        if (currentSection != null)
        {
            currentSection.Content = contentBuilder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(currentSection.Content))
                sections.Add(currentSection);
        }

        return sections;
    }

    [RelayCommand]
    private async Task RunDrainTestAsync()
    {
        if (_batteryService == null)
        {
            StatusMessage = L("error.batteryService");
            return;
        }

        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        IsTesting = true;
        DrainHistory.Clear();
        StatusMessage = L("battery.drainMonitoring");

        try
        {
            await _batteryService.StartDrainTestAsync(reading =>
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    CurrentCharge = reading.ChargePercent;
                    Wattage = reading.WattageW;
                    DrainHistory.Add(new BatteryDrainPoint(reading.Time, reading.ChargePercent, reading.WattageW));

                    // Keep only last 60 readings (1 minute)
                    while (DrainHistory.Count > 60)
                    {
                        DrainHistory.RemoveAt(0);
                    }
                }));
            }, _cts.Token);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("battery.drainTestStopped");
        }
        finally
        {
            IsTesting = false;
            if (DrainHistory.Count > 0)
            {
                var avgWattage = DrainHistory.Average(d => d.Wattage);
                StatusMessage = string.Format(L("battery.drainTestComplete"), avgWattage.ToString("F1"));
            }
        }
    }

    [RelayCommand]
    private void StopDrainTest()
    {
        _cts?.Cancel();
    }

    [RelayCommand]
    private async Task StartStressTestAsync()
    {
        // Reload battery info first to get current status
        await LoadBatteryInfoAsync();
        
        // Check if on AC power — must unplug charger for stress test
        if (_batteryService != null && _batteryService.IsOnAcPower())
        {
            ShowInfoDialog(L("battery.unplugCharger"), "LaptopTester Pro", System.Windows.MessageBoxImage.Warning);
            StatusMessage = "[!] " + L("battery.unplugCharger");
            return;
        }

        if (_batteryService == null)
        {
            StatusMessage = L("error.batteryService");
            return;
        }

        // Validate at least one workload is selected
        if (!EnableCpuLoad && !EnableMemoryLoad && !EnableBrowserTest && !EnableOfficeTest && !EnableYouTubeTest)
        {
             ShowInfoDialog(L("battery.selectWorkload"), "LaptopTester Pro", System.Windows.MessageBoxImage.Warning);
             return;
        }

        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        IsStressTesting = true;

        // Set immediate rough estimate FIRST so UI shows something useful right away
        {
            double capWh = 50.0;
            if (DesignCapacity > 0) capWh = DesignCapacity;
            else if (CurrentCapacity > 0) capWh = CurrentCapacity;
            var estTotalHours = capWh / STRESS_TEST_TYPICAL_POWER_W; // #10: Use constant
            var estRemainingHours = estTotalHours * Math.Max(CurrentCharge, 1) / 100.0;
            StressTestEstimatedRuntime = $"~{estTotalHours:F1}h ({L("battery.preliminary")})";
            StressTestEstimatedRemaining = $"~{estRemainingHours:F1}h ({L("battery.preliminary")})";
            StressTestAvgWattage = Math.Round(capWh / estTotalHours, 1);
        }

        // Signal View to show floating widget (MVVM-compliant)
        IsStressWidgetVisible = true;

        StressTestLog.Clear();
        StressTestElapsed = "00:00:00";
        StressTestDrainedPercent = 0;
        StressTestCurrentTask = L("battery.starting");
        StatusMessage = "🔄 " + L("battery.stressTestRunning");

        var config = new BatteryStressTestConfig(
            EnableCpuLoad,
            EnableMemoryLoad,
            EnableBrowserTest,
            EnableOfficeTest,
            EnableYouTubeTest,
            CpuLoadPercent,
            5 // Log every 5 seconds
        );

        // Build workloads summary for floating widget
        var workloads = new List<string>();
        if (EnableCpuLoad) workloads.Add($"CPU {CpuLoadPercent}%");
        if (EnableMemoryLoad) workloads.Add("RAM");
        if (EnableBrowserTest) workloads.Add("Web");
        if (EnableOfficeTest) workloads.Add("Office");
        if (EnableYouTubeTest) workloads.Add("YouTube");
        StressTestWorkloads = string.Join(" · ", workloads);

        try
        {

            await _batteryService.StartStressTestAsync(config, progress =>
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    StressTestProgress = progress;
                    CurrentCharge = progress.CurrentChargePercent;
                    Wattage = progress.CurrentWattage;
                    StressTestElapsed = progress.ElapsedTime.ToString(@"hh\:mm\:ss");
                    StressTestDrainedPercent = progress.DrainedPercent;
                    StressTestCurrentTask = progress.CurrentTask;

                    // Show real avg wattage, or estimate from capacity/runtime if WMI returns 0
                    if (progress.AverageWattage > 0.1)
                    {
                        StressTestAvgWattage = progress.AverageWattage;
                    }
                    else if (progress.EstimatedTotalRuntime.TotalHours > 0 && DesignCapacity > 0)
                    {
                        // Reverse-calculate: W = Wh / h
                        StressTestAvgWattage = DesignCapacity / progress.EstimatedTotalRuntime.TotalHours;
                    }
                    else if (StressTestAvgWattage < 0.1)
                    {
                        // Fallback: typical laptop ~17.5W
                        StressTestAvgWattage = 17.5;
                    }

                    if (progress.EstimatedTotalRuntime.TotalMinutes > 0)
                    {
                        // Capacity had to be assumed (50Wh/17.5W) — label it so the
                        // number is never mistaken for a measurement.
                        var roughSuffix = progress.RuntimeIsRoughEstimate
                            ? $" ({L("battery.roughEstimate")})" : "";
                        StressTestEstimatedRuntime = FormatTimeSpan(progress.EstimatedTotalRuntime) + roughSuffix;
                        StressTestEstimatedRemaining = FormatTimeSpan(progress.EstimatedRemainingTime) + roughSuffix;
                    }
                    else
                    {
                        // Keep the rough estimate if we already have one, don't overwrite with warmingUp
                        if (!StressTestEstimatedRuntime.StartsWith("~"))
                        {
                            StressTestEstimatedRuntime = L("battery.warmingUp");
                            StressTestEstimatedRemaining = L("battery.warmingUp");
                        }
                    }

                    // Update log
                    foreach (var entry in progress.Log.TakeLast(20))
                    {
                        if (!StressTestLog.Any(e => e.Time == entry.Time))
                        {
                            StressTestLog.Add(entry);
                            if (StressTestLog.Count > 200) StressTestLog.RemoveAt(0);
                        }
                    }

                    StatusMessage = "🔋 " + string.Format(L("battery.stressTestStatus"), progress.DrainedPercent, StressTestEstimatedRemaining);
                }));
            }, _cts.Token);
        }
        catch (OperationCanceledException)
        {

            StatusMessage = "⛔ " + L("battery.stressTestStopped");
        }
        catch (Exception ex)
        {
            ShowInfoDialog(string.Format(L("battery.testStartError"), ex.Message), "LaptopTester Pro", System.Windows.MessageBoxImage.Error);
            StatusMessage = $"❌ {L("common.error")}: {ex.Message}";
        }
        finally
        {
            IsStressTesting = false;

            // Signal View to hide floating widget
            IsStressWidgetVisible = false;
            if (StressTestDrainedPercent > 0)
            {
                StatusMessage = "✅ " + string.Format(L("battery.stressTestComplete"), StressTestDrainedPercent, StressTestElapsed, StressTestEstimatedRuntime);
                
                // Update Test Result box
                HasTestResult = true;
                TestResultTime = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                TestResultRuntime = StressTestEstimatedRuntime;
                TestResultAvgWattage = StressTestAvgWattage;
                TestResultSummary = string.Format(L("battery.testResultSummary"), 
                    StressTestDrainedPercent, StressTestElapsed, StressTestAvgWattage.ToString("F1"), StressTestEstimatedRuntime);
                
                // Determine result quality for dynamic card styling
                TestResultStatusKey = StressTestAvgWattage switch
                {
                    > 30 => "Poor",    // High power draw = short battery life
                    > 20 => "Warning", // Moderate
                    _ => "Good"        // Efficient
                };
            }
        }
    }

    [RelayCommand]
    private void StopStressTest()
    {
        // Only confirm if test has been running for more than 5 minutes
        if (StressTestProgress?.ElapsedTime.TotalMinutes >= 5)
        {
            var confirmed = _dialogService?.ShowConfirmDialog("LaptopTester Pro", L("battery.confirmStop")) ?? false;
            if (!confirmed) return;
        }
        _cts?.Cancel();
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
        IsAutoConfiguring = true;
        StatusMessage = "⚙️ " + L("battery.autoConfiguring");

        try
        {
            if (_batteryService == null)
            {
                StatusMessage = L("error.batteryService");
                AutoConfigStatus = "";
                IsAutoConfiguring = false;
                return;
            }

            var result = await _batteryService.AutoConfigureForTestAsync();
            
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
            
            AutoConfigStatus = "✅ " + string.Format(L("battery.autoConfigDone"), string.Join(", ", autoItems));
            
            if (manualMessages.Count > 0)
            {
                StatusMessage = result.IsOnBattery 
                    ? $"⚠️ {string.Join(" | ", manualMessages)}"
                    : $"⚠️ {L("battery.pluggedIn").Split('|')[0].Trim()} | {string.Join(" | ", manualMessages)}";
            }
            else
            {
                StatusMessage = result.IsOnBattery 
                    ? "✅ " + string.Format(L("battery.readyToTest"), result.CurrentBatteryPercent)
                    : "⚠️ " + string.Format(L("battery.pluggedIn"), result.CurrentBatteryPercent);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ {L("common.error")}: {ex.Message}";
            AutoConfigStatus = "";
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
        await LoadBatteryInfoAsync();
        StatusMessage = L("battery.refreshed");
    }

    [RelayCommand]
    private void ClearHistory()
    {
        DrainHistory.Clear();
        StatusMessage = L("battery.historyCleared");
    }

    /// <summary>
    /// Returns the localized health status text for display.
    /// </summary>
    private string GetHealthStatus(int healthPercent) => healthPercent switch
    {
        < 0 or > 100 => L("battery.healthUnavailable"),
        > 90 => L("battery.healthExcellent"),
        > 80 => L("battery.healthGood"),
        > 60 => L("battery.healthFair"),
        > 40 => L("battery.healthPoor"),
        _ => L("battery.healthReplace")
    };

    /// <summary>
    /// Returns a non-localized key for XAML DataTrigger matching.
    /// Must match the Value attributes in BatteryTestView.xaml DataTriggers.
    /// </summary>
    private static string GetHealthStatusKey(int healthPercent) => healthPercent switch
    {
        < 0 or > 100 => "Unavailable",
        > 90 => "Excellent",
        > 80 => "Good",
        > 60 => "Fair",
        > 40 => "Poor",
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
            
            StatusMessage = $"📋 {L("battery.previousResult")} {saved.StartTime:dd/MM HH:mm}";
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[BatteryTestViewModel] Failed to load previous stress test result");
        }
    }

    [RelayCommand]
    private async Task ExportStressTestReportAsync()
    {
        try
        {
            var saved = BatteryTestService.LoadLastStressTestResult();
            if (saved == null || saved.DrainedPercent <= 0)
            {
                StatusMessage = $"⚠️ {L("battery.noResultToExport")}";
                return;
            }

            if (_reportService == null)
            {
                StatusMessage = $"⚠️ {L("battery.reportServiceUnavailable")}";
                return;
            }

            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;

            var selectedPath = _dialogService?.ShowSaveFileDialog(
                L("battery.exportReport"),
                $"StressTest_{saved.StartTime:yyyyMMdd_HHmm}",
                "HTML Report (*.html)|*.html|PDF Report (*.pdf)|*.pdf",
                ".html");

            if (string.IsNullOrEmpty(selectedPath)) return;

            StatusMessage = $"⏳ {L("battery.exportingReport")}...";

            string outputPath;
            if (selectedPath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                outputPath = await _reportService.ExportStressTestPdfAsync(saved, selectedPath, false, maskSensitive);
            }
            else // HTML
            {
                outputPath = await _reportService.ExportStressTestHtmlAsync(saved, selectedPath, false, maskSensitive);
            }

            StatusMessage = $"✅ {L("battery.reportExported")}";

            // Open the report
            _dialogService?.OpenUrl(outputPath);
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Export failed: {ex.Message}";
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
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            var owner = System.Windows.Application.Current.MainWindow;
            Views.InfoDialog.ShowDialog(title, message, icon, owner);
        });
    }
}
