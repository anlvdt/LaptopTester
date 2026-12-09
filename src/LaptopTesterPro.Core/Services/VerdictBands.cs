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

    public static bool IsCriticalTestId(string? testId) =>
        !string.IsNullOrEmpty(testId) && CriticalTestIds.Contains(testId);

    public static bool IsCriticalTestName(string? testName)
    {
        if (string.IsNullOrWhiteSpace(testName)) return false;
        if (IsCriticalTestId(testName)) return true;
        return CriticalNameTokens.Any(t => testName.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    public static bool HasFailedCritical(IEnumerable<KeyValuePair<string, string>> statuses) =>
        statuses.Any(kv =>
            string.Equals(EvaluationService.NormalizeStatus(kv.Value), "Failed", StringComparison.OrdinalIgnoreCase)
            && IsCriticalTestId(kv.Key));

    public static string GetVerdictKey(
        int score,
        bool hasFailedCritical,
        bool hasWarningTests,
        double completionRate = 100)
    {
        if (completionRate < InsufficientCompletionPercent)
            return "evaluation.verdictInsufficientData";
        if (hasFailedCritical)
            return "evaluation.verdictDoNotBuy";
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

    public static string GetColorHex(int score, bool hasFailedCritical, double completionRate = 100)
    {
        if (completionRate < InsufficientCompletionPercent) return ColorInsufficient;
        if (hasFailedCritical) return ColorBad;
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
        if (IsStorageUnavailableStatus(status, healthPercent))
            return "Warning";
        if (IsStorageCriticalStatus(status) || healthPercent < 50)
            return "Failed";
        if (healthPercent >= 80)
            return "Passed";
        return "Warning";
    }

    public static bool IsStorageUnavailableStatus(string? status, int healthPercent)
    {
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
