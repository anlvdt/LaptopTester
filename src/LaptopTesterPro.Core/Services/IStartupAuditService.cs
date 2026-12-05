namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Read-only scan of common Windows autostart locations (registry Run/RunOnce + Startup folders).
/// </summary>
public interface IStartupAuditService
{
    /// <summary>
    /// Enumerate startup entries and produce a simple health score / risk hints for shop workflows.
    /// Does not modify the system.
    /// </summary>
    Task<StartupAuditReport> AnalyzeAsync(CancellationToken cancellationToken = default);
}

public enum StartupRiskHint
{
    Unknown = 0,
    Low = 1,
    Medium = 2
}

public enum StartupLocationKind
{
    Unknown = 0,
    HkcuRun = 1,
    HkcuRunOnce = 2,
    HklmRun = 3,
    HklmRunOnce = 4,
    HklmRunWow64 = 5,
    HklmRunOnceWow64 = 6,
    UserStartupFolder = 7,
    CommonStartupFolder = 8,
    ScheduledTask = 9,
    WindowsService = 10
}

public record StartupAuditItem(
    string Name,
    string Command,
    StartupLocationKind Location,
    string LocationLabel,
    StartupRiskHint RiskHint,
    string RiskReason
);

public record StartupAuditReport(
    int TotalItems,
    int MediumRiskCount,
    int LowRiskCount,
    int UnknownRiskCount,
    int HealthScore,
    string Verdict,
    IReadOnlyList<StartupAuditItem> Items,
    DateTime ScannedAt,
    string? Error
)
{
    public static StartupAuditReport Empty(string? error = null) => new(
        TotalItems: 0,
        MediumRiskCount: 0,
        LowRiskCount: 0,
        UnknownRiskCount: 0,
        HealthScore: 0,
        Verdict: error is null ? "Unknown" : "Error",
        Items: Array.Empty<StartupAuditItem>(),
        ScannedAt: DateTime.Now,
        Error: error
    );
}
