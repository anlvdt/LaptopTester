using System.Management;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace LaptopTesterPro.Core.Services;

public partial class SmartDataService
{
    /// Calculate overall health score based on SMART attributes.
    /// CrystalDiskInfo-style penalties + Backblaze/Scrutiny AFR clamps
    /// (<see cref="SmartThresholds"/>) for critical raw attributes.
    /// </summary>
    internal static void CalculateHealthScore(SmartData data)
    {
        bool hasAttributeData = data.HasSmartData ||
                                data.SmartAttributes.Count > 0 ||
                                data.PredictFailure ||
                                data.Temperature > 0 ||
                                data.PowerOnHours > 0 ||
                                data.PowerCycleCount > 0 ||
                                data.TotalBytesWritten > 0 ||
                                data.TotalBytesRead > 0 ||
                                data.PercentageUsed > 0 ||
                                data.UnsafeShutdowns > 0 ||
                                data.MediaErrors > 0;
        bool wmiUnhealthy = string.Equals(data.WmiHealthStatus, "Unhealthy", StringComparison.OrdinalIgnoreCase);
        bool wmiWarning = string.Equals(data.WmiHealthStatus, "Warning", StringComparison.OrdinalIgnoreCase);

        // Never fabricate 100% / Good when 0 attributes were read
        if (!hasAttributeData && !wmiUnhealthy && !wmiWarning)
        {
            data.HealthPercent = 0;
            data.HealthStatus = "Unavailable";
            return;
        }

        // Start with 100% health
        int health = 100;
        
        // CrystalDiskInfo-style linear penalties
        if (data.ReallocatedSectors > 0)
            health -= Math.Min(50, data.ReallocatedSectors * 5);
        if (data.PendingSectors > 0)
            health -= Math.Min(30, data.PendingSectors * 3);
        if (data.UncorrectableSectors > 0)
            health -= Math.Min(40, data.UncorrectableSectors * 4);
        if (data.ReallocationEventCount > 0)
            health -= Math.Min(20, data.ReallocationEventCount * 2);

        // Backblaze/Scrutiny AFR clamps (may be stricter than linear for mid-range raw values)
        health = ApplyAfrClamp(health, 5, data.ReallocatedSectors);
        health = ApplyAfrClamp(health, 197, data.PendingSectors);
        health = ApplyAfrClamp(health, 198, data.UncorrectableSectors);
        health = ApplyAfrClamp(health, 196, data.ReallocationEventCount);
        health = ApplyAfrClamp(health, 10, data.SpinRetryCount);
        if (data.SmartAttributes.TryGetValue(187, out var reportedUncorr))
            health = ApplyAfrClamp(health, 187, reportedUncorr.RawValue);
        if (data.SmartAttributes.TryGetValue(188, out var cmdTimeout))
            health = ApplyAfrClamp(health, 188, cmdTimeout.RawValue & 0xFFFF);
        if (data.SmartAttributes.TryGetValue(184, out var e2e) && (e2e.RawValue > 0 || e2e.IsBelowThreshold))
            health = Math.Min(health, 20);

        // SATA SSD wear attributes (177, 202, 231, 233): normalized remaining life clamped [0..100]
        if (!data.IsNVMe)
        {
            foreach (byte wearId in new byte[] { 177, 202, 231, 233 })
            {
                if (!data.SmartAttributes.TryGetValue(wearId, out var wearAttr))
                    continue;
                if (wearAttr.Current == 0 && wearAttr.Worst == 0 && !(wearId == 202 && wearAttr.RawValue is > 0 and <= 100))
                    continue;

                int remaining = Math.Clamp((int)wearAttr.Current, 0, 100);
                if (wearId == 202 && wearAttr.RawValue is > 0 and <= 100)
                {
                    int fromRaw = Math.Clamp(100 - (int)wearAttr.RawValue, 0, 100);
                    remaining = wearAttr.Current > 0 ? Math.Min(remaining, fromRaw) : fromRaw;
                }

                health = Math.Min(health, remaining);
            }
        }

        if (data.CrcErrorCount > 100)
            health = Math.Min(health, 90);

        // SMART attribute fell below its vendor threshold during parse
        if (data.HasCriticalAttribute)
            health = Math.Min(health, 20);

        // MSFT_PhysicalDisk HealthStatus & OperationalStatus hints
        if (data.WmiHealthPercentHint > 0)
            health = Math.Min(health, data.WmiHealthPercentHint);
        if (wmiUnhealthy)
            health = Math.Min(health, 30);
        else if (wmiWarning)
            health = Math.Min(health, 75);

        // NVMe & WMI wear percentage used (linear clamp)
        if (data.PercentageUsed > 0)
        {
            health = Math.Min(health, Math.Clamp(100 - data.PercentageUsed, 0, 100));
        }
        
        if (data.IsNVMe && data.AvailableSpare < 100)
        {
            health -= (100 - data.AvailableSpare) / 2;
        }
        
        // === NVMe: AvailableSpare vs Threshold (CRITICAL indicator) ===
        if (data.IsNVMe && data.AvailableSpare >= 0 && data.AvailableSpareThreshold > 0)
        {
            if (data.AvailableSpare <= data.AvailableSpareThreshold)
            {
                health = Math.Min(health, 10); // Critical: spare blocks exhausted
                data.HasCriticalAttribute = true;
            }
        }

        if (data.IsNVMe && data.MediaErrors > 0)
        {
            health = Math.Min(health, 50);
        }
        
        // Temperature warning
        if (data.Temperature > 60)
        {
            health -= Math.Min(10, (data.Temperature - 60) / 2);
        }
        
        // Failure prediction
        if (data.PredictFailure)
        {
            health = Math.Min(health, 10);
        }
        
        // Ensure health is within bounds
        data.HealthPercent = Math.Max(0, Math.Min(100, health));
        
        // Set status text (never overwrite WMI "Unhealthy" back to "Good")
        if (data.PredictFailure)
        {
            data.HealthStatus = "Critical - Failure Imminent";
        }
        else if (wmiUnhealthy)
        {
            data.HealthStatus = "Unhealthy";
        }
        else
        {
            data.HealthStatus = data.HealthPercent >= 90 ? "Good" :
                               data.HealthPercent >= 70 ? "Caution" :
                               data.HealthPercent >= 50 ? "Bad" : "Critical";
        }
        
        // === SMART DATA RESET DETECTION ===
        // Cross-reference attributes to detect drives with reset SMART data
        DetectSmartReset(data);
    }

