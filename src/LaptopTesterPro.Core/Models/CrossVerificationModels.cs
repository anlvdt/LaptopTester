namespace LaptopTesterPro.Core.Models;

/// <summary>
/// Unified confidence level across per-test multi-source verification.
/// </summary>
public enum VerificationConfidence
{
    Unavailable = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Conflict = 4
}

/// <summary>
/// Single independent telemetry source reading used during per-test cross-verification.
/// </summary>
public record VerificationSourceReading(
    string SourceName,
    string Status,
    string ValueSummary,
    int Priority,
    bool IsDetailed,
    string? AnomalyNote = null);

/// <summary>
/// Reconciled per-test multi-source cross-verification result.
/// </summary>
public record CrossVerificationResult(
    string TestKey,
    VerificationConfidence Confidence,
    int AgreeingSourceCount,
    int TotalSourceCount,
    string Summary,
    string? ConflictWarning,
    bool DowngradedToNeedsVerification,
    IReadOnlyList<VerificationSourceReading> Sources);

/// <summary>
/// Severity category for cross-test consistency findings.
/// </summary>
public enum CrossTestFindingSeverity
{
    Verified = 0,
    RootCauseExplained = 1,
    Conflict = 2,
    CorroboratedFailure = 3
}

/// <summary>
/// One cross-test finding produced by <c>CrossTestVerificationEngine</c>.
/// </summary>
public record CrossTestFinding(
    string RuleId,
    CrossTestFindingSeverity Severity,
    IReadOnlyList<string> InvolvedTestKeys,
    string? AffectedTestKey,
    TestStatus? RecommendedStatus,
    string TitleKey,
    string ExplanationKey,
    IReadOnlyList<string> FormatArgs,
    string RootCauseCategory);

/// <summary>
/// Input snapshot of a single test result for cross-test verification.
/// </summary>
public record CrossTestSnapshot(
    string TestKey,
    TestStatus Status,
    string Details,
    CrossVerificationResult? SourceVerification = null);

/// <summary>
/// Aggregate report from evaluating all cross-test consistency rules.
/// </summary>
public record CrossTestVerificationReport(
    int RulesEvaluated,
    int VerifiedPairsCount,
    int RootCauseCount,
    int ConflictCount,
    int CorroboratedFailureCount,
    IReadOnlyList<CrossTestFinding> Findings,
    IReadOnlyDictionary<string, TestStatus> AdjustedStatuses,
    IReadOnlyDictionary<string, string> RootCauseNoteKeys);
