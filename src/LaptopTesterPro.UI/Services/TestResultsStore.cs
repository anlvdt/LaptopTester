using CommunityToolkit.Mvvm.ComponentModel;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using System.Collections.Concurrent;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Source of test results for filtering and isolation
/// </summary>
public enum TestSource
{
    /// <summary>Quick Test Wizard (9 basic tests)</summary>
    QuickTest,
    /// <summary>Full workflow tests</summary>
    Workflow,
    /// <summary>Manual individual tests</summary>
    Manual
}

/// <summary>
/// Singleton store để lưu trữ và chia sẻ kết quả test giữa các ViewModels
/// </summary>
public partial class TestResultsStore : ObservableObject
{
    private static TestResultsStore? _instance;
    public static TestResultsStore Instance => _instance ??= new TestResultsStore();

    private readonly ConcurrentDictionary<string, TestResultEntry> _results = new();
    private readonly object _contextLock = new();
    private CrossTestContext _context = new();

    public event EventHandler<TestResultEntry>? ResultUpdated;
    public event EventHandler? ResultsCleared;
    public event EventHandler? ResultsChanged;

    private TestResultsStore() { }

    /// <summary>
    /// Cập nhật kết quả test (backward compatible - defaults to Manual source)
    /// </summary>
    public void UpdateResult(string testName, TestStatus status, string details)
    {
        UpdateResult(testName, status, details, TestSource.Manual, null);
    }

    /// <summary>
    /// Cập nhật kết quả test với source tagging
    /// </summary>
    public void UpdateResult(string testName, TestStatus status, string details, TestSource source)
    {
        UpdateResult(testName, status, details, source, null);
    }

    /// <summary>
    /// Cập nhật kết quả test kèm dữ liệu kiểm chứng đa nguồn (Tier 2).
    /// </summary>
    public void UpdateResult(
        string testName,
        TestStatus status,
        string details,
        TestSource source,
        CrossVerificationResult? crossVerification)
    {
        var entry = new TestResultEntry(testName, status, details, DateTime.Now, source, crossVerification);
        _results[testName] = entry;
        ResultUpdated?.Invoke(this, entry);
        ResultsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Cập nhật ngữ cảnh phần cứng/telemetry dùng cho kiểm chéo liên bài test (Tier 1).
    /// </summary>
    public void UpdateContext(Action<CrossTestContext> updater)
    {
        if (updater == null) return;
        lock (_contextLock)
        {
            updater(_context);
        }
    }

    /// <summary>
    /// Lấy bản sao an toàn của ngữ cảnh kiểm chéo hiện tại.
    /// </summary>
    public CrossTestContext GetContextSnapshot()
    {
        lock (_contextLock)
        {
            return _context.Clone();
        }
    }

    /// <summary>
    /// Đánh giá toàn bộ 12 quy tắc kiểm chéo liên bài test (CT-01..CT-12).
    /// </summary>
    public CrossTestVerificationReport EvaluateCrossChecks(IEnumerable<CrossTestSnapshot>? overrideSnapshots = null)
    {
        var snapshots = overrideSnapshots ?? _results.Values.Select(v =>
            new CrossTestSnapshot(v.TestName, v.Status, v.Details, v.CrossVerification));
        return LaptopTesterPro.Core.Services.CrossTestVerificationEngine.Evaluate(snapshots, GetContextSnapshot());
    }

    /// <summary>
    /// Lấy kết quả test theo tên
    /// </summary>
    public TestResultEntry? GetResult(string testName)
    {
        return _results.TryGetValue(testName, out var entry) ? entry : null;
    }

    /// <summary>
    /// Lấy tất cả kết quả
    /// </summary>
    public IReadOnlyDictionary<string, TestResultEntry> GetAllResults()
    {
        return _results;
    }

    /// <summary>
    /// Lấy kết quả theo source (QuickTest, Workflow, Manual)
    /// </summary>
    public IReadOnlyDictionary<string, TestResultEntry> GetResultsBySource(TestSource source)
    {
        return _results.Where(kvp => kvp.Value.Source == source)
                       .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
    }

    /// <summary>
    /// Xóa tất cả kết quả
    /// </summary>
    public void ClearAll()
    {
        _results.Clear();
        lock (_contextLock)
        {
            _context = new CrossTestContext();
        }
        ResultsCleared?.Invoke(this, EventArgs.Empty);
        ResultsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Kiểm tra xem test đã được chạy chưa
    /// </summary>
    public bool HasResult(string testName)
    {
        return _results.ContainsKey(testName);
    }
}

public record TestResultEntry(
    string TestName,
    TestStatus Status,
    string Details,
    DateTime Timestamp,
    TestSource Source = TestSource.Manual,
    CrossVerificationResult? CrossVerification = null
)
{
    public DateTime TimestampUtc => Timestamp.Kind == DateTimeKind.Utc ? Timestamp : Timestamp.ToUniversalTime();
    public DateTime LastUpdatedUtc => TimestampUtc;
}

/// <summary>
/// Tên các test chuẩn để đồng bộ giữa các ViewModels
/// Sử dụng localization keys - cần gọi LocalizationService.Get() để lấy text hiển thị
/// </summary>
public static class TestNames
{
    // Localization keys for test names
    public const string Hardware = "testName.hardware";
    public const string AntiFake = "testName.antiFake";
    public const string Keyboard = "testName.keyboard";
    public const string Touchpad = "testName.touchpad";
    public const string Display = "testName.display";
    public const string Speaker = "testName.speaker";
    public const string Microphone = "testName.microphone";
    public const string Camera = "testName.camera";
    public const string USB = "testName.usb";
    public const string WiFi = "testName.wifi";
    public const string Bluetooth = "testName.bluetooth";
    public const string Storage = "testName.storage";
    public const string RAM = "testName.ram";
    public const string CPUBenchmark = "testName.cpuBenchmark";
    public const string GPUBenchmark = "testName.gpuBenchmark";
    public const string Temperature = "testName.temperature";
    public const string Battery = "testName.battery";

    // v4.1.0 extended inspection/diagnostic modules
    public const string DriverHealth = "testName.driverHealth";
    public const string StartupAudit = "testName.startupAudit";
    public const string License = "testName.license";
    public const string Physical = "testName.physical";
    public const string Charger = "testName.charger";
    public const string Bios = "testName.bios";
    public const string GameCompat = "testName.gameCompat";

    public static readonly IReadOnlyList<string> ExtendedTestNames = new[]
    {
        DriverHealth,
        StartupAudit,
        License,
        Physical,
        Charger,
        Bios,
        GameCompat
    };
}
