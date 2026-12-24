using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace LaptopTesterPro.UI.ViewModels;

public enum GuidedCheckPreset
{
    BuyUsed,
    HealthCheck,
    FullInspection
}

public enum GuidedPeripheralStatus
{
    Passed,
    Failed,
    Skipped
}

/// <summary>
/// Unified Guided Check Wizard (v5.0):
/// 1. Choose scenario preset (Buy Used / Health Check / Full Inspection)
/// 2. Auto Scan (Hardware, Anti-Fake, Battery, Storage SMART, Drivers, Startup)
/// 3. Optional Peripherals (Display, Keyboard, Touchpad, Speaker, Mic, Camera) with 1-click Pass/Fail or open test
/// 4. Traffic-Light Verdict (Green / Yellow / Red) + plain-language buyer advice + PDF/HTML export.
/// </summary>
public partial class GuidedCheckViewModel : ObservableObject, IDisposable
{
    private readonly IShopCheckoutService _checkoutService;
    private readonly IReportService? _reportService;
    private readonly ITestHistoryService? _historyService;
    private readonly ILocalizationService? _localization;
    private readonly IAppDataPathResolver _pathResolver;
    private readonly IWinPeEnvironment _winPe;
    private readonly IServiceProvider? _services;
    private readonly MainViewModel? _mainViewModelOverride;
    private readonly Dispatcher _dispatcher;

    private CancellationTokenSource? _cts;
    private ShopCheckoutSession? _session;
    private CrossTestVerificationReport? _lastCrossCheckReport;
    private string? _lastExportPath;
    private int _activePeripheralIndex = -1;
    private volatile bool _isDeactivated;
    private bool _isPublishingToStore;
    private bool _disposed;

    private string L(string key) => _localization?.Get(key) ?? key;

    private string ZeroChargePendingText() =>
        string.Format(L("battery.zeroChargePending"), BatteryTestService.ZeroChargeMinutesRemaining());

