using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Core.Models;

/// <summary>
/// Quick Test session data for report generation.
/// Contains only results from Quick Test (9 tests).
/// </summary>
public class QuickTestSession
{
    public DateTime Date { get; set; } = DateTime.Now;
    public string MachineName { get; set; } = Environment.MachineName;
    public string MachineModel { get; set; } = "";
    public HardwareSummary Hardware { get; set; } = new();
    public List<QuickTestResultItem> Results { get; set; } = new();
    public int Score { get; set; }
    public string Verdict { get; set; } = "";
    public List<ScoreDeduction>? Deductions { get; set; }
}

/// <summary>
/// Individual Quick Test result with points.
/// Named QuickTestResultItem to avoid conflict with UI.Services.QuickTestResult.
/// </summary>
public class QuickTestResultItem
{
    public string TestName { get; set; } = "";
    public string Status { get; set; } = "Pending"; // Passed, Warning, Failed, Skipped
    public string Details { get; set; } = "";
    public int MaxPoints { get; set; }
    public int EarnedPoints { get; set; }

    public override string ToString() => $"{TestName}: {Status} ({EarnedPoints}/{MaxPoints})";
}

/// <summary>
/// Quick Test score result with verdict and deductions.
/// </summary>
public class QuickTestScore
{
    public int TotalScore { get; set; }
    public string Verdict { get; set; } = "";
    public string VerdictColor { get; set; } = "#16A34A";
    public List<ScoreDeduction> Deductions { get; set; } = new();
}

/// <summary>
/// Score deduction detail for a single test.
/// </summary>
public class ScoreDeduction
{
    public string TestName { get; set; } = "";
    public string Status { get; set; } = "";
    public int MaxPoints { get; set; }
    public int PointsDeducted { get; set; }
    public string Reason { get; set; } = "";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Reason)
            ? $"{TestName} (-{PointsDeducted})"
            : $"{TestName} (-{PointsDeducted}): {Reason}";
}
