using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI;
using System.Collections.ObjectModel;
using System.IO;

namespace LaptopTesterPro.UI.ViewModels;

public partial class ReportViewModel : ObservableObject, IDisposable
{
    private readonly IReportService? _reportService;
    private readonly IHardwareService? _hardwareService;
    private readonly IWorkflowService? _workflowService;
    private readonly ISettingsService? _settingsService;
    private readonly ILocalizationService? _localization;
    private readonly IAppDataPathResolver _pathResolver;
    private readonly IWinPeEnvironment _winPe;
    private readonly ITestHistoryService? _historyService;
    private readonly TestResultsStore _resultsStore;
    private bool _isRefreshingSourceOptions;
    private bool _disposed;

    // Localization helper - uses LocalizationService (reliable) with XAML fallback
    private string L(string key)
    {
        if (_localization != null)
        {
            var value = _localization.Get(key);
            if (!string.IsNullOrEmpty(value) && value != key)
                return value;
        }

        return LStatic(key);
    }

    private static string LStatic(string key)
    {
        try
        {
            var locService = App.Services?.GetService(typeof(ILocalizationService)) as ILocalizationService;
            if (locService != null)
            {
                var value = locService.Get(key);
                if (!string.IsNullOrEmpty(value) && value != key)
                    return value;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportViewModel] Loc DI not ready: {ex.Message}"); }

        var xamlValue = System.Windows.Application.Current?.Resources[key] as string;
        if (!string.IsNullOrEmpty(xamlValue) && xamlValue != key)
            return xamlValue;

        return key;
    }

    [ObservableProperty]
    private bool _isGenerating;

    [ObservableProperty]
    private int _totalTests;

    /// <summary>True when at least one test has been executed (Passed, Failed, or Warning).</summary>
    public bool HasResults => PassedTests + FailedTests + WarningTests > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    private int _passedTests;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    private int _failedTests;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    private int _warningTests;

    [ObservableProperty]
    private int _skippedTests;

    [ObservableProperty]
    private string _overallStatus = "";

    [ObservableProperty]
    private string _overallStatusColor = "TextMuted";

    [ObservableProperty]
    private string _reportDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

    [ObservableProperty]
    private string _deviceName = "Laptop Test";

    [ObservableProperty]
    private string _deviceModel = "";

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private FullTestReport? _currentReport;

    [ObservableProperty]
    private bool _hasWorkflowResults;

    [ObservableProperty]
    private string _workflowName = "";

    [ObservableProperty]
    private string _workflowDuration = "";

    /// <summary>Traffic-Light Verdict (Green | Yellow | Red) for plain-language summary.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTrafficGreen))]
    [NotifyPropertyChangedFor(nameof(IsTrafficYellow))]
    [NotifyPropertyChangedFor(nameof(IsTrafficRed))]
    private string _trafficLightLevel = "Yellow";

    public bool IsTrafficGreen => string.Equals(TrafficLightLevel, "Green", StringComparison.Ordinal);
    public bool IsTrafficYellow => string.Equals(TrafficLightLevel, "Yellow", StringComparison.Ordinal);
    public bool IsTrafficRed => string.Equals(TrafficLightLevel, "Red", StringComparison.Ordinal);

    [ObservableProperty]
    private string _trafficLightTitle = "";

    [ObservableProperty]
    private string _trafficLightDescription = "";

    public ObservableCollection<string> AttentionHighlights { get; } = new();
    public ObservableCollection<TestResultDisplay> AttentionItems { get; } = new();
    public ObservableCollection<CrossCheckFindingDisplay> CrossCheckFindings { get; } = new();

    [ObservableProperty]
    private bool _hasCrossCheckFindings;

    [ObservableProperty]
    private string _crossCheckSummaryText = "";

    private IReadOnlyList<CrossTestFinding> _lastRawCrossCheckFindings = Array.Empty<CrossTestFinding>();

    /// <summary>
    /// Selected source filter for report generation
    /// </summary>
    [ObservableProperty]
    private TestSource? _selectedSource;

    /// <summary>
    /// Selected source option for ComboBox binding
    /// </summary>
    [ObservableProperty]
    private SourceFilterOption? _selectedSourceOption;

    /// <summary>
    /// Available source options for filtering
    /// </summary>
    public ObservableCollection<SourceFilterOption> SourceOptions { get; } = new();

    public ObservableCollection<TestResultDisplay> TestResults { get; } = new();
    public ObservableCollection<TestResultDisplay> HardwareResults { get; } = new();
    public ObservableCollection<TestResultDisplay> DeviceResults { get; } = new();

    [ObservableProperty]
    private string _notes = "";

    [ObservableProperty]
    private string _overallRating = "";

    [ObservableProperty]
    private bool _isBlackAndWhite;

    [ObservableProperty]
    private double _passRate;

    [ObservableProperty]
    private string _passRateColor = "TextMuted";

    [ObservableProperty]
    private bool _showCelebration;

    [ObservableProperty]
    private bool _includeNotesInExport = true;

    public ReportViewModel() : this(null, null, null, null, null, null, null, null) { }

    public ReportViewModel(
        IReportService? reportService,
        IHardwareService? hardwareService,
        IWorkflowService? workflowService = null,
        ISettingsService? settingsService = null,
        ILocalizationService? localization = null,
        IAppDataPathResolver? pathResolver = null,
        IWinPeEnvironment? winPe = null,
        ITestHistoryService? historyService = null)
    {
        _reportService = reportService;
        _hardwareService = hardwareService;
        _workflowService = workflowService;
        _settingsService = settingsService;
        _localization = localization ?? TryResolveLocalization();
        _pathResolver = pathResolver ?? AppDataPathResolver.Current;
        _winPe = winPe ?? WinPeEnvironment.Current;
        _historyService = historyService;
        _resultsStore = TestResultsStore.Instance;

        RefreshSourceOptions();

        // Initialize localized strings
        _overallStatus = L("Report.NoData");
        _statusMessage = "";
        _overallRating = L("Report.NotRated");

        // Subscribe to result updates & language changes
        _resultsStore.ResultUpdated += OnResultUpdated;
        _resultsStore.ResultsCleared += OnResultsCleared;
        if (_localization != null)
            _localization.LanguageChanged += OnLanguageChanged;

        // Load defaults + stored + workflow results
        LoadFromStore();
    }

    private static ILocalizationService? TryResolveLocalization()
    {
        try
        {
            return App.Services?.GetService(typeof(ILocalizationService)) as ILocalizationService;
        }
        catch
        {
            return null;
        }
    }

    private static ITestHistoryService? TryResolveHistoryService()
    {
        try
        {
            return App.Services?.GetService(typeof(ITestHistoryService)) as ITestHistoryService;
        }
        catch
        {
            return null;
        }
    }

    private void OnLanguageChanged()
    {
        if (_disposed) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(() => { if (!_disposed) RefreshLocalization(); });
        else
            RefreshLocalization();
    }

    private void RefreshLocalization()
    {
        if (_disposed) return;
        RefreshSourceOptions();

        foreach (var item in TestResults)
            item.RefreshLocalization(L);
        foreach (var item in HardwareResults)
            item.RefreshLocalization(L);
        foreach (var item in DeviceResults)
            item.RefreshLocalization(L);

        CurrentReport = null;
        UpdateSummary();
    }

    private void RefreshSourceOptions()
    {
        _isRefreshingSourceOptions = true;
        try
        {
            var currentSource = SelectedSource;
            SourceOptions.Clear();
            SourceOptions.Add(new SourceFilterOption(null, L("report.sourceAll")));
            SourceOptions.Add(new SourceFilterOption(TestSource.QuickTest, L("report.sourceQuickTest")));
            SourceOptions.Add(new SourceFilterOption(TestSource.Workflow, L("report.sourceWorkflow")));
            SourceOptions.Add(new SourceFilterOption(TestSource.Manual, L("report.sourceManual")));
            SelectedSourceOption = SourceOptions.FirstOrDefault(o => o.Source == currentSource)
                                   ?? SourceOptions.FirstOrDefault();
        }
        finally
        {
            _isRefreshingSourceOptions = false;
        }
    }

    /// <summary>
    /// Called when navigating to Report view - refresh data from store
    /// </summary>
    public async Task RefreshFromStoreAsync()
    {
        await GenerateReportAsync();
    }

    private void LoadWorkflowResults()
    {
        if (_workflowService == null) return;

        // Try to restore workflow
        _workflowService.RestoreWorkflow();
        var progress = _workflowService.CurrentProgress;

        if (progress != null && progress.IsComplete)
        {
            HasWorkflowResults = true;
            WorkflowName = progress.Definition.Name;

            var duration = progress.CompletedAt.HasValue
                ? progress.CompletedAt.Value - progress.StartedAt
                : DateTime.Now - progress.StartedAt;
            WorkflowDuration = $"{(int)duration.TotalMinutes} {L("Report.Minutes")}";

            // Merge workflow results into the same projections used by manual
            // and Quick Test data.
            foreach (var step in progress.Definition.Steps)
            {
                var result = progress.Results.FirstOrDefault(r => r.TestId == step.TestId);
                var status = result?.Status ?? WorkflowStepStatus.Pending;

                var testStatus = status switch
                {
                    WorkflowStepStatus.Passed => TestStatus.Passed,
                    WorkflowStepStatus.Failed => TestStatus.Failed,
                    WorkflowStepStatus.Warning => TestStatus.Warning,
                    WorkflowStepStatus.Skipped => TestStatus.Skipped,
                    _ => TestStatus.NotStarted
                };

                var canonicalKey = ResolveWorkflowTestKey(step.TestId, step.TestName);
                ApplyResultToCollections(canonicalKey, testStatus, result?.Details ?? L("Test.NotTested"));
            }

            StatusMessage = $"{L("Report.WorkflowResult")} '{WorkflowName}'";
        }
    }

    private static string ResolveWorkflowTestKey(string? testId, string fallbackName)
    {
        return (testId ?? "").Trim().ToLowerInvariant() switch
        {
            "hardware" => TestNames.Hardware,
            "antifake" or "anti-fake" => TestNames.AntiFake,
            "cpu" or "cpubenchmark" => TestNames.CPUBenchmark,
            "gpu" or "gpubenchmark" => TestNames.GPUBenchmark,
            "ram" or "memory" => TestNames.RAM,
            "storage" => TestNames.Storage,
            "battery" => TestNames.Battery,
            "temperature" or "thermal" => TestNames.Temperature,
            "keyboard" => TestNames.Keyboard,
            "touchpad" => TestNames.Touchpad,
            "display" => TestNames.Display,
            "speaker" => TestNames.Speaker,
            "microphone" or "mic" => TestNames.Microphone,
            "camera" => TestNames.Camera,
            "usb" => TestNames.USB,
            "wifi" => TestNames.WiFi,
            "bluetooth" => TestNames.Bluetooth,
            "driverhealth" or "driver-health" => TestNames.DriverHealth,
            "startupaudit" or "startup-audit" => TestNames.StartupAudit,
            "license" => TestNames.License,
            "physical" => TestNames.Physical,
            "charger" or "chargertest" => TestNames.Charger,
            _ => fallbackName
        };
    }

    private void OnResultUpdated(object? sender, TestResultEntry entry)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            CurrentReport = null;
            if (SelectedSource.HasValue && entry.Source != SelectedSource.Value)
                return;

            ApplyResultToCollections(entry.TestName, entry.Status, entry.Details);
            UpdateSummary();
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(Apply);
        else
            Apply();
    }

