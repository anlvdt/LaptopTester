namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Unified evaluation service for consistent scoring and verdict logic
/// across QuickTest and Full Report.
/// </summary>
public interface IEvaluationService
{
    /// <summary>
    /// Calculate score and verdict from test statuses.
    /// </summary>
    EvaluationResult Evaluate(Dictionary<string, string> testStatuses);
    
    /// <summary>
    /// Calculate running score during test execution.
    /// </summary>
    int CalculateRunningScore(Dictionary<string, string> testStatuses);
    
    /// <summary>
    /// Get verdict text based on score.
    /// </summary>
    string GetVerdict(int score, bool hasFailedTests, bool hasWarningTests, double completionRate = 100);
    
    /// <summary>
    /// Get verdict color based on score.
    /// </summary>
    string GetVerdictColor(int score, bool hasFailedTests, double completionRate = 100);
}

/// <summary>
/// Result of evaluation containing score, verdict, and deductions.
/// </summary>
public class EvaluationResult
{
    public int TotalScore { get; set; }
    public string Verdict { get; set; } = "";
    public string VerdictColor { get; set; } = VerdictBands.ColorGood;
    public List<EvaluationDeduction> Deductions { get; set; } = new();
    public bool HasFailedTests { get; set; }
    public bool HasWarningTests { get; set; }
    
    /// <summary>
    /// Percentage of tests that were actually run (not Pending/Skipped).
    /// </summary>
    public double CompletionRate { get; set; }
    
    /// <summary>
    /// Number of tests that were actually executed (Passed/Warning/Failed).
    /// </summary>
    public int TestedCount { get; set; }
}

/// <summary>
/// Represents a score deduction for a specific test.
/// </summary>
public class EvaluationDeduction
{
    public string TestName { get; set; } = "";
    public string Status { get; set; } = "";
    public int Points { get; set; }
    public string Reason { get; set; } = "";
}
