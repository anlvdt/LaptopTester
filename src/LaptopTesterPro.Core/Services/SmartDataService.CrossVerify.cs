using LibreHardwareMonitor.Hardware;

namespace LaptopTesterPro.Core.Services;

public partial class SmartDataService
{
    private const int SourcePriorityNvmeIoctl = 100;
    private const int SourcePriorityLhm = 85;
    private const int SourcePriorityAtaWmi = 80;
    private const int SourcePriorityKrugertech = 70;
    private const int SourcePriorityWmiStorage = 60;

    /// <summary>
    /// Collect independent SMART readings from every available source for the target drive,
    /// cross-verify them, reject lone bogus/inverted outliers, and reconcile into <paramref name="data"/>.
    /// </summary>
    private static void CollectAndCrossVerifySmartData(int diskIndex, SmartData data)
    {
        var readings = new List<SmartSourceReading>();
        SmartData? ataTemplate = null;

        // 1) Windows Storage WMI (MSFT_PhysicalDisk + MSFT_StorageReliabilityCounter)
        try
        {
            var wmiReading = ReadWmiStorageSourceReading(diskIndex, data);
            if (wmiReading != null)
                readings.Add(wmiReading);
        }
        catch { /* WMI Storage unavailable */ }

        // 2) NVMe IOCTL SMART / Health Information Log Page 0x02 (direct from controller)
        if (data.IsNVMe)
        {
            try
            {
                var nvmeReading = ReadNvmeIoctlSourceReading(diskIndex, data);
                if (nvmeReading != null)
                    readings.Add(nvmeReading);
            }
            catch { /* NVMe IOCTL unavailable */ }
        }

        // 3) LibreHardwareMonitor (both NVMe and SATA drives!)
        try
        {
            var lhmReading = ReadLibreHardwareMonitorSourceReading(data);
            if (lhmReading != null)
                readings.Add(lhmReading);
        }
        catch { /* LHM unavailable */ }

        // 4) ATA WMI SMART (MSStorageDriver_ATAPISmartData + Thresholds + FailurePredictStatus)
        try
        {
            var (ataReading, ataTemp) = ReadAtaWmiSourceReading(diskIndex, data);
            if (ataReading != null)
                readings.Add(ataReading);
            if (ataTemp != null)
                ataTemplate = ataTemp;
        }
        catch { /* ATA WMI SMART unavailable */ }

        // 5) Krugertech.IO.Smart (non-NVMe direct fallback/corroboration)
        if (!data.IsNVMe)
        {
            try
            {
                var krugerReading = ReadKrugertechSourceReading(diskIndex, data);
                if (krugerReading != null)
                    readings.Add(krugerReading);
            }
            catch { /* Krugertech unavailable */ }
        }

        // Copy detailed ATA attribute dictionary if matched cleanly
        if (ataTemplate != null && ataTemplate.SmartAttributes.Count > 0)
        {
            data.SmartAttributes = ataTemplate.SmartAttributes;
            data.ReallocationEventCount = ataTemplate.ReallocationEventCount;
            data.RawReadErrorRate = ataTemplate.RawReadErrorRate;
            data.CrcErrorCount = ataTemplate.CrcErrorCount;
            data.SpinRetryCount = ataTemplate.SpinRetryCount;
        }

        CrossVerifyAndReconcile(data, readings);
    }

    private static SmartData CreateIsolatedTemp(SmartData template) => new()
    {
        Model = template.Model,
        SerialNumber = template.SerialNumber,
        FirmwareRevision = template.FirmwareRevision,
        InterfaceType = template.InterfaceType,
        MediaType = template.MediaType,
        Size = template.Size,
        IsNVMe = template.IsNVMe,
        IsHdd = template.IsHdd,
        DiskIndex = template.DiskIndex,
        PnpDeviceId = template.PnpDeviceId
    };