    private string LOr(string key, string fallback)
    {
        var val = _localization?.Get(key);
        return !string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal)
            ? val
            : fallback;
    }

    private MainViewModel? ResolveMainViewModel() =>
        _mainViewModelOverride
        ?? _services?.GetService<MainViewModel>()
        ?? Application.Current?.MainWindow?.DataContext as MainViewModel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StepIndicator))]
    [NotifyPropertyChangedFor(nameof(CurrentStage))]
    [NotifyPropertyChangedFor(nameof(IsStage1Active))]
    [NotifyPropertyChangedFor(nameof(IsStage1Done))]
    [NotifyPropertyChangedFor(nameof(IsStage2Active))]
    [NotifyPropertyChangedFor(nameof(IsStage2Done))]
    [NotifyPropertyChangedFor(nameof(IsStage3Active))]
    [NotifyPropertyChangedFor(nameof(IsPresetStep))]
    [NotifyPropertyChangedFor(nameof(IsAutoScanStep))]
    [NotifyPropertyChangedFor(nameof(IsPeripheralStep))]
    [NotifyPropertyChangedFor(nameof(IsVerdictStep))]
    private int _currentStep = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBuyUsedPreset))]
    [NotifyPropertyChangedFor(nameof(IsHealthCheckPreset))]
    [NotifyPropertyChangedFor(nameof(IsFullInspectionPreset))]
    private GuidedCheckPreset _selectedPreset = GuidedCheckPreset.BuyUsed;

    public bool IsBuyUsedPreset => SelectedPreset == GuidedCheckPreset.BuyUsed;
    public bool IsHealthCheckPreset => SelectedPreset == GuidedCheckPreset.HealthCheck;
    public bool IsFullInspectionPreset => SelectedPreset == GuidedCheckPreset.FullInspection;

    public bool IsPresetStep => CurrentStep == 1;
    public bool IsAutoScanStep => CurrentStep == 2;
    public bool IsPeripheralStep => CurrentStep == 3;
    public bool IsVerdictStep => CurrentStep == 4;
    public int CurrentStage => CurrentStep <= 2 ? 1 : CurrentStep == 3 ? 2 : 3;
    public bool IsStage1Active => CurrentStage == 1;
    public bool IsStage1Done => CurrentStage > 1;
    public bool IsStage2Active => CurrentStage == 2;
    public bool IsStage2Done => CurrentStage > 2;
    public bool IsStage3Active => CurrentStage == 3;
    public string StepIndicator => $"{CurrentStage}/3";

    [ObservableProperty] private string _activePeripheralLabel = "";
    [ObservableProperty] private string _activePeripheralHint = "";

    [ObservableProperty] private string _note = "";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isExporting;
    [ObservableProperty] private int _progressPercent;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _hasSession;
    [ObservableProperty] private string _autoSummaryText = "";

    // Peripheral progress summary
    [ObservableProperty] private int _peripheralsTestedCount;
    [ObservableProperty] private int _peripheralsPassedCount;
    [ObservableProperty] private int _peripheralsFailedCount;
    [ObservableProperty] private string _peripheralsSummaryText = "";

    // Traffic-Light Verdict (Step 4)
    /// <summary>Green | Yellow | Red</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGreenVerdict))]
    [NotifyPropertyChangedFor(nameof(IsYellowVerdict))]
    [NotifyPropertyChangedFor(nameof(IsRedVerdict))]
    private string _verdictLevel = "Yellow";

    public bool IsGreenVerdict => string.Equals(VerdictLevel, "Green", StringComparison.Ordinal);
    public bool IsYellowVerdict => string.Equals(VerdictLevel, "Yellow", StringComparison.Ordinal);
    public bool IsRedVerdict => string.Equals(VerdictLevel, "Red", StringComparison.Ordinal);

    [ObservableProperty] private int _overallScore;
    [ObservableProperty] private string _verdictTitle = "";
    [ObservableProperty] private string _verdictSubtitle = "";

    // Plain-language technical summary lines (inside collapsible Details expander)
    [ObservableProperty] private string _detailHardware = "";
    [ObservableProperty] private string _detailBattery = "";
    [ObservableProperty] private string _detailStorage = "";
    [ObservableProperty] private string _detailAntiFake = "";
    [ObservableProperty] private string _detailDrivers = "";

    // Export
    [ObservableProperty] private bool _maskSensitiveData = true;
    [ObservableProperty] private bool _hasExportPath;
    [ObservableProperty] private string _exportMessage = "";

    public ObservableCollection<GuidedModuleItem> Modules { get; } = new();
    public ObservableCollection<GuidedPeripheralItem> PeripheralItems { get; } = new();
    public ObservableCollection<string> PlainAdviceItems { get; } = new();
    public ObservableCollection<CrossCheckFindingDisplay> CrossCheckFindings { get; } = new();

    [ObservableProperty] private bool _hasCrossCheckFindings;
    [ObservableProperty] private string _crossCheckSummaryText = "";

    public GuidedCheckViewModel(
        IShopCheckoutService checkoutService,
        IReportService? reportService = null,
        ITestHistoryService? historyService = null,
        ILocalizationService? localization = null,
        IAppDataPathResolver? pathResolver = null,
        IWinPeEnvironment? winPe = null,
        IServiceProvider? services = null,
        MainViewModel? mainViewModel = null)
    {
        _checkoutService = checkoutService ?? throw new ArgumentNullException(nameof(checkoutService));
        _reportService = reportService;
        _historyService = historyService;
        _localization = localization;
        _pathResolver = pathResolver ?? AppDataPathResolver.Current;
        _winPe = winPe ?? WinPeEnvironment.Current;
        _services = services;
        _mainViewModelOverride = mainViewModel;
        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        StatusText = LOr("guidedCheck.ready", "Choose a scenario to begin automatic inspection.");
        InitializeModules();
        InitializePeripherals();
        RefreshFromStore();

        if (_localization != null)
            _localization.LanguageChanged += OnLanguageChanged;
        TestResultsStore.Instance.ResultsChanged += OnResultsStoreChanged;
    }

    private void OnLanguageChanged()
    {
        if (_disposed || _isDeactivated) return;
        void Apply()
        {
            if (_disposed || _isDeactivated) return;
            RefreshModuleTitles();
            RefreshPeripheralLabels();
            if (_activePeripheralIndex >= 0 && _activePeripheralIndex < PeripheralItems.Count)
                SetActivePeripheralInfo(_activePeripheralIndex, PeripheralItems[_activePeripheralIndex]);
            if (HasSession)
            {
                RefreshFromStore();
                if (CurrentStep != 4)
                    BuildPlainSummaryAndVerdict();
            }
            else if (!IsRunning)
            {
                StatusText = LOr("guidedCheck.ready", "Choose a scenario to begin automatic inspection.");
            }
        }

        if (_dispatcher.CheckAccess()) Apply();
        else if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            _dispatcher.BeginInvoke(Apply);
    }

    private void OnResultsStoreChanged(object? sender, EventArgs e)
    {
        if (_disposed || _isDeactivated || _isPublishingToStore) return;
        void Apply()
        {
            if (_disposed || _isDeactivated) return;
            RefreshFromStore();
        }

        if (_dispatcher.CheckAccess()) Apply();
        else if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            _dispatcher.BeginInvoke(Apply);
    }

    private void InitializeModules()
    {
        Modules.Clear();
        Modules.Add(new GuidedModuleItem("hardware", LOr("guidedCheck.mod.hardware", "Hardware & Specs")));
        Modules.Add(new GuidedModuleItem("antifake", LOr("guidedCheck.mod.antifake", "Genuine Hardware Check")));
        Modules.Add(new GuidedModuleItem("battery", LOr("guidedCheck.mod.battery", "Battery Health")));
        Modules.Add(new GuidedModuleItem("storage", LOr("guidedCheck.mod.storage", "SSD/HDD Health")));
        Modules.Add(new GuidedModuleItem("drivers", LOr("guidedCheck.mod.drivers", "System Drivers")));
        Modules.Add(new GuidedModuleItem("startup", LOr("guidedCheck.mod.startup", "Background Startup Apps")));
        Modules.Add(new GuidedModuleItem("score", LOr("guidedCheck.mod.score", "Evaluating Verdict")));
        RefreshModuleTitles();
    }

    private void RefreshModuleTitles()
    {
        foreach (var m in Modules)
        {
            m.Title = m.Key switch
            {
                "hardware" => LOr("guidedCheck.mod.hardware", "Hardware & Specs"),
                "antifake" => LOr("guidedCheck.mod.antifake", "Genuine Hardware Check"),
                "battery" => LOr("guidedCheck.mod.battery", "Battery Health"),
                "storage" => LOr("guidedCheck.mod.storage", "SSD/HDD Health"),
                "drivers" => LOr("guidedCheck.mod.drivers", "System Drivers"),
                "startup" => LOr("guidedCheck.mod.startup", "Background Startup Apps"),
                "score" => LOr("guidedCheck.mod.score", "Evaluating Verdict"),
                _ => m.Title
            };
            m.Description = m.Key switch
            {
                "hardware" => LOr("guidedCheck.prog.hardware", "Checking CPU, RAM and graphics"),
                "antifake" => LOr("guidedCheck.prog.antifake", "Verifying genuine components"),
                "battery" => LOr("guidedCheck.prog.battery", "Inspecting battery wear and cells"),
                "storage" => LOr("guidedCheck.prog.storage", "Reading SSD/HDD health"),
                "drivers" => LOr("guidedCheck.prog.drivers", "Checking Windows drivers"),
                "startup" => LOr("guidedCheck.prog.startup", "Scanning background startup apps"),
                "score" => LOr("guidedCheck.prog.score", "Preparing overall verdict"),
                _ => m.Description
            };
            m.NotifyStatusText(L);
        }
    }

    private void ResetModules()
    {
        foreach (var m in Modules)
        {
            m.Status = "Pending";
            m.Outcome = "Pending";
            m.Message = "";
            m.ReasonText = "";
            m.NotifyStatusText(L);
        }
        ProgressPercent = 0;
    }

    private void InitializePeripherals()
    {
        PeripheralItems.Clear();
        PeripheralItems.Add(new GuidedPeripheralItem(TestNames.Display, NavigationPages.Display, "\uE7F4",
            LOr("guidedCheck.periph.displayTitle", "Screen & Dead Pixels"),
            LOr("guidedCheck.periph.displayHint", "Check for dead pixels, color shift, or backlight bleed.")));
        PeripheralItems.Add(new GuidedPeripheralItem(TestNames.Keyboard, NavigationPages.Keyboard, "\uE765",
            LOr("guidedCheck.periph.keyboardTitle", "Keyboard"),
            LOr("guidedCheck.periph.keyboardHint", "Type every key to check for stuck or dead keys.")));
        PeripheralItems.Add(new GuidedPeripheralItem(TestNames.Touchpad, NavigationPages.Touchpad, "\uEFA5",
            LOr("guidedCheck.periph.touchpadTitle", "Touchpad"),
            LOr("guidedCheck.periph.touchpadHint", "Move cursor, tap, and scroll with two fingers.")));
        PeripheralItems.Add(new GuidedPeripheralItem(TestNames.Speaker, NavigationPages.Speaker, "\uE767",
            LOr("guidedCheck.periph.speakerTitle", "Speakers"),
            LOr("guidedCheck.periph.speakerHint", "Play audio on Left and Right channels without crackling.")));
        PeripheralItems.Add(new GuidedPeripheralItem(TestNames.Microphone, NavigationPages.Microphone, "\uE720",
            LOr("guidedCheck.periph.micTitle", "Microphone"),
            LOr("guidedCheck.periph.micHint", "Speak a short phrase to confirm clear recording.")));
        PeripheralItems.Add(new GuidedPeripheralItem(TestNames.Camera, NavigationPages.Camera, "\uE722",
            LOr("guidedCheck.periph.cameraTitle", "Webcam"),
            LOr("guidedCheck.periph.cameraHint", "Open camera preview to ensure a clear video feed.")));
        RefreshPeripheralLabels();
    }

    private void RefreshPeripheralLabels()
    {
        foreach (var item in PeripheralItems)
        {
            (item.Title, item.Instruction) = item.TestNameKey switch
            {
                TestNames.Display => (LOr("guidedCheck.periph.displayTitle", "Screen & Dead Pixels"), LOr("guidedCheck.periph.displayHint", "Check for dead pixels, color shift, or backlight bleed.")),
                TestNames.Keyboard => (LOr("guidedCheck.periph.keyboardTitle", "Keyboard"), LOr("guidedCheck.periph.keyboardHint", "Type every key to check for stuck or dead keys.")),
                TestNames.Touchpad => (LOr("guidedCheck.periph.touchpadTitle", "Touchpad"), LOr("guidedCheck.periph.touchpadHint", "Move cursor, tap, and scroll with two fingers.")),
                TestNames.Speaker => (LOr("guidedCheck.periph.speakerTitle", "Speakers"), LOr("guidedCheck.periph.speakerHint", "Play audio on Left and Right channels without crackling.")),
                TestNames.Microphone => (LOr("guidedCheck.periph.micTitle", "Microphone"), LOr("guidedCheck.periph.micHint", "Speak a short phrase to confirm clear recording.")),
                TestNames.Camera => (LOr("guidedCheck.periph.cameraTitle", "Webcam"), LOr("guidedCheck.periph.cameraHint", "Open camera preview to ensure a clear video feed.")),
                _ => (item.Title, item.Instruction)
            };
            item.NotifyStatusText(L);
        }
    }

    public void RefreshFromStore()
    {
        var store = TestResultsStore.Instance;
        int tested = 0, passed = 0, failed = 0;
        foreach (var item in PeripheralItems)
        {
            var entry = store.GetResult(item.TestNameKey);
            item.Status = entry?.Status ?? TestStatus.NotStarted;
            item.Details = entry?.Details ?? "";
            item.NotifyStatusText(L);
            if (item.Status is TestStatus.Passed or TestStatus.Warning or TestStatus.Failed)
                tested++;
            if (item.Status == TestStatus.Passed)
                passed++;
            if (item.Status == TestStatus.Failed)
                failed++;
        }

        PeripheralsTestedCount = tested;
        PeripheralsPassedCount = passed;
        PeripheralsFailedCount = failed;
        PeripheralsSummaryText = string.Format(
            LOr("guidedCheck.periph.summaryFormat", "{0}/6 tested · {1} passed · {2} failed"),
            tested, passed, failed);

        if (HasSession && CurrentStep == 4)
            BuildPlainSummaryAndVerdict();
    }

    [RelayCommand]
    public void SelectPreset(GuidedCheckPreset preset)
    {
        SelectedPreset = preset;
        MaskSensitiveData = preset != GuidedCheckPreset.HealthCheck;
    }

    [RelayCommand]
    private void SelectBuyUsedPreset() => SelectPreset(GuidedCheckPreset.BuyUsed);

    [RelayCommand]
    private void SelectHealthCheckPreset() => SelectPreset(GuidedCheckPreset.HealthCheck);

    [RelayCommand]
    private void SelectFullInspectionPreset() => SelectPreset(GuidedCheckPreset.FullInspection);

    [RelayCommand]
    private async Task StartAutoScanAsync()
    {
        if (_disposed || IsRunning) return;

        _isDeactivated = false;
        CurrentStep = 2;
        IsRunning = true;
        HasSession = false;
        _session = null;
        _lastExportPath = null;
        HasExportPath = false;
        ExportMessage = "";
        PlainAdviceItems.Clear();
        ResetModules();
        StatusText = LOr("guidedCheck.scanning", "Checking hardware, genuine status, battery and storage...");

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        var mode = SelectedPreset == GuidedCheckPreset.HealthCheck
            ? ShopCheckoutMode.Sell
            : ShopCheckoutMode.Buy;

        var request = new ShopCheckoutRequest(
            Mode: mode,
            Note: string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());

        var progress = new Progress<ShopCheckoutProgress>(OnProgress);

        try
        {
            var session = await _checkoutService.RunAsync(request, progress, cts.Token)
                .ConfigureAwait(true);

            if (_disposed || _isDeactivated) return;

            ApplySession(session);
        }
        catch (OperationCanceledException)
        {
            if (_disposed || _isDeactivated) return;
            StatusText = LOr("guidedCheck.cancelled", "Automatic scan cancelled.");
            CurrentStep = 1;
        }
        catch (Exception ex)
        {
            if (_disposed || _isDeactivated) return;
            StatusText = $"{L("common.error")}: {ex.Message}";
            CurrentStep = 1;
        }
        finally
        {
            IsRunning = false;
        }
    }

    [RelayCommand]
    private void CancelScan()
    {
        if (IsRunning)
        {
            CancelSafe(_cts);
            return;
        }
        CurrentStep = 1;
    }

    private void OnProgress(ShopCheckoutProgress p)
    {
        if (_disposed || _isDeactivated) return;
        void Apply()
        {
            if (_disposed || _isDeactivated) return;
            ProgressPercent = Math.Clamp(p.PercentComplete, 0, 100);
            StatusText = p.ModuleKey switch
            {
                "hardware" => LOr("guidedCheck.prog.hardware", "Scanning CPU, RAM and graphics..."),
                "antifake" => LOr("guidedCheck.prog.antifake", "Verifying genuine components (Anti-Fake)..."),
                "drivers" => LOr("guidedCheck.prog.drivers", "Checking Windows drivers..."),
                "startup" => LOr("guidedCheck.prog.startup", "Scanning background startup apps..."),
                "battery" => LOr("guidedCheck.prog.battery", "Inspecting battery wear and cells..."),
                "storage" => LOr("guidedCheck.prog.storage", "Reading SSD/HDD health (SMART)..."),
                "score" => LOr("guidedCheck.prog.score", "Preparing verdict..."),
                _ => LOr("guidedCheck.prog.done", "Automatic scan completed.")
            };

            foreach (var m in Modules)
            {
                if (m.Key == p.ModuleKey)
                {
                    var isDone = p.Message.StartsWith("Done", StringComparison.OrdinalIgnoreCase);
                    m.Status = isDone ? "Done" : "Running";
                    m.Outcome = isDone ? "Passed" : "Running";
                    m.Message = p.Message;
                    m.ReasonText = isDone ? "" : m.Description;
                    m.NotifyStatusText(L);
                }
            }
        }

        if (_dispatcher.CheckAccess()) Apply();
        else if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            _dispatcher.BeginInvoke(Apply);
    }

    internal void ApplySession(ShopCheckoutSession session)
    {
        _session = session;
        HasSession = true;
        ProgressPercent = 100;

        PublishAutoResultsToStore(session);
        ApplyModuleOutcomes(session);
        RefreshFromStore();
        BuildPlainSummaryAndVerdict();

        CurrentStep = SelectedPreset == GuidedCheckPreset.HealthCheck ? 4 : 3;
    }

    private void ApplyModuleOutcomes(ShopCheckoutSession session)
    {
        foreach (var m in Modules)
        {
            m.Status = "Done";
            switch (m.Key)
            {
                case "hardware":
                    m.Outcome = session.Hardware != null ? "Passed" : "Warning";
                    m.ReasonText = FormatHardwareDetail(session);
                    break;
                case "antifake":
                    if (session.AntiFake == null)
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = LOr("shopCheckout.detail.unavailable", "Data unavailable");
                    }
                    else
                    {
                        m.Outcome = session.AntiFake.OverallRisk switch
                        {
                            SpoofingRisk.None or SpoofingRisk.Low => "Passed",
                            SpoofingRisk.Medium => "Warning",
                            _ => "Failed"
                        };
                        m.ReasonText = string.Format(L("shopCheckout.detail.antifake"), LocalizeRisk(session.AntiFake.OverallRisk));
                    }
                    break;
                case "battery":
                    if (session.Battery == null)
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = LOr("shopCheckout.detail.noBattery", "No battery");
                    }
                    else if (session.Battery.IsAbnormal)
                    {
                        m.Outcome = "Failed";
                        m.ReasonText = string.Format(LOr("shopCheckout.detail.batteryAbnormal", "Abnormal: {0}% ({1})"),
                            session.Battery.CurrentCharge,
                            session.Battery.VoltageV > 0 ? $"{session.Battery.VoltageV:F1}V" : "AC");
                    }
                    else if (session.Battery.IsZeroChargePending)
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = ZeroChargePendingText();
                    }
                    else if (session.Battery.HealthPercent < 0)
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = LOr("shopCheckout.risk.batteryUnknown", "Battery health unavailable");
                    }
                    else
                    {
                        m.Outcome = session.Battery.HealthPercent >= 80 ? "Passed"
                            : session.Battery.HealthPercent >= 60 ? "Warning" : "Failed";
                        m.ReasonText = string.Format(L("shopCheckout.detail.battery"),
                            session.Battery.HealthPercent, session.Battery.CycleCount);
                    }
                    break;
                case "storage":
                    if (session.Storage == null)
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = LOr("shopCheckout.detail.unavailable", "Data unavailable");
                    }
                    else if (VerdictBands.IsStorageUnavailableStatus(session.Storage.Status, session.Storage.HealthPercent))
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = string.Format(LOr("shopCheckout.risk.storageUnavailable", "Storage ({0}): SMART unavailable"), session.Storage.DriveLetter);
                    }
                    else
                    {
                        m.Outcome = session.Storage.HealthPercent >= 80 ? "Passed"
                            : session.Storage.HealthPercent >= 50 ? "Warning" : "Failed";
                        m.ReasonText = string.Format(L("shopCheckout.detail.storage"),
                            session.Storage.DriveLetter, session.Storage.HealthPercent, session.Storage.Status);
                    }
                    break;
                case "drivers":
                    if (session.Drivers == null)
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = LOr("shopCheckout.detail.unavailable", "Data unavailable");
                    }
                    else
                    {
                        m.Outcome = session.Drivers.ProblemDeviceCount == 0 ? "Passed"
                            : session.Drivers.ProblemDeviceCount <= 2 ? "Warning" : "Failed";
                        m.ReasonText = string.Format(L("shopCheckout.detail.drivers"),
                            session.Drivers.HealthScore, session.Drivers.ProblemDeviceCount, session.Drivers.TotalDevicesScanned);
                    }
                    break;
                case "startup":
                    if (session.Startup == null)
                    {
                        m.Outcome = "Warning";
                        m.ReasonText = LOr("shopCheckout.detail.unavailable", "Data unavailable");
                    }
                    else
                    {
                        m.Outcome = session.Startup.MediumRiskCount == 0 ? "Passed" : "Warning";
                        m.ReasonText = string.Format(L("shopCheckout.detail.startup"),
                            session.Startup.HealthScore, session.Startup.MediumRiskCount);
                    }
                    break;
                case "score":
                    m.Outcome = session.VerdictBand == "Critical" ? "Failed"
                        : session.VerdictBand is "Fair" or "Poor" ? "Warning" : "Passed";
                    m.ReasonText = $"{session.OverallScore}/100";
                    break;
            }
            m.NotifyStatusText(L);
        }
    }

    private void PublishAutoResultsToStore(ShopCheckoutSession session)
    {
        _isPublishingToStore = true;
        try
        {
            var store = TestResultsStore.Instance;
            store.UpdateContext(ctx =>
            {
                if (session.Hardware != null) ctx.Hardware = session.Hardware;
                if (session.AntiFake != null) ctx.AntiFake = session.AntiFake;
                if (session.Drivers != null) ctx.Drivers = session.Drivers;
                if (session.Startup != null) ctx.Startup = session.Startup;
                if (session.Battery != null)
                {
                    ctx.Battery = session.Battery;
                    ctx.IsOnAcPower = session.Battery.IsOnAcPower;
                }
                if (session.Storage != null) ctx.Storage = session.Storage;
            });
            var hwSummary = FormatHardwareDetail(session);
            store.UpdateResult(
                TestNames.Hardware,
                session.Hardware != null ? TestStatus.Passed : TestStatus.Warning,
                hwSummary,
                TestSource.Workflow);

            if (session.AntiFake != null)
            {
                var afStatus = session.AntiFake.OverallRisk switch
                {
                    SpoofingRisk.None or SpoofingRisk.Low => TestStatus.Passed,
                    SpoofingRisk.Medium => TestStatus.Warning,
                    _ => TestStatus.Failed
                };
                store.UpdateResult(
                    TestNames.AntiFake,
                    afStatus,
                    string.Format(L("shopCheckout.detail.antifake"), LocalizeRisk(session.AntiFake.OverallRisk)),
                    TestSource.Workflow);
            }

            if (session.Drivers != null)
            {
                var drvStatus = session.Drivers.ProblemDeviceCount == 0
                    ? TestStatus.Passed
                    : session.Drivers.ProblemDeviceCount <= 2 ? TestStatus.Warning : TestStatus.Failed;
                store.UpdateResult(
                    TestNames.DriverHealth,
                    drvStatus,
                    string.Format(L("shopCheckout.detail.drivers"),
                        session.Drivers.HealthScore,
                        session.Drivers.ProblemDeviceCount,
                        session.Drivers.TotalDevicesScanned),
                    TestSource.Workflow);
            }

            if (session.Startup != null)
            {
                var stStatus = session.Startup.MediumRiskCount == 0 ? TestStatus.Passed : TestStatus.Warning;
                store.UpdateResult(
                    TestNames.StartupAudit,
                    stStatus,
                    string.Format(L("shopCheckout.detail.startup"),
                        session.Startup.HealthScore,
                        session.Startup.MediumRiskCount),
                    TestSource.Workflow);
            }

            if (session.Battery != null)
            {
                var batStatus = session.Battery.IsAbnormal
                    ? TestStatus.Failed
                    : session.Battery.IsZeroChargePending ? TestStatus.Warning
                    : session.Battery.HealthPercent < 0 ? TestStatus.Warning
                    : session.Battery.HealthPercent >= 80 ? TestStatus.Passed
                    : session.Battery.HealthPercent >= 60 ? TestStatus.Warning
                    : TestStatus.Failed;
                var batMsg = session.Battery.IsAbnormal
                    ? string.Format(LOr("shopCheckout.detail.batteryAbnormal", "Abnormal: {0}% ({1})"),
                        session.Battery.CurrentCharge,
                        session.Battery.VoltageV > 0 ? $"{session.Battery.VoltageV:F1}V" : "AC")
                    : session.Battery.IsZeroChargePending
                        ? ZeroChargePendingText()
                    : session.Battery.HealthPercent < 0
                        ? LOr("shopCheckout.risk.batteryUnknown", "Battery health unavailable")
                        : string.Format(L("shopCheckout.detail.battery"),
                            session.Battery.HealthPercent,
                            session.Battery.CycleCount);
                var batStatusForDetail = session.Battery.IsOnAcPower &&
                                         !BatteryTestService.IsStatusOnAcPower(session.Battery.Status)
                    ? $"{session.Battery.Status} (AC)".Trim()
                    : session.Battery.Status;
                var batDetail = new BatteryDetailInfo(
                    "",
                    "",
                    session.Battery.DesignCapacity,
                    session.Battery.FullChargeCapacity,
                    0,
                    session.Battery.CurrentCharge,
                    session.Battery.CycleCount,
                    session.Battery.HealthPercent,
                    session.Battery.VoltageV,
                    0,
                    batStatusForDetail,
                    null);
                var batVer = PerTestCrossVerifier.VerifyBattery(batDetail);
                store.UpdateResult(TestNames.Battery, batStatus, batMsg, TestSource.Workflow, batVer);
            }
            else
            {
                store.UpdateResult(TestNames.Battery, TestStatus.Skipped, LOr("shopCheckout.detail.noBattery", "No battery"), TestSource.Workflow);
            }

            if (session.Storage != null)
            {
                var isUnavailable = VerdictBands.IsStorageUnavailableStatus(session.Storage.Status, session.Storage.HealthPercent);
                var stoStatus = isUnavailable
                    ? TestStatus.Warning
                    : session.Storage.HealthPercent >= 80 ? TestStatus.Passed
                    : session.Storage.HealthPercent >= 50 ? TestStatus.Warning
                    : TestStatus.Failed;
                var stoMsg = isUnavailable
                    ? string.Format(LOr("shopCheckout.risk.storageUnavailable", "Storage ({0}): SMART unavailable"), session.Storage.DriveLetter)
                    : string.Format(L("shopCheckout.detail.storage"),
                        session.Storage.DriveLetter,
                        session.Storage.HealthPercent,
                        session.Storage.Status);
                var storageSmart = new SmartData
                {
                    HealthPercent = session.Storage.HealthPercent,
                    HealthStatus = session.Storage.Status,
                    Temperature = session.Storage.Temperature,
                    PowerOnHours = (int)Math.Clamp(session.Storage.PowerOnHours, 0, int.MaxValue),
                    VerificationConfidence = session.Storage.Confidence,
                    VerificationSummary = session.Storage.VerificationSummary ?? "",
                    ConflictWarning = session.Storage.ConflictWarning,
                    AgreeingSourceCount = session.Storage.Confidence == SmartVerificationConfidence.Unavailable ? 0 : 1,
                    TotalSourceCount = session.Storage.Confidence == SmartVerificationConfidence.Unavailable ? 0 : 1
                };
                var storageVer = PerTestCrossVerifier.FromSmartData(storageSmart);
                store.UpdateResult(
                    TestNames.Storage,
                    stoStatus,
                    stoMsg,
                    TestSource.Workflow,
                    storageVer);
            }
        }
        finally
        {
            _isPublishingToStore = false;
        }
    }

    private string LocalizeRisk(SpoofingRisk risk) => risk switch
    {
        SpoofingRisk.None => LOr("antifake.riskNone", "Safe"),
        SpoofingRisk.Low => LOr("antifake.riskLow", "Low"),
        SpoofingRisk.Medium => LOr("antifake.riskMedium", "Medium"),
        SpoofingRisk.High => LOr("antifake.riskHigh", "High"),
        SpoofingRisk.Critical => LOr("antifake.riskCritical", "Critical"),
        _ => LOr("antifake.riskUnknown", "Unknown")
    };

    internal void BuildPlainSummaryAndVerdict()
    {
        var session = _session;
        if (session == null) return;

        DetailHardware = FormatHardwareDetail(session);
        DetailBattery = session.Battery == null
            ? LOr("shopCheckout.detail.noBattery", "No battery detected")
            : session.Battery.IsAbnormal
                ? string.Format(LOr("shopCheckout.detail.batteryAbnormal", "Battery faulty: {0}% ({1}) — won't charge"),
                    session.Battery.CurrentCharge,
                    session.Battery.VoltageV > 0 ? $"{session.Battery.VoltageV:F1}V" : "AC")
                : session.Battery.IsZeroChargePending
                    ? ZeroChargePendingText()
                : session.Battery.HealthPercent < 0
                    ? LOr("shopCheckout.risk.batteryUnknown", "Battery: health unknown")
                    : string.Format(LOr("shopCheckout.detail.battery", "Battery: {0:F0}% health, {1} cycles"),
                        session.Battery.HealthPercent, session.Battery.CycleCount);
        DetailStorage = session.Storage == null
            ? LOr("shopCheckout.detail.unavailable", "Module data unavailable")
            : VerdictBands.IsStorageUnavailableStatus(session.Storage.Status, session.Storage.HealthPercent)
                ? string.Format(LOr("shopCheckout.risk.storageUnavailable", "Storage ({0}): SMART unavailable"), session.Storage.DriveLetter)
                : string.Format(LOr("shopCheckout.detail.storage", "Storage ({0}): {1}% health ({2})"),
                    session.Storage.DriveLetter, session.Storage.HealthPercent, session.Storage.Status);
        DetailAntiFake = session.AntiFake == null
            ? LOr("shopCheckout.detail.unavailable", "Module data unavailable")
            : session.AntiFake.OverallRisk.ToString();
        DetailDrivers = session.Drivers == null
            ? LOr("shopCheckout.detail.unavailable", "Module data unavailable")
            : string.Format(LOr("shopCheckout.detail.drivers", "Drivers: score {0}, {1}/{2} problem devices"),
                session.Drivers.HealthScore, session.Drivers.ProblemDeviceCount, session.Drivers.TotalDevicesScanned);

        var advice = new List<string>();
        bool isCriticalBand = string.Equals(session.VerdictBand, "Critical", StringComparison.OrdinalIgnoreCase);
        bool hasFixableBatteryIssue = session.Battery?.IsAbnormal == true ||
                                      session.Battery?.IsZeroChargePending == true ||
                                      (session.Battery != null && session.Battery.HealthPercent >= 0 && session.Battery.HealthPercent < 50);
        bool hasCritical = isCriticalBand ||
                           session.AntiFake?.OverallRisk >= SpoofingRisk.High ||
                           // Same Red cutoff as Shop Checkout's "Critical" band (P2-11).
                           session.OverallScore < VerdictBands.PoorMin;

        bool hasPeripheralFailure = PeripheralItems.Any(p => p.Status == TestStatus.Failed);
        bool hasPeripheralWarning = PeripheralItems.Any(p => p.Status == TestStatus.Warning);

        if (session.Battery?.IsAbnormal == true)
            advice.Add(LOr("guidedCheck.advice.batteryAbnormal", "Battery faulty / won't charge (0%) — replaceable part (~500k-1M VND), negotiate a price discount or replacement."));
        else if (session.Battery?.IsZeroChargePending == true)
            advice.Add(ZeroChargePendingText());
        else if (session.Battery is { HealthPercent: >= 0 and < 60 })
            advice.Add(string.Format(LOr("guidedCheck.advice.batteryWeak", "Battery heavily worn ({0:F0}%) — expect short unplugged runtime and likely replacement."), session.Battery.HealthPercent));

        if (session.AntiFake?.OverallRisk >= SpoofingRisk.High || session.AntiFake?.IsSuspicious == true)
            advice.Add(LOr("guidedCheck.advice.antifakeRisk", "Possible hardware mismatch or spoofing detected — double-check BIOS serial and specs against label."));

        if (session.Storage != null && !VerdictBands.IsStorageUnavailableStatus(session.Storage.Status, session.Storage.HealthPercent) && session.Storage.HealthPercent < 80)
            advice.Add(string.Format(LOr("guidedCheck.advice.storageLow", "Drive {0} durability is down to {1}% — back up data and consider replacement."), session.Storage.DriveLetter, session.Storage.HealthPercent));

        if (session.Drivers is { HardwareFaultCount: > 0 } hwDrivers)
        {
            var faulty = string.Join(", ", hwDrivers.ProblemDevices
                .Where(d => d.IsPossibleHardwareFault)
                .Take(3)
                .Select(d => $"{d.Name} · Code {d.ConfigManagerErrorCode}"));
            advice.Add(string.Format(LOr("guidedCheck.advice.driverHardware",
                "{0} device(s) report a possible hardware fault ({1}) — test that part before buying; a driver reinstall may not fix it."),
                hwDrivers.HardwareFaultCount, faulty));
        }
        if (session.Drivers is { SoftwareIssueCount: > 0 })
            advice.Add(string.Format(LOr("guidedCheck.advice.driverIssues", "{0} device(s) have driver warnings (e.g. Code 28) — usually fixed free via Windows Update, not a hardware failure."), session.Drivers.SoftwareIssueCount));

        foreach (var p in PeripheralItems.Where(p => p.Status == TestStatus.Failed))
            advice.Add(string.Format(LOr("guidedCheck.advice.peripheralFailed", "{0} reported an issue — inspect hardware physically or ask for a repair."), p.Title));

        // Run Tier-1 Cross-Test Verification combining session modules + peripherals + live store context
        var crossReport = EvaluateSessionCrossChecks(session);
        _lastCrossCheckReport = crossReport;
        CrossCheckFindings.Clear();
        foreach (var f in crossReport.Findings)
        {
            var (ftitle, fexp) = CrossTestVerificationEngine.FormatFindingText(f, key => LOr(key, key));
            var badge = f.Severity switch
            {
                CrossTestFindingSeverity.Verified => LOr("crossCheck.badge.verified", "Verified"),
                CrossTestFindingSeverity.RootCauseExplained => LOr("crossCheck.badge.rootCause", "Root Cause"),
                CrossTestFindingSeverity.Conflict => LOr("crossCheck.badge.conflict", "Needs Check"),
                CrossTestFindingSeverity.CorroboratedFailure => LOr("crossCheck.badge.corroborated", "Confirmed"),
                _ => f.Severity.ToString()
            };
            CrossCheckFindings.Add(new CrossCheckFindingDisplay(f.RuleId, f.Severity, ftitle, fexp, badge, f.RootCauseCategory));
        }
        HasCrossCheckFindings = CrossCheckFindings.Count > 0;
        CrossCheckSummaryText = HasCrossCheckFindings
            ? string.Format(
                LOr("crossCheck.summaryFormat", "{0} verified · {1} root-cause · {2} conflicts"),
                crossReport.VerifiedPairsCount,
                crossReport.RootCauseCount,
                crossReport.ConflictCount)
            : "";

        // Downgrade peripheral failure to warning when explained by upstream root cause (e.g. driver/privacy)
        // and propagate AdjustedStatuses + notes back to PeripheralItems.
        int pTested = 0, pPassed = 0, pFailed = 0;
        bool hasExplainedPeripheralFailure = false;
        foreach (var p in PeripheralItems)
        {
            var pk = CrossTestVerificationEngine.NormalizeKey(p.TestNameKey);
            if (p.Status == TestStatus.Failed &&
                crossReport.AdjustedStatuses.TryGetValue(pk, out var adj) &&
                adj == TestStatus.Warning)
            {
                p.Status = TestStatus.Warning;
                hasExplainedPeripheralFailure = true;
                string? note = null;
                if (crossReport.RootCauseNoteKeys.TryGetValue(pk, out var noteKey))
                {
                    var matchingFinding = crossReport.Findings.FirstOrDefault(f =>
                        string.Equals(f.AffectedTestKey, pk, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(f.ExplanationKey, noteKey, StringComparison.OrdinalIgnoreCase));
                    if (matchingFinding != null)
                    {
                        var (_, exp) = CrossTestVerificationEngine.FormatFindingText(matchingFinding, key => LOr(key, key));
                        note = exp;
                    }
                }
                p.CrossCheckNote = note;
                if (!string.IsNullOrWhiteSpace(note) && !p.Details.Contains(note, StringComparison.Ordinal))
                    p.Details = string.IsNullOrWhiteSpace(p.Details) ? note : $"{p.Details} — {note}";
                p.NotifyStatusText(L);
            }
            else if (p.Status != TestStatus.Warning)
            {
                p.CrossCheckNote = null;
            }

            if (p.Status is TestStatus.Passed or TestStatus.Warning or TestStatus.Failed) pTested++;
            if (p.Status == TestStatus.Passed) pPassed++;
            if (p.Status == TestStatus.Failed) pFailed++;
        }
        PeripheralsTestedCount = pTested;
        PeripheralsPassedCount = pPassed;
        PeripheralsFailedCount = pFailed;
        PeripheralsSummaryText = string.Format(
            LOr("guidedCheck.periph.summaryFormat", "{0}/6 tested · {1} passed · {2} failed"),
            pTested, pPassed, pFailed);

        bool hasUnexplainedPeripheralFailure = PeripheralItems.Any(p => p.Status == TestStatus.Failed);
        if (hasExplainedPeripheralFailure || PeripheralItems.Any(p => p.Status == TestStatus.Warning && !string.IsNullOrWhiteSpace(p.CrossCheckNote)))
            hasPeripheralWarning = true;
        hasPeripheralFailure = hasUnexplainedPeripheralFailure;

        if (advice.Count == 0)
            advice.Add(LOr("guidedCheck.advice.allGood", "No major hardware defects found. Main components passed inspection."));

        PlainAdviceItems.Clear();
        foreach (var item in advice.Take(5))
            PlainAdviceItems.Add(item);

        int adjustedScore = session.OverallScore;
        if (hasPeripheralFailure)
            adjustedScore = Math.Min(adjustedScore, hasCritical ? 45 : 64);

        OverallScore = Math.Clamp(adjustedScore, 0, 100);

        if (hasCritical || hasPeripheralFailure)
        {
            VerdictLevel = "Red";
            VerdictTitle = LOr("guidedCheck.verdict.redTitle", "Attention Required — Do Not Buy As-Is");
            VerdictSubtitle = LOr("guidedCheck.verdict.redDesc", "Critical fault found. Review the checklist below and request a fix or discount.");
        }
        else if (hasFixableBatteryIssue || session.VerdictBand is "Fair" or "Poor" || hasPeripheralWarning || session.Drivers is { ProblemDeviceCount: > 0 })
        {
            VerdictLevel = "Yellow";
            VerdictTitle = LOr("guidedCheck.verdict.yellowTitle", "WORTH CONSIDERING — Fixable Issues Found");
            VerdictSubtitle = LOr("guidedCheck.verdict.yellowDesc", "Core hardware works well; minor wear or software/replaceable warnings found to negotiate or fix.");
        }
        else
        {
            VerdictLevel = "Green";
            VerdictTitle = LOr("guidedCheck.verdict.greenTitle", "Healthy Laptop — Safe to Use or Buy");
            VerdictSubtitle = LOr("guidedCheck.verdict.greenDesc", "Automatic diagnostics passed cleanly with no critical hardware issues.");
        }

        AutoSummaryText = string.Format(
            LOr("guidedCheck.autoSummaryFormat", "Auto Score: {0}/100 · {1}"),
            session.OverallScore,
            VerdictTitle);
    }

    [RelayCommand]
    private void StartSequentialPeripherals()
    {
        if (_disposed || PeripheralItems.Count == 0) return;
        _activePeripheralIndex = 0;
        var first = PeripheralItems[0];
        SetActivePeripheralInfo(0, first);
        ResolveMainViewModel()?.OpenPeripheralTestFromGuidedCheck(this, first.PageName);
    }

    [RelayCommand]
    private void OpenPeripheralTest(GuidedPeripheralItem? item)
    {
        if (item == null || _disposed) return;
        var idx = PeripheralItems.IndexOf(item);
        if (idx < 0) idx = 0;
        _activePeripheralIndex = idx;
        SetActivePeripheralInfo(idx, item);
        ResolveMainViewModel()?.OpenPeripheralTestFromGuidedCheck(this, item.PageName);
    }

    public string? CompleteActivePeripheralAndAdvance(GuidedPeripheralStatus status)
    {
        if (_disposed || PeripheralItems.Count == 0)
            return null;

        var idx = (_activePeripheralIndex >= 0 && _activePeripheralIndex < PeripheralItems.Count)
            ? _activePeripheralIndex
            : 0;
        var current = PeripheralItems[idx];

        var (testStatus, note) = status switch
        {
            GuidedPeripheralStatus.Passed => (TestStatus.Passed, LOr("guidedCheck.quickPassNote", "Confirmed OK by user")),
            GuidedPeripheralStatus.Failed => (TestStatus.Failed, LOr("guidedCheck.quickFailNote", "Issue reported by user")),
            _ => (TestStatus.Skipped, LOr("quicktest.skipped", "Skipped"))
        };

        TestResultsStore.Instance.UpdateResult(
            current.TestNameKey,
            testStatus,
            note,
            TestSource.Workflow);
        RefreshFromStore();

        var nextIdx = idx + 1;
        if (nextIdx < PeripheralItems.Count)
        {
            _activePeripheralIndex = nextIdx;
            var next = PeripheralItems[nextIdx];
            SetActivePeripheralInfo(nextIdx, next);
            return next.PageName;
        }

        _activePeripheralIndex = -1;
        ActivePeripheralLabel = "";
        ActivePeripheralHint = "";
        RefreshFromStore();
        BuildPlainSummaryAndVerdict();
        CurrentStep = 4;
        return null;
    }

    private void SetActivePeripheralInfo(int index, GuidedPeripheralItem item)
    {
        ActivePeripheralLabel = $"{index + 1}/{PeripheralItems.Count} · {item.Title}";
        ActivePeripheralHint = item.Instruction;
    }

    [RelayCommand]
    private void MarkPeripheralPass(GuidedPeripheralItem? item)
    {
        if (item == null || _disposed) return;
        TestResultsStore.Instance.UpdateResult(
            item.TestNameKey,
            TestStatus.Passed,
            LOr("guidedCheck.quickPassNote", "Confirmed OK by user"),
            TestSource.Workflow);
        RefreshFromStore();
    }

    [RelayCommand]
    private void MarkPeripheralFail(GuidedPeripheralItem? item)
    {
        if (item == null || _disposed) return;
        TestResultsStore.Instance.UpdateResult(
            item.TestNameKey,
            TestStatus.Failed,
            LOr("guidedCheck.quickFailNote", "Issue reported by user"),
            TestSource.Workflow);
        RefreshFromStore();
    }

    [RelayCommand]
    private void GoToPeripherals()
    {
        if (!HasSession || IsRunning) return;
        RefreshFromStore();
        CurrentStep = 3;
    }

    [RelayCommand]
    private void SkipPeripherals()
    {
        if (!HasSession) return;
        RefreshFromStore();
        BuildPlainSummaryAndVerdict();
        CurrentStep = 4;
    }

    [RelayCommand]
    private void GoToVerdict()
    {
        if (!HasSession) return;
        RefreshFromStore();
        BuildPlainSummaryAndVerdict();
        CurrentStep = 4;
    }

    [RelayCommand]
    private void BackStep()
    {
        if (IsRunning) return;
        if (CurrentStep == 4)
            CurrentStep = SelectedPreset == GuidedCheckPreset.HealthCheck ? 1 : 3;
        else if (CurrentStep == 3)
            CurrentStep = 1;
    }

    [RelayCommand]
    private void OpenFullReport()
    {
        if (_disposed) return;
        ResolveMainViewModel()?.NavigateToCommand.Execute(NavigationPages.Report);
    }

    [RelayCommand]
    private void StartNewCheck()
    {
        _session = null;
        _lastCrossCheckReport = null;
        HasSession = false;
        _lastExportPath = null;
        HasExportPath = false;
        ExportMessage = "";
        _activePeripheralIndex = -1;
        ActivePeripheralLabel = "";
        ActivePeripheralHint = "";
        OverallScore = 0;
        VerdictTitle = "";
        VerdictSubtitle = "";
        AutoSummaryText = "";
        PlainAdviceItems.Clear();
        CrossCheckFindings.Clear();
        HasCrossCheckFindings = false;
        CrossCheckSummaryText = "";
        ResetModules();
        CurrentStep = 1;
        StatusText = LOr("guidedCheck.ready", "Choose a scenario to begin automatic inspection.");
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (_session == null || _reportService == null || IsExporting) return;
        await ExportInternalAsync(isPdf: true);
    }

    [RelayCommand]
    private async Task ExportHtmlAsync()
    {
        if (_session == null || _reportService == null || IsExporting) return;
        await ExportInternalAsync(isPdf: false);
    }

    private async Task ExportInternalAsync(bool isPdf)
    {
        if (_session == null || _reportService == null) return;
        IsExporting = true;
        ExportMessage = L("shopCheckout.export.working");
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm");
            var ext = isPdf ? "pdf" : "html";
            var defaultName = $"LaptopTester-Guided-{stamp}.{ext}";
            string? path = null;

            if (_winPe.IsWinPe || _pathResolver.IsReadOnlyMode)
            {
                var dir = _pathResolver.GetReportsDirectory();
                if (!string.IsNullOrEmpty(dir))
                {
                    AppDataPathResolver.TryCreateDirectory(dir);
                    path = Path.Combine(dir, defaultName);
                }
            }
            else
            {
                var dlg = new SaveFileDialog
                {
                    FileName = defaultName,
                    DefaultExt = $".{ext}",
                    Filter = isPdf ? "PDF Document (*.pdf)|*.pdf" : "HTML Report (*.html)|*.html"
                };
                if (dlg.ShowDialog() == true)
                    path = dlg.FileName;
            }

            if (string.IsNullOrWhiteSpace(path))
            {
                ExportMessage = L("shopCheckout.export.cancelled");
                return;
            }

            var report = BuildCombinedReport(_session);
            if (isPdf)
            {
                await _reportService.ExportToPdfAsync(report, path, false, MaskSensitiveData).ConfigureAwait(true);
            }
            else
            {
                var html = _reportService.GenerateBuyerSummaryHtml(report);
                await File.WriteAllTextAsync(path, html).ConfigureAwait(true);
            }

            _lastExportPath = path;
            HasExportPath = true;
            SaveHistory(path);
            ExportMessage = string.Format(L("shopCheckout.export.success"), path);
        }
        catch (Exception ex)
        {
            ExportMessage = string.Format(L("shopCheckout.export.failed"), ex.Message);
        }
        finally
        {
            IsExporting = false;
        }
    }

    [RelayCommand]
    private void OpenExportFolder()
    {
        if (string.IsNullOrWhiteSpace(_lastExportPath)) return;
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{_lastExportPath}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            ExportMessage = string.Format(LOr("Report.SavedWinPeNoPreview", "Saved: {0}"), _lastExportPath);
        }
    }

    [RelayCommand]
    private void SaveToHistory()
    {
        if (_session == null)
        {
            ExportMessage = L("shopCheckout.export.unavailable");
            return;
        }
        try
        {
            SaveHistory(_lastExportPath);
            ExportMessage = L("shopCheckout.history.saved");
        }
        catch (Exception ex)
        {
            ExportMessage = string.Format(L("shopCheckout.export.failed"), ex.Message);
        }
    }

    private CrossTestVerificationReport EvaluateSessionCrossChecks(ShopCheckoutSession session)
    {
        var ccContext = TestResultsStore.Instance.GetContextSnapshot();
        if (session.Hardware != null) ccContext.Hardware = session.Hardware;
        if (session.AntiFake != null) ccContext.AntiFake = session.AntiFake;
        if (session.Drivers != null) ccContext.Drivers = session.Drivers;
        if (session.Startup != null) ccContext.Startup = session.Startup;
        if (session.Battery != null)
        {
            ccContext.Battery = session.Battery;
            ccContext.IsOnAcPower = session.Battery.IsOnAcPower;
        }
        if (session.Storage != null) ccContext.Storage = session.Storage;

        var ccSnapshots = new List<CrossTestSnapshot>();
        foreach (var kv in TestResultsStore.Instance.GetAllResults())
            ccSnapshots.Add(new CrossTestSnapshot(kv.Key, kv.Value.Status, kv.Value.Details, kv.Value.CrossVerification));
        foreach (var p in PeripheralItems.Where(x => x.Status is TestStatus.Passed or TestStatus.Warning or TestStatus.Failed))
        {
            var pk = CrossTestVerificationEngine.NormalizeKey(p.TestNameKey);
            var stored = TestResultsStore.Instance.GetResult(p.TestNameKey);
            var details = !string.IsNullOrWhiteSpace(p.Details)
                ? p.Details
                : stored?.Details ?? p.Title;
            ccSnapshots.RemoveAll(s => string.Equals(CrossTestVerificationEngine.NormalizeKey(s.TestKey), pk, StringComparison.OrdinalIgnoreCase));
            ccSnapshots.Add(new CrossTestSnapshot(pk, p.Status, details, stored?.CrossVerification));
        }

        return CrossTestVerificationEngine.Evaluate(ccSnapshots, ccContext);
    }

    internal FullTestReport BuildCombinedReport(ShopCheckoutSession session)
    {
        var crossReport = _lastCrossCheckReport ?? EvaluateSessionCrossChecks(session);

        string AppendCrossCheckNote(string? baseText, string normalizedKey, string? preformattedNote = null)
        {
            var text = baseText ?? "";
            var note = preformattedNote;
            if (string.IsNullOrWhiteSpace(note) &&
                crossReport.RootCauseNoteKeys.TryGetValue(normalizedKey, out var noteKey))
            {
                var matchingFinding = crossReport.Findings.FirstOrDefault(f =>
                    string.Equals(f.AffectedTestKey, normalizedKey, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(f.ExplanationKey, noteKey, StringComparison.OrdinalIgnoreCase));
                if (matchingFinding != null)
                {
                    var (_, exp) = CrossTestVerificationEngine.FormatFindingText(matchingFinding, L);
                    note = exp;
                }
            }

            if (string.IsNullOrWhiteSpace(note) ||
                (!string.IsNullOrWhiteSpace(text) && text.Contains(note, StringComparison.Ordinal)))
            {
                return text;
            }

            return string.IsNullOrWhiteSpace(text) ? note : $"{text} — {note}";
        }

        var baseReport = ShopCheckoutViewModel.BuildBuyerReport(session);
        var results = baseReport.TestResults.Select(r =>
        {
            var key = CrossTestVerificationEngine.NormalizeKey(r.TestName);
            if (r.Status == TestStatus.Failed &&
                crossReport.AdjustedStatuses.TryGetValue(key, out var adj) &&
                adj == TestStatus.Warning)
            {
                return r with
                {
                    Status = TestStatus.Warning,
                    Message = AppendCrossCheckNote(r.Message, key)
                };
            }
            return r;
        }).ToList();

        var now = DateTime.Now;
        foreach (var p in PeripheralItems.Where(i => i.Status != TestStatus.NotStarted))
        {
            var pk = CrossTestVerificationEngine.NormalizeKey(p.TestNameKey);
            var status = p.Status;
            var msg = string.IsNullOrWhiteSpace(p.Details) ? p.StatusText : p.Details;
            if (status == TestStatus.Failed &&
                crossReport.AdjustedStatuses.TryGetValue(pk, out var adj) &&
                adj == TestStatus.Warning)
            {
                status = TestStatus.Warning;
                msg = AppendCrossCheckNote(msg, pk, p.CrossCheckNote);
            }
            else if (status == TestStatus.Warning && !string.IsNullOrWhiteSpace(p.CrossCheckNote))
            {
                msg = AppendCrossCheckNote(msg, pk, p.CrossCheckNote);
            }
            results.Add(new TestResult(
                p.Title,
                status,
                msg,
                null,
                now,
                now));
        }

        return baseReport with
        {
            TestResults = results,
            TotalTests = results.Count,
            PassedTests = results.Count(r => r.Status == TestStatus.Passed),
            FailedTests = results.Count(r => r.Status == TestStatus.Failed),
            WarningTests = results.Count(r => r.Status == TestStatus.Warning),
            CrossCheckFindings = crossReport.Findings
        };
    }

    private void SaveHistory(string? exportPath)
    {
        if (_historyService == null || _session == null) return;
        var report = BuildCombinedReport(_session);
        var hw = _session.Hardware;
        var items = report.TestResults.Select(r => new TestResultItem
        {
            TestName = r.TestName,
            Status = r.Status.ToString(),
            Details = r.Message ?? ""
        }).ToList();

        var session = new TestSession
        {
            Id = _session.SessionId,
            Date = _session.CompletedAt.ToLocalTime(),
            MachineName = Environment.MachineName,
            MachineModel = hw?.System.Model ?? "",
            WorkflowType = SelectedPreset.ToString(),
            SourceType = "GuidedCheck",
            TotalTests = items.Count,
            PassedTests = items.Count(r => r.Status == "Passed"),
            WarningTests = items.Count(r => r.Status == "Warning"),
            FailedTests = items.Count(r => r.Status == "Failed"),
            Results = items,
            Hardware = new HardwareSummary
            {
                Manufacturer = hw?.System.Manufacturer ?? "",
                Model = hw?.System.Model ?? "",
                SerialNumber = MaskSensitiveData
                    ? ReportPrivacyHelper.MaskSerial(hw?.System.SerialNumber ?? "")
                    : hw?.System.SerialNumber ?? "",
                CPU = hw?.Cpu?.Name ?? "",
                GPU = HardwareService.SelectPrimaryGpu(hw?.Gpus)?.Name ?? "",
                RAM = hw?.Ram != null ? $"{hw.Ram.TotalCapacity / (1024.0 * 1024 * 1024):F0} GB" : "",
                Storage = hw?.Storages?.FirstOrDefault()?.Model ?? "",
                Battery = _session.Battery != null
                    ? (_session.Battery.IsAbnormal ? "0% (Abnormal)" : $"{_session.Battery.HealthPercent:F0}% / {_session.Battery.CycleCount} cycles")
                    : "",
                OS = hw?.System.OsVersion ?? ""
            }
        };

        if (items.Count > 0)
        {
            items[0].Metrics["OverallScore"] = OverallScore.ToString();
            items[0].Metrics["VerdictLevel"] = VerdictLevel;
            if (!string.IsNullOrEmpty(exportPath))
                items[0].Metrics["ExportPath"] = exportPath;
        }

        _historyService.SaveSession(session);
    }

    private string FormatHardwareDetail(ShopCheckoutSession session)
    {
        var hw = session.Hardware;
        if (hw == null) return L("shopCheckout.detail.unavailable");
        var cpu = hw.Cpu?.Name ?? "—";
        var ramGb = hw.Ram != null ? hw.Ram.TotalCapacity / (1024.0 * 1024 * 1024) : 0;
        var gpu = HardwareService.SelectPrimaryGpu(hw.Gpus)?.Name ?? "—";
        return string.Format(L("shopCheckout.detail.hardware"),
            hw.System.DisplayName, cpu, ramGb, gpu);
    }

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    public void Deactivate()
    {
        _isDeactivated = true;
        CancelSafe(_cts);
    }

    /// <summary>
    /// Re-attach a kept instance when the user navigates back (P2-03): resume reacting to
    /// language and store changes, re-localize text built while away, and pull fresh results.
    /// </summary>
    public void Activate()
    {
        if (_disposed) return;
        var wasDeactivated = _isDeactivated;
        _isDeactivated = false;
        if (wasDeactivated)
            OnLanguageChanged();
        RefreshFromStore();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Deactivate();
        Interlocked.Exchange(ref _cts, null)?.Dispose();
        if (_localization != null)
            _localization.LanguageChanged -= OnLanguageChanged;
        TestResultsStore.Instance.ResultsChanged -= OnResultsStoreChanged;
        GC.SuppressFinalize(this);
    }
}

