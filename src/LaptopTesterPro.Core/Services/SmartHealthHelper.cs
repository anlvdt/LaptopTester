namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Unified SMART entry point. Prefer <see cref="SmartDataService"/> (WMI + LibreHardwareMonitor
/// + Backblaze/Scrutiny AFR). Optionally enrich with Krugertech direct DeviceIoControl when available.
/// </summary>
public static class SmartHealthHelper
{
    /// <summary>
    /// Get SMART for all physical drives — single cross-verified scoring path via SmartDataService
    /// (NVMe IOCTL + LibreHardwareMonitor + ATA WMI + Krugertech + Windows Storage WMI).
    /// </summary>
    public static List<SmartDriveReport> GetAllDrivesSmart()
    {
        var results = new List<SmartDriveReport>();
        var primary = SmartDataService.GetAllDrivesSmartData();

        foreach (var data in primary)
        {
            int? wear = data.PercentageUsed > 0 ? Math.Clamp(100 - data.PercentageUsed, 0, 100) : null;
            var attrs = data.SmartAttributes.Values
                .Select(a => new SmartAttributeInfo(a.Id, a.Name, a.Current, a.Worst, a.Threshold, a.RawValue))
                .ToList();
            var source = !string.IsNullOrWhiteSpace(data.VerificationSummary)
                ? data.VerificationSummary
                : "SmartDataService";

            results.Add(new SmartDriveReport(
                DriveIndex: data.DiskIndex,
                Model: data.Model,
                SerialNumber: data.SerialNumber,
                FirmwareVersion: data.FirmwareRevision,
                Status: data.HealthStatus,
                HealthPercent: data.HealthPercent,
                Temperature: data.Temperature,
                PowerOnHours: data.PowerOnHours,
                ReallocatedSectors: data.ReallocatedSectors,
                WearLevelPercent: wear,
                Attributes: attrs,
                Source: source
            ));
        }

        return results;
    }

    /// <summary>Quick check: is any drive unhealthy?</summary>
    public static bool HasUnhealthyDrive()
    {
        try
        {
            foreach (var d in GetAllDrivesSmart())
            {
                if (VerdictBands.IsStorageConflictStatus(d.Status) ||
                    string.Equals(d.Status, "Unavailable", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(d.Status, "Unknown", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (d.HealthPercent < 50) return true;
                if (string.Equals(d.Status, "BAD", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(d.Status, "Critical", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(d.Status, "Unhealthy", StringComparison.OrdinalIgnoreCase)) return true;
                if (d.Status.Contains("Critical", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
        catch { return false; }
    }

    private static List<SmartDriveReport> TryReadKrugertech()
    {
        var results = new List<SmartDriveReport>();
        try
        {
            var drives = new Krugertech.IO.Smart.DriveCollection();
            foreach (Krugertech.IO.Smart.Drive drive in drives)
            {
                if (!drive.IsSupported) continue;
                try
                {
                    var attributes = new List<SmartAttributeInfo>();
                    int healthPercent = 100;
                    int temperature = 0;
                    int powerOnHours = 0;
                    int reallocatedSectors = 0;
                    int? wearLevel = null;

                    if (drive.SmartAttributes != null)
                    {
                        foreach (Krugertech.IO.Smart.SmartAttribute attr in drive.SmartAttributes)
                        {
                            if (!attr.HasData) continue;

                            var info = new SmartAttributeInfo(
                                Id: (byte)attr.Register,
                                Name: attr.Name ?? SmartThresholds.DisplayNames.GetValueOrDefault(attr.Register, $"Attribute {attr.Register}"),
                                Current: attr.Current,
                                Worst: attr.Worst,
                                Threshold: attr.Threshold,
                                RawValue: attr.Data
                            );
                            attributes.Add(info);

                            if (!attr.IsOK && attr.Current > 0 && attr.Threshold > 0)
                                healthPercent = Math.Min(healthPercent, 50);

                            switch (attr.Register)
                            {
                                case 194:
                                case 190:
                                    temperature = attr.Data & 0xFF;
                                    break;
                                case 9:
                                    powerOnHours = attr.Data;
                                    break;
                                case 5:
                                    reallocatedSectors = attr.Data & 0xFFFF;
                                    if (reallocatedSectors > 0) healthPercent = Math.Min(healthPercent, 80);
                                    if (reallocatedSectors > 10) healthPercent = Math.Min(healthPercent, 50);
                                    break;
                                case 231:
                                case 233:
                                    if (attr.Current > 0 && attr.Current <= 100)
                                    {
                                        wearLevel = attr.Current;
                                        healthPercent = Math.Min(healthPercent, attr.Current);
                                    }
                                    break;
                                case 197:
                                    if (attr.Data > 0) healthPercent = Math.Min(healthPercent, 70);
                                    break;
                                case 198:
                                    if (attr.Data > 0) healthPercent = Math.Min(healthPercent, 60);
                                    break;
                            }
                        }
                    }

                    // AFR clamp (same path as SmartDataService)
                    foreach (var attr in attributes)
                    {
                        if (attr.Id == 184)
                        {
                            // ID 184 End-to-End Error: 0 raw = healthy, >= 1 or below normalized threshold = critical
                            if (attr.RawValue > 0 || (attr.Threshold > 0 && attr.Current > 0 && attr.Current <= attr.Threshold))
                                healthPercent = Math.Min(healthPercent, 20);
                            continue;
                        }

                        if (!SmartThresholds.AtaMetadata.TryGetValue(attr.Id, out var meta) || !meta.Critical)
                            continue;
                        var afr = SmartThresholds.GetAnnualFailureRate(attr.Id, attr.RawValue);
                        if (afr <= 0) continue;
                        healthPercent = SmartThresholds.GetRiskLevel(afr) switch
                        {
                            "Critical" => Math.Min(healthPercent, 20),
                            "High" => Math.Min(healthPercent, 45),
                            "Moderate" => Math.Min(healthPercent, 75),
                            _ => healthPercent
                        };
                    }

                    if (!drive.IsOK)
                        healthPercent = Math.Min(healthPercent, 20);

                    results.Add(new SmartDriveReport(
                        DriveIndex: drive.Index,
                        Model: drive.Model ?? "Unknown",
                        SerialNumber: drive.Serial ?? "",
                        FirmwareVersion: "",
                        Status: drive.IsOK ? "Good" : "BAD",
                        HealthPercent: healthPercent,
                        Temperature: temperature,
                        PowerOnHours: powerOnHours,
                        ReallocatedSectors: reallocatedSectors,
                        WearLevelPercent: wearLevel,
                        Attributes: attributes,
                        Source: "Krugertech.IO.Smart"
                    ));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SmartHealthHelper] Drive {drive.Index}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmartHealthHelper] Krugertech failed: {ex.Message}");
        }

        return results;
    }
}

// ==================== RECORDS ====================

public record SmartDriveReport(
    int DriveIndex,
    string Model,
    string SerialNumber,
    string FirmwareVersion,
    string Status,
    int HealthPercent,
    int Temperature,
    int PowerOnHours,
    int ReallocatedSectors,
    int? WearLevelPercent,
    List<SmartAttributeInfo> Attributes,
    string Source
);

public record SmartAttributeInfo(
    byte Id,
    string Name,
    int Current,
    int Worst,
    int Threshold,
    long RawValue
);
