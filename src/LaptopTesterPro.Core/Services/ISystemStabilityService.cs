namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Analyzes Windows Event Logs to assess system stability.
/// </summary>
public interface ISystemStabilityService
{
    Task<StabilityReport> AnalyzeStabilityAsync(int daysToScan = 30, CancellationToken cancellationToken = default);
}