    private static SmartSourceReading? ReadWmiStorageSourceReading(int diskIndex, SmartData data)
    {
        var temp = CreateIsolatedTemp(data);
        bool hasAnyInfo = TryReadMsftPhysicalDiskAndReliability(diskIndex, temp);

        // Propagate hardware metadata updates (bus type, firmware, HDD flag) back to main SmartData
        if (temp.IsNVMe)
            data.IsNVMe = true;
        else if (!string.Equals(temp.InterfaceType, "Unknown", StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(temp.InterfaceType, data.InterfaceType, StringComparison.OrdinalIgnoreCase))
        {
            data.IsNVMe = false;
            data.InterfaceType = temp.InterfaceType;
        }
        if (temp.IsHdd) data.IsHdd = true;
        if (!string.IsNullOrEmpty(temp.FirmwareRevision) && temp.FirmwareRevision != "Unknown" &&
            (string.IsNullOrEmpty(data.FirmwareRevision) || data.FirmwareRevision == "Unknown"))
            data.FirmwareRevision = temp.FirmwareRevision;
        if (!string.IsNullOrEmpty(temp.WmiHealthStatus))
            data.WmiHealthStatus = temp.WmiHealthStatus;
        if (temp.WmiHealthPercentHint > 0)
            data.WmiHealthPercentHint = temp.WmiHealthPercentHint;

        if (!hasAnyInfo)
            return null;

        bool hasDetailed = temp.HasSmartData;
        bool wmiUnhealthy = string.Equals(temp.WmiHealthStatus, "Unhealthy", StringComparison.OrdinalIgnoreCase);
        bool wmiWarning = string.Equals(temp.WmiHealthStatus, "Warning", StringComparison.OrdinalIgnoreCase);
        string? anomaly = null;

        int? healthPercent = null;
        string? healthStatus = temp.WmiHealthStatus;

        if (hasDetailed)
        {
            CalculateHealthScore(temp);
            healthPercent = temp.HealthPercent;
            healthStatus = temp.HealthStatus;

            // Detect common WMI/VMD inverted-wear bug (Wear=100 while PhysicalDisk says Healthy)
            if (temp.PercentageUsed == 100 &&
                string.Equals(temp.WmiHealthStatus, "Healthy", StringComparison.OrdinalIgnoreCase) &&
                temp.MediaErrors == 0)
            {
                anomaly = "WMI Wear=100% conflicts with PhysicalDisk=Healthy (possible inverted/sentinel value)";
            }
        }
        else if (wmiUnhealthy)
        {
            healthPercent = temp.WmiHealthPercentHint > 0 ? temp.WmiHealthPercentHint : 30;
            healthStatus = "Unhealthy";
        }
        else if (wmiWarning)
        {
            healthPercent = temp.WmiHealthPercentHint > 0 ? temp.WmiHealthPercentHint : 75;
            healthStatus = "Warning";
        }

        return new SmartSourceReading(
            SourceName: "Windows Storage WMI",
            Priority: SourcePriorityWmiStorage,
            HasDetailedTelemetry: hasDetailed,
            HealthPercent: healthPercent,
            HealthStatus: healthStatus,
            PercentageUsed: hasDetailed && temp.PercentageUsed > 0 ? temp.PercentageUsed : null,
            TemperatureC: temp.Temperature > 0 ? temp.Temperature : null,
            PowerOnHours: temp.PowerOnHours > 0 ? temp.PowerOnHours : null,
            PowerCycleCount: temp.PowerCycleCount > 0 ? temp.PowerCycleCount : null,
            MediaErrors: temp.MediaErrors > 0 ? temp.MediaErrors : null,
            HasCriticalFlag: wmiUnhealthy,
            AnomalyNote: anomaly);
    }

    private static SmartSourceReading? ReadNvmeIoctlSourceReading(int diskIndex, SmartData data)
    {
        var temp = CreateIsolatedTemp(data);
        if (!TryReadNvmeLogPageViaIoctl(diskIndex, temp) || !temp.HasSmartData)
            return null;

        // Propagate warning/critical thresholds if read
        if (temp.WarningTemp > 0) data.WarningTemp = temp.WarningTemp;
        if (temp.CriticalTemp > 0) data.CriticalTemp = temp.CriticalTemp;

        // Temperature-only log pages (e.g. Hyper-V / virtual NVMe stubs) must NOT fabricate 100% Good
        // or 50% Bad — match ReadLibreHardwareMonitorSourceReading's honest telemetry check.
        bool hasRealHealthTelemetry = temp.HasAvailableSpare ||
                                      temp.PercentageUsed > 0 ||
                                      temp.PowerOnHours > 0 ||
                                      temp.PowerCycleCount > 0 ||
                                      temp.TotalBytesWritten > 0 ||
                                      temp.TotalBytesRead > 0 ||
                                      temp.MediaErrors > 0 ||
                                      temp.UnsafeShutdowns > 0 ||
                                      temp.HasCriticalAttribute;

        if (!hasRealHealthTelemetry && temp.Temperature == 0)
            return null;

        if (hasRealHealthTelemetry)
            CalculateHealthScore(temp);

        bool hasCritical = hasRealHealthTelemetry &&
                           (temp.HasCriticalAttribute ||
                            (temp.HasAvailableSpare && temp.AvailableSpareThreshold > 0 &&
                             temp.AvailableSpare <= temp.AvailableSpareThreshold));

        return new SmartSourceReading(
            SourceName: "NVMe IOCTL",
            Priority: SourcePriorityNvmeIoctl,
            HasDetailedTelemetry: hasRealHealthTelemetry,
            HealthPercent: hasRealHealthTelemetry ? temp.HealthPercent : null,
            HealthStatus: hasRealHealthTelemetry ? temp.HealthStatus : null,
            PercentageUsed: hasRealHealthTelemetry && temp.PercentageUsed > 0 ? temp.PercentageUsed : null,
            AvailableSpare: temp.HasAvailableSpare ? temp.AvailableSpare : null,
            AvailableSpareThreshold: temp.AvailableSpareThreshold > 0 ? temp.AvailableSpareThreshold : null,
            TemperatureC: temp.Temperature > 0 ? temp.Temperature : null,
            PowerOnHours: temp.PowerOnHours > 0 ? temp.PowerOnHours : null,
            PowerCycleCount: temp.PowerCycleCount > 0 ? temp.PowerCycleCount : null,
            TotalBytesWritten: temp.TotalBytesWritten > 0 ? temp.TotalBytesWritten : null,
            TotalBytesRead: temp.TotalBytesRead > 0 ? temp.TotalBytesRead : null,
            MediaErrors: temp.MediaErrors > 0 ? temp.MediaErrors : null,
            HasCriticalFlag: hasCritical);
    }

    private static SmartSourceReading? ReadLibreHardwareMonitorSourceReading(SmartData data)
    {
        var temp = CreateIsolatedTemp(data);
        var modelSearch = data.Model?.ToUpperInvariant() ?? "";

        bool foundAny = HardwareMonitorProvider.Shared.Execute(computer =>
        {
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType != HardwareType.Storage) continue;

                var hwName = hardware.Name?.ToUpperInvariant() ?? "";
                if (!string.IsNullOrEmpty(modelSearch) &&
                    !hwName.Contains(modelSearch) && !modelSearch.Contains(hwName))
                    continue;

                hardware.Update();
                foreach (var sensor in hardware.Sensors)
                {
                    ApplyLhmStorageSensor(temp, sensor.SensorType, sensor.Name, sensor.Value);
                }
                return temp.HasSmartData || temp.Temperature > 0;
            }
            return false;
        }, false);