public sealed partial class GuidedModuleItem : ObservableObject
{
    public string Key { get; }

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _status = "Pending"; // Pending, Running, Done, Error
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning))]
    [NotifyPropertyChangedFor(nameof(IsPassed))]
    [NotifyPropertyChangedFor(nameof(IsWarning))]
    [NotifyPropertyChangedFor(nameof(IsFailed))]
    private string _outcome = "Pending"; // Pending, Running, Passed, Warning, Failed
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _reasonText = "";
    [ObservableProperty] private string _statusText = "";

    public bool IsRunning => string.Equals(Outcome, "Running", StringComparison.Ordinal);
    public bool IsPassed => string.Equals(Outcome, "Passed", StringComparison.Ordinal);
    public bool IsWarning => string.Equals(Outcome, "Warning", StringComparison.Ordinal);
    public bool IsFailed => string.Equals(Outcome, "Failed", StringComparison.Ordinal);

    public GuidedModuleItem(string key, string title)
    {
        Key = key;
        _title = title;
        _statusText = "Pending";
    }

    public void NotifyStatusText(Func<string, string> localize)
    {
        StatusText = Outcome switch
        {
            "Running" => localize("shopCheckout.moduleStatus.running"),
            "Passed" => $"✓ {localize("guidedCheck.btnQuickOk")}",
            "Warning" => $"⚠ {localize("status.warning")}",
            "Failed" => $"✗ {localize("guidedCheck.btnQuickFail")}",
            _ => localize("shopCheckout.moduleStatus.pending")
        };
    }

    public override string ToString() => $"{Title}: {StatusText}";
}