    private void OnResultsCleared(object? sender, EventArgs e)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            CurrentReport = null;
            HasWorkflowResults = false;
            WorkflowName = "";
            WorkflowDuration = "";
            LoadDefaultResults();
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(Apply);
        else
            Apply();
    }

    private void LoadFromStore(bool includeAllSources = false)
    {
        // Always rebuild the three projections from one canonical baseline. This
        // prevents source changes and page refreshes from leaving stale group rows.
        LoadDefaultResults();

        // Get results filtered by source if selected
        var storedResults = !includeAllSources && SelectedSource.HasValue
            ? _resultsStore.GetResultsBySource(SelectedSource.Value)
            : _resultsStore.GetAllResults();

        foreach (var kvp in storedResults)
        {
            // kvp.Key is a canonical key like "testName.hardware"
            ApplyResultToCollections(kvp.Key, kvp.Value.Status, kvp.Value.Details);
        }

        if (includeAllSources || !SelectedSource.HasValue || SelectedSource == TestSource.Workflow)
        {
            LoadWorkflowResults();
        }
        else
        {
            HasWorkflowResults = false;
            WorkflowName = "";
            WorkflowDuration = "";
        }

        UpdateSummary();
    }

    private void ApplyResultToCollections(string testKeyOrName, TestStatus status, string? details)
    {
        if (status == TestStatus.NotStarted &&
            IsExtendedTest(testKeyOrName) &&
            !TestResults.Any(r => string.Equals(r.TestKey, testKeyOrName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var displayName = ResolveTestDisplayName(testKeyOrName);
        var defaultIcon = ResolveTestIcon(testKeyOrName);
        ReplaceResult(TestResults, testKeyOrName, displayName, status, details, addWhenMissing: true, defaultIcon: defaultIcon);
        ReplaceResult(HardwareResults, testKeyOrName, displayName, status, details, addWhenMissing: IsHardwareExtendedTest(testKeyOrName), defaultIcon: defaultIcon);
        ReplaceResult(DeviceResults, testKeyOrName, displayName, status, details, addWhenMissing: IsDeviceExtendedTest(testKeyOrName), defaultIcon: defaultIcon);
    }

    private static bool IsHardwareExtendedTest(string testKeyOrName) =>
        string.Equals(testKeyOrName, TestNames.DriverHealth, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(testKeyOrName, TestNames.StartupAudit, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(testKeyOrName, TestNames.Charger, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(testKeyOrName, TestNames.Bios, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(testKeyOrName, TestNames.GameCompat, StringComparison.OrdinalIgnoreCase);

    private static bool IsDeviceExtendedTest(string testKeyOrName) =>
        string.Equals(testKeyOrName, TestNames.License, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(testKeyOrName, TestNames.Physical, StringComparison.OrdinalIgnoreCase);

    private static bool IsExtendedTest(string testKeyOrName) =>
        IsHardwareExtendedTest(testKeyOrName) || IsDeviceExtendedTest(testKeyOrName);

    private static string ResolveTestIcon(string testKeyOrName) => testKeyOrName switch
    {
        TestNames.DriverHealth => "\uE950",
        TestNames.StartupAudit => "\uE7B5",
        TestNames.Charger => "\uEBB1",
        TestNames.Bios => "\uE964",
        TestNames.GameCompat => "\uE7FC",
        TestNames.License => "\uE8D7",
        TestNames.Physical => "\uE773",
        _ => "\uE9D9"
    };

    private string ResolveTestDisplayName(string testKeyOrName)
    {
        var localized = L(testKeyOrName);
        if (!string.IsNullOrEmpty(localized) && !string.Equals(localized, testKeyOrName, StringComparison.Ordinal))
            return localized;

        var fallbackKey = testKeyOrName switch
        {
            TestNames.DriverHealth => "hardwareHub.driverHealth",
            TestNames.StartupAudit => "hardwareHub.startupAudit",
            TestNames.License => "deviceHub.license",
            TestNames.Physical => "deviceHub.physical",
            TestNames.Charger => "hardwareHub.charger",
            TestNames.Bios => "hardwareHub.bios",
            TestNames.GameCompat => "hardwareHub.gaming",
            _ => null
        };
        if (fallbackKey != null)
        {
            var fb = L(fallbackKey);
            if (!string.IsNullOrEmpty(fb) && !string.Equals(fb, fallbackKey, StringComparison.Ordinal))
                return fb;
        }

        return testKeyOrName switch
        {
            TestNames.DriverHealth => "Driver Health",
            TestNames.StartupAudit => "Startup Audit",
            TestNames.License => "Windows License",
            TestNames.Physical => "Physical Inspection",
            TestNames.Charger => "Charger & Power",
            TestNames.Bios => "BIOS / UEFI",
            TestNames.GameCompat => "Game Compatibility",
            _ => !string.IsNullOrEmpty(localized) ? localized : testKeyOrName
        };
    }

    private static void ReplaceResult(
        ObservableCollection<TestResultDisplay> collection,
        string testKeyOrName,
        string displayName,
        TestStatus status,
        string? details,
        bool addWhenMissing,
        string defaultIcon = "\uE9D9")
    {
        var existing = collection.FirstOrDefault(r =>
            string.Equals(r.TestKey, testKeyOrName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r.TestName, testKeyOrName, StringComparison.OrdinalIgnoreCase));
        var canonicalKey = existing?.TestKey ?? testKeyOrName;
        var resolvedName = existing != null && !string.Equals(displayName, testKeyOrName, StringComparison.Ordinal)
            ? displayName
            : existing?.TestName ?? displayName;
        var replacement = new TestResultDisplay(canonicalKey, resolvedName, status, details ?? string.Empty)
        {
            Icon = existing?.Icon ?? defaultIcon
        };

        if (existing != null)
            collection[collection.IndexOf(existing)] = replacement;
        else if (addWhenMissing)
            collection.Add(replacement);
    }

    private void LoadDefaultResults()
    {
        TestResults.Clear();
        HardwareResults.Clear();
        DeviceResults.Clear();
        AttentionHighlights.Clear();
        AttentionItems.Clear();

        // Hardware tests - use canonical TestNames.* keys to match TestResultsStore
        var hwTests = new[]
        {
            new TestResultDisplay(TestNames.Hardware, L(TestNames.Hardware), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE950" },
            new TestResultDisplay(TestNames.CPUBenchmark, L(TestNames.CPUBenchmark), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE9D9" },
            new TestResultDisplay(TestNames.GPUBenchmark, L(TestNames.GPUBenchmark), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE7F4" },
            new TestResultDisplay(TestNames.RAM, L(TestNames.RAM), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE964" },
            new TestResultDisplay(TestNames.Storage, L(TestNames.Storage), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uEDA2" },
            new TestResultDisplay(TestNames.Battery, L(TestNames.Battery), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE83E" },
            new TestResultDisplay(TestNames.Temperature, L(TestNames.Temperature), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE9CA" },
            new TestResultDisplay(TestNames.AntiFake, L(TestNames.AntiFake), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE72E" },
        };

        // Device tests - use canonical TestNames.* keys to match TestResultsStore
        var devTests = new[]
        {
            new TestResultDisplay(TestNames.Keyboard, L(TestNames.Keyboard), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE92E" },
            new TestResultDisplay(TestNames.Touchpad, L(TestNames.Touchpad), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE962" },
            new TestResultDisplay(TestNames.Display, L(TestNames.Display), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE7F4" },
            new TestResultDisplay(TestNames.Speaker, L(TestNames.Speaker), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE995" },
            new TestResultDisplay(TestNames.Microphone, L(TestNames.Microphone), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE720" },
            new TestResultDisplay(TestNames.Camera, L(TestNames.Camera), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE722" },
            new TestResultDisplay(TestNames.USB, L(TestNames.USB), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE88E" },
            new TestResultDisplay(TestNames.WiFi, L(TestNames.WiFi), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE701" },
            new TestResultDisplay(TestNames.Bluetooth, L(TestNames.Bluetooth), TestStatus.NotStarted, L("status.notTested")) { Icon = "\uE702" },
        };

        foreach (var t in hwTests)
        {
            HardwareResults.Add(t);
            TestResults.Add(t);
        }

        foreach (var t in devTests)
        {
            DeviceResults.Add(t);
            TestResults.Add(t);
        }

        UpdateSummary();
    }

    private static bool IsCriticalResult(TestResultDisplay r) =>
        r.TestKey is TestNames.Hardware or TestNames.Storage or TestNames.Battery or TestNames.Keyboard or TestNames.AntiFake
        || VerdictBands.IsCriticalTestName(r.TestKey)
        || VerdictBands.IsCriticalTestName(r.TestName);

    private void UpdateSummary()
    {
        // Run Tier-1 Cross-Test Verification across all currently displayed tests + store context
        var crossReport = _resultsStore.EvaluateCrossChecks(
            TestResults.Select(r => new CrossTestSnapshot(
                r.TestKey,
                r.RawStatus,
                r.Details,
                _resultsStore.GetResult(r.TestKey)?.CrossVerification)));
        _lastRawCrossCheckFindings = crossReport.Findings;

        // Apply safe downgrades (Failed -> Warning) across all three projections when cross-check identifies root cause or source conflict
        foreach (var item in TestResults.Concat(HardwareResults).Concat(DeviceResults))
        {
            var normalizedKey = CrossTestVerificationEngine.NormalizeKey(item.TestKey);
            if (item.RawStatus == TestStatus.Failed &&
                crossReport.AdjustedStatuses.TryGetValue(normalizedKey, out var adjusted) &&
                adjusted == TestStatus.Warning)
            {
                item.Status = TestStatus.Warning;
                string? note = null;
                if (crossReport.RootCauseNoteKeys.TryGetValue(normalizedKey, out var noteKey))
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
                item.CrossCheckNote = note;
            }
            else
            {
                item.Status = item.RawStatus;
                item.CrossCheckNote = null;
            }
        }

        // Rebuild CrossCheckFindings display collection
        CrossCheckFindings.Clear();
        foreach (var f in crossReport.Findings)
        {
            var (title, exp) = CrossTestVerificationEngine.FormatFindingText(f, L);
            var badge = f.Severity switch
            {
                CrossTestFindingSeverity.Verified => L("crossCheck.badge.verified"),
                CrossTestFindingSeverity.RootCauseExplained => L("crossCheck.badge.rootCause"),
                CrossTestFindingSeverity.Conflict => L("crossCheck.badge.conflict"),
                CrossTestFindingSeverity.CorroboratedFailure => L("crossCheck.badge.corroborated"),
                _ => f.Severity.ToString()
            };
            CrossCheckFindings.Add(new CrossCheckFindingDisplay(f.RuleId, f.Severity, title, exp, badge, f.RootCauseCategory));
        }
        HasCrossCheckFindings = CrossCheckFindings.Count > 0;
        CrossCheckSummaryText = HasCrossCheckFindings
            ? string.Format(
                L("crossCheck.summaryFormat"),
                crossReport.VerifiedPairsCount,
                crossReport.RootCauseCount,
                crossReport.ConflictCount)
            : "";

        TotalTests = TestResults.Count;
        PassedTests = TestResults.Count(r => r.Status == TestStatus.Passed);
        FailedTests = TestResults.Count(r => r.Status == TestStatus.Failed);
        WarningTests = TestResults.Count(r => r.Status == TestStatus.Warning);
        SkippedTests = TestResults.Count(r => r.Status == TestStatus.Skipped);

        var testedCount = PassedTests + FailedTests + WarningTests;

        // Calculate pass rate based on TESTED items only (not total)
        var completionRate = TotalTests > 0 ? (double)testedCount / TotalTests * 100 : 0;
        PassRate = testedCount > 0 ? (double)PassedTests / testedCount * 100 : 0;
        PassRateColor = PassRate >= VerdictBands.GoodMin ? "Success"
            : PassRate >= VerdictBands.PoorMin ? "Warning" : "Error";

        // Show celebration when all tests pass and completion >= 80%
        ShowCelebration = testedCount > 0 && FailedTests == 0 && WarningTests == 0 && completionRate >= VerdictBands.GoodMin;

        var hasFailedCritical = TestResults.Any(r =>
            r.Status == TestStatus.Failed && IsCriticalResult(r));
        var hasFailedNonBatteryCritical = TestResults.Any(r =>
            r.Status == TestStatus.Failed
            && IsCriticalResult(r)
            && !VerdictBands.IsFixableMajorTestName(r.TestKey)
            && !VerdictBands.IsFixableMajorTestName(r.TestName));
        var hasNonFixableFailure = TestResults.Any(r =>
            r.Status == TestStatus.Failed
            && !VerdictBands.IsFixableMajorTestName(r.TestKey)
            && !VerdictBands.IsFixableMajorTestName(r.TestName));
        var criticalNotTested = TestResults
            .Where(r => r.Status == TestStatus.NotStarted)
            .Any(IsCriticalResult);

        // === UNIFIED EVALUATION LOGIC (VerdictBands) ===
        if (hasFailedNonBatteryCritical)
        {
            OverallStatus = L("Report.Failed");
            OverallStatusColor = "Error";
            OverallRating = L("Report.DontBuy");
        }
        else if (hasFailedCritical)
        {
            OverallStatus = L("Report.PassedWithWarning");
            OverallStatusColor = "Warning";
            OverallRating = L("Report.ConsiderCarefully");
        }
        else if (testedCount == 0)
        {
            OverallStatus = L("Report.NoData");
            OverallStatusColor = "TextMuted";
            OverallRating = L("Report.NotRated");
        }
        else if (completionRate < VerdictBands.InsufficientCompletionPercent)
        {
            OverallStatus = L("Report.Incomplete");
            OverallStatusColor = "TextMuted";
            OverallRating = L("Report.NeedMoreTests");
        }
        else if (FailedTests > 0 || WarningTests > 0 || PassRate < VerdictBands.GoodMin || criticalNotTested)
        {
            OverallStatus = L("Report.PassedWithWarning");
            OverallStatusColor = "Warning";
            if (criticalNotTested)
                OverallRating = L("Report.MissingCriticalTests");
            else if (PassRate < VerdictBands.GoodMin)
                OverallRating = L("Report.Acceptable");
            else
                OverallRating = L("Report.ConsiderCarefully");
        }
        // 3. PASSED: pass rate >= 80%, no Failed/Warning, sufficient tests
        else
        {
            OverallStatus = L("Report.Passed");
            OverallStatusColor = "Success";
            OverallRating = L("Report.WorthBuying");
        }

        // === TRAFFIC-LIGHT SUMMARY + PINNED ATTENTION ITEMS ===
        AttentionHighlights.Clear();
        AttentionItems.Clear();
        var attentionList = TestResults
            .Where(r => r.Status is TestStatus.Failed or TestStatus.Warning)
            .OrderByDescending(r => r.Status == TestStatus.Failed)
            .ToList();
        foreach (var item in attentionList)
        {
            AttentionItems.Add(item);
        }
        foreach (var item in attentionList.Take(3))
        {
            var detail = item.DiagnosisText;
            AttentionHighlights.Add($"{item.TestName}: {detail}");
        }

        if (testedCount == 0)
        {
            TrafficLightLevel = "Yellow";
            TrafficLightTitle = L("Report.NoData");
            TrafficLightDescription = L("Report.EmptyDesc");
        }
        else if (hasFailedNonBatteryCritical || (hasNonFixableFailure && PassRate < VerdictBands.PoorMin))
        {
            TrafficLightLevel = "Red";
            TrafficLightTitle = L("report.verdictRed");
            TrafficLightDescription = string.Format(
                L("report.verdictSummary"),
                testedCount, PassedTests, WarningTests, FailedTests);
        }
        else if (FailedTests > 0 || WarningTests > 0 || completionRate < VerdictBands.InsufficientCompletionPercent || criticalNotTested)
        {
            TrafficLightLevel = "Yellow";
            TrafficLightTitle = (FailedTests > 0 || WarningTests > 0) ? L("report.verdictYellow") : L("report.verdictPartial");
            TrafficLightDescription = string.Format(
                L("report.verdictSummary"),
                testedCount, PassedTests, WarningTests, FailedTests);
        }
        else
        {
            TrafficLightLevel = "Green";
            TrafficLightTitle = L("report.verdictGreen");
            TrafficLightDescription = string.Format(
                L("report.verdictSummary"),
                testedCount, PassedTests, WarningTests, FailedTests);
        }
    }

    [RelayCommand]
    private async Task GenerateReportAsync()
    {
        if (IsGenerating) return;
        IsGenerating = true;
        StatusMessage = L("Report.Collecting");

        try
        {
            await GenerateReportCoreAsync();
            StatusMessage = L("Report.Generated");
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    private async Task GenerateReportCoreAsync()
    {
        // Get system info
        if (_hardwareService != null)
        {
            var systemInfo = await _hardwareService.GetSystemInfoAsync();
            var mfg = systemInfo.Manufacturer?.Trim() ?? "";
            var mdl = systemInfo.Model?.Trim() ?? "";
            DeviceName = mfg;
            if (!string.IsNullOrEmpty(mfg) && !string.IsNullOrEmpty(mdl) &&
                mdl.StartsWith(mfg, StringComparison.OrdinalIgnoreCase))
            {
                DeviceModel = mdl[mfg.Length..].TrimStart(' ', '-', '_');
                if (string.IsNullOrEmpty(DeviceModel))
                {
                    DeviceName = "";
                    DeviceModel = mdl;
                }
            }
            else
            {
                DeviceModel = mdl;
            }
        }

        ReportDate = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

        // Honor SelectedSource filter when rebuilding projections for display/export.
        LoadFromStore(includeAllSources: false);

        // Generate report with full details
        if (_reportService != null)
        {
            var testData = new Dictionary<string, object>();
            foreach (var r in TestResults)
            {
                var name = string.IsNullOrWhiteSpace(r.TestName) ? r.TestKey : r.TestName;
                if (string.IsNullOrWhiteSpace(name)) name = "Unknown";
                testData[name] = new { Status = r.Status.ToString(), Details = r.HasCrossCheckNote ? r.DiagnosisText : (r.Details ?? "") };
            }

            var generated = await _reportService.GenerateReportAsync(testData);
            CurrentReport = generated with { CrossCheckFindings = _lastRawCrossCheckFindings };
        }

        UpdateSummary();
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        await ExportPdfInternalAsync(IsBlackAndWhite);
    }

    private async Task ExportPdfInternalAsync(bool blackAndWhite)
    {
        if (IsGenerating) return;
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        IsGenerating = true;
        StatusMessage = blackAndWhite ? L("Report.ExportingPDFBW") : L("Report.ExportingPDF");

        try
        {
            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;

            // Auto-generate report if not exists
            if (CurrentReport == null)
            {
                await GenerateReportCoreAsync();
            }

            if (CurrentReport == null)
            {
                StatusMessage = L("common.cannotGenerate");
                return;
            }

            var suffix = blackAndWhite ? "_BW" : "";
            var outputPath = GetExportPath($"LaptopTest_Report_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.pdf");

            string path;
            var notesToInclude = IncludeNotesInExport && !string.IsNullOrWhiteSpace(Notes) ? Notes : null;

            if (notesToInclude != null)
            {
                path = blackAndWhite
                    ? await _reportService.ExportToPdfBWWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive)
                    : await _reportService.ExportToPdfWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive);
            }
            else
            {
                path = blackAndWhite
                    ? await _reportService.ExportToPdfBWAsync(CurrentReport, outputPath, false, maskSensitive)
                    : await _reportService.ExportToPdfAsync(CurrentReport, outputPath, false, maskSensitive);
            }

            StatusMessage = $"{L("Report.Exported")}: {path}";

            OpenExportedFile(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PDF export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private async Task ExportHtmlAsync()
    {
        if (IsGenerating) return;
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        IsGenerating = true;
        StatusMessage = L("Report.ExportingHTML");

        try
        {
            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;

            if (CurrentReport == null)
            {
                await GenerateReportCoreAsync();
            }

            if (CurrentReport == null)
            {
                StatusMessage = L("common.cannotGenerate");
                return;
            }

            var suffix = IsBlackAndWhite ? "_BW" : "";
            var outputPath = GetExportPath($"LaptopTest_Report_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.html");

            string path;
            var notesToInclude = IncludeNotesInExport && !string.IsNullOrWhiteSpace(Notes) ? Notes : null;

            if (notesToInclude != null)
            {
                path = IsBlackAndWhite
                    ? await _reportService.ExportToHtmlBWWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive)
                    : await _reportService.ExportToHtmlWithNotesAsync(CurrentReport, outputPath, notesToInclude, false, maskSensitive);
            }
            else
            {
                path = IsBlackAndWhite
                    ? await _reportService.ExportToHtmlBWAsync(CurrentReport, outputPath, false, maskSensitive)
                    : await _reportService.ExportToHtmlAsync(CurrentReport, outputPath, false, maskSensitive);
            }

            StatusMessage = $"{L("Report.Exported")}: {path}";

            OpenExportedFile(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "HTML export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private async Task ExportBuyerSummaryAsync()
    {
        if (IsGenerating) return;
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        IsGenerating = true;
        StatusMessage = L("Report.ExportingBuyerSummary");

        try
        {
            if (CurrentReport == null)
            {
                await GenerateReportCoreAsync();
            }

            if (CurrentReport == null)
            {
                StatusMessage = L("common.cannotGenerate");
                return;
            }

            var outputPath = GetExportPath($"LaptopTest_BuyerSummary_{DateTime.Now:yyyyMMdd_HHmmss}.html");

            // Serial is always masked inside GenerateBuyerSummaryHtml.
            var html = _reportService.GenerateBuyerSummaryHtml(CurrentReport);
            await File.WriteAllTextAsync(outputPath, html);

            StatusMessage = $"{L("Report.Exported")}: {outputPath}";
            OpenExportedFile(outputPath);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Buyer summary export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private async Task ExportJsonAsync()
    {
        if (IsGenerating) return;
        if (_reportService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "Report");
            return;
        }

        IsGenerating = true;
        StatusMessage = L("Report.ExportingJSON");

        try
        {
            if (CurrentReport == null)
            {
                await GenerateReportCoreAsync();
            }

            if (CurrentReport == null)
            {
                StatusMessage = L("common.noReportToExport");
                return;
            }

            var outputPath = GetExportPath($"LaptopTest_Report_{DateTime.Now:yyyyMMdd_HHmmss}.json");

            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;
            var path = await _reportService.ExportToJsonAsync(CurrentReport, outputPath, maskSensitive);
            StatusMessage = $"{L("Report.Exported")}: {path}";
            OpenExportedFile(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "JSON export failed");
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    /// <summary>Portable Reports dir in WinPE; else Desktop if available, else Documents\LaptopTesterReports.</summary>
    private string GetExportPath(string fileName)
    {
        string? targetDir = null;

        if (_winPe.IsWinPe)
        {
            var peReports = _pathResolver.GetReportsDirectory();
            if (!string.IsNullOrEmpty(peReports) && AppDataPathResolver.TryCreateDirectory(peReports))
                targetDir = peReports;
        }

        if (string.IsNullOrEmpty(targetDir))
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrWhiteSpace(desktop) && Directory.Exists(desktop))
            {
                targetDir = desktop;
            }
            else
            {
                var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrWhiteSpace(docs))
                {
                    var docsReports = Path.Combine(docs, "LaptopTesterReports");
                    if (AppDataPathResolver.TryCreateDirectory(docsReports))
                        targetDir = docsReports;
                }
            }
        }

        if (string.IsNullOrEmpty(targetDir))
        {
            var fallback = _pathResolver.GetReportsDirectory();
            if (!string.IsNullOrEmpty(fallback) && AppDataPathResolver.TryCreateDirectory(fallback))
                targetDir = fallback;
        }

        if (string.IsNullOrEmpty(targetDir))
            targetDir = Path.GetTempPath();

        return Path.Combine(targetDir, fileName);
    }

    private void OpenExportedFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        if (_winPe.IsWinPe)
        {
            StatusMessage = string.Format(L("Report.SavedWinPeNoPreview"), path);
            return;
        }

        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            };
            System.Diagnostics.Process.Start(psi);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Could not open exported file {Path}", path);
        }
    }

    [RelayCommand]
    private async Task PrintReportAsync()
    {
        await PrintReportInternalAsync(IsBlackAndWhite);
    }

    private async Task PrintReportInternalAsync(bool blackAndWhite)
    {
        if (IsGenerating) return;
        IsGenerating = true;
        StatusMessage = L("Report.PreparingPrint");

        try
        {
            if (CurrentReport == null)
            {
                await GenerateReportCoreAsync();
            }

            if (CurrentReport == null)
            {
                StatusMessage = L("Report.NoReportToPrint");
                return;
            }

            var maskSensitive = _settingsService?.Settings.MaskSensitiveData ?? false;
            var suffix = blackAndWhite ? "_BW" : "";
            var tempPath = Path.Combine(Path.GetTempPath(), $"LaptopTest_Print_{DateTime.Now:yyyyMMdd_HHmmss}{suffix}.html");

            if (_reportService == null)
            {
                StatusMessage = L("report.printUnavailable");
                return;
            }

            if (blackAndWhite)
                await _reportService.ExportToHtmlBWAsync(CurrentReport, tempPath, false, maskSensitive);
            else
                await _reportService.ExportToHtmlAsync(CurrentReport, tempPath, false, maskSensitive);

            if (_winPe.IsWinPe)
            {
                StatusMessage = string.Format(L("Report.SavedWinPeNoPreview"), tempPath);
            }
            else
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = tempPath,
                    UseShellExecute = true
                };
                System.Diagnostics.Process.Start(psi);

                StatusMessage = L("Report.OpenedForPrint");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("Report.Error")}: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand]
    private void UpdateTestResult(TestResultDisplay result)
    {
        CurrentReport = null;
        ApplyResultToCollections(result.TestKey, result.Status, result.Details);
        UpdateSummary();
    }

    [RelayCommand]
    private void ClearResults()
    {
        CurrentReport = null;
        _resultsStore.ClearAll();
        TestResults.Clear();
        HardwareResults.Clear();
        DeviceResults.Clear();
        AttentionHighlights.Clear();
        AttentionItems.Clear();
        TotalTests = 0;
        PassedTests = 0;
        FailedTests = 0;
        WarningTests = 0;
        SkippedTests = 0;
        PassRate = 0;
        ShowCelebration = false;
        HasWorkflowResults = false;
        WorkflowName = "";
        WorkflowDuration = "";
        _lastRawCrossCheckFindings = Array.Empty<CrossTestFinding>();
        CrossCheckFindings.Clear();
        HasCrossCheckFindings = false;
        CrossCheckSummaryText = "";
        TrafficLightLevel = "Yellow";
        TrafficLightTitle = L("Report.NoData");
        TrafficLightDescription = L("Report.EmptyDesc");
        OverallStatus = L("Report.NoData");
        OverallStatusColor = "TextMuted";
        OverallRating = L("Report.NotRated");
        StatusMessage = L("Report.Cleared");
    }

    /// <summary>
    /// Filter results by source and refresh display
    /// </summary>
    [RelayCommand]
    private void FilterBySource(SourceFilterOption? option)
    {
        SelectedSource = option?.Source;
        CurrentReport = null;
        LoadFromStore();
        StatusMessage = option?.Source == null
            ? L("Report.ShowingAll")
            : $"{L("Report.FilteredBy")}: {option.DisplayName}";
    }

    [RelayCommand]
    private void SaveToHistory()
    {
        if (!HasResults)
        {
            StatusMessage = L("Report.NoData");
            return;
        }

        var historyService = _historyService ?? TryResolveHistoryService();
        if (historyService == null)
        {
            StatusMessage = string.Format(L("common.serviceUnavailable"), "History");
            return;
        }

        var testedItems = TestResults
            .Where(r => r.Status != TestStatus.NotStarted)
            .Select(r => new TestResultItem
            {
                TestName = r.TestKey,
                Status = r.Status.ToString(),
                Details = r.HasCrossCheckNote ? r.DiagnosisText : (r.Details ?? string.Empty),
                Timestamp = DateTime.Now
            })
            .ToList();

        var sourceType = SelectedSource switch
        {
            TestSource.QuickTest => "Quick Test",
            TestSource.Workflow => "Workflow",
            TestSource.Manual => "Manual",
            _ => HasWorkflowResults ? "Workflow" : "Manual"
        };

        var session = new TestSession
        {
            Date = DateTime.Now,
            MachineName = Environment.MachineName,
            MachineModel = string.IsNullOrWhiteSpace(DeviceModel)
                ? DeviceName
                : $"{DeviceName} {DeviceModel}".Trim(),
            WorkflowType = HasWorkflowResults && !string.IsNullOrWhiteSpace(WorkflowName)
                ? WorkflowName
                : L("Report.Title"),
            SourceType = sourceType,
            TotalTests = testedItems.Count,
            PassedTests = testedItems.Count(r => r.Status == nameof(TestStatus.Passed)),
            WarningTests = testedItems.Count(r => r.Status == nameof(TestStatus.Warning)),
            FailedTests = testedItems.Count(r => r.Status == nameof(TestStatus.Failed)),
            Results = testedItems,
            Hardware = new HardwareSummary
            {
                Manufacturer = DeviceName ?? "",
                Model = DeviceModel ?? ""
            }
        };

        historyService.SaveSession(session);
        var saved = L("report.savedToHistory");
        StatusMessage = !string.IsNullOrWhiteSpace(saved) && !string.Equals(saved, "report.savedToHistory", StringComparison.Ordinal)
            ? saved
            : L("report.saveToHistory");
    }

    [RelayCommand]
    private void StartGuidedCheck()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.OpenGuidedCheck();
    }

    [RelayCommand]
    private void RetestItem(TestResultDisplay? item)
    {
        if (item == null || string.IsNullOrEmpty(item.TargetPage)) return;
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute(item.TargetPage);
    }

    [RelayCommand]
    private void StartShopCheckout()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute("ShopCheckout");
    }

    [RelayCommand]
    private void StartQuickTest()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.NavigateToCommand.Execute("QuickTest");
    }

    partial void OnSelectedSourceChanged(TestSource? value)
    {
        CurrentReport = null;
        LoadFromStore();
    }

    partial void OnSelectedSourceOptionChanged(SourceFilterOption? value)
    {
        if (_isRefreshingSourceOptions) return;
        SelectedSource = value?.Source;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _resultsStore.ResultUpdated -= OnResultUpdated;
        _resultsStore.ResultsCleared -= OnResultsCleared;
        if (_localization != null)
            _localization.LanguageChanged -= OnLanguageChanged;
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Option for source filter dropdown
/// </summary>
public class SourceFilterOption
{
    public TestSource? Source { get; }
    public string DisplayName { get; }

    public SourceFilterOption(TestSource? source, string displayName)
    {
        Source = source;
        DisplayName = displayName;
    }

    public override string ToString() => DisplayName;
}

public partial class TestResultDisplay : ObservableObject
{
    private static string L(string key)
    {
        try
        {
            var locService = App.Services?.GetService(typeof(ILocalizationService)) as ILocalizationService;
            if (locService != null)
            {
                var value = locService.Get(key);
                if (!string.IsNullOrEmpty(value) && value != key)
                    return value;
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportViewModel] Nested loc failed: {ex.Message}"); }
        return System.Windows.Application.Current?.Resources[key] as string ?? key;
    }

    public string TestKey { get; }
    public TestStatus RawStatus { get; }

    [ObservableProperty]
    private string _testName = "";

    private TestStatus _status;
    public TestStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusIcon));
                OnPropertyChanged(nameof(StatusColor));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(DiagnosisText));
                OnPropertyChanged(nameof(CanRetest));
            }
        }
    }

    public string Details { get; }

    private string? _crossCheckNote;
    public string? CrossCheckNote
    {
        get => _crossCheckNote;
        set
        {
            if (SetProperty(ref _crossCheckNote, value))
            {
                OnPropertyChanged(nameof(HasCrossCheckNote));
                OnPropertyChanged(nameof(DiagnosisText));
            }
        }
    }

    public bool HasCrossCheckNote => !string.IsNullOrWhiteSpace(CrossCheckNote);

    public string DiagnosisText =>
        !string.IsNullOrWhiteSpace(CrossCheckNote)
            ? $"{(string.IsNullOrWhiteSpace(Details) ? StatusText : Details)} — {CrossCheckNote}"
            : (string.IsNullOrWhiteSpace(Details) ? StatusText : Details);
    public string Icon { get; set; } = "\uE9D9";

    public string TargetPage => ResolveTargetPage(TestKey);
    public bool CanRetest => Status is TestStatus.Failed or TestStatus.Warning && !string.IsNullOrEmpty(TargetPage);
    public string RetestActionName => $"{TestName} — {L("Report.Retest")}";

    internal static string ResolveTargetPage(string testKey) => testKey switch
    {
        TestNames.Hardware or TestNames.RAM => NavigationPages.Hardware,
        TestNames.CPUBenchmark or TestNames.GPUBenchmark => NavigationPages.Benchmark,
        TestNames.Storage => NavigationPages.Storage,
        TestNames.Battery => NavigationPages.Battery,
        TestNames.Temperature => NavigationPages.Temperature,
        TestNames.AntiFake => NavigationPages.AntiFake,
        TestNames.DriverHealth => NavigationPages.DriverHealth,
        TestNames.StartupAudit => NavigationPages.StartupAudit,
        TestNames.Charger => NavigationPages.ChargerTest,
        TestNames.Bios => NavigationPages.BIOS,
        TestNames.GameCompat => NavigationPages.GameCompatibility,
        TestNames.Keyboard => NavigationPages.Keyboard,
        TestNames.Touchpad => NavigationPages.Touchpad,
        TestNames.Display => NavigationPages.Display,
        TestNames.Speaker => NavigationPages.Speaker,
        TestNames.Microphone => NavigationPages.Microphone,
        TestNames.Camera => NavigationPages.Camera,
        TestNames.USB => NavigationPages.USB,
        TestNames.WiFi or TestNames.Bluetooth => NavigationPages.Connectivity,
        TestNames.License => NavigationPages.License,
        TestNames.Physical => NavigationPages.Physical,
        _ => ""
    };

    public string StatusIcon => Status switch
    {
        TestStatus.Passed => "✓",
        TestStatus.Failed => "✗",
        TestStatus.Warning => "⚠",
        TestStatus.Running => "⟳",
        TestStatus.NotStarted => "○",
        _ => "○"
    };

    public string StatusColor => Status switch
    {
        TestStatus.Passed => "Success",
        TestStatus.Failed => "Error",
        TestStatus.Warning => "Warning",
        TestStatus.Running => "Info",
        _ => "TextMuted"
    };

    public string StatusText => Status switch
    {
        TestStatus.Passed => L("Status.Passed"),
        TestStatus.Failed => L("Status.Failed"),
        TestStatus.Warning => L("Status.Warning"),
        TestStatus.Running => L("Status.Testing"),
        TestStatus.NotStarted => L("Status.NotTested"),
        TestStatus.Skipped => L("Btn.Skip"),
        _ => "N/A"
    };

    public TestResultDisplay(string testName, TestStatus status, string details)
        : this(testName, testName, status, details)
    {
    }

    public TestResultDisplay(string testKey, string testName, TestStatus status, string details)
    {
        TestKey = testKey;
        _testName = testName;
        RawStatus = status;
        _status = status;
        Details = details;
    }

    public void RefreshLocalization(Func<string, string> localizer)
    {
        if (!string.IsNullOrEmpty(TestKey))
        {
            var localized = localizer(TestKey);
            if (!string.IsNullOrEmpty(localized) && localized != TestKey)
                TestName = localized;
        }
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(RetestActionName));
    }

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Details)
            ? $"{TestName} — {StatusText}"
            : $"{TestName} ({StatusText}): {Details}";
}

public record CrossCheckFindingDisplay(
    string RuleId,
    CrossTestFindingSeverity Severity,
    string Title,
    string Explanation,
    string BadgeText,
    string RootCauseCategory)
{
    public bool IsVerified => Severity == CrossTestFindingSeverity.Verified;
    public bool IsCorroboratedFailure => Severity == CrossTestFindingSeverity.CorroboratedFailure;
    public bool IsWarningLike => Severity is CrossTestFindingSeverity.RootCauseExplained or CrossTestFindingSeverity.Conflict;
}
