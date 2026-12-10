namespace LaptopTesterPro.Core.Models;

public enum SpoofingRisk
{
    None,
    Low,
    Medium,
    High,
    Critical
}

/// <summary>
/// Trust level for hardware data sources
/// </summary>
public enum TrustLevel
{
    /// <summary>Hardware-level data, very difficult to fake (CPUID instruction, physical inspection)</summary>
    Hardware,
    /// <summary>Hard to fake, requires specialized tools (BIOS/SMBIOS - DMIEdit, RW-Everything)</summary>
    High,
    /// <summary>Can be faked with admin rights and special tools</summary>
    Medium,
    /// <summary>Can be easily faked with software (registry edits)</summary>
    Low
}

public record SpoofingIndicator(
    string Component,
    string Issue,
    string ExpectedValue,
    string ActualValue,
    SpoofingRisk Risk
)
{
    public override string ToString() => $"{Component}: {Issue} ({Risk})";
}

public record SourceComparison(
    string Component,
    string WmiValue,
    string RegistryValue,
    bool IsMatched,
    TrustLevel TrustLevel = TrustLevel.Medium,
    string TrustNote = ""
)
{
    /// <summary>
    /// Display text for trust level
    /// </summary>
    public string TrustLevelDisplay => TrustLevel switch
    {
        TrustLevel.Hardware => "🔒 Hardware",
        TrustLevel.High => "🛡️ High",
        TrustLevel.Medium => "⚠️ Medium",
        TrustLevel.Low => "⚡ Low",
        _ => "?"
    };

    /// <summary>
    /// Color for trust level indicator
    /// </summary>
    public string TrustLevelColor => TrustLevel switch
    {
        TrustLevel.Hardware => "#10B981", // Green
        TrustLevel.High => "#3B82F6",     // Blue
        TrustLevel.Medium => "#F59E0B",   // Yellow
        TrustLevel.Low => "#EF4444",      // Red
        _ => "#6B7280"
    };

    public override string ToString()
    {
        var matchText = IsMatched ? "OK" : "Mismatch";
        return $"{Component}: {WmiValue} | {RegistryValue} ({matchText}, {TrustLevelDisplay})";
    }
}

public record AntiFakeReport(
    bool IsSuspicious,
    SpoofingRisk OverallRisk,
    List<SpoofingIndicator> Indicators,
    List<string> DetectedSpoofingSoftware,
    List<SourceComparison> SourceComparisons,
    DateTime ScanTime
)
{
    /// <summary>
    /// Running inside a VM (P3-14): hardware readings are virtual, so the results are not valid
    /// for judging a physical purchase. This is not evidence of spoofing and never raises the risk.
    /// </summary>
    public bool IsVirtualMachine { get; init; }
}
