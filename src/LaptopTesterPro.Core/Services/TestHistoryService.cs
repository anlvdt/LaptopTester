using System.Text.Json;
using System.Text.Json.Serialization;
using System.Diagnostics;

namespace LaptopTesterPro.Core.Services;

public interface ITestHistoryService
{
    List<TestSession> GetAllSessions();
    TestSession? GetSession(string sessionId);
    void SaveSession(TestSession session);
    void DeleteSession(string sessionId);
    List<TestSession> GetSessionsForComparison(int count = 5);
    event EventHandler? HistoryChanged { add { } remove { } }
    void ClearAllSessions() { }
}

public class TestSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DateTime Date { get; set; } = DateTime.Now;
    public string MachineName { get; set; } = Environment.MachineName;
    public string MachineModel { get; set; } = "";
    public string WorkflowType { get; set; } = "";
    /// <summary>
    /// Source type for display: "Quick Test", "Workflow", "Manual"
    /// </summary>
    public string SourceType { get; set; } = "Manual";
    public int TotalTests { get; set; }
    public int PassedTests { get; set; }
    public int WarningTests { get; set; }
    public int FailedTests { get; set; }
    public List<TestResultItem> Results { get; set; } = new();
    public HardwareSummary Hardware { get; set; } = new();

    /// <summary>
    /// Visual card severity aligned with VerdictBands: a replaceable-part failure
    /// (battery alone) surfaces "Warning" instead of alarmist red "Error".
    /// </summary>
    [JsonIgnore]
    public string CardSeverity
    {
        get
        {
            if (FailedTests > 0)
            {
                if (Results.Count == 0) return "Error";
                var failedResults = Results
                    .Where(r => string.Equals(EvaluationService.NormalizeStatus(r.Status), "Failed", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (failedResults.Count == 0) return "Error";

                var hasDealBreaker = failedResults.Any(r => VerdictBands.IsDealBreakerTestName(r.TestName));
                var hasNonFixable = failedResults.Any(r => !VerdictBands.IsFixableMajorTestName(r.TestName));
                var tested = PassedTests + WarningTests + FailedTests;
                var passRate = tested > 0 ? (double)PassedTests / tested * 100.0 : 0.0;
                return (hasDealBreaker || (hasNonFixable && passRate < VerdictBands.PoorMin)) ? "Error" : "Warning";
            }

            return WarningTests > 0 ? "Warning" : "Normal";
        }
    }

    [JsonIgnore]
    public string AutomationLabel
    {
        get
        {
            var host = string.IsNullOrWhiteSpace(MachineModel)
                ? MachineName
                : $"{MachineName} ({MachineModel})";
            var source = string.IsNullOrWhiteSpace(SourceType) ? "" : $" · {SourceType}";
            var shortId = !string.IsNullOrEmpty(Id) && Id.Length >= 4 ? $" #{Id[..4]}" : "";
            return $"{host}{source} — {Date:yyyy-MM-dd HH:mm:ss} ({PassedTests}/{TotalTests}){shortId}";
        }
    }

    public override string ToString() => AutomationLabel;
}

public class TestResultItem
{
    public string TestName { get; set; } = "";
    public string Status { get; set; } = ""; // Passed, Warning, Failed
    public string Details { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public Dictionary<string, string> Metrics { get; set; } = new();

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Details) ? $"{TestName}: {Status}" : $"{TestName}: {Status} — {Details}";
}

public class HardwareSummary
{
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public string CPU { get; set; } = "";
    public string GPU { get; set; } = "";
    public string RAM { get; set; } = "";
    public string Storage { get; set; } = "";
    public string StorageType { get; set; } = "";
    public string Display { get; set; } = "";
    public string Battery { get; set; } = "";
    public string OS { get; set; } = "";
}

public class TestHistoryService : ITestHistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _historyFolder;
    private readonly IUsageMetricsService? _usageMetrics;
    private readonly object _cacheLock = new();
    private List<TestSession>? _cachedSessions;

    public event EventHandler? HistoryChanged;

    public TestHistoryService(IUsageMetricsService? usageMetrics = null, IAppDataPathResolver? pathResolver = null)
    {
        _usageMetrics = usageMetrics;
        var resolver = pathResolver ?? AppDataPathResolver.Current;
        _historyFolder = resolver.GetHistoryDirectory();
        if (!string.IsNullOrEmpty(_historyFolder))
            AppDataPathResolver.TryCreateDirectory(_historyFolder);
    }

    private string? GetSessionFilePath(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(_historyFolder)) return null;
        if (sessionId.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || sessionId.Contains("..", StringComparison.Ordinal))
            return null;

        var fileName = Path.GetFileName(sessionId);
        if (string.IsNullOrWhiteSpace(fileName) || !string.Equals(fileName, sessionId, StringComparison.Ordinal))
            return null;

        foreach (var invalidChar in Path.GetInvalidFileNameChars())
        {
            if (fileName.Contains(invalidChar))
                return null;
        }

        var rootFull = Path.GetFullPath(_historyFolder);
        if (!rootFull.EndsWith(Path.DirectorySeparatorChar))
            rootFull += Path.DirectorySeparatorChar;

        var candidate = Path.GetFullPath(Path.Combine(rootFull, $"{fileName}.json"));
        return candidate.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) ? candidate : null;
    }

    public List<TestSession> GetAllSessions()
    {
        lock (_cacheLock)
        {
            if (_cachedSessions != null)
                return new List<TestSession>(_cachedSessions);
        }

        if (string.IsNullOrEmpty(_historyFolder))
            return new List<TestSession>();

        var sessions = new List<TestSession>();
        try
        {
            if (!Directory.Exists(_historyFolder))
                AppDataPathResolver.TryCreateDirectory(_historyFolder);

            if (!Directory.Exists(_historyFolder))
                return new List<TestSession>();

            var files = Directory.GetFiles(_historyFolder, "*.json");
            foreach (var file in files)
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var session = JsonSerializer.Deserialize<TestSession>(json);
                    if (session != null) sessions.Add(session);
                }
                catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] Skip invalid file: {ex.Message}"); }
            }

            var ordered = sessions.OrderByDescending(s => s.Date).ToList();
            lock (_cacheLock)
            {
                _cachedSessions = ordered;
                return new List<TestSession>(_cachedSessions);
            }
        }
        catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] GetAllSessions error: {ex.Message}"); }

        return new List<TestSession>();
    }

    public TestSession? GetSession(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return null;

        // Fast direct filename lookup ({sessionId}.json) before scanning all files
        var directPath = GetSessionFilePath(sessionId);
        if (directPath != null && File.Exists(directPath))
        {
            try
            {
                var json = File.ReadAllText(directPath);
                var session = JsonSerializer.Deserialize<TestSession>(json);
                if (session != null)
                    return session;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[TestHistoryService] Direct GetSession read failed: {ex.Message}");
            }
        }

        return GetAllSessions().FirstOrDefault(s => s.Id == sessionId);
    }

    public void SaveSession(TestSession session)
    {
        if (session == null) return;
        try
        {
            var filePath = GetSessionFilePath(session.Id);
            if (filePath == null)
            {
                Debug.WriteLine($"[TestHistoryService] Rejected unsafe or read-only sessionId: {session.Id}");
                return;
            }

            if (!AppDataPathResolver.TryCreateDirectory(_historyFolder))
                return;

            var json = JsonSerializer.Serialize(session, JsonOptions);
            var tempPath = filePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, filePath, overwrite: true);
            lock (_cacheLock)
            {
                _cachedSessions = null; // Invalidate cache
            }
            _usageMetrics?.TrackTestSession(session.Id);
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] SaveSession failed: {ex.Message}"); }
    }

    public void DeleteSession(string sessionId)
    {
        try
        {
            var filePath = GetSessionFilePath(sessionId);
            if (filePath == null) return;

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                lock (_cacheLock)
                {
                    _cachedSessions = null; // Invalidate cache
                }
                HistoryChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] DeleteSession failed: {ex.Message}"); }
    }

    public void ClearAllSessions()
    {
        try
        {
            if (!string.IsNullOrEmpty(_historyFolder) && Directory.Exists(_historyFolder))
            {
                foreach (var file in Directory.GetFiles(_historyFolder, "*.json"))
                {
                    try { File.Delete(file); }
                    catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] ClearAllSessions delete failed: {ex.Message}"); }
                }
            }
        }
        catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] ClearAllSessions error: {ex.Message}"); }
        finally
        {
            lock (_cacheLock)
            {
                _cachedSessions = null;
            }
            HistoryChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public List<TestSession> GetSessionsForComparison(int count = 5)
    {
        return GetAllSessions().Take(count).ToList();
    }
}
