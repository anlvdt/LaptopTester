namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Unified evaluation service implementing consistent scoring logic.
/// Combines the best of QuickTestScoreEngine and ReportService evaluation.
/// </summary>
public class EvaluationService : IEvaluationService
{
    /// <summary>
    /// Point values for each test category.
    /// Total: 100 points.
    /// </summary>
    public static readonly Dictionary<string, int> TestPoints = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hardware"] = 15,    // CPU, RAM, GPU detection
        ["Storage"] = 15,     // Storage health (SMART)
        ["Battery"] = 15,     // Battery health
        ["Display"] = 10,     // Display quality
        ["Keyboard"] = 10,    // Keyboard functionality
        ["Touchpad"] = 10,    // Touchpad functionality
        ["Speaker"] = 10,     // Speaker quality
        ["Microphone"] = 8,   // Microphone functionality
        ["Camera"] = 7        // Camera functionality
    };

    internal static string NormalizeStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return "Pending";
        var trimmed = status.Trim();
        if (trimmed.Equals("Passed", StringComparison.OrdinalIgnoreCase)) return "Passed";
        if (trimmed.Equals("Warning", StringComparison.OrdinalIgnoreCase)) return "Warning";
        if (trimmed.Equals("Failed", StringComparison.OrdinalIgnoreCase)) return "Failed";
        if (trimmed.Equals("Skipped", StringComparison.OrdinalIgnoreCase)) return "Skipped";
        if (trimmed.Equals("Pending", StringComparison.OrdinalIgnoreCase)) return "Pending";
        return trimmed;
    }

    public EvaluationResult Evaluate(Dictionary<string, string> testStatuses)
    {
        var result = new EvaluationResult { TotalScore = 100 };
        int testedCount = 0;
        int earnedPoints = 0;
        int testedMaxPoints = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        foreach (var (testName, rawStatus) in testStatuses)
        {
            if (!TestPoints.TryGetValue(testName, out var maxPoints) || !seen.Add(testName)) continue;
            var status = NormalizeStatus(rawStatus);
            
            switch (status)
            {
                case "Failed":
                    testedCount++;
                    testedMaxPoints += maxPoints;
                    // Earned 0 for this test
                    result.HasFailedTests = true;
                    result.Deductions.Add(new EvaluationDeduction
                    {
                        TestName = testName,
                        Status = status,
                        Points = -maxPoints,
                        Reason = "evaluation.failed"
                    });
                    break;
                    
                case "Warning":
                    testedCount++;
                    testedMaxPoints += maxPoints;
                    var earned = maxPoints / 2;
                    earnedPoints += earned;
                    result.HasWarningTests = true;
                    result.Deductions.Add(new EvaluationDeduction
                    {
                        TestName = testName,
                        Status = status,
                        Points = -(maxPoints - earned),
                        Reason = "evaluation.warning"
                    });
                    break;
                
                case "Passed":
                    testedCount++;
                    testedMaxPoints += maxPoints;
                    earnedPoints += maxPoints;
                    break;
                    
                case "Skipped":
                    // Skipped tests are excluded from scoring denominator
                    result.Deductions.Add(new EvaluationDeduction
                    {
                        TestName = testName,
                        Status = status,
                        Points = 0,
                        Reason = "evaluation.skipped"
                    });
                    break;
            }
        }
        
        // Track completion metrics against total Quick Test categories (9)
        result.TestedCount = testedCount;
        result.CompletionRate = TestPoints.Count > 0 ? (double)testedCount / TestPoints.Count * 100 : 0;
        
        // Proportional scoring: score = (earned / tested) × 100
        // If no tests were run, score is 0
        result.TotalScore = VerdictBands.WeightedScore(earnedPoints, testedMaxPoints);
        var hasFailedCritical = VerdictBands.HasFailedCritical(testStatuses);
        var hasFailedFixableMajor = VerdictBands.HasFailedFixableMajor(testStatuses);
        // TotalScore stays the raw weighted points; the verdict applies the shared caps
        // (deal-breaker → Do Not Buy, failed battery → at most Fair).
        result.Verdict = VerdictBands.GetVerdictKey(
            result.TotalScore, hasFailedCritical, result.HasWarningTests, result.CompletionRate, hasFailedFixableMajor);
        result.VerdictColor = VerdictBands.GetColorHex(
            result.TotalScore, hasFailedCritical, result.CompletionRate, hasFailedFixableMajor);
        
        return result;
    }

    public int CalculateRunningScore(Dictionary<string, string> testStatuses)
    {
        int earnedPoints = 0;
        int testedMaxPoints = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        foreach (var (testName, rawStatus) in testStatuses)
        {
            if (!TestPoints.TryGetValue(testName, out var maxPoints) || !seen.Add(testName))
                continue;

            var status = NormalizeStatus(rawStatus);
            if (status is "Pending" or "Skipped")
                continue;
            
            testedMaxPoints += maxPoints;
            switch (status)
            {
                case "Passed":
                    earnedPoints += maxPoints;
                    break;
                case "Warning":
                    earnedPoints += maxPoints / 2;
                    break;
                // Failed: earned 0
            }
        }
        
        // Proportional scoring — consistent with Evaluate()
        return testedMaxPoints > 0
            ? VerdictBands.WeightedScore(earnedPoints, testedMaxPoints)
            : 100; // No tests completed yet → show 100
    }

    /// <summary>
    /// Unified verdict — delegates to <see cref="VerdictBands"/>.
    /// <paramref name="hasFailedTests"/> is treated as a failed *critical* test
    /// (battery / storage / keyboard / hardware / anti-fake).
    /// </summary>
    public string GetVerdict(int score, bool hasFailedTests, bool hasWarningTests, double completionRate = 100) =>
        GetVerdictCore(score, hasFailedTests, hasWarningTests, completionRate);

    public static string GetVerdictCore(
        int score,
        bool hasFailedCritical,
        bool hasWarningTests,
        double completionRate = 100) =>
        VerdictBands.GetVerdictKey(score, hasFailedCritical, hasWarningTests, completionRate);

    public string GetVerdictColor(int score, bool hasFailedTests, double completionRate = 100) =>
        GetVerdictColorCore(score, hasFailedTests, completionRate);

    public static string GetVerdictColorCore(int score, bool hasFailedCritical, double completionRate = 100) =>
        VerdictBands.GetColorHex(score, hasFailedCritical, completionRate);

    public static int ApplyCriticalFloorCap(int score, bool hasFailedCritical, bool hasPoorFloor = false) =>
        VerdictBands.ApplyCriticalFloorCap(score, hasFailedCritical, hasPoorFloor);
}
