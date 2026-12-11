using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public enum CompareDiffKind
{
    Unchanged,
    Improved,
    Regressed,
    Changed
}

public partial class CompareViewModel : ObservableObject
{
    private static readonly Lazy<LocalizationService> FallbackLocalization = new(() => new LocalizationService());
    private readonly ILocalizationService? _localization;

    [ObservableProperty]
    private ObservableCollection<TestSession> _sessions = new();

    [ObservableProperty]
    private ObservableCollection<CompareRow> _compareRows = new();

    [ObservableProperty]
    private bool _hasSessions;

    [ObservableProperty]
    private int _improvedCount;

    [ObservableProperty]
    private int _regressedCount;

    [ObservableProperty]
    private int _changedCount;

    [ObservableProperty]
    private int _unchangedCount;

    public bool HasDiffSummary => ImprovedCount + RegressedCount + ChangedCount > 0;

    public string ImprovedLabel => L("compare.improved", "Improved");
    public string RegressedLabel => L("compare.regressed", "Regressed");
    public string ChangedLabel => L("compare.changed", "Changed");

    public CompareViewModel(ILocalizationService? localization = null)
    {
        _localization = localization ?? TryResolveLocalization();
        LoadCompareData();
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

    private string L(string key, string fallback)
    {
        var loc = _localization ?? FallbackLocalization.Value;
        var val = loc.Get(key);
        if (!string.IsNullOrWhiteSpace(val) && !string.Equals(val, key, StringComparison.Ordinal))
            return val;

        if (Application.Current?.Resources[key] is string xamlVal && !string.IsNullOrWhiteSpace(xamlVal))
            return xamlVal;

        return fallback;
    }

    public static string ResolveTestDisplayName(string rawName, ILocalizationService? localization)
    {
        if (string.IsNullOrWhiteSpace(rawName))
            return rawName ?? "";

        var loc = localization ?? TryResolveLocalization();
        if (loc != null)
        {
            var translated = loc.Get(rawName);
            if (!string.IsNullOrWhiteSpace(translated) &&
                !string.Equals(translated, rawName, StringComparison.Ordinal))
            {
                return translated;
            }
        }

        var fallbackKey = rawName switch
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
        if (fallbackKey != null && loc != null)
        {
            var fb = loc.Get(fallbackKey);
            if (!string.IsNullOrWhiteSpace(fb) &&
                !string.Equals(fb, fallbackKey, StringComparison.Ordinal))
            {
                return fb;
            }
        }

        if (rawName.StartsWith("testName.", StringComparison.OrdinalIgnoreCase))
        {
            var builtIn = FallbackLocalization.Value.Get(rawName);
            if (!string.IsNullOrWhiteSpace(builtIn) &&
                !string.Equals(builtIn, rawName, StringComparison.Ordinal))
            {
                return builtIn;
            }
        }

        return rawName switch
        {
            TestNames.DriverHealth => "Driver Health",
            TestNames.StartupAudit => "Startup Audit",
            TestNames.License => "Windows License",
            TestNames.Physical => "Physical Inspection",
            TestNames.Charger => "Charger & Power",
            TestNames.Bios => "BIOS / UEFI",
            TestNames.GameCompat => "Game Compatibility",
            _ => rawName
        };
    }

    internal static string NormalizeTestKey(string? rawName)
    {
        var trimmed = (rawName ?? "").Trim();
        if (trimmed.Length == 0) return "";
        return trimmed.ToLowerInvariant() switch
        {
            "hardware" or "testname.hardware" => TestNames.Hardware,
            "anti-fake" or "antifake" or "testname.antifake" => TestNames.AntiFake,
            "driver health" or "driverhealth" or "drivers" or "testname.driverhealth" => TestNames.DriverHealth,
            "startup audit" or "startupaudit" or "startup" or "testname.startupaudit" => TestNames.StartupAudit,
            "battery" or "battery health" or "testname.battery" => TestNames.Battery,
            "storage" or "testname.storage" => TestNames.Storage,
            "keyboard" or "testname.keyboard" => TestNames.Keyboard,
            "touchpad" or "testname.touchpad" => TestNames.Touchpad,
            "display" or "screen" or "testname.display" => TestNames.Display,
            "speaker" or "audio" or "testname.speaker" => TestNames.Speaker,
            "microphone" or "mic" or "testname.microphone" => TestNames.Microphone,
            "camera" or "webcam" or "testname.camera" => TestNames.Camera,
            "usb" or "testname.usb" => TestNames.USB,
            "wifi" or "wi-fi" or "testname.wifi" => TestNames.WiFi,
            "bluetooth" or "testname.bluetooth" => TestNames.Bluetooth,
            "ram" or "memory" or "testname.ram" => TestNames.RAM,
            "cpu" or "cpu benchmark" or "cpubenchmark" or "testname.cpubenchmark" => TestNames.CPUBenchmark,
            "gpu" or "gpu benchmark" or "gpubenchmark" or "testname.gpubenchmark" => TestNames.GPUBenchmark,
            "temperature" or "thermal" or "testname.temperature" => TestNames.Temperature,
            "license" or "windows license" or "testname.license" => TestNames.License,
            "physical" or "physical inspection" or "testname.physical" => TestNames.Physical,
            "charger" or "charger & power" or "testname.charger" => TestNames.Charger,
            "bios" or "bios / uefi" or "testname.bios" => TestNames.Bios,
            "gamecompat" or "game compatibility" or "testname.gamecompat" => TestNames.GameCompat,
            _ => trimmed
        };
    }

    [RelayCommand]
    public void Refresh() => LoadCompareData();

    private void LoadCompareData()
    {
        Sessions.Clear();
        CompareRows.Clear();
        ImprovedCount = 0;
        RegressedCount = 0;
        ChangedCount = 0;
        UnchangedCount = 0;

        foreach (var session in CompareData.Sessions)
        {
            Sessions.Add(session);
        }

        HasSessions = Sessions.Count >= 2;
        if (!HasSessions)
        {
            OnPropertyChanged(nameof(HasDiffSummary));
            return;
        }

        var distinctTests = new List<(string CanonicalKey, string FirstRawName)>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var result in Sessions.SelectMany(s => s.Results))
        {
            var canonical = NormalizeTestKey(result.TestName);
            if (seenKeys.Add(canonical))
            {
                distinctTests.Add((canonical, result.TestName));
            }
        }

        foreach (var entry in distinctTests)
        {
            var displaySource = _localization != null ? entry.CanonicalKey : entry.FirstRawName;
            var row = new CompareRow { TestName = ResolveTestDisplayName(displaySource, _localization) };
            var timeline = new List<(DateTime Date, int Index, CompareResult CompareEntry)>();

            for (int i = 0; i < Sessions.Count; i++)
            {
                var session = Sessions[i];
                var result = session.Results.FirstOrDefault(r =>
                    string.Equals(NormalizeTestKey(r.TestName), entry.CanonicalKey, StringComparison.OrdinalIgnoreCase));
                var compareResult = new CompareResult
                {
                    SessionId = session.Id,
                    Status = result?.Status ?? "N/A",
                    Details = result?.Details ?? ""
                };
                row.Results.Add(compareResult);
                timeline.Add((session.Date, i, compareResult));
            }

            row.DiffKind = ClassifyDiff(timeline);
            row.DiffLabel = ResolveDiffLabel(row.DiffKind);

            switch (row.DiffKind)
            {
                case CompareDiffKind.Improved: ImprovedCount++; break;
                case CompareDiffKind.Regressed: RegressedCount++; break;
                case CompareDiffKind.Changed: ChangedCount++; break;
                default: UnchangedCount++; break;
            }

            CompareRows.Add(row);
        }

        OnPropertyChanged(nameof(HasDiffSummary));
        OnPropertyChanged(nameof(ImprovedLabel));
        OnPropertyChanged(nameof(RegressedLabel));
        OnPropertyChanged(nameof(ChangedLabel));
    }

