using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>Maps persisted history sessions to Quick Test report DTOs for reuse of report generators.</summary>
public static class TestSessionReportMapper
{
    public static QuickTestSession ToQuickTestSession(TestSession session)
    {
        var total = Math.Max(1, session.TotalTests);
        var score = (int)Math.Round(100.0 * session.PassedTests / total);
        var verdict = session.FailedTests > 0
            ? "Cần kiểm tra"
            : session.WarningTests > 0
                ? "Chấp nhận được"
                : "Tốt";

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
            Results = session.Results.Select(r => new QuickTestResultItem
            {
                TestName = r.TestName,
                Status = r.Status,
                Details = r.Details,
                MaxPoints = 0,
                EarnedPoints = 0
            }).ToList()
        };
    }
}
