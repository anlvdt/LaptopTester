using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Scoring engine for Quick Test.
/// Delegates to EvaluationService.TestPoints for consistent weights.
/// Maximum score: 100 points.
/// </summary>
public class QuickTestScoreEngine : IQuickTestScoreEngine
{
    /// <summary>
    /// Single source of truth for test weights — delegates to EvaluationService.
    /// </summary>
    public static Dictionary<string, int> TestPoints => EvaluationService.TestPoints;

    /// <summary>
    /// Calculate Quick Test score from test statuses.
    /// </summary>
    /// <param name="testStatuses">Dictionary of test name to status (Passed, Warning, Failed, Skipped)</param>
    /// <returns>QuickTestScore with total score, verdict, and deductions</returns>
    public QuickTestScore Calculate(Dictionary<string, string> testStatuses)
    {
        var evaluated = new EvaluationService().Evaluate(testStatuses);
        return new QuickTestScore
        {
            TotalScore = evaluated.TotalScore,
            Verdict = evaluated.Verdict,
            VerdictColor = evaluated.VerdictColor,
            Deductions = GetDeductions(testStatuses)
        };
    }

    /// <summary>
    /// Get verdict text based on score.
    /// Delegates to the shared verdict table in EvaluationService.
    /// Returns localization keys that should be resolved by the consumer.
    /// </summary>
    public string GetVerdict(int score) => GetVerdict(score, false, false);

    /// <summary>
    /// Get verdict text based on score and test results.
    /// Returns localization keys.
    /// </summary>
    public string GetVerdict(int score, bool hasFailedTests, bool hasWarningTests) =>
        EvaluationService.GetVerdictCore(score, hasFailedTests, hasWarningTests);


    /// <summary>
    /// Get verdict color based on score.
    /// </summary>
    public string GetVerdictColor(int score) => GetVerdictColor(score, false);

    /// <summary>
    /// Get verdict color based on score and failed tests.
    /// </summary>
    public string GetVerdictColor(int score, bool hasFailedTests) =>
        EvaluationService.GetVerdictColorCore(score, hasFailedTests);

    public static int ApplyCriticalFloorCap(int score, bool hasFailedCritical) =>
        VerdictBands.ApplyCriticalFloorCap(score, hasFailedCritical);

    /// <summary>
    /// Calculate point deductions for each test.
    /// Passed = 0 deduction, Warning = 50% deduction, Failed = 100% deduction, Skipped = 0 (no penalty)
    /// </summary>
    public List<ScoreDeduction> GetDeductions(Dictionary<string, string> testStatuses)
    {
        var deductions = new List<ScoreDeduction>();

        foreach (var (testName, maxPoints) in TestPoints)
        {
            if (!TryGetStatusIgnoreCase(testStatuses, testName, out var rawStatus))
                rawStatus = "Skipped";

            var status = EvaluationService.NormalizeStatus(rawStatus);
            var earned = status switch
            {
                "Passed" => maxPoints,
                "Skipped" or "Pending" => maxPoints,
                "Warning" => maxPoints / 2,
                _ => 0        // Failed or unknown
            };
            var deduction = maxPoints - earned;

            if (deduction > 0)
            {
                deductions.Add(new ScoreDeduction
                {
                    TestName = testName,
                    Status = status,
                    MaxPoints = maxPoints,
                    PointsDeducted = deduction,
                    Reason = GetDeductionReason(testName, status, deduction)
                });
            }
        }

        return deductions;
    }

    private static bool TryGetStatusIgnoreCase(Dictionary<string, string> testStatuses, string testName, out string? status)
    {
        if (testStatuses.TryGetValue(testName, out status))
            return true;
        foreach (var kv in testStatuses)
        {
            if (string.Equals(kv.Key, testName, StringComparison.OrdinalIgnoreCase))
            {
                status = kv.Value;
                return true;
            }
        }
        status = null;
        return false;
    }

    /// <summary>
    /// Calculate running score after N tests completed.
    /// </summary>
    public int CalculateRunningScore(Dictionary<string, string> testStatuses) =>
        new EvaluationService().CalculateRunningScore(testStatuses);

    private static string GetDeductionReason(string testName, string status, int deduction)
    {
        // Return a localization-friendly key format
        // The consumer should resolve "evaluation.testName.{testName}" for the localized name
        return EvaluationService.NormalizeStatus(status) switch
        {
            "Warning" => $"evaluation.deduction.warning|{testName}|{deduction}",
            "Failed" => $"evaluation.deduction.failed|{testName}|{deduction}",
            "Skipped" => $"evaluation.deduction.skipped|{testName}|{deduction}",
            _ => $"evaluation.deduction.other|{testName}|{deduction}"
        };
    }
}