    internal static CompareDiffKind ClassifyDiff(IReadOnlyList<(DateTime Date, int Index, CompareResult CompareEntry)> entries)
    {
        if (entries.Count < 2) return CompareDiffKind.Unchanged;

        var ordered = entries
            .OrderBy(e => e.Date)
            .ThenBy(e => e.Index)
            .Select(e => e.CompareEntry)
            .ToList();

        var baseline = ordered[0];
        var latest = ordered[^1];

        var baselineRank = GetStatusRank(baseline.Status);
        var latestRank = GetStatusRank(latest.Status);

        if (baselineRank.HasValue && latestRank.HasValue)
        {
            if (latestRank.Value > baselineRank.Value)
                return CompareDiffKind.Improved;
            if (latestRank.Value < baselineRank.Value)
                return CompareDiffKind.Regressed;
        }

        var firstStatus = (baseline.Status ?? "").Trim();
        var anyStatusChanged = ordered.Any(r =>
            !string.Equals((r.Status ?? "").Trim(), firstStatus, StringComparison.OrdinalIgnoreCase));
        if (anyStatusChanged)
            return CompareDiffKind.Changed;

        var firstDetails = (baseline.Details ?? "").Trim();
        var anyDetailsChanged = ordered.Any(r =>
            !string.Equals((r.Details ?? "").Trim(), firstDetails, StringComparison.OrdinalIgnoreCase));
        return anyDetailsChanged ? CompareDiffKind.Changed : CompareDiffKind.Unchanged;
    }

    private static int? GetStatusRank(string? status) => (status ?? "").Trim().ToLowerInvariant() switch
    {
        "passed" or "ok" => 3,
        "warning" => 2,
        "failed" or "error" => 1,
        _ => null
    };

    private string ResolveDiffLabel(CompareDiffKind kind) => kind switch
    {
        CompareDiffKind.Improved => L("compare.improved", "Improved"),
        CompareDiffKind.Regressed => L("compare.regressed", "Regressed"),
        CompareDiffKind.Changed => L("compare.changed", "Changed"),
        _ => L("compare.unchanged", "Unchanged")
    };

    [RelayCommand]
    private void GoBack()
    {
        var mainWindow = Application.Current?.MainWindow;
        if (mainWindow?.DataContext is MainViewModel mainVm)
        {
            mainVm.GoBackCommand.Execute(null);
        }
    }
}

public class CompareRow
{
    public string TestName { get; set; } = "";
    public CompareDiffKind DiffKind { get; set; } = CompareDiffKind.Unchanged;
    public string DiffLabel { get; set; } = "";
    public bool HasDiff => DiffKind != CompareDiffKind.Unchanged;
    public ObservableCollection<CompareResult> Results { get; set; } = new();

    public override string ToString() => TestName;
}

public class CompareResult
{
    public string SessionId { get; set; } = "";
    public string Status { get; set; } = "";
    public string Details { get; set; } = "";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Details) ? Status : $"{Status}: {Details}";
}
