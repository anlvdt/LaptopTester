namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Single verdict table for Quick Test, Evaluation, Shop Checkout, and reports.
/// Callers exclude skipped/missing tests from the score denominator.
/// </summary>
public static class VerdictBands
{
    public const int ExcellentScore = 100;
    public const int GoodMin = 80;
    public const int FairMin = 60;
    public const int PoorMin = 40;
    public const int CriticalScoreCeiling = PoorMin - 1; // 39 — critical failure numeric ceiling
    public const int PoorScoreCeiling = FairMin - 1;     // 59 — poor/moderate floor ceiling
    public const double InsufficientCompletionPercent = 50;

    public const string ColorGood = "#16A34A";
    public const string ColorFair = "#C9862A";
    public const string ColorBad = "#DC5A5A";
    public const string ColorInsufficient = "#6B7280";

    // Report-only text tokens (P3-20): the screen colors above are 3.0–3.7:1 on white, below
    // WCAG AA (4.5:1) for 18px bold verdict text. These darker shades are all ≥ 4.9:1.
    public const string ReportColorGood = "#15803D";
    public const string ReportColorFair = "#A16207";
    public const string ReportColorBad = "#B91C1C";
    public const string ReportColorWarnAccent = "#B45309";

    /// <summary>Map a screen verdict/status color to its AA-contrast report equivalent (others unchanged).</summary>
    public static string ToReportTextColor(string? hex) => (hex ?? "").ToUpperInvariant() switch
    {
        "#16A34A" => ReportColorGood,
        "#C9862A" => ReportColorFair,
        "#DC5A5A" or "#EF4444" => ReportColorBad,
        "#F59E0B" => ReportColorWarnAccent,
        _ => hex ?? ""
    };