        if (!foundAny)
            return null;

        if (temp.WarningTemp > 0) data.WarningTemp = temp.WarningTemp;
        if (temp.CriticalTemp > 0) data.CriticalTemp = temp.CriticalTemp;

        CalculateHealthScore(temp);

        // Temperature-only sensor does NOT count as full health telemetry unless health attributes were present
        bool hasRealHealthTelemetry = temp.HasAvailableSpare ||
                                      temp.PercentageUsed > 0 ||
                                      temp.PowerOnHours > 0 ||
                                      temp.PowerCycleCount > 0 ||
                                      temp.TotalBytesWritten > 0 ||
                                      temp.TotalBytesRead > 0 ||
                                      temp.ReallocatedSectors > 0 ||
                                      temp.MediaErrors > 0 ||
                                      temp.UnsafeShutdowns > 0;

        if (!hasRealHealthTelemetry && temp.Temperature == 0)
            return null;

        return new SmartSourceReading(
            SourceName: "LibreHardwareMonitor",
            Priority: SourcePriorityLhm,
            HasDetailedTelemetry: hasRealHealthTelemetry,
            HealthPercent: hasRealHealthTelemetry ? temp.HealthPercent : null,
            HealthStatus: hasRealHealthTelemetry ? temp.HealthStatus : null,
            PercentageUsed: hasRealHealthTelemetry && temp.PercentageUsed > 0 ? temp.PercentageUsed : null,
            AvailableSpare: temp.HasAvailableSpare ? temp.AvailableSpare : null,
            AvailableSpareThreshold: temp.AvailableSpareThreshold > 0 ? temp.AvailableSpareThreshold : null,
            TemperatureC: temp.Temperature > 0 ? temp.Temperature : null,
            PowerOnHours: temp.PowerOnHours > 0 ? temp.PowerOnHours : null,
            PowerCycleCount: temp.PowerCycleCount > 0 ? temp.PowerCycleCount : null,
            TotalBytesWritten: temp.TotalBytesWritten > 0 ? temp.TotalBytesWritten : null,
            TotalBytesRead: temp.TotalBytesRead > 0 ? temp.TotalBytesRead : null,
            ReallocatedSectors: temp.ReallocatedSectors > 0 ? temp.ReallocatedSectors : null,
            MediaErrors: temp.MediaErrors > 0 ? temp.MediaErrors : null,
            HasCriticalFlag: temp.HasCriticalAttribute);
    }

    private static (SmartSourceReading? Reading, SmartData? Temp) ReadAtaWmiSourceReading(int diskIndex, SmartData data)
    {
        var temp = CreateIsolatedTemp(data);
        GetATASmartData(diskIndex, temp);

        bool hasData = temp.HasSmartData || temp.SmartAttributes.Count > 0 || temp.PredictFailure;
        if (!hasData)
            return (null, null);

        CalculateHealthScore(temp);

        return (new SmartSourceReading(
            SourceName: "ATA WMI SMART",
            Priority: SourcePriorityAtaWmi,
            HasDetailedTelemetry: temp.SmartAttributes.Count > 0 || temp.PredictFailure,
            HealthPercent: temp.HealthPercent,
            HealthStatus: temp.HealthStatus,
            PercentageUsed: temp.PercentageUsed > 0 ? temp.PercentageUsed : null,
            TemperatureC: temp.Temperature > 0 ? temp.Temperature : null,
            PowerOnHours: temp.PowerOnHours > 0 ? temp.PowerOnHours : null,
            PowerCycleCount: temp.PowerCycleCount > 0 ? temp.PowerCycleCount : null,
            TotalBytesWritten: temp.TotalBytesWritten > 0 ? temp.TotalBytesWritten : null,
            TotalBytesRead: temp.TotalBytesRead > 0 ? temp.TotalBytesRead : null,
            ReallocatedSectors: temp.ReallocatedSectors > 0 ? temp.ReallocatedSectors : null,
            PendingSectors: temp.PendingSectors > 0 ? temp.PendingSectors : null,
            UncorrectableSectors: temp.UncorrectableSectors > 0 ? temp.UncorrectableSectors : null,
            PredictFailure: temp.PredictFailure,
            HasCriticalFlag: temp.PredictFailure || temp.HasCriticalAttribute), temp);
    }

    private static SmartSourceReading? ReadKrugertechSourceReading(int diskIndex, SmartData data)
    {
        var drives = new Krugertech.IO.Smart.DriveCollection();
        bool isHdd = data.IsHdd || IsLikelyHddModel(data.Model, data.MediaType);

        foreach (Krugertech.IO.Smart.Drive drive in drives)
        {
            if (drive.Index != diskIndex || !drive.IsSupported)
                continue;

            // Sanity-check model isn't a clear cross-drive mismatch
            var kModel = (drive.Model ?? "").Trim().ToUpperInvariant();
            var dModel = (data.Model ?? "").Trim().ToUpperInvariant();
            if (!string.IsNullOrEmpty(kModel) && !string.IsNullOrEmpty(dModel) &&
                dModel != "UNKNOWN" && kModel != "UNKNOWN" &&
                !kModel.Contains(dModel[..Math.Min(6, dModel.Length)]) &&
                !dModel.Contains(kModel[..Math.Min(6, kModel.Length)]))
            {
                continue;
            }

            var temp = CreateIsolatedTemp(data);
            if (drive.SmartAttributes != null)
            {
                foreach (Krugertech.IO.Smart.SmartAttribute attr in drive.SmartAttributes)
                {
                    if (!attr.HasData) continue;
                    var id = (byte)attr.Register;
                    long raw = id switch
                    {
                        5 or 188 or 196 or 197 or 198 => (long)(attr.Data & 0xFFFF),
                        9 => (long)((uint)attr.Data),
                        _ => attr.Data
                    };
                    temp.SmartAttributes[id] = new SmartAttribute
                    {
                        Id = id,
                        Current = (byte)Math.Clamp(attr.Current, 0, 255),
                        Worst = (byte)Math.Clamp(attr.Worst, 0, 255),
                        Threshold = (byte)Math.Clamp(attr.Threshold, 0, 255),
                        RawValue = raw
                    };
                    temp.HasSmartData = true;

                    switch (id)
                    {
                        case 194:
                        case 190:
                            int t = attr.Data & 0xFF;
                            if (t is > 0 and <= 120) temp.Temperature = t;
                            break;
                        case 9:
                            long poh = (uint)attr.Data;
                            if (poh is > 0 and <= 200_000) temp.PowerOnHours = (int)poh;
                            break;
                        case 12:
                            if (attr.Data > 0) temp.PowerCycleCount = ClampRawToInt32(attr.Data);
                            break;
                        case 5:
                            temp.ReallocatedSectors = attr.Data & 0xFFFF;
                            break;
                        case 196:
                            temp.ReallocationEventCount = attr.Data & 0xFFFF;
                            break;
                        case 197:
                            temp.PendingSectors = attr.Data & 0xFFFF;
                            break;
                        case 198:
                            temp.UncorrectableSectors = attr.Data & 0xFFFF;
                            break;
                    }
                }
            }

            if (!drive.IsOK)
            {
                temp.PredictFailure = true;
                temp.HasCriticalAttribute = true;
                temp.HasSmartData = true;
            }

            if (!temp.HasSmartData)
                return null;

            CalculateHealthScore(temp);

            return new SmartSourceReading(
                SourceName: "Krugertech SMART",
                Priority: SourcePriorityKrugertech,
                HasDetailedTelemetry: true,
                HealthPercent: temp.HealthPercent,
                HealthStatus: temp.HealthStatus,
                PercentageUsed: temp.PercentageUsed > 0 ? temp.PercentageUsed : null,
                TemperatureC: temp.Temperature > 0 ? temp.Temperature : null,
                PowerOnHours: temp.PowerOnHours > 0 ? temp.PowerOnHours : null,
                PowerCycleCount: temp.PowerCycleCount > 0 ? temp.PowerCycleCount : null,
                ReallocatedSectors: temp.ReallocatedSectors > 0 ? temp.ReallocatedSectors : null,
                PendingSectors: temp.PendingSectors > 0 ? temp.PendingSectors : null,
                UncorrectableSectors: temp.UncorrectableSectors > 0 ? temp.UncorrectableSectors : null,
                PredictFailure: !drive.IsOK,
                HasCriticalFlag: !drive.IsOK || temp.HasCriticalAttribute);
        }

        return null;
    }

    /// <summary>
    /// Cross-verify independent SMART readings, reject uncorroborated outliers (e.g. WMI Wear=100%),
    /// and never declare Critical/Bad from a single conflicting source without corroboration.
    /// </summary>
    internal static void CrossVerifyAndReconcile(SmartData data, IReadOnlyList<SmartSourceReading> readings)
    {
        data.SourceReadings = readings.ToList();
        data.AgreeingSources = new List<SmartSourceReading>();
        data.TotalSourceCount = readings.Count;
        data.AgreeingSourceCount = 0;
        data.ConflictWarning = null;

        // First populate neutral telemetry (temp, POH, cycles, bytes) from all sources by priority
        var ordered = readings.OrderByDescending(r => r.Priority).ToList();
        foreach (var r in ordered)
        {
            if (data.Temperature == 0 && r.TemperatureC is > 0 and <= 120) data.Temperature = r.TemperatureC.Value;
            if (data.PowerOnHours == 0 && r.PowerOnHours is > 0) data.PowerOnHours = r.PowerOnHours.Value;
            if (data.PowerCycleCount == 0 && r.PowerCycleCount is > 0) data.PowerCycleCount = r.PowerCycleCount.Value;
            if (data.TotalBytesWritten == 0 && r.TotalBytesWritten is > 0) data.TotalBytesWritten = r.TotalBytesWritten.Value;
            if (data.TotalBytesRead == 0 && r.TotalBytesRead is > 0) data.TotalBytesRead = r.TotalBytesRead.Value;
            if (r.AvailableSpare.HasValue && !data.HasAvailableSpare)
            {
                data.AvailableSpare = r.AvailableSpare.Value;
                data.HasAvailableSpare = true;
            }
            if (r.AvailableSpareThreshold is > 0) data.AvailableSpareThreshold = r.AvailableSpareThreshold.Value;
        }

        var detailedReadings = ordered.Where(r => r.HasDetailedTelemetry && r.HealthPercent.HasValue).ToList();
        var wmiStatusOnly = ordered.FirstOrDefault(r =>
            r.SourceName.Contains("WMI", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(r.HealthStatus) &&
            !string.Equals(r.HealthStatus, "Unknown", StringComparison.OrdinalIgnoreCase));

        bool hasWmiUnhealthy = string.Equals(data.WmiHealthStatus, "Unhealthy", StringComparison.OrdinalIgnoreCase) ||
            ordered.Any(r =>
                r.SourceName.Contains("WMI", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.HealthStatus, "Unhealthy", StringComparison.OrdinalIgnoreCase));
        bool hasWmiWarning = string.Equals(data.WmiHealthStatus, "Warning", StringComparison.OrdinalIgnoreCase) ||
            ordered.Any(r =>
                r.SourceName.Contains("WMI", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.HealthStatus, "Warning", StringComparison.OrdinalIgnoreCase));

        // No detailed telemetry at all
        if (detailedReadings.Count == 0)
        {
            if (hasWmiUnhealthy)
            {
                data.HealthPercent = 30;
                data.HealthStatus = "Unhealthy";
                data.HasCriticalAttribute = true;
                data.VerificationConfidence = SmartVerificationConfidence.Low;
                data.AgreeingSourceCount = 1;
                data.VerificationSummary = "1 source (Windows Storage WMI reports Unhealthy)";
            }
            else if (hasWmiWarning)
            {
                data.HealthPercent = 75;
                data.HealthStatus = "Warning";
                data.VerificationConfidence = SmartVerificationConfidence.Low;
                data.AgreeingSourceCount = 1;
                data.VerificationSummary = "1 source (Windows Storage WMI reports Warning)";
            }
            else
            {
                data.HealthPercent = 0;
                data.HealthStatus = "Unavailable";
                data.VerificationConfidence = SmartVerificationConfidence.Unavailable;
                data.VerificationSummary = data.Temperature > 0
                    ? "Temperature only — no detailed SMART health attributes readable"
                    : "No readable SMART sources";
            }
            return;
        }

        data.HasSmartData = true;

        // Check for corroborated critical failure (high confidence genuine hardware failure)
        int criticalCount = detailedReadings.Count(r => r.HealthPercent!.Value < 50 || r.HasCriticalFlag || r.PredictFailure);
        if (hasWmiUnhealthy && !detailedReadings.Any(r => r.SourceName.Contains("WMI", StringComparison.OrdinalIgnoreCase) && (r.HealthPercent!.Value < 50 || r.HasCriticalFlag)))
            criticalCount++;

        var nvmeIoctl = detailedReadings.FirstOrDefault(r => r.SourceName == "NVMe IOCTL");
        bool nvmeDirectCritical = nvmeIoctl != null &&
            (nvmeIoctl.HasCriticalFlag ||
             (nvmeIoctl.AvailableSpare.HasValue && nvmeIoctl.AvailableSpareThreshold is > 0 &&
              nvmeIoctl.AvailableSpare.Value <= nvmeIoctl.AvailableSpareThreshold.Value));

        var ataReading = detailedReadings.FirstOrDefault(r => r.SourceName == "ATA WMI SMART");
        bool ataPredictFailureConfirmed = ataReading is { PredictFailure: true } &&
            (hasWmiUnhealthy || (ataReading.ReallocatedSectors ?? 0) > 0 || (ataReading.PendingSectors ?? 0) > 0 || (ataReading.UncorrectableSectors ?? 0) > 0);

        bool hasCorroboratedCritical = criticalCount >= 2 || nvmeDirectCritical || ataPredictFailureConfirmed;

        // Filter out obvious WMI Wear=100% inverted-health outlier when another higher-priority detailed source is healthy
        var credibleDetailed = detailedReadings.ToList();
        var rejectedOutliers = new List<SmartSourceReading>();
        if (credibleDetailed.Count >= 2)
        {
            bool wmiNotUnhealthy = !string.Equals(data.WmiHealthStatus, "Unhealthy", StringComparison.OrdinalIgnoreCase);
            bool otherHealthy = credibleDetailed.Any(r =>
                r.SourceName != "Windows Storage WMI" &&
                r.HealthPercent!.Value >= 70 &&
                !r.PredictFailure &&
                !r.HasCriticalFlag);
            var anomalousWmi = wmiNotUnhealthy && otherHealthy
                ? credibleDetailed
                    .Where(r => r.SourceName == "Windows Storage WMI" &&
                                r.PercentageUsed == 100 &&
                                (!string.IsNullOrEmpty(r.AnomalyNote) ||
                                 (!r.HasCriticalFlag && (r.MediaErrors ?? 0) == 0)))
                    .ToList()
                : new List<SmartSourceReading>();
            if (anomalousWmi.Count > 0)
            {
                foreach (var bad in anomalousWmi)
                {
                    credibleDetailed.Remove(bad);
                    rejectedOutliers.Add(bad);
                }
            }
        }

        // Single detailed source (plus possibly WMI Healthy/Unavailable)
        if (credibleDetailed.Count == 1)
        {
            var single = credibleDetailed[0];
            bool wmiSaysHealthy = string.Equals(data.WmiHealthStatus, "Healthy", StringComparison.OrdinalIgnoreCase);

            // Detect unresolved conflict: single detailed source says Bad/Critical (<70%) while WMI says Healthy (and not corroborated)
            if (single.HealthPercent!.Value < 70 && wmiSaysHealthy && !hasCorroboratedCritical)
            {
                data.VerificationConfidence = SmartVerificationConfidence.Conflict;
                data.HealthStatus = "Needs Verification";
                data.HealthPercent = single.HealthPercent.Value;
                data.AgreeingSourceCount = 1;
                data.ConflictWarning = $"{single.SourceName}: {single.HealthPercent}% ({single.HealthStatus}) vs Windows Storage WMI: Healthy. Verify with CrystalDiskInfo or vendor tool.";
                data.VerificationSummary = $"Conflict between {single.SourceName} ({single.HealthPercent}%) and Windows Storage WMI (Healthy)";
                ApplyHealthMetricsFromSources(data, new[] { single });
                DetectSmartReset(data);
                return;
            }

            ApplyHealthMetricsFromSources(data, new[] { single });
            data.HealthPercent = Math.Clamp(single.HealthPercent.Value, 0, 100);
            data.HealthStatus = !string.IsNullOrWhiteSpace(single.HealthStatus)
                ? single.HealthStatus!
                : (data.HealthPercent >= 90 ? "Good" : data.HealthPercent >= 70 ? "Caution" : data.HealthPercent >= 50 ? "Bad" : "Critical");

            if (single.HasCriticalFlag || single.PredictFailure)
                data.HasCriticalAttribute = true;
            if (single.PredictFailure)
                data.PredictFailure = true;

            bool agreedWithWmi = single.HealthPercent.Value >= 70 && wmiSaysHealthy;
            data.AgreeingSources = new List<SmartSourceReading> { single };
            data.AgreeingSourceCount = agreedWithWmi ? 2 : 1;
            data.VerificationConfidence = agreedWithWmi
                ? SmartVerificationConfidence.Medium
                : SmartVerificationConfidence.Low;
            data.VerificationSummary = rejectedOutliers.Count > 0
                ? $"{single.SourceName}: {data.HealthPercent}% (rejected outlier: {string.Join(", ", rejectedOutliers.Select(o => $"{o.SourceName} {o.HealthPercent}%"))})"
                : agreedWithWmi
                    ? $"2 sources agree ({single.SourceName} {data.HealthPercent}% + Windows Storage WMI Healthy)"
                    : $"1 source ({single.SourceName}: {data.HealthPercent}%)";

            DetectSmartReset(data);
            return;
        }

        // 2+ credible detailed sources: cluster values within 15% tolerance
        List<SmartSourceReading> bestCluster = new();
        foreach (var seed in credibleDetailed)
        {
            var cluster = credibleDetailed
                .Where(r => Math.Abs(r.HealthPercent!.Value - seed.HealthPercent!.Value) <= 15)
                .OrderByDescending(r => r.Priority)
                .ToList();

            bool isBetter = cluster.Count > bestCluster.Count ||
                (cluster.Count == bestCluster.Count &&
                 cluster.Max(r => r.Priority) > (bestCluster.Count > 0 ? bestCluster.Max(r => r.Priority) : -1));
            if (isBetter)
                bestCluster = cluster;
        }

        var outliers = credibleDetailed.Except(bestCluster).Concat(rejectedOutliers).ToList();

        // Check for unresolved material conflict: no majority consensus (e.g. 1 vs 1 split across >= 30% gap)
        bool isSplitConflict = bestCluster.Count == 1 &&
                               credibleDetailed.Count >= 2 &&
                               !hasCorroboratedCritical &&
                               (credibleDetailed.Max(r => r.HealthPercent!.Value) - credibleDetailed.Min(r => r.HealthPercent!.Value) >= 30);

        if (isSplitConflict)
        {
            // Keep highest credible reading for display only; NEVER trigger Critical/Failed on unresolved split
            var optimistic = credibleDetailed.OrderByDescending(r => r.HealthPercent!.Value).First();
            data.VerificationConfidence = SmartVerificationConfidence.Conflict;
            data.HealthStatus = "Needs Verification";
            data.HealthPercent = Math.Clamp(optimistic.HealthPercent!.Value, 0, 100);
            data.AgreeingSourceCount = 1;
            data.ConflictWarning = string.Join(" vs ", credibleDetailed.Select(r => $"{r.SourceName}: {r.HealthPercent}% ({r.HealthStatus})")) +
                                   " — verify with CrystalDiskInfo or vendor tool.";
            data.VerificationSummary = $"Conflict ({credibleDetailed.Count} sources disagree): " +
                                       string.Join(", ", credibleDetailed.Select(r => $"{r.SourceName} {r.HealthPercent}%"));
            ApplyHealthMetricsFromSources(data, new[] { optimistic });
            DetectSmartReset(data);
            return;
        }

        // Consensus reached (either majority cluster >= 2 or corroborated critical failure)
        var chosenCluster = hasCorroboratedCritical
            ? credibleDetailed.Where(r => r.HealthPercent!.Value < 50 || r.HasCriticalFlag || r.PredictFailure).OrderByDescending(r => r.Priority).ToList()
            : bestCluster;
        if (chosenCluster.Count == 0)
            chosenCluster = bestCluster;

        var primary = chosenCluster[0];
        ApplyHealthMetricsFromSources(data, chosenCluster);

        // Weighted/priority representative score: highest-priority reading in the agreeing cluster
        int reconciledPercent = Math.Clamp(primary.HealthPercent!.Value, 0, 100);
        if (hasCorroboratedCritical)
            reconciledPercent = Math.Min(reconciledPercent, chosenCluster.Min(r => r.HealthPercent!.Value));

        data.HealthPercent = reconciledPercent;
        data.PredictFailure = chosenCluster.Any(r => r.PredictFailure);
        data.HasCriticalAttribute = chosenCluster.Any(r => r.HasCriticalFlag);

        if (data.PredictFailure)
            data.HealthStatus = "Critical - Failure Imminent";
        else if (hasCorroboratedCritical && hasWmiUnhealthy)
            data.HealthStatus = "Unhealthy";
        else
            data.HealthStatus = data.HealthPercent >= 90 ? "Good" :
                                data.HealthPercent >= 70 ? "Caution" :
                                data.HealthPercent >= 50 ? "Bad" : "Critical";

        data.AgreeingSources = chosenCluster.ToList();
        data.AgreeingSourceCount = chosenCluster.Count;
        data.VerificationConfidence = chosenCluster.Count >= 2
            ? SmartVerificationConfidence.High
            : SmartVerificationConfidence.Medium;

        var agreeNames = string.Join(", ", chosenCluster.Select(r => $"{r.SourceName} {r.HealthPercent}%"));
        data.VerificationSummary = outliers.Count > 0
            ? $"{chosenCluster.Count}/{readings.Count} sources agree ({agreeNames}) • Rejected outlier: {string.Join(", ", outliers.Select(o => $"{o.SourceName} {o.HealthPercent}%"))}"
            : $"{chosenCluster.Count}/{readings.Count} sources agree ({agreeNames})";

        DetectSmartReset(data);
    }

    private static void ApplyHealthMetricsFromSources(SmartData data, IReadOnlyList<SmartSourceReading> sources)
    {
        var ordered = sources.OrderByDescending(r => r.Priority).ToList();
        foreach (var r in ordered)
        {
            if (data.PercentageUsed == 0 && r.PercentageUsed is > 0) data.PercentageUsed = r.PercentageUsed.Value;
            if (data.ReallocatedSectors == 0 && r.ReallocatedSectors is > 0) data.ReallocatedSectors = r.ReallocatedSectors.Value;
            if (data.PendingSectors == 0 && r.PendingSectors is > 0) data.PendingSectors = r.PendingSectors.Value;
            if (data.UncorrectableSectors == 0 && r.UncorrectableSectors is > 0) data.UncorrectableSectors = r.UncorrectableSectors.Value;
            if (data.MediaErrors == 0 && r.MediaErrors is > 0) data.MediaErrors = r.MediaErrors.Value;
        }
    }

    /// <summary>
    /// Formats a localized summary string for a reconciled <see cref="SmartData"/> result,
    /// falling back to the raw English <see cref="SmartData.VerificationSummary"/> when no localizer is supplied.
    /// </summary>
    public static string FormatVerificationSummary(SmartData data, Func<string, string>? localize)
    {
        if (localize == null)
            return data.VerificationSummary ?? "";

        string L(string key, string fallback)
        {
            var val = localize(key);
            return !string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal)
                ? val
                : fallback;
        }

        if (data.VerificationConfidence == SmartVerificationConfidence.Unavailable)
        {
            return data.Temperature > 0
                ? L("storage.verify.summaryTempOnly", "Temperature only — no detailed SMART health attributes readable")
                : L("storage.verify.summaryNoSources", "No readable SMART sources");
        }

        var detailed = data.SourceReadings
            .Where(r => r.HasDetailedTelemetry && r.HealthPercent.HasValue)
            .OrderByDescending(r => r.Priority)
            .ToList();

        if (data.VerificationConfidence == SmartVerificationConfidence.Conflict)
        {
            var detailList = detailed.Count > 0
                ? string.Join(", ", detailed.Select(r => $"{r.SourceName} {r.HealthPercent}%"))
                : data.VerificationSummary ?? "";
            return string.Format(
                L("storage.verify.summaryConflict", "Conflict ({0} sources disagree): {1}"),
                Math.Max(detailed.Count, data.TotalSourceCount),
                detailList);
        }

        if (detailed.Count >= 1)
        {
            var agreeingSources = ResolveAgreeingSourcesForSummary(data, detailed);
            if (agreeingSources.Count == 1)
            {
                var single = agreeingSources[0];
                bool agreedWithWmi = data.AgreeingSourceCount >= 2 &&
                                     string.Equals(data.WmiHealthStatus, "Healthy", StringComparison.OrdinalIgnoreCase);
                if (agreedWithWmi)
                {
                    return string.Format(
                        L("storage.verify.summaryTwoAgreeWmi", "2 sources agree ({0} {1}% + Windows Storage WMI Healthy)"),
                        single.SourceName,
                        data.HealthPercent);
                }
                return string.Format(
                    L("storage.verify.summarySingle", "1 source ({0}: {1}%)"),
                    single.SourceName,
                    data.HealthPercent);
            }

            if (agreeingSources.Count >= 2)
            {
                var names = string.Join(", ", agreeingSources
                    .Select(r => $"{r.SourceName} {r.HealthPercent}%"));
                return string.Format(
                    L("storage.verify.summaryMultiAgree", "{0}/{1} sources agree ({2})"),
                    data.AgreeingSourceCount,
                    Math.Max(data.TotalSourceCount, data.SourceReadings.Count),
                    names);
            }
        }

        return data.VerificationSummary ?? "";
    }

    private static List<SmartSourceReading> ResolveAgreeingSourcesForSummary(
        SmartData data,
        List<SmartSourceReading> detailed)
    {
        if (data.AgreeingSources.Count > 0)
            return data.AgreeingSources;

        var cluster = detailed
            .Where(r => Math.Abs(r.HealthPercent!.Value - data.HealthPercent) <= 15)
            .OrderByDescending(r => r.Priority)
            .ToList();
        if (cluster.Count > 0)
            return cluster;

        return detailed.Take(Math.Max(1, Math.Min(data.AgreeingSourceCount, detailed.Count))).ToList();
    }
}
