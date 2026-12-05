using System.Text.Json;
using System.Diagnostics;

namespace LaptopTesterPro.Core.Services;

public interface ITestHistoryService
{
    List<TestSession> GetAllSessions();
    TestSession? GetSession(string sessionId);
    void SaveSession(TestSession session);
    void DeleteSession(string sessionId);
    List<TestSession> GetSessionsForComparison(int count = 5);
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
}

public class TestResultItem
{
    public string TestName { get; set; } = "";
    public string Status { get; set; } = ""; // Passed, Warning, Failed
    public string Details { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public Dictionary<string, string> Metrics { get; set; } = new();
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
    private readonly string _historyFolder;
    private readonly IUsageMetricsService? _usageMetrics;
    private List<TestSession>? _cachedSessions;

    public TestHistoryService(IUsageMetricsService? usageMetrics = null)
    {
        _usageMetrics = usageMetrics;
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _historyFolder = Path.Combine(appData, "LaptopTesterPro", "History");
        Directory.CreateDirectory(_historyFolder);
    }

    public List<TestSession> GetAllSessions()
    {
        if (_cachedSessions != null) return _cachedSessions;

        var sessions = new List<TestSession>();
        try
        {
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
            _cachedSessions = sessions.OrderByDescending(s => s.Date).ToList();
        }
        catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] GetAllSessions error: {ex.Message}"); }
        
        return _cachedSessions ?? new List<TestSession>();
    }

    public TestSession? GetSession(string sessionId)
    {
        return GetAllSessions().FirstOrDefault(s => s.Id == sessionId);
    }

    public void SaveSession(TestSession session)
    {
        try
        {
            var filePath = Path.Combine(_historyFolder, $"{session.Id}.json");
            var json = JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
            _cachedSessions = null; // Invalidate cache
            _usageMetrics?.TrackTestSession(session.Id);
        }
        catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] SaveSession failed: {ex.Message}"); }
    }

    public void DeleteSession(string sessionId)
    {
        try
        {
            var filePath = Path.Combine(_historyFolder, $"{sessionId}.json");
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                _cachedSessions = null; // Invalidate cache
            }
        }
        catch (Exception ex) { Debug.WriteLine($"[TestHistoryService] DeleteSession failed: {ex.Message}"); }
    }

    public List<TestSession> GetSessionsForComparison(int count = 5)
    {
        return GetAllSessions().Take(count).ToList();
    }
}