public sealed partial class GuidedPeripheralItem : ObservableObject
{
    public string TestNameKey { get; }
    public string PageName { get; }
    public string IconGlyph { get; }

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _instruction;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPassed))]
    [NotifyPropertyChangedFor(nameof(IsFailed))]
    private TestStatus _status = TestStatus.NotStarted;
    [ObservableProperty] private string _details = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCrossCheckNote))]
    private string? _crossCheckNote;
    public bool HasCrossCheckNote => !string.IsNullOrWhiteSpace(CrossCheckNote);
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _openActionName = "";
    [ObservableProperty] private string _passActionName = "";
    [ObservableProperty] private string _failActionName = "";

    public bool IsPassed => Status == TestStatus.Passed;
    public bool IsFailed => Status == TestStatus.Failed;

    public GuidedPeripheralItem(string testNameKey, string pageName, string iconGlyph, string title, string instruction)
    {
        TestNameKey = testNameKey;
        PageName = pageName;
        IconGlyph = iconGlyph;
        _title = title;
        _instruction = instruction;
    }

    public override string ToString() =>
        string.IsNullOrWhiteSpace(StatusText) ? Title : $"{Title} ({StatusText})";

    public void NotifyStatusText(Func<string, string> localize)
    {
        StatusText = Status switch
        {
            TestStatus.Passed => localize("status.passed"),
            TestStatus.Failed => localize("status.failed"),
            TestStatus.Warning => localize("status.warning"),
            TestStatus.Skipped => localize("status.skipped"),
            _ => localize("status.notTested")
        };

        var openLabel = localize("guidedCheck.btnOpenTest");
        var okLabel = localize("guidedCheck.btnQuickOk");
        var failLabel = localize("guidedCheck.btnQuickFail");
        OpenActionName = $"{Title} — {openLabel}";
        PassActionName = $"{Title} — {okLabel}";
        FailActionName = $"{Title} — {failLabel}";
    }
}
