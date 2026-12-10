using CommunityToolkit.Mvvm.ComponentModel;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class HubTileStatus : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusColor))]
    [NotifyPropertyChangedFor(nameof(StatusBackground))]
    private TestStatus _status = TestStatus.NotStarted;

    [ObservableProperty]
    private string _statusText = "";

    public string StatusColor => Status switch
    {
        TestStatus.Passed => "Success",
        TestStatus.Warning => "Warning",
        TestStatus.Failed => "Error",
        TestStatus.Running => "Info",
        _ => "TextMuted"
    };

    public string StatusBackground => Status switch
    {
        TestStatus.Passed => "SuccessSubtle",
        TestStatus.Warning => "WarningSubtle",
        TestStatus.Failed => "ErrorSubtle",
        TestStatus.Running => "InfoSubtle",
        _ => "Surface"
    };

    public void Update(TestStatus status, string statusText)
    {
        Status = status;
        StatusText = statusText;
    }
}

public partial class HardwareHubViewModel : ObservableObject, IDisposable
{
    private readonly ILocalizationService _localization;
    private readonly TestResultsStore _resultsStore;
    private bool _disposed;

    // Localized labels - Page header
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _subtitle = "";

    // Overall completion summary
    [ObservableProperty] private int _testedCount;
    [ObservableProperty] private int _totalCount = 11;
    [ObservableProperty] private string _completionSummary = "";
    
    // Section headers
    [ObservableProperty] private string _systemInfoSection = "";
    [ObservableProperty] private string _perfAndTempSection = "";
    [ObservableProperty] private string _storageAndPowerSection = "";
    
    // Card titles
    [ObservableProperty] private string _hardwareTitle = "";
    [ObservableProperty] private string _hardwareDesc = "";
    [ObservableProperty] private string _antiFakeTitle = "";
    [ObservableProperty] private string _antiFakeDesc = "";
    [ObservableProperty] private string _biosTitle = "";
    [ObservableProperty] private string _biosDesc = "";
    [ObservableProperty] private string _benchmarkTitle = "";
    [ObservableProperty] private string _benchmarkDesc = "";
    [ObservableProperty] private string _tempTitle = "";
    [ObservableProperty] private string _tempDesc = "";
    [ObservableProperty] private string _gamingTitle = "";
    [ObservableProperty] private string _gamingDesc = "";
    [ObservableProperty] private string _storageTitle = "";
    [ObservableProperty] private string _storageDesc = "";
    [ObservableProperty] private string _batteryDesc = "";
    [ObservableProperty] private string _chargerTitle = "";
    [ObservableProperty] private string _chargerDesc = "";

    // Live tile statuses
    public HubTileStatus HardwareStatus { get; } = new();
    public HubTileStatus AntiFakeStatus { get; } = new();
    public HubTileStatus BiosStatus { get; } = new();
    public HubTileStatus DriverHealthStatus { get; } = new();
    public HubTileStatus StartupAuditStatus { get; } = new();
    public HubTileStatus BenchmarkStatus { get; } = new();
    public HubTileStatus TemperatureStatus { get; } = new();
    public HubTileStatus GameCompatStatus { get; } = new();
    public HubTileStatus StorageStatus { get; } = new();
    public HubTileStatus BatteryStatus { get; } = new();
    public HubTileStatus ChargerStatus { get; } = new();

    public HardwareHubViewModel(ILocalizationService localization)
        : this(localization, null)
    {
    }

    public HardwareHubViewModel(ILocalizationService localization, TestResultsStore? resultsStore)
    {
        _localization = localization;
        _resultsStore = resultsStore ?? TestResultsStore.Instance;

        _localization.LanguageChanged += OnLanguageChanged;
        _resultsStore.ResultsChanged += OnResultsChanged;

        UpdateLabels();
    }

    private void OnLanguageChanged()
    {
        if (_disposed) return;
        RunOnUi(UpdateLabels);
    }