    /// <summary>Clamp health using Backblaze-derived AFR for a critical SMART attribute.</summary>
    private static int ApplyAfrClamp(int health, int attributeId, long rawValue)
    {
        if (rawValue <= 0) return health;
        var afr = SmartThresholds.GetAnnualFailureRate(attributeId, rawValue);
        if (afr <= 0) return health;
        return SmartThresholds.GetRiskLevel(afr) switch
        {
            "Critical" => Math.Min(health, 20),
            "High" => Math.Min(health, 45),
            "Moderate" => Math.Min(health, 75),
            _ => health
        };
    }
    
    /// <summary>
    /// Cross-reference SMART attributes to detect if data has been reset.
    /// Common trick: sellers reset power-on hours to make drives appear new.
    /// </summary>
    private static void DetectSmartReset(SmartData data)
    {
        // Case 1: ATA - Power-on hours is 0 but data has been written
        if (!data.IsNVMe && data.PowerOnHours == 0 && data.TotalBytesWritten > 0)
        {
            data.SuspectedSmartReset = true;
            data.SmartResetWarning = "⚠️ Power-on hours is 0 but data has been written — SMART data may have been reset";
        }
        
        // Case 2: ATA - Very low power-on hours but sectors already reallocated
        if (!data.IsNVMe && data.PowerOnHours < 100 && data.ReallocatedSectors > 0)
        {
            data.SuspectedSmartReset = true;
            data.SmartResetWarning = "⚠️ Very low power-on hours but sectors already reallocated — suspicious";
        }
        
        // Case 3: NVMe - Power-on hours very low but significant percentage used
        if (data.IsNVMe && data.PowerOnHours == 0 && data.PercentageUsed > 0)
        {
            data.SuspectedSmartReset = true;
            data.SmartResetWarning = "⚠️ NVMe power-on hours is 0 but wear detected — SMART data may have been reset";
        }
        
        // Case 4: NVMe - Low hours but high wear
        if (data.IsNVMe && data.PowerOnHours > 0 && data.PowerOnHours < 100 && data.PercentageUsed > 10)
        {
            data.SuspectedSmartReset = true;
            data.SmartResetWarning = $"⚠️ Only {data.PowerOnHours} hours but {data.PercentageUsed}% wear — hours may have been reset";
        }
        
        // Case 5: Power cycle count is 0 (even factory-new drives have a few cycles)
        if (data.PowerCycleCount == 0 && data.TotalBytesWritten > 0)
        {
            data.SuspectedSmartReset = true;
            var existing = data.SmartResetWarning;
            var msg = "ℹ️ Power cycle count is 0 but data written — possible SMART reset";
            data.SmartResetWarning = string.IsNullOrEmpty(existing) ? msg : existing + "\n" + msg;
        }
    }
}

public class SmartData
{
    public string Model { get; set; } = "Unknown";
    public string SerialNumber { get; set; } = "Unknown";
    public string FirmwareRevision { get; set; } = "Unknown";
    public string InterfaceType { get; set; } = "Unknown";
    public string MediaType { get; set; } = "Unknown";
    public long Size { get; set; }
    public bool IsNVMe { get; set; }
    public int DiskIndex { get; set; } = -1;
    /// <summary>Win32_DiskDrive.PNPDeviceID — used to match MSStorageDriver_* InstanceName.</summary>
    public string? PnpDeviceId { get; set; }
    
