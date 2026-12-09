// ============================================================================
// SmartThresholds.cs — Real-world SMART failure rate thresholds
//
// Data sourced from AnalogJ/scrutiny (MIT License)
// https://github.com/AnalogJ/scrutiny
//
// Original failure rate data derived from Backblaze hard drive statistics.
// Scrutiny is Copyright (c) 2020 Jason Kulatunga (AnalogJ), licensed under MIT.
//
// The observed threshold buckets map raw SMART attribute values to
// annual failure rates (AFR) based on millions of drive-years of data.
// ============================================================================

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Observed failure rate threshold for a specific value range of a SMART attribute.
/// </summary>
public record ObservedThreshold(long Low, long High, double AnnualFailureRate);

/// <summary>
/// Metadata for a SMART attribute including display info and real-world thresholds.
/// </summary>
public record SmartAttributeMetadata(
    int Id,
    string DisplayName,
    bool Critical,
    string Description,
    ObservedThreshold[]? Thresholds = null);

/// <summary>
/// Real-world SMART failure thresholds derived from Backblaze drive statistics
/// via the Scrutiny project (https://github.com/AnalogJ/scrutiny).
/// </summary>
public static class SmartThresholds
{
    /// <summary>
    /// ATA SMART attribute metadata with observed failure rate thresholds.
    /// Only attributes with meaningful Backblaze failure data are included.
    /// </summary>
    public static readonly Dictionary<int, SmartAttributeMetadata> AtaMetadata = new()
    {
        // ── ID 5: Reallocated Sectors Count ──────────────────────────────
        // Most critical indicator of drive health. Higher values = more bad sectors remapped.
        [5] = new(5, "Reallocated Sectors Count", Critical: true,
            "Count of reallocated sectors. A drive with any reallocations is significantly more likely to fail.",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0252),        // Healthy: 2.5% AFR
                new(1, 4, 0.0274),         // Early warning
                new(4, 16, 0.0750),        // Moderate concern
                new(16, 70, 0.2359),       // Elevated risk
                new(70, 260, 0.3619),      // High risk
                new(260, 1100, 0.5677),    // Very high risk
                new(1100, 4500, 1.5028),   // Critical
                new(4500, 17000, 2.0660),  // Imminent failure
                new(17000, 70000, 1.7755)  // End of life
            }),

        // ── ID 10: Spin Retry Count ──────────────────────────────────────
        [10] = new(10, "Spin Retry Count", Critical: true,
            "Count of retry of spin start attempts. Increase indicates mechanical problems.",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0546),
                new(1, 80, 0.5556)
            }),

        // ── ID 184: End-to-End Error ─────────────────────────────────────
        [184] = new(184, "End-to-End Error", Critical: true,
            "Parity errors in the data path to media via cache RAM.",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0),
                new(1, long.MaxValue, 1.0)
            }),

        // ── ID 187: Reported Uncorrectable Errors ────────────────────────
        [187] = new(187, "Reported Uncorrectable Errors", Critical: true,
            "Errors that could not be recovered using hardware ECC.",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0281),
                new(1, 1, 0.3388),
                new(1, 3, 0.2406),
                new(3, 6, 0.5014),
                new(6, 11, 0.3801),
                new(11, 20, 0.5346),
                new(20, 35, 0.8428),
                new(35, 65, 1.4429),
                new(65, 120, 1.6191)
            }),

        // ── ID 188: Command Timeout ──────────────────────────────────────
        [188] = new(188, "Command Timeout", Critical: true,
            "Count of aborted operations due to HDD timeout. Should normally be zero.",
            new ObservedThreshold[]
            {
                new(0, 100, 0.0249),
                new(100, 13_000_000_000, 0.1004),
                new(13_000_000_000, 26_000_000_000, 0.3340),
                new(26_000_000_000, 39_000_000_000, 0.3672),
                new(39_000_000_000, 52_000_000_000, 0.2985),
                new(52_000_000_000, 65_000_000_000, 0.2203)
            }),

        // ── ID 196: Reallocation Event Count ─────────────────────────────
        [196] = new(196, "Reallocation Event Count", Critical: true,
            "Count of remap operations (transferring data from bad sectors to spare area).",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0194),
                new(1, 1, 0.1176),
                new(1, 4, 0.1528),
                new(4, 16, 0.2867),
                new(16, 70, 0.5765),
                new(70, 260, 0.5831),
                new(260, 1100, 0.8653),
                new(1100, 4500, 0.8173),
                new(4500, 17000, 0.6832)
            }),

        // ── ID 197: Current Pending Sector Count ─────────────────────────
        [197] = new(197, "Current Pending Sector Count", Critical: true,
            "Sectors waiting to be remapped due to read errors. If remapping fails, data is lost.",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0210),
                new(1, 1, 0.5350),
                new(1, 4, 0.4062),
                new(4, 16, 0.7513),
                new(16, 70, 1.0700),
                new(70, 260, 1.5259),
                new(260, 1100, 1.8501),
                new(1100, 4500, 1.3547),
                new(4500, 17000, 1.1578)
            }),

        // ── ID 198: Offline Uncorrectable / Uncorrectable Sector Count ───
        [198] = new(198, "Uncorrectable Sector Count", Critical: true,
            "Total count of uncorrectable errors when reading/writing. Non-zero = data loss risk.",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0222),
                new(1, 1, 0.7510),
                new(1, 4, 0.4843),
                new(4, 16, 0.7480),
                new(16, 70, 0.9846),
                new(70, 260, 1.5190),
                new(260, 1100, 0.9498),
                new(1100, 4500, 0.8667),
                new(4500, 17000, 1.2336)
            }),

        // ── ID 199: UltraDMA CRC Error Count ─────────────────────────────
        [199] = new(199, "UltraDMA CRC Error Count", Critical: false,
            "Count of CRC errors during data transfer. Often indicates cable or connector issues.",
            new ObservedThreshold[]
            {
                new(0, 0, 0.0223),
                new(1, 100, 0.0550),
                new(100, 300, 0.0904),
                new(300, 600, 0.1355),
                new(600, 1500, 0.1462),
                new(1500, 3000, 0.2401),
                new(3000, 6000, 0.1785),
                new(6000, 12000, 0.0963),
                new(12000, 25000, 0.1502)
            })
    };

    /// <summary>
    /// Enriched display names for all common SMART attributes.
    /// Sourced from Scrutiny's comprehensive attribute database.
    /// </summary>
    public static readonly Dictionary<int, string> DisplayNames = new()
    {
        [1] = "Raw Read Error Rate",
        [2] = "Throughput Performance",
        [3] = "Spin-Up Time",
        [4] = "Start/Stop Count",
        [5] = "Reallocated Sectors Count",
        [7] = "Seek Error Rate",
        [8] = "Seek Time Performance",
        [9] = "Power-On Hours",
        [10] = "Spin Retry Count",
        [11] = "Calibration Retry Count",
        [12] = "Power Cycle Count",
        [13] = "Soft Read Error Rate",
        [22] = "Current Helium Level",
        [170] = "Available Reserved Space",
        [171] = "SSD Program Fail Count",
        [172] = "SSD Erase Fail Count",
        [173] = "SSD Wear Leveling Count",
        [174] = "Unexpected Power Loss Count",
        [175] = "Power Loss Protection Failure",
        [176] = "Erase Fail Count",
        [177] = "Wear Range Delta",
        [179] = "Used Reserved Block Count",
        [180] = "Unused Reserved Block Count",
        [181] = "Program Fail Count Total",
        [182] = "Erase Fail Count Total",
        [183] = "SATA Downshift Error Count",
        [184] = "End-to-End Error",
        [185] = "Head Stability",
        [186] = "Induced Op-Vibration Detection",
        [187] = "Reported Uncorrectable Errors",
        [188] = "Command Timeout",
        [189] = "High Fly Writes",
        [190] = "Airflow Temperature",
        [191] = "G-Sense Error Rate",
        [192] = "Power-Off Retract Count",
        [193] = "Load/Unload Cycle Count",
        [194] = "Temperature",
        [195] = "Hardware ECC Recovered",
        [196] = "Reallocation Event Count",
        [197] = "Current Pending Sector Count",
        [198] = "Uncorrectable Sector Count",
        [199] = "UltraDMA CRC Error Count",
        [200] = "Write Error Rate",
        [201] = "Soft Read Error Rate",
        [202] = "Percent Lifetime Remaining",
        [220] = "Disk Shift",
        [222] = "Loaded Hours",
        [223] = "Load/Unload Retry Count",
        [224] = "Load Friction",
        [226] = "Load-in Time",
        [231] = "SSD Life Left",
        [233] = "Media Wearout Indicator",
        [240] = "Head Flying Hours",
        [241] = "Total LBAs Written",
        [242] = "Total LBAs Read",
        [254] = "Free Fall Sensor"
    };

    /// <summary>
    /// Look up annual failure rate for a SMART attribute's raw value.
    /// Returns 0.0 if no threshold data is available.
    /// </summary>
    public static double GetAnnualFailureRate(int attributeId, long rawValue)
    {
        // Zero errors on failure-counter attributes always means 0.0 AFR
        // (including ID 10 Spin Retry Count and ID 184 End-to-End Error).
        if (rawValue <= 0)
            return 0.0;

        if (!AtaMetadata.TryGetValue(attributeId, out var meta) || meta.Thresholds is null || meta.Thresholds.Length == 0)
            return 0.0;

        if (rawValue < meta.Thresholds[0].Low)
            return 0.0;

        foreach (var t in meta.Thresholds)
        {
            if (rawValue >= t.Low && rawValue <= t.High)
                return t.AnnualFailureRate;
        }

        // Value exceeds all buckets — use the last bucket's rate
        return meta.Thresholds[^1].AnnualFailureRate;
    }

    /// <summary>
    /// Convert AFR to a human-readable risk level.
    /// Thresholds based on Backblaze industry data:
    ///   &lt; 5%  = Low (normal drive population baseline)
    ///   &lt; 20% = Moderate (elevated, worth monitoring)
    ///   &lt; 50% = High (significant failure risk)
    ///   ≥ 50% = Critical (replace drive soon)
    /// </summary>
    public static string GetRiskLevel(double annualFailureRate) => annualFailureRate switch
    {
        < 0.05 => "Low",
        < 0.20 => "Moderate",
        < 0.50 => "High",
        _ => "Critical"
    };
}