    public static readonly HashSet<string> CriticalTestIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hardware", "Storage", "Battery", "Keyboard", "AntiFake", "Anti-Fake"
    };

    private static readonly string[] CriticalNameTokens =
    {
        "Hardware", "Storage", "Battery", "Keyboard",
        "Pin", "Ổ Cứng", "O Cung", "Bàn Phím", "Ban Phim",
        "Phần Cứng", "Phan Cung", "Anti-Fake", "AntiFake", "Chống Giả"
    };

    /// <summary>
    /// Critical tests whose failure is a replaceable-part problem (battery), not a deal-breaker.
    /// They still count as "must test" for completeness, but a failure caps the score at
    /// <see cref="FixableMajorScoreCeiling"/> (Fair / Yellow) instead of forcing "Do Not Buy".
    /// Same policy as Shop Checkout and Guided Check.
    /// </summary>
    public static readonly HashSet<string> FixableMajorTestIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Battery"
    };

    private static readonly string[] FixableMajorNameTokens = { "Battery", "Pin" };

    /// <summary>Score ceiling when a fixable major part (battery) failed: Fair band, never Good.</summary>
    public const int FixableMajorScoreCeiling = 74;

    public static bool IsCriticalTestId(string? testId) =>
        !string.IsNullOrEmpty(testId) && CriticalTestIds.Contains(testId);

    public static bool IsCriticalTestName(string? testName)
    {
        if (string.IsNullOrWhiteSpace(testName)) return false;
        if (IsCriticalTestId(testName)) return true;
        return CriticalNameTokens.Any(t => testName.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsFixableMajorTestName(string? testName)
    {
        if (string.IsNullOrWhiteSpace(testName)) return false;
        if (FixableMajorTestIds.Contains(testName)) return true;
        return FixableMajorNameTokens.Any(t => testName.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A failure of this test means "Do Not Buy" (critical and not a replaceable part).</summary>
    public static bool IsDealBreakerTestName(string? testName) =>
        IsCriticalTestName(testName) && !IsFixableMajorTestName(testName);

    private static bool IsFailedStatus(string? status) =>
        string.Equals(EvaluationService.NormalizeStatus(status), "Failed", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when a deal-breaker test (Hardware/Storage/Keyboard/Anti-Fake) failed. Battery is excluded.</summary>
    public static bool HasFailedCritical(IEnumerable<KeyValuePair<string, string>> statuses) =>
        statuses.Any(kv => IsFailedStatus(kv.Value)
                           && IsCriticalTestId(kv.Key)
                           && !FixableMajorTestIds.Contains(kv.Key));

    public static bool HasFailedFixableMajor(IEnumerable<KeyValuePair<string, string>> statuses) =>
        statuses.Any(kv => IsFailedStatus(kv.Value) && FixableMajorTestIds.Contains(kv.Key));

    /// <summary>
    /// Single score policy: deal-breaker failure caps at 39; fixable-part failure caps at 74.
    /// </summary>
    public static int ApplyVerdictCaps(int rawScore, bool hasFailedCritical, bool hasFailedFixableMajor)
    {
        var capped = ApplyCriticalFloorCap(rawScore, hasFailedCritical);
        return hasFailedFixableMajor ? Math.Min(capped, FixableMajorScoreCeiling) : capped;
    }

    public static string GetVerdictKey(
        int score,
        bool hasFailedCritical,
        bool hasWarningTests,
        double completionRate = 100,
        bool hasFailedFixableMajor = false)
    {
        if (completionRate < InsufficientCompletionPercent)
            return "evaluation.verdictInsufficientData";
        if (hasFailedCritical)
            return "evaluation.verdictDoNotBuy";
        if (hasFailedFixableMajor)
            score = Math.Min(score, FixableMajorScoreCeiling);
        return score switch
        {
            ExcellentScore => "evaluation.verdictExcellent",
            >= GoodMin when hasWarningTests => "evaluation.verdictGoodWarning",
            >= GoodMin => "evaluation.verdictGood",
            >= FairMin => "evaluation.verdictFair",
            >= PoorMin => "evaluation.verdictConsider",
            _ => "evaluation.verdictDoNotBuy"
        };
    }

    public static string GetColorHex(int score, bool hasFailedCritical, double completionRate = 100,
        bool hasFailedFixableMajor = false)
    {
        if (completionRate < InsufficientCompletionPercent) return ColorInsufficient;
        if (hasFailedCritical) return ColorBad;
        if (hasFailedFixableMajor)
            score = Math.Min(score, FixableMajorScoreCeiling);
        return score switch
        {
            >= GoodMin => ColorGood,
            >= PoorMin => ColorFair,
            _ => ColorBad
        };
    }

    public static string GetBand(int score) => score switch
    {
        >= GoodMin => "Healthy",
        >= FairMin => "Fair",
        >= PoorMin => "Poor",
        _ => "Critical"
    };

    public static string GetBrushKey(string band) => band switch
    {
        "Healthy" or "Good" => "Success",
        "Fair" => "WarningLight",
        "Poor" => "Warning",
        "Critical" or "Error" => "Error",
        _ => "TextPrimary"
    };

    public static int WeightedScore(int earnedPoints, int testedMaxPoints)
    {
        if (testedMaxPoints <= 0) return 0;
        return Math.Clamp((int)Math.Round(earnedPoints * 100.0 / testedMaxPoints), 0, 100);
    }

    /// <summary>
    /// Equal-weight score from status counts, with the same rules as <see cref="WeightedScore"/>:
    /// Passed = full credit, Warning = half, Failed = none, Skipped/not run excluded.
    /// </summary>
    public static int ScoreFromCounts(int passed, int warning, int failed)
    {
        passed = Math.Max(0, passed); warning = Math.Max(0, warning); failed = Math.Max(0, failed);
        return WeightedScore(2 * passed + warning, 2 * (passed + warning + failed));
    }

    public static string EvaluateBatteryHealthStatus(double healthPercent)
    {
        if (double.IsNaN(healthPercent) || healthPercent <= 0)
            return "Warning";
        if (healthPercent >= 80)
            return "Passed";
        if (healthPercent >= 60)
            return "Warning";
        return "Failed";
    }

    public static string EvaluateStorageHealthStatus(int healthPercent, string? status = null)
    {
        if (IsStorageConflictStatus(status))
            return "Warning";
        if (IsStorageUnavailableStatus(status, healthPercent))
            return "Warning";
        if (IsStorageCriticalStatus(status) || healthPercent < 50)
            return "Failed";
        if (healthPercent >= 80)
            return "Passed";
        return "Warning";
    }

    public static bool IsStorageConflictStatus(string? status) =>
        !string.IsNullOrWhiteSpace(status) &&
        (status.Equals("Needs Verification", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("Conflict", StringComparison.OrdinalIgnoreCase));

    public static bool IsStorageUnavailableStatus(string? status, int healthPercent)
    {
        if (IsStorageConflictStatus(status))
            return false;
        if (string.Equals(status, "Unavailable", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Cannot read", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Unknown", StringComparison.OrdinalIgnoreCase))
            return true;

        return healthPercent <= 0 && !IsStorageCriticalStatus(status);
    }

    public static bool IsStorageCriticalStatus(string? status) =>
        !string.IsNullOrWhiteSpace(status) &&
        (status.Equals("Unhealthy", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("Critical", StringComparison.OrdinalIgnoreCase) ||
         status.Equals("Bad", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Enforces a numeric score ceiling when a critical module failure occurs,
    /// ensuring high weighted averages never conceal fatal hardware defects.
    /// </summary>
    public static int ApplyCriticalFloorCap(int rawScore, bool hasCriticalFailure, bool hasPoorFloor = false)
    {
        var clamped = Math.Clamp(rawScore, 0, 100);
        if (hasCriticalFailure)
            return Math.Min(clamped, CriticalScoreCeiling);
        if (hasPoorFloor)
            return Math.Min(clamped, PoorScoreCeiling);
        return clamped;
    }
}
