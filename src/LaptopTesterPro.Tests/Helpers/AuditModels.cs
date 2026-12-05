namespace LaptopTesterPro.Tests.Helpers;

/// <summary>
/// Data models for codebase audit findings.
/// </summary>
public record AuditFinding(
    string Category,        // "CodeQuality", "MVVM", "Security", etc.
    string Severity,        // "Critical", "Warning", "Info"
    string File,            // Relative file path
    int? LineNumber,        // Optional line number
    string Description,     // What was found
    string Recommendation   // How to fix
);

public record AuditReport(
    DateTime AuditDate,
    string ProjectVersion,
    List<AuditFinding> Findings,
    Dictionary<string, int> Summary  // Category -> count
);

public record TestCoverageMap(
    string ServiceName,
    string? TestFileName,
    bool HasUnitTests,
    bool HasPropertyTests,
    int TestCount
);