    private void OnResultsChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        RunOnUi(RefreshStatuses);
    }

    private void RunOnUi(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => { if (!_disposed) action(); });
        }
        else
        {
            action();
        }
    }
    
    private void UpdateLabels()
    {
        if (_disposed) return;
        // Page header
        Title = _localization.Get("hardware.title");
        Subtitle = _localization.Get("hardware.subtitle");
        
        // Section headers
        SystemInfoSection = _localization.Get("hardwareHub.systemInfo");
        PerfAndTempSection = _localization.Get("hardwareHub.perfAndTemp");
        StorageAndPowerSection = _localization.Get("hardwareHub.storageAndPower");
        
        // Card titles and descriptions
        HardwareTitle = _localization.Get("hardwareHub.hardware");
        HardwareDesc = _localization.Get("hardwareHub.hardwareDesc");
        AntiFakeTitle = _localization.Get("hardwareHub.antiFake");
        AntiFakeDesc = _localization.Get("hardwareHub.antiFakeDesc");
        BiosTitle = _localization.Get("hardwareHub.bios");
        BiosDesc = _localization.Get("hardwareHub.biosDesc");
        BenchmarkTitle = _localization.Get("hardwareHub.benchmark");
        BenchmarkDesc = _localization.Get("hardwareHub.benchmarkDesc");
        TempTitle = _localization.Get("hardwareHub.temp");
        TempDesc = _localization.Get("hardwareHub.tempDesc");
        GamingTitle = _localization.Get("hardwareHub.gaming");
        GamingDesc = _localization.Get("hardwareHub.gamingDesc");
        StorageTitle = _localization.Get("hardwareHub.storage");
        StorageDesc = _localization.Get("hardwareHub.storageDesc");
        BatteryDesc = _localization.Get("hardwareHub.batteryDesc");
        ChargerTitle = _localization.Get("hardwareHub.charger");
        ChargerDesc = _localization.Get("hardwareHub.chargerDesc");

        RefreshStatuses();
    }

    public void RefreshStatuses()
    {
        if (_disposed) return;

        UpdateTile(HardwareStatus, AggregateStatuses(_resultsStore, TestNames.Hardware));
        UpdateTile(AntiFakeStatus, AggregateStatuses(_resultsStore, TestNames.AntiFake));
        UpdateTile(BiosStatus, AggregateStatuses(_resultsStore, TestNames.Bios));
        UpdateTile(DriverHealthStatus, AggregateStatuses(_resultsStore, TestNames.DriverHealth));
        UpdateTile(StartupAuditStatus, AggregateStatuses(_resultsStore, TestNames.StartupAudit));
        UpdateTile(BenchmarkStatus, AggregateStatuses(_resultsStore, TestNames.CPUBenchmark, TestNames.GPUBenchmark, TestNames.RAM));
        UpdateTile(TemperatureStatus, AggregateStatuses(_resultsStore, TestNames.Temperature));
        UpdateTile(GameCompatStatus, AggregateStatuses(_resultsStore, TestNames.GameCompat));
        UpdateTile(StorageStatus, AggregateStatuses(_resultsStore, TestNames.Storage));
        UpdateTile(BatteryStatus, AggregateStatuses(_resultsStore, TestNames.Battery));
        UpdateTile(ChargerStatus, AggregateStatuses(_resultsStore, TestNames.Charger));

        var tracked = new[]
        {
            HardwareStatus, AntiFakeStatus, BiosStatus, DriverHealthStatus, StartupAuditStatus,
            BenchmarkStatus, TemperatureStatus, GameCompatStatus, StorageStatus, BatteryStatus, ChargerStatus
        };
        TotalCount = tracked.Length;
        TestedCount = tracked.Count(IsTestedStatus);
        CompletionSummary = FormatTestedSummary(_localization, TestedCount, TotalCount);
    }

    private void UpdateTile(HubTileStatus tile, TestStatus status) =>
        tile.Update(status, ResolveStatusLabel(_localization, status));

    internal static bool IsTestedStatus(HubTileStatus tile) =>
        tile.Status is TestStatus.Passed or TestStatus.Warning or TestStatus.Failed;

    internal static TestStatus AggregateStatuses(TestResultsStore store, params string[] testNames)
    {
        var found = testNames
            .Select(store.GetResult)
            .Where(r => r != null)
            .Select(r => r!.Status)
            .ToList();

        if (found.Count == 0) return TestStatus.NotStarted;
        if (found.Contains(TestStatus.Failed)) return TestStatus.Failed;
        if (found.Contains(TestStatus.Warning)) return TestStatus.Warning;
        if (found.Contains(TestStatus.Running)) return TestStatus.Running;
        if (found.Contains(TestStatus.Passed)) return TestStatus.Passed;
        if (found.Contains(TestStatus.Skipped)) return TestStatus.Skipped;
        return TestStatus.NotStarted;
    }

    internal static string ResolveStatusLabel(ILocalizationService localization, TestStatus status)
    {
        var (primaryKey, fallbackKey, englishFallback) = status switch
        {
            TestStatus.Passed => ("Status.Passed", "status.passed", "Passed"),
            TestStatus.Warning => ("Status.Warning", "status.warning", "Warning"),
            TestStatus.Failed => ("Status.Failed", "status.failed", "Failed"),
            TestStatus.Running => ("Status.Testing", "status.testing", "Testing..."),
            TestStatus.Skipped => ("Status.Skipped", "status.skipped", "Skipped"),
            _ => ("Status.NotTested", "status.notTested", "Not tested")
        };

        var value = localization.Get(primaryKey);
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, primaryKey, StringComparison.Ordinal))
            return value;

        value = localization.Get(fallbackKey);
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, fallbackKey, StringComparison.Ordinal))
            return value;

        return englishFallback;
    }

    internal static string FormatTestedSummary(ILocalizationService localization, int tested, int total)
    {
        var fmt = localization.Get("hub.testedSummary");
        if (!string.IsNullOrWhiteSpace(fmt) && !string.Equals(fmt, "hub.testedSummary", StringComparison.Ordinal))
        {
            try { return string.Format(fmt, tested, total); }
            catch (FormatException) { /* fallback */ }
        }
        return $"{tested}/{total} tested";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        _resultsStore.ResultsChanged -= OnResultsChanged;
        GC.SuppressFinalize(this);
    }
}
