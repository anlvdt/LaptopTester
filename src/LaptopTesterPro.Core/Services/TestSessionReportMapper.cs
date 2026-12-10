using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>Maps persisted history sessions to Quick Test report DTOs for reuse of report generators.</summary>
public static class TestSessionReportMapper
{
    public static QuickTestSession ToQuickTestSession(TestSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var results = session.Results ?? new List<TestResultItem>();
        var mappedResults = results.Select(r =>
        {
            var normalized = EvaluationService.NormalizeStatus(r.Status);
            var maxPoints = EvaluationService.TestPoints.TryGetValue(r.TestName, out var pts) ? pts : 10;
            var earnedPoints = normalized switch
            {
                "Passed" => maxPoints,
                "Warning" => maxPoints / 2,
                _ => 0
            };

            return new QuickTestResultItem
            {
                TestName = r.TestName,
                Status = normalized,
                Details = r.Details,
                MaxPoints = maxPoints,
                EarnedPoints = earnedPoints
            };
        }).ToList();

        int score;
        string verdict;
        var deductions = new List<ScoreDeduction>();

        var hasQuickTestEntries = results.Any(r => EvaluationService.TestPoints.ContainsKey(r.TestName));
        if (hasQuickTestEntries && results.Count >= Math.Max(1, session.TotalTests))
        {
            var statusMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in mappedResults)
                statusMap[item.TestName] = item.Status;

            var scoreResult = new QuickTestScoreEngine().Calculate(statusMap);
            score = scoreResult.TotalScore;
            verdict = scoreResult.Verdict;
            deductions = scoreResult.Deductions;
        }
        else
        {
            var total = session.TotalTests > 0 ? session.TotalTests : results.Count;
            int passedCount = session.PassedTests, warningCount = session.WarningTests, failedCount = session.FailedTests;
            if (passedCount + warningCount + failedCount == 0 && results.Count > 0)
            {
                passedCount = results.Count(r => EvaluationService.NormalizeStatus(r.Status) == "Passed");
                warningCount = results.Count(r => EvaluationService.NormalizeStatus(r.Status) == "Warning");
                failedCount = results.Count(r => EvaluationService.NormalizeStatus(r.Status) == "Failed");
            }
            // Same rule as the live screens: Warning = half credit, Skipped excluded (P2-11).
            score = VerdictBands.ScoreFromCounts(passedCount, warningCount, failedCount);

            var testedCount = session.PassedTests + session.FailedTests + session.WarningTests;
            if (testedCount == 0 && results.Count > 0)
            {
                testedCount = results.Count(r => EvaluationService.NormalizeStatus(r.Status) is "Passed" or "Warning" or "Failed");
            }
            var completionRate = total > 0 ? (double)testedCount / total * 100 : 0;
            var hasFailedCritical = results.Any(r =>
                EvaluationService.NormalizeStatus(r.Status) == "Failed" &&
                VerdictBands.IsDealBreakerTestName(r.TestName));
            var hasFailedFixableMajor = results.Any(r =>
                EvaluationService.NormalizeStatus(r.Status) == "Failed" &&
                VerdictBands.IsFixableMajorTestName(r.TestName));
            var hasWarning = session.WarningTests > 0 ||
                results.Any(r => EvaluationService.NormalizeStatus(r.Status) == "Warning");

            verdict = VerdictBands.GetVerdictKey(score, hasFailedCritical, hasWarning, completionRate, hasFailedFixableMajor);
        }

        return new QuickTestSession
        {
            Date = session.Date,
            MachineName = session.MachineName,
            MachineModel = string.IsNullOrWhiteSpace(session.MachineModel)
                ? session.Hardware.Model
                : session.MachineModel,
            Hardware = session.Hardware,
            Score = score,
            Verdict = verdict,
            Results = mappedResults,
            Deductions = deductions
        };
    }
}
