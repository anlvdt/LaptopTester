using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Scoring engine for Quick Test workflow.
/// </summary>
public interface IQuickTestScoreEngine
{
    QuickTestScore Calculate(Dictionary<string, string> testStatuses);
    List<ScoreDeduction> GetDeductions(Dictionary<string, string> testStatuses);
    int CalculateRunningScore(Dictionary<string, string> testStatuses);
}
