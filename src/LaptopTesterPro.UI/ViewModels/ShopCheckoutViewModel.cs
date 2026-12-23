using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Views;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;

namespace LaptopTesterPro.UI.ViewModels;

/// <summary>
/// Shop Checkout wizard (v3.6 PR2–PR5): Context → Scan → Verdict → Export.
/// Orchestrates <see cref="IShopCheckoutService"/> and buyer-safe export.
/// </summary>
public partial class ShopCheckoutViewModel : ObservableObject, IDisposable
{
    private readonly IShopCheckoutService _checkoutService;
    private readonly IReportService? _reportService;
    private readonly ITestHistoryService? _historyService;
    private readonly ILocalizationService? _localization;
    private readonly IAppDataPathResolver _pathResolver;
    private readonly IWinPeEnvironment _winPe;
    private readonly MainViewModel? _mainViewModel;
    private readonly Dispatcher _dispatcher;

    private CancellationTokenSource? _cts;
    private ShopCheckoutSession? _session;
    private string? _lastExportPath;
    private volatile bool _isDeactivated;
    private bool _isPublishingToStore;
    private bool _disposed;

    private string L(string key) => _localization?.Get(key) ?? key;

    private string LOr(string key, string fallback)
    {
        var value = _localization?.Get(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

    /// <summary>Wizard step 1–4 (Context, Scan, Verdict, Export).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StepIndicator))]
    [NotifyPropertyChangedFor(nameof(IsContextStep))]
    [NotifyPropertyChangedFor(nameof(IsScanStep))]
    [NotifyPropertyChangedFor(nameof(IsVerdictStep))]
    [NotifyPropertyChangedFor(nameof(IsExportStep))]
    [NotifyPropertyChangedFor(nameof(CanGoBackStep))]
    private int _currentStep = 1;

    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private bool _isExporting;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private int _progressPercent;

    // Step 1 — Context
    [ObservableProperty] private bool _isSellMode = true;
    [ObservableProperty] private bool _isBuyMode;
    [ObservableProperty] private string _note = "";

    // Step 3 — Verdict
    [ObservableProperty] private int _overallScore;
    [ObservableProperty] private string _verdictBand = "";
    /// <summary>Theme brush resource key (Success / WarningLight / Warning / Error) — no hex.</summary>
    [ObservableProperty] private string _verdictBrushKey = "TextPrimary";
    [ObservableProperty] private bool _hasSession;
    [ObservableProperty] private string _detailHardware = "";
    [ObservableProperty] private string _detailDrivers = "";
    [ObservableProperty] private string _detailStartup = "";
    [ObservableProperty] private string _detailAntiFake = "";
    [ObservableProperty] private string _detailBattery = "";
    [ObservableProperty] private string _detailStorage = "";
    [ObservableProperty] private string _moduleErrorsText = "";

    // Step 4 — Export
    /// <summary>Shop Checkout default: mask serial/MAC ON (spec §9).</summary>
    [ObservableProperty] private bool _maskSensitiveData = true;
    [ObservableProperty] private string _exportMessage = "";
    [ObservableProperty] private bool _hasExportPath;

    public string StepIndicator => $"{CurrentStep}/4";
    public bool IsContextStep => CurrentStep == 1;
    public bool IsScanStep => CurrentStep == 2;
    public bool IsVerdictStep => CurrentStep == 3;
    public bool IsExportStep => CurrentStep == 4;
    public bool CanGoBackStep => CurrentStep is 3 or 4;

    // Live verification sync (TestResultsStore)
    [ObservableProperty] private int _syncedTestedCount;
    [ObservableProperty] private int _syncedTotalCount;
    [ObservableProperty] private bool _hasSyncedResults;
    [ObservableProperty] private string _syncedSummaryText = "0/0";

    public ObservableCollection<ShopCheckoutModuleItem> Modules { get; } = new();
    public ObservableCollection<ShopCheckoutVerificationItem> VerificationItems { get; } = new();
    public ObservableCollection<string> RiskBullets { get; } = new();

    public ShopCheckoutViewModel(
        IShopCheckoutService checkoutService,
        IReportService? reportService = null,
        ITestHistoryService? historyService = null,
        ILocalizationService? localization = null,
        IAppDataPathResolver? pathResolver = null,
        IWinPeEnvironment? winPe = null,
        MainViewModel? mainViewModel = null)
    {
        _checkoutService = checkoutService ?? throw new ArgumentNullException(nameof(checkoutService));
        _reportService = reportService;
        _historyService = historyService;
        _localization = localization;
        _pathResolver = pathResolver ?? AppDataPathResolver.Current;
        _winPe = winPe ?? WinPeEnvironment.Current;
        _mainViewModel = mainViewModel;
        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        StatusText = L("shopCheckout.ready");
        InitializeModules();
        SyncFromResultsStore();

        if (_localization != null)
        {
            _localization.LanguageChanged += OnLanguageChanged;
        }
        TestResultsStore.Instance.ResultsChanged += OnResultsStoreChanged;
    }

    private void OnLanguageChanged()
    {
        if (_disposed || _isDeactivated) return;
        void Refresh()
        {
            if (_disposed || _isDeactivated) return;
            if (!IsRunning)
                StatusText = L("shopCheckout.ready");
            RefreshModuleTitles();
            if (_session != null)
                ApplySession(_session);
            else
                SyncFromResultsStore();
        }

        if (_dispatcher.CheckAccess())
            Refresh();
        else if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            _dispatcher.BeginInvoke(Refresh);
    }

    private void OnResultsStoreChanged(object? sender, EventArgs e)
    {
        if (_disposed || _isDeactivated || _isPublishingToStore) return;

        void Refresh()
        {
            if (_disposed || _isDeactivated || _isPublishingToStore) return;
            SyncFromResultsStore();
        }

        if (_dispatcher.CheckAccess())
            Refresh();
        else if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            _dispatcher.BeginInvoke(Refresh);
    }

    private static readonly string[] TrackedVerificationKeys =
    {
        TestNames.Hardware,
        TestNames.AntiFake,
        TestNames.DriverHealth,
        TestNames.StartupAudit,
        TestNames.Battery,
        TestNames.Storage,
        TestNames.Display,
        TestNames.Keyboard,
        TestNames.Touchpad,
        TestNames.Speaker,
        TestNames.Microphone,
        TestNames.Camera,
        TestNames.USB,
        TestNames.WiFi,
        TestNames.Bluetooth
    };

    /// <summary>
    /// Syncs live hardware and peripheral verification items (and pending suite modules) from <see cref="TestResultsStore"/>.
    /// </summary>
    public void SyncFromResultsStore()
    {
        if (_disposed || _isDeactivated) return;

        var store = TestResultsStore.Instance;
        VerificationItems.Clear();

        var testedCount = 0;
        foreach (var testKey in TrackedVerificationKeys)
        {
            var entry = store.GetResult(testKey);
            var status = entry?.Status ?? TestStatus.NotStarted;
            if (status is not TestStatus.NotStarted and not TestStatus.Running)
                testedCount++;

            VerificationItems.Add(new ShopCheckoutVerificationItem
            {
                TestKey = testKey,
                Title = LOr(testKey, testKey),
                Status = status,
                StatusText = FormatTestStatusText(status),
                Details = entry?.Details ?? "",
                IsTested = status is not TestStatus.NotStarted and not TestStatus.Running
            });
        }

        SyncedTestedCount = testedCount;
        SyncedTotalCount = TrackedVerificationKeys.Length;
        HasSyncedResults = testedCount > 0;
        SyncedSummaryText = $"{testedCount}/{SyncedTotalCount}";

        if (!IsRunning && _session == null)
        {
            SyncModuleFromStore("hardware", store.GetResult(TestNames.Hardware), detail => DetailHardware = detail);
            SyncModuleFromStore("antifake", store.GetResult(TestNames.AntiFake), detail => DetailAntiFake = detail);
            SyncModuleFromStore("drivers", store.GetResult(TestNames.DriverHealth), detail => DetailDrivers = detail);
            SyncModuleFromStore("startup", store.GetResult(TestNames.StartupAudit), detail => DetailStartup = detail);
            SyncModuleFromStore("battery", store.GetResult(TestNames.Battery), detail => DetailBattery = detail);
            SyncModuleFromStore("storage", store.GetResult(TestNames.Storage), detail => DetailStorage = detail);
        }
    }

    private void SyncModuleFromStore(string moduleKey, TestResultEntry? entry, Action<string> setDetail)
    {
        var module = Modules.FirstOrDefault(m => m.Key == moduleKey);
        if (module == null) return;

        if (entry == null || entry.Status is TestStatus.NotStarted or TestStatus.Running)
        {
            module.Status = "Pending";
            module.Message = "";
            module.NotifyStatusText(L);
            return;
        }

        module.Status = entry.Status == TestStatus.Failed ? "Error" : "Done";
        module.Message = entry.Details ?? "";
        module.NotifyStatusText(L);
        if (!string.IsNullOrWhiteSpace(entry.Details))
            setDetail(entry.Details);
    }

    private string FormatTestStatusText(TestStatus status) => status switch
    {
        TestStatus.Passed => LOr("status.passed", "Passed"),
        TestStatus.Warning => LOr("status.warning", "Warning"),
        TestStatus.Failed => LOr("status.failed", "Failed"),
        TestStatus.Skipped => LOr("status.skipped", "Skipped"),
        TestStatus.Running => LOr("status.testing", "Testing..."),
        _ => LOr("status.notTested", "Not tested")
    };

    private MainViewModel? ResolveMainViewModel()
    {
        if (_mainViewModel != null) return _mainViewModel;
        try
        {
            return App.Services?.GetService(typeof(MainViewModel)) as MainViewModel;
        }
        catch
        {
            return null;
        }
    }

    [RelayCommand]
    private void TestPeripherals()
    {
        ResolveMainViewModel()?.NavigateToCommand.Execute("QuickTest");
    }

    [RelayCommand]
    private void OpenFullReport()
    {
        if (_session != null)
            PublishModuleResultsToStore(_session);
        ResolveMainViewModel()?.NavigateToCommand.Execute("Report");
    }

    private void InitializeModules()
    {
        Modules.Clear();
        Modules.Add(new ShopCheckoutModuleItem("hardware", L("shopCheckout.module.hardware")));
        Modules.Add(new ShopCheckoutModuleItem("antifake", L("shopCheckout.module.antifake")));
        Modules.Add(new ShopCheckoutModuleItem("drivers", L("shopCheckout.module.drivers")));
        Modules.Add(new ShopCheckoutModuleItem("startup", L("shopCheckout.module.startup")));
        Modules.Add(new ShopCheckoutModuleItem("battery", L("shopCheckout.module.battery")));
        Modules.Add(new ShopCheckoutModuleItem("storage", L("shopCheckout.module.storage")));
        Modules.Add(new ShopCheckoutModuleItem("score", L("shopCheckout.module.score")));
    }

    private void RefreshModuleTitles()
    {
        foreach (var m in Modules)
        {
            m.Title = m.Key switch
            {
                "hardware" => L("shopCheckout.module.hardware"),
                "antifake" => L("shopCheckout.module.antifake"),
                "drivers" => L("shopCheckout.module.drivers"),
                "startup" => L("shopCheckout.module.startup"),
                "battery" => L("shopCheckout.module.battery"),
                "storage" => L("shopCheckout.module.storage"),
                "score" => L("shopCheckout.module.score"),
                _ => m.Title
            };
            m.NotifyStatusText(L);
        }
    }

    private void ResetModules()
    {
        foreach (var m in Modules)
        {
            m.Status = "Pending";
            m.Message = "";
            m.NotifyStatusText(L);
        }
        ProgressPercent = 0;
    }

    partial void OnIsSellModeChanged(bool value)
    {
        if (value) IsBuyMode = false;
    }

    partial void OnIsBuyModeChanged(bool value)
    {
        if (value) IsSellMode = false;
    }

    [RelayCommand]
    private void SelectSellMode() => IsSellMode = true;

    [RelayCommand]
    private void SelectBuyMode() => IsBuyMode = true;

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    [RelayCommand]
    private async Task StartSuiteAsync()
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
        RiskBullets.Clear();
        ResetModules();
        StatusText = L("shopCheckout.scanning");

        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        var request = new ShopCheckoutRequest(
            Mode: IsBuyMode ? ShopCheckoutMode.Buy : ShopCheckoutMode.Sell,
            Note: string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());

        var progress = new Progress<ShopCheckoutProgress>(OnProgress);

        try
        {
            // Service runs fail-soft modules; progress is marshalled to UI via OnProgress.
            var session = await _checkoutService.RunAsync(request, progress, cts.Token)
                .ConfigureAwait(true);

            if (_isDeactivated || _disposed)
                return;

            ApplySession(session);
            CurrentStep = 3;
            StatusText = L("shopCheckout.verdictReady");
        }
        catch (OperationCanceledException)
        {
            // Service returns partial session when ≥1 module done; pure cancel (0 modules) throws.
            if (_isDeactivated || _disposed)
                return;
            StatusText = L("shopCheckout.cancelled");
            if (!HasSession)
                CurrentStep = 1;
        }
        catch (Exception ex)
        {
            StatusText = $"{L("shopCheckout.error")}: {ex.Message}";
            if (!_isDeactivated && !_disposed && !cts.IsCancellationRequested)
            {
                CustomDialog.Show(
                    L("shopCheckout.errorTitle"),
                    StatusText,
                    DialogType.Error);
            }
            CurrentStep = 1;
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsRunning = false;
        }
    }

    private void OnProgress(ShopCheckoutProgress p)
    {
        if (_disposed || _isDeactivated) return;

        void Apply()
        {
            if (_disposed || _isDeactivated) return;
            ProgressPercent = Math.Clamp(p.PercentComplete, 0, 100);
            StatusText = MapProgressMessage(p.ModuleKey, p.Message);

            if (p.ModuleKey == "parallel")
            {
                foreach (var m in Modules)
                {
                    if (m.Key == "hardware" && m.Status != "Error")
                        m.Status = "Done";
                    else if (m.Key is "antifake" or "drivers" or "startup" or "battery" or "storage")
                    {
                        m.Status = "Running";
                        m.Message = p.Message;
                    }
                    m.NotifyStatusText(L);
                }
            }
            else
            {
                // Mark previous modules done when a new one starts
                var keys = new[] { "hardware", "antifake", "drivers", "startup", "battery", "storage", "score", "done" };
                var idx = Array.IndexOf(keys, p.ModuleKey);
                for (var i = 0; i < Modules.Count; i++)
                {
                    var m = Modules[i];
                    var mIdx = Array.IndexOf(keys, m.Key);
                    if (mIdx < 0) continue;

                    if (p.ModuleKey == "done" || (idx >= 0 && mIdx < idx))
                    {
                        if (m.Status != "Error")
                            m.Status = "Done";
                    }
                    else if (m.Key == p.ModuleKey)
                    {
                        m.Status = "Running";
                        m.Message = p.Message;
                    }

                    m.NotifyStatusText(L);
                }
            }
        }

        if (_dispatcher.CheckAccess()) Apply();
        else if (!_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
            _dispatcher.BeginInvoke(Apply);
    }

    private string MapProgressMessage(string moduleKey, string fallback) => moduleKey switch
    {
        "hardware" => L("shopCheckout.progress.hardware"),
        "antifake" => L("shopCheckout.progress.antifake"),
        "drivers" => L("shopCheckout.progress.drivers"),
        "startup" => L("shopCheckout.progress.startup"),
        "battery" => L("shopCheckout.progress.battery"),
        "storage" => L("shopCheckout.progress.storage"),
        "score" => L("shopCheckout.progress.score"),
        "done" => L("shopCheckout.progress.done"),
        _ => fallback
    };

    internal void ApplySession(ShopCheckoutSession session)
    {
        _session = session;
        HasSession = true;
        OverallScore = session.OverallScore;
        VerdictBand = LocalizeBand(session.VerdictBand);
        VerdictBrushKey = session.VerdictBrushKey;
        ProgressPercent = 100;

        foreach (var m in Modules)
        {
            if (m.Status == "Running" || m.Status == "Pending")
                m.Status = "Done";
            m.NotifyStatusText(L);
        }

        RiskBullets.Clear();
        foreach (var b in session.RiskBullets)
            RiskBullets.Add(LocalizeRiskBullet(b));

        DetailHardware = FormatHardwareDetail(session);
        DetailDrivers = session.Drivers == null
            ? L("shopCheckout.detail.unavailable")
            : string.Format(L("shopCheckout.detail.drivers"), session.Drivers.HealthScore, session.Drivers.ProblemDeviceCount, session.Drivers.TotalDevicesScanned);
        DetailStartup = session.Startup == null
            ? L("shopCheckout.detail.unavailable")
            : string.Format(L("shopCheckout.detail.startup"), session.Startup.HealthScore, session.Startup.MediumRiskCount);
        DetailAntiFake = session.AntiFake == null
            ? L("shopCheckout.detail.unavailable")
            : string.Format(L("shopCheckout.detail.antifake"), LocalizeRisk(session.AntiFake.OverallRisk));
        DetailBattery = session.Battery == null
            ? L("shopCheckout.detail.noBattery")
            : session.Battery.IsAbnormal
                ? string.Format(
                    L("shopCheckout.detail.batteryAbnormal"),
                    session.Battery.CurrentCharge,
                    session.Battery.VoltageV > 0 ? $"{session.Battery.VoltageV:F1}V" : "AC")
                : session.Battery.IsZeroChargePending
                    ? string.Format(L("battery.zeroChargePending"), BatteryTestService.ZeroChargeMinutesRemaining())
                : session.Battery.HealthPercent < 0
                    ? L("shopCheckout.risk.batteryUnknown")
                    : string.Format(L("shopCheckout.detail.battery"), session.Battery.HealthPercent, session.Battery.CycleCount);
        DetailStorage = session.Storage == null
            ? L("shopCheckout.detail.unavailable")
            : IsStorageSmartUnavailable(session.Storage)
                ? string.Format(L("shopCheckout.risk.storageUnavailable"), session.Storage.DriveLetter)
                : string.Format(L("shopCheckout.detail.storage"), session.Storage.DriveLetter, session.Storage.HealthPercent, session.Storage.Status);
        ModuleErrorsText = session.ModuleErrors.Count == 0
            ? ""
            : string.Join(Environment.NewLine, session.ModuleErrors);

        PublishModuleResultsToStore(session);
    }

    private void PublishModuleResultsToStore(ShopCheckoutSession session)
    {
        _isPublishingToStore = true;
        try
        {
            var store = TestResultsStore.Instance;
            store.UpdateResult(
                TestNames.Hardware,
                session.Hardware != null ? TestStatus.Passed : TestStatus.Warning,
                DetailHardware,
                TestSource.Workflow);

            if (session.AntiFake != null)
            {
                var afStatus = session.AntiFake.OverallRisk switch
                {
                    SpoofingRisk.None or SpoofingRisk.Low => TestStatus.Passed,
                    SpoofingRisk.Medium => TestStatus.Warning,
                    _ => TestStatus.Failed
                };
                store.UpdateResult(TestNames.AntiFake, afStatus, DetailAntiFake, TestSource.Workflow);
            }

            if (session.Drivers != null)
            {
                var drvStatus = session.Drivers.ProblemDeviceCount == 0
                    ? TestStatus.Passed
                    : session.Drivers.ProblemDeviceCount <= 2 ? TestStatus.Warning : TestStatus.Failed;
                store.UpdateResult(TestNames.DriverHealth, drvStatus, DetailDrivers, TestSource.Workflow);
            }

            if (session.Startup != null)
            {
                var stStatus = session.Startup.MediumRiskCount == 0 ? TestStatus.Passed : TestStatus.Warning;
                store.UpdateResult(TestNames.StartupAudit, stStatus, DetailStartup, TestSource.Workflow);
            }

            if (session.Battery != null)
            {
                var batStatus = GetBatteryHealthStatus(session.Battery);
                store.UpdateResult(TestNames.Battery, batStatus, DetailBattery, TestSource.Workflow);
            }
            else
            {
                store.UpdateResult(TestNames.Battery, TestStatus.Skipped, DetailBattery, TestSource.Workflow);
            }

            if (session.Storage != null)
            {
                store.UpdateResult(
                    TestNames.Storage,
                    GetStorageHealthStatus(session.Storage),
                    DetailStorage,
                    TestSource.Workflow);
            }
        }
        finally
        {
            _isPublishingToStore = false;
        }

        SyncFromResultsStore();
    }

    private static bool IsStorageSmartUnavailable(StorageHealthInfo storage)
    {
        if (storage.Confidence == SmartVerificationConfidence.Conflict ||
            VerdictBands.IsStorageConflictStatus(storage.Status))
            return false;
        var status = storage.Status ?? string.Empty;
        return storage.HealthPercent <= 0 &&
               (status.Contains("Unavailable", StringComparison.OrdinalIgnoreCase) ||
                status.Contains("Cannot read", StringComparison.OrdinalIgnoreCase));
    }

    private static TestStatus GetStorageHealthStatus(StorageHealthInfo storage)
    {
        if (storage.Confidence == SmartVerificationConfidence.Conflict ||
            VerdictBands.IsStorageConflictStatus(storage.Status))
            return TestStatus.Warning;
        if (IsStorageSmartUnavailable(storage)) return TestStatus.Warning;
        return storage.HealthPercent >= 80 ? TestStatus.Passed
            : storage.HealthPercent >= 50 ? TestStatus.Warning
            : TestStatus.Failed;
    }

    private static TestStatus GetBatteryHealthStatus(BatteryInfo battery) =>
        battery.IsAbnormal ? TestStatus.Failed
        : battery.IsZeroChargePending ? TestStatus.Warning
        : GetBatteryHealthStatus(battery.HealthPercent);

    private static TestStatus GetBatteryHealthStatus(double healthPercent)
    {
        if (healthPercent < 0) return TestStatus.Warning;
        return healthPercent >= 80 ? TestStatus.Passed
            : healthPercent >= 60 ? TestStatus.Warning
            : TestStatus.Failed;
    }

    private string LocalizeBand(string band) => band switch
    {
        "Healthy" or "Good" => L("shopCheckout.band.healthy"),
        "Fair" => L("shopCheckout.band.fair"),
        "Poor" => L("shopCheckout.band.poor"),
        "Critical" => L("shopCheckout.band.critical"),
        _ => band
    };

    private string LocalizeRisk(SpoofingRisk risk) => risk switch
    {
        SpoofingRisk.None => LOr("antifake.riskNone", "Safe"),
        SpoofingRisk.Low => LOr("antifake.riskLow", "Low"),
        SpoofingRisk.Medium => LOr("antifake.riskMedium", "Medium"),
        SpoofingRisk.High => LOr("antifake.riskHigh", "High"),
        SpoofingRisk.Critical => LOr("antifake.riskCritical", "Critical"),
        _ => LOr("antifake.riskUnknown", "Unknown")
    };

    private string LocalizeCmError(uint code, string fallback)
    {
        var key = $"driverHealth.cm.{code}";
        return LOr(key, fallback);
    }

    private string LocalizeStartupReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return LOr("startupAudit.reason.unknown", reason);

        if (reason.Contains("temporary", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("download", StringComparison.OrdinalIgnoreCase))
            return LOr("startupAudit.reason.tempPath", reason);
        if (reason.Contains("Script", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("script-host", StringComparison.OrdinalIgnoreCase))
            return LOr("startupAudit.reason.script", reason);
        if (reason.Contains("Double-extension", StringComparison.OrdinalIgnoreCase))
            return LOr("startupAudit.reason.doubleExt", reason);
        if (reason.Contains("Known Microsoft", StringComparison.OrdinalIgnoreCase))
            return LOr("startupAudit.reason.knownSafe", reason);
        if (reason.Contains("Program Files", StringComparison.OrdinalIgnoreCase))
            return LOr("startupAudit.reason.programFiles", reason);
        if (reason.Contains("Unrecognized", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("review manually", StringComparison.OrdinalIgnoreCase))
            return LOr("startupAudit.reason.unknown", reason);

        return reason;
    }

    private static readonly Regex DriverBulletRegex = new(
        @"^Driver:\s*(.+?)\s*\(code\s+(\d+)\)\s*[—-]\s*(.+)$",
        RegexOptions.Compiled);

    private static readonly Regex MoreDriversBulletRegex = new(
        @"^Driver:\s*\+(\d+)\s+more problem device\(s\)$",
        RegexOptions.Compiled);

    private static readonly Regex StartupBulletRegex = new(
        @"^Startup:\s*(.+?)\s*[—-]\s*(.+)$",
        RegexOptions.Compiled);

    private static readonly Regex AntiFakeBulletRegex = new(
        @"^Anti-fake:\s*risk\s+(\w+)(\s*\(.+\))?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex BatteryLowBulletRegex = new(
        @"^Battery:\s*(\d+(?:\.\d+)?)%\s*health,\s*(\d+)\s*cycles$",
        RegexOptions.Compiled);

    private static readonly Regex BatteryOkBulletRegex = new(
        @"^Battery:\s*OK\s*\((\d+(?:\.\d+)?)%,\s*(\d+)\s*cycles\)$",
        RegexOptions.Compiled);

    private static readonly Regex BatteryAbnormalBulletRegex = new(
        @"^Battery:\s*abnormal state\s*\((.+)\)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex StorageHealthBulletRegex = new(
        @"^Storage:\s*(\d+)%\s*health\s*\((.+)\)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private string ResolvePipeBullet(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;
        var sepIdx = raw.IndexOf('|');
        if (sepIdx <= 0) return raw;

        var key = raw[..sepIdx].Trim();
        var arg = raw[(sepIdx + 1)..];
        var template = LOr(key, "");
        if (string.IsNullOrEmpty(template) || string.Equals(template, key, StringComparison.Ordinal))
            return raw;

        try
        {
            return string.Format(template, arg);
        }
        catch (FormatException)
        {
            return $"{template}: {arg}";
        }
    }

    private string LocalizeAntiFakeSuffix(string suffix)
    {
        if (string.IsNullOrWhiteSpace(suffix)) return "";
        var trimmed = suffix.Trim();
        if (trimmed.StartsWith('(') && trimmed.EndsWith(')'))
        {
            var inner = trimmed[1..^1];
            var parts = inner.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                             .Select(ResolvePipeBullet);
            return $" ({string.Join(", ", parts)})";
        }
        return suffix;
    }

    private string LocalizeRiskBullet(string bullet)
    {
        if (string.IsNullOrWhiteSpace(bullet)) return bullet;

        if (bullet.Contains('|') &&
            (bullet.StartsWith("antifake.", StringComparison.OrdinalIgnoreCase) ||
             bullet.StartsWith("shop", StringComparison.OrdinalIgnoreCase)))
        {
            return ResolvePipeBullet(bullet);
        }

        var mDriver = DriverBulletRegex.Match(bullet);
        if (mDriver.Success && uint.TryParse(mDriver.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var code))
        {
            var devName = mDriver.Groups[1].Value;
            var errDesc = LocalizeCmError(code, mDriver.Groups[3].Value);
            return string.Format(
                LOr("shopCheckout.risk.driverItem", "Driver: {0} (code {1}) — {2}"),
                devName, code, errDesc);
        }

        var mMore = MoreDriversBulletRegex.Match(bullet);
        if (mMore.Success)
        {
            return string.Format(
                LOr("shopCheckout.risk.moreDrivers", "Driver: +{0} more problem device(s)"),
                mMore.Groups[1].Value);
        }

        var mStartup = StartupBulletRegex.Match(bullet);
        if (mStartup.Success)
        {
            var itemName = mStartup.Groups[1].Value;
            var reason = LocalizeStartupReason(mStartup.Groups[2].Value);
            return string.Format(
                LOr("shopCheckout.risk.startupItem", "Startup: {0} — {1}"),
                itemName, reason);
        }

        var mAf = AntiFakeBulletRegex.Match(bullet);
        if (mAf.Success && Enum.TryParse<SpoofingRisk>(mAf.Groups[1].Value, true, out var risk))
        {
            var suffix = mAf.Groups[2].Success ? LocalizeAntiFakeSuffix(mAf.Groups[2].Value) : "";
            return string.Format(
                LOr("shopCheckout.risk.antifake", "Anti-fake: risk {0}"),
                LocalizeRisk(risk)) + suffix;
        }

        if (bullet.StartsWith("Storage: SMART health unavailable", StringComparison.OrdinalIgnoreCase))
        {
            var drive = string.IsNullOrWhiteSpace(_session?.Storage?.DriveLetter) ? "C:" : _session!.Storage!.DriveLetter;
            return string.Format(
                LOr("shopCheckout.risk.storageUnavailable", "Storage ({0}): SMART unavailable"),
                drive);
        }

        var mStorage = StorageHealthBulletRegex.Match(bullet);
        if (mStorage.Success && int.TryParse(mStorage.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var storagePct))
        {
            var drive = string.IsNullOrWhiteSpace(_session?.Storage?.DriveLetter) ? "C:" : _session!.Storage!.DriveLetter;
            return string.Format(
                LOr("shopCheckout.risk.storageLow", "Storage ({0}): {1}% health ({2})"),
                drive, storagePct, mStorage.Groups[2].Value);
        }

        var mBatLow = BatteryLowBulletRegex.Match(bullet);
        if (mBatLow.Success &&
            double.TryParse(mBatLow.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pctLow))
        {
            return string.Format(
                LOr("shopCheckout.risk.batteryLow", "Battery: {0:F0}% health, {1} cycles"),
                pctLow, mBatLow.Groups[2].Value);
        }

        var mBatOk = BatteryOkBulletRegex.Match(bullet);
        if (mBatOk.Success &&
            double.TryParse(mBatOk.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pctOk))
        {
            return string.Format(
                LOr("shopCheckout.risk.batteryOk", "Battery: OK ({0:F0}%, {1} cycles)"),
                pctOk, mBatOk.Groups[2].Value);
        }

        var mBatAbnormal = BatteryAbnormalBulletRegex.Match(bullet);
        if (mBatAbnormal.Success)
        {
            return string.Format(
                LOr("shopCheckout.risk.batteryAbnormal", "Battery: abnormal ({0})"),
                mBatAbnormal.Groups[1].Value);
        }

        if (bullet.Equals("Battery: health unknown (capacity not readable)", StringComparison.OrdinalIgnoreCase))
            return LOr("shopCheckout.risk.batteryUnknown", bullet);

        if (bullet.Equals("No major risks flagged in suite modules.", StringComparison.OrdinalIgnoreCase))
            return LOr("shopCheckout.risk.none", bullet);

        if (bullet.StartsWith("WinPE:", StringComparison.OrdinalIgnoreCase))
            return LOr("ShopCheckout.WinPeReweighted", bullet);

        return bullet;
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

    [RelayCommand]
    private void CancelSuite()
    {
        if (!IsRunning)
        {
            CurrentStep = 1;
            return;
        }

        var confirmed = ConfirmDialog.ShowConfirm(
            L("shopCheckout.cancelTitle"),
            L("shopCheckout.cancelMessage"),
            L("shopCheckout.cancelYes"),
            L("shopCheckout.cancelNo"),
            Application.Current?.MainWindow);

        if (!confirmed || !IsRunning || _isDeactivated || _disposed) return;
        CancelSafe(Volatile.Read(ref _cts));
        StatusText = L("shopCheckout.cancelling");
    }

    [RelayCommand]
    private void GoToExport()
    {
        if (!HasSession) return;
        CurrentStep = 4;
        ExportMessage = L("shopCheckout.export.hint");
    }

    [RelayCommand]
    private void BackFromVerdict()
    {
        // Spec: back from Verdict → re-run suite (not silent stale)
        CurrentStep = 1;
        StatusText = L("shopCheckout.ready");
    }

    [RelayCommand]
    private void BackFromExport()
    {
        CurrentStep = 3;
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        await ExportAsync(pdf: true);
    }

    [RelayCommand]
    private async Task ExportHtmlAsync()
    {
        await ExportAsync(pdf: false);
    }

    private async Task ExportAsync(bool pdf)
    {
        if (_session == null || _reportService == null)
        {
            ExportMessage = L("shopCheckout.export.unavailable");
            return;
        }

        if (IsExporting) return;
        IsExporting = true;
        ExportMessage = L("shopCheckout.export.working");

        try
        {
            var report = BuildBuyerReport(_session);
            var model = SanitizeFileName(report.System.Model);
            if (string.IsNullOrWhiteSpace(model)) model = "Laptop";
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm");
            var defaultName = pdf
                ? $"LaptopTester-Buyer-{model}-{stamp}.pdf"
                : $"LaptopTester-Buyer-{model}-{stamp}.html";

            var initialDir = ResolveExportInitialDirectory();
            var dialog = new SaveFileDialog
            {
                Filter = pdf ? "PDF (*.pdf)|*.pdf" : "HTML (*.html)|*.html",
                FileName = defaultName,
                InitialDirectory = initialDir
            };

            if (dialog.ShowDialog() != true)
            {
                ExportMessage = L("shopCheckout.export.cancelled");
                return;
            }

            // Shop Checkout: mask ON by default; still honor toggle (buyer HTML always masks serial internally)
            var mask = MaskSensitiveData;

            string path;
            if (pdf)
            {
                path = await _reportService.ExportToPdfAsync(report, dialog.FileName, false, mask);
            }
            else
            {
                // Prefer buyer one-page summary (always masks serial)
                var html = _reportService.GenerateBuyerSummaryHtml(report);
                await File.WriteAllTextAsync(dialog.FileName, html);
                path = dialog.FileName;
            }

            _lastExportPath = path;
            HasExportPath = true;

            if (_winPe.IsWinPe)
            {
                ExportMessage = string.Format(LOr("Report.SavedWinPeNoPreview", "Saved: {0}"), path);
            }
            else
            {
                ExportMessage = string.Format(L("shopCheckout.export.success"), path);
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
                }
                catch
                {
                    // Fail soft — file still saved
                }
            }

            SaveHistory(path);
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

    private string ResolveExportInitialDirectory()
    {
        if (_winPe.IsWinPe)
        {
            var reportsDir = _pathResolver.GetReportsDirectory();
            if (!string.IsNullOrEmpty(reportsDir) && AppDataPathResolver.TryCreateDirectory(reportsDir))
                return reportsDir;
        }

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        if (!string.IsNullOrWhiteSpace(desktop) && Directory.Exists(desktop))
            return desktop;

        var fallbackReports = _pathResolver.GetReportsDirectory();
        if (!string.IsNullOrEmpty(fallbackReports) && AppDataPathResolver.TryCreateDirectory(fallbackReports))
            return fallbackReports;

        return Path.GetTempPath();
    }

    [RelayCommand]
    private void OpenExportFolder()
    {
        if (string.IsNullOrEmpty(_lastExportPath) || !File.Exists(_lastExportPath))
        {
            ExportMessage = L("shopCheckout.export.noFile");
            return;
        }

        if (_winPe.IsWinPe && !_winPe.Capabilities.HasShell)
        {
            ExportMessage = string.Format(LOr("Report.SavedWinPeNoPreview", "Saved: {0}"), _lastExportPath);
            return;
        }

        try
        {
            var folder = Path.GetDirectoryName(_lastExportPath);
            if (string.IsNullOrEmpty(folder)) return;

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
    private void SaveHistoryOnly()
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

    [RelayCommand]
    private void CheckoutAnother()
    {
        _session = null;
        HasSession = false;
        _lastExportPath = null;
        HasExportPath = false;
        Note = "";
        IsSellMode = true;
        IsBuyMode = false;
        MaskSensitiveData = true;
        OverallScore = 0;
        VerdictBand = "";
        VerdictBrushKey = "TextPrimary";
        RiskBullets.Clear();
        ExportMessage = "";
        DetailHardware = DetailDrivers = DetailStartup = DetailAntiFake = DetailBattery = DetailStorage = "";
        ModuleErrorsText = "";
        ResetModules();
        CurrentStep = 1;
        StatusText = L("shopCheckout.ready");
    }

    private void SaveHistory(string? exportPath)
    {
        if (_historyService == null || _session == null) return;

        var session = _session;
        var hw = session.Hardware;
        var results = new List<TestResultItem>
        {
            new()
            {
                TestName = L("shopCheckout.module.hardware"),
                Status = hw != null ? "Passed" : "Warning",
                Details = DetailHardware
            },
            new()
            {
                TestName = L("shopCheckout.module.antifake"),
                Status = session.AntiFake == null ? "Warning" :
                    session.AntiFake.OverallRisk >= SpoofingRisk.Medium ? "Failed" : "Passed",
                Details = DetailAntiFake
            },
            new()
            {
                TestName = L("shopCheckout.module.drivers"),
                Status = session.Drivers == null ? "Warning" :
                    session.Drivers.ProblemDeviceCount > 0 ? "Warning" : "Passed",
                Details = DetailDrivers
            },
            new()
            {
                TestName = L("shopCheckout.module.startup"),
                Status = session.Startup == null ? "Warning" :
                    session.Startup.MediumRiskCount > 0 ? "Warning" : "Passed",
                Details = DetailStartup
            },
            new()
            {
                TestName = L("shopCheckout.module.battery"),
                Status = session.Battery == null ? "Skipped" : GetBatteryHealthStatus(session.Battery.HealthPercent).ToString(),
                Details = DetailBattery
            }
        };

        if (session.Storage != null)
        {
            results.Add(new TestResultItem
            {
                TestName = L("shopCheckout.module.storage"),
                Status = GetStorageHealthStatus(session.Storage).ToString(),
                Details = DetailStorage
            });
        }

        var history = new TestSession
        {
            Id = session.SessionId,
            Date = session.CompletedAt.ToLocalTime(),
            MachineName = Environment.MachineName,
            MachineModel = hw?.System.Model ?? "",
            WorkflowType = "Shop Checkout",
            SourceType = "ShopCheckout",
            TotalTests = results.Count,
            PassedTests = results.Count(r => r.Status == "Passed"),
            WarningTests = results.Count(r => r.Status == "Warning"),
            FailedTests = results.Count(r => r.Status == "Failed"),
            Results = results,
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
                Battery = session.Battery != null
                    ? $"{session.Battery.HealthPercent:F0}% / {session.Battery.CycleCount} cycles"
                    : "",
                OS = hw?.System.OsVersion ?? ""
            }
        };

        // Stash export path + score in first result metrics for History without schema change
        if (results.Count > 0)
        {
            results[0].Metrics["OverallScore"] = session.OverallScore.ToString();
            results[0].Metrics["VerdictBand"] = session.VerdictBand;
            results[0].Metrics["Masked"] = MaskSensitiveData.ToString();
            if (!string.IsNullOrEmpty(exportPath))
                results[0].Metrics["ExportPath"] = exportPath;
            if (!string.IsNullOrEmpty(session.Note))
                results[0].Metrics["Note"] = session.Note;
            results[0].Metrics["Mode"] = session.Mode.ToString();
        }

        _historyService.SaveSession(history);
    }

    /// <summary>
    /// Build a <see cref="FullTestReport"/> from suite modules for buyer PDF/HTML export.
    /// </summary>
    internal static FullTestReport BuildBuyerReport(ShopCheckoutSession session)
    {
        var system = session.Hardware?.System
                     ?? new SystemInfo("Unknown", "Unknown", "", "", Environment.OSVersion.ToString());

        var results = new List<TestResult>();
        var now = DateTime.Now;

        void Add(string name, TestStatus status, string? message)
        {
            results.Add(new TestResult(name, status, message, null, now, now));
        }

        if (session.Hardware != null)
            Add("Hardware", TestStatus.Passed,
                $"{system.DisplayName} · {session.Hardware.Cpu?.Name}");
        else
            Add("Hardware", TestStatus.Warning, "No hardware report");

        if (session.AntiFake != null)
        {
            var st = session.AntiFake.OverallRisk switch
            {
                SpoofingRisk.None or SpoofingRisk.Low => TestStatus.Passed,
                SpoofingRisk.Medium => TestStatus.Warning,
                _ => TestStatus.Failed
            };
            Add("Anti-Fake", st, $"Risk: {session.AntiFake.OverallRisk}");
        }
        else
            Add("Anti-Fake", TestStatus.Skipped, "Not available");

        if (session.Drivers != null)
        {
            var st = session.Drivers.ProblemDeviceCount == 0 ? TestStatus.Passed
                : session.Drivers.ProblemDeviceCount <= 2 ? TestStatus.Warning : TestStatus.Failed;
            var driverDetails = $"Score {session.Drivers.HealthScore}, problems: {session.Drivers.ProblemDeviceCount}";
            if (session.Drivers.HardwareFaultCount > 0)
            {
                // Possible hardware faults (Code 10/43) are named so the buyer can test that part (P2-09).
                driverDetails += " · possible hardware fault: " + string.Join(", ", session.Drivers.ProblemDevices
                    .Where(d => d.IsPossibleHardwareFault).Take(3)
                    .Select(d => $"{d.Name} (Code {d.ConfigManagerErrorCode})"));
            }
            Add("Driver Health", st, driverDetails);
        }
        else
            Add("Driver Health", TestStatus.Skipped, "Not available");

        if (session.Startup != null)
        {
            var st = session.Startup.MediumRiskCount == 0 ? TestStatus.Passed : TestStatus.Warning;
            Add("Startup Audit", st,
                $"Score {session.Startup.HealthScore}, medium risk: {session.Startup.MediumRiskCount}");
        }
        else
            Add("Startup Audit", TestStatus.Skipped, "Not available");

        if (session.Battery != null)
        {
            if (session.Battery.IsAbnormal)
            {
                var volt = session.Battery.VoltageV > 0 ? $", {session.Battery.VoltageV:F1}V" : "";
                Add("Battery", TestStatus.Failed, $"Faulty battery ({session.Battery.CurrentCharge}%{volt} — won't charge)");
            }
            else if (session.Battery.IsZeroChargePending)
            {
                Add("Battery", TestStatus.Warning,
                    $"0% on AC, not charging yet — re-check in {BatteryTestService.ZeroChargeMinutesRemaining()} min before judging");
            }
            else if (session.Battery.HealthPercent < 0)
            {
                Add("Battery", TestStatus.Warning, "Health unknown (capacity not readable)");
            }
            else
            {
                var st = GetBatteryHealthStatus(session.Battery.HealthPercent);
                Add("Battery", st,
                    $"{session.Battery.HealthPercent:F0}% health, {session.Battery.CycleCount} cycles");
            }
        }
        else
            Add("Battery", TestStatus.Skipped, "No battery");

        if (session.Storage != null)
        {
            var st = GetStorageHealthStatus(session.Storage);
            var msg = IsStorageSmartUnavailable(session.Storage)
                ? "SMART health unavailable"
                : $"{session.Storage.DriveLetter} {session.Storage.HealthPercent}% ({session.Storage.Status})";
            Add("Storage", st, msg);
        }

        var scoreStatus = session.VerdictBand switch
        {
            "Healthy" => TestStatus.Passed,
            "Fair" or "Poor" => TestStatus.Warning,
            _ => TestStatus.Failed
        };
        var riskSummary = string.Join(" | ", session.RiskBullets
            .Where(b => !b.StartsWith("No major risks", StringComparison.OrdinalIgnoreCase))
            .Take(5));
        var scoreDetails = $"{session.OverallScore}/100 · {session.VerdictBand}";
        if (!string.IsNullOrWhiteSpace(riskSummary))
            scoreDetails += $" · {riskSummary}";
        Add("Shop Checkout Score", scoreStatus, scoreDetails);

        var passed = results.Count(r => r.Status == TestStatus.Passed);
        var failed = results.Count(r => r.Status == TestStatus.Failed);
        var warning = results.Count(r => r.Status == TestStatus.Warning);

        return new FullTestReport(
            GeneratedAt: now,
            System: system,
            TestResults: results,
            TotalTests: results.Count,
            PassedTests: passed,
            FailedTests: failed,
            WarningTests: warning);
    }

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Laptop";
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Trim();
    }

    public void Deactivate()
    {
        _isDeactivated = true;
        CancelSafe(Volatile.Read(ref _cts));
        if (_localization != null)
            _localization.LanguageChanged -= OnLanguageChanged;
        TestResultsStore.Instance.ResultsChanged -= OnResultsStoreChanged;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _isDeactivated = true;
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        if (_localization != null)
            _localization.LanguageChanged -= OnLanguageChanged;
        TestResultsStore.Instance.ResultsChanged -= OnResultsStoreChanged;
        GC.SuppressFinalize(this);
    }
}

/// <summary>One suite module row on the Scan step.</summary>
public partial class ShopCheckoutModuleItem : ObservableObject
{
    public string Key { get; }

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _status = "Pending"; // Pending, Running, Done, Error
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _statusText = "Pending";

    public ShopCheckoutModuleItem(string key, string title)
    {
        Key = key;
        Title = title;
        StatusText = "Pending";
    }

    public void NotifyStatusText(Func<string, string> L)
    {
        StatusText = Status switch
        {
            "Pending" => L("shopCheckout.moduleStatus.pending"),
            "Running" => L("shopCheckout.moduleStatus.running"),
            "Done" => L("shopCheckout.moduleStatus.done"),
            "Error" => L("shopCheckout.moduleStatus.error"),
            _ => Status
        };
    }

    public override string ToString() => $"{Title}: {StatusText}";
}

/// <summary>Live hardware/peripheral verification item synced from <see cref="TestResultsStore"/>.</summary>
public sealed class ShopCheckoutVerificationItem
{
    public string TestKey { get; init; } = "";
    public string Title { get; init; } = "";
    public TestStatus Status { get; init; } = TestStatus.NotStarted;
    public string StatusText { get; init; } = "";
    public string Details { get; init; } = "";
    public bool IsTested { get; init; }

    public override string ToString() => $"{Title}: {StatusText}";
}
