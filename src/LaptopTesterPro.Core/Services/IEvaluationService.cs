namespace LaptopTesterPro.Core.Services;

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