    public int HealthPercent { get; set; }
    public string HealthStatus { get; set; } = "Unknown";
    public bool HasSmartData { get; set; }
    public string? WmiHealthStatus { get; set; }
    public int Temperature { get; set; }
    /// <summary>Nullable temperature in °C; null when sensor reports 0 / unsupported.</summary>
    public int? TemperatureC => Temperature > 0 && Temperature <= 120 ? Temperature : null;
    public bool HasValidTemperature => TemperatureC.HasValue;
    public bool PredictFailure { get; set; }
    public bool HasCriticalAttribute { get; set; }
    
    public int PowerOnHours { get; set; }
    public int PowerCycleCount { get; set; }
    public long TotalBytesWritten { get; set; }
    public long TotalBytesRead { get; set; }
    
    public int ReallocatedSectors { get; set; }
    public int PendingSectors { get; set; }
    public int UncorrectableSectors { get; set; }
    public int ReallocationEventCount { get; set; }
    public int RawReadErrorRate { get; set; }
    public int CrcErrorCount { get; set; }
    public int SpinRetryCount { get; set; }

    /// <summary>Health cap derived from MSFT_PhysicalDisk OperationalStatus;
    /// applied in <c>CalculateHealthScore</c> — never written straight to
    /// HealthPercent or it gets overwritten by the score recomputation.</summary>
    public int WmiHealthPercentHint { get; set; }
    
    // NVMe specific
    public int AvailableSpare { get; set; } = 100;
    internal bool HasAvailableSpare { get; set; }
    public int AvailableSpareThreshold { get; set; } = 10;
    public int PercentageUsed { get; set; }
    public int WarningTemp { get; set; } = 70;
    public int CriticalTemp { get; set; } = 85;
    public int UnsafeShutdowns { get; set; }
    public int MediaErrors { get; set; }
    public int ErrorLogEntries { get; set; }
    
    // SMART attributes dictionary for detailed view
    public Dictionary<byte, SmartAttribute> SmartAttributes { get; set; } = new();
    
    // Formatted properties
    public string SizeFormatted => Size > 0 ? $"{Size / (1024.0 * 1024 * 1024):F0} GB" : "Unknown";
    public string PowerOnDays => PowerOnHours > 0 ? $"{PowerOnHours / 24} days ({PowerOnHours} hours)" : "Unknown";
    public string TotalWrittenFormatted => TotalBytesWritten > 0 
        ? $"{TotalBytesWritten / (1024.0 * 1024 * 1024 * 1024):F2} TB" 
        : "Unknown";
    public string TotalReadFormatted => TotalBytesRead > 0 
        ? $"{TotalBytesRead / (1024.0 * 1024 * 1024 * 1024):F2} TB" 
        : "Unknown";
    
    // SMART reset detection
    public bool SuspectedSmartReset { get; set; }
    public string? SmartResetWarning { get; set; }
    
    // Computed failure risk based on SMART indicators
    public string FailureRiskLevel
    {
        get
        {
            if (string.Equals(HealthStatus, "Unavailable", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(HealthStatus, "Unknown", StringComparison.OrdinalIgnoreCase))
                return "Unknown";
            if (PredictFailure || HasCriticalAttribute ||
                string.Equals(HealthStatus, "Unhealthy", StringComparison.OrdinalIgnoreCase))
                return "High";
            if (ReallocatedSectors > 0 || PendingSectors > 0 || UncorrectableSectors > 0) return "Medium";
            if (HealthPercent < 70) return "Medium";
            return "Low";
        }
    }
}

/// <summary>
/// Represents a single SMART attribute
/// </summary>
public class SmartAttribute
{
    public byte Id { get; set; }
    public string Name => GetAttributeName(Id);
    public byte Current { get; set; }
    public byte Worst { get; set; }
    public byte Threshold { get; set; }
    public long RawValue { get; set; }
    
    public bool IsCritical => Id is 5 or 10 or 184 or 187 or 196 or 197 or 198;
    public bool IsBelowThreshold => Threshold > 0 && Current > 0 && Current <= Threshold;
    
    private static string GetAttributeName(byte id) => id switch
    {
        1 => "Raw Read Error Rate",
        2 => "Throughput Performance",
        3 => "Spin-Up Time",
        4 => "Start/Stop Count",
        5 => "Reallocated Sectors Count",
        7 => "Seek Error Rate",
        9 => "Power-On Hours",
        10 => "Spin Retry Count",
        12 => "Power Cycle Count",
        13 => "Soft Read Error Rate",
        177 => "Wear Leveling Count",
        184 => "End-to-End Error",
        187 => "Reported Uncorrectable Errors",
        188 => "Command Timeout",
        190 => "Airflow Temperature",
        194 => "Temperature",
        196 => "Reallocation Event Count",
        197 => "Current Pending Sector Count",
        198 => "Uncorrectable Sector Count",
        199 => "UltraDMA CRC Error Count",
        200 => "Write Error Rate",
        202 => "Percent Lifetime Remaining",
        231 => "SSD Life Left",
        233 => "Media Wearout Indicator",
        241 => "Total LBAs Written",
        242 => "Total LBAs Read",
        _ => $"Unknown ({id})"
    };
}
