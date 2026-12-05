namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Scans PnP devices for driver problems (read-only WMI).
/// </summary>
public interface IDriverHealthService
{
    /// <summary>
    /// Query all PnP entities and report devices with ConfigManagerErrorCode != 0,
    /// plus a simple health score for shop / buyer workflows.
    /// </summary>
    Task<DriverHealthReport> AnalyzeAsync(CancellationToken cancellationToken = default);
}
