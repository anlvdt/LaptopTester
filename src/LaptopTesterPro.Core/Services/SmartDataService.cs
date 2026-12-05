using System.Management;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Service to read S.M.A.R.T. data from storage drives
/// Inspired by CrystalDiskInfo's approach to reading disk health
/// Uses LibreHardwareMonitor for accurate temperature reading
/// </summary>
public partial class SmartDataService
{
    private static readonly object _lock = new();
    private static Dictionary<string, int>? _tempCache;
    private static DateTime _tempCacheUtc;
    private static readonly TimeSpan TempCacheTtl = TimeSpan.FromSeconds(8);
    
    // SMART attribute IDs (based on CrystalDiskInfo definitions)
    private const byte SMART_ID_RAW_READ_ERROR_RATE = 1;
    private const byte SMART_ID_THROUGHPUT_PERFORMANCE = 2;
    private const byte SMART_ID_SPIN_UP_TIME = 3;
    private const byte SMART_ID_START_STOP_COUNT = 4;
    private const byte SMART_ID_REALLOCATED_SECTORS_COUNT = 5;
    private const byte SMART_ID_SEEK_ERROR_RATE = 7;
    private const byte SMART_ID_POWER_ON_HOURS = 9;
    private const byte SMART_ID_SPIN_RETRY_COUNT = 10;
    private const byte SMART_ID_POWER_CYCLE_COUNT = 12;
    private const byte SMART_ID_SOFT_READ_ERROR_RATE = 13;
    private const byte SMART_ID_TEMPERATURE_CELSIUS = 194;
    private const byte SMART_ID_REALLOCATION_EVENT_COUNT = 196;
    private const byte SMART_ID_CURRENT_PENDING_SECTOR = 197;
    private const byte SMART_ID_UNCORRECTABLE_SECTOR_COUNT = 198;
    private const byte SMART_ID_UDMA_CRC_ERROR_COUNT = 199;
    private const byte SMART_ID_WRITE_ERROR_RATE = 200;
    private const byte SMART_ID_TOTAL_LBA_WRITTEN = 241;
    private const byte SMART_ID_TOTAL_LBA_READ = 242;
    
    // NVMe specific attributes
    private const byte NVME_CRITICAL_WARNING = 1;
    private const byte NVME_TEMPERATURE = 2;
    private const byte NVME_AVAILABLE_SPARE = 3;
    private const byte NVME_AVAILABLE_SPARE_THRESHOLD = 4;
    private const byte NVME_PERCENTAGE_USED = 5;
    private const byte NVME_DATA_UNITS_READ = 6;
    private const byte NVME_DATA_UNITS_WRITTEN = 7;
    private const byte NVME_HOST_READ_COMMANDS = 8;
    private const byte NVME_HOST_WRITE_COMMANDS = 9;
    private const byte NVME_CONTROLLER_BUSY_TIME = 10;
    private const byte NVME_POWER_CYCLES = 11;
    private const byte NVME_POWER_ON_HOURS = 12;
    private const byte NVME_UNSAFE_SHUTDOWNS = 13;
    private const byte NVME_MEDIA_ERRORS = 14;
    private const byte NVME_ERROR_LOG_ENTRIES = 15;

    /// <summary>
    /// Get storage temperature using LibreHardwareMonitor
    /// </summary>
    public static int GetStorageTemperature(string modelName)
    {
        var all = GetAllStorageTemperatures();
        if (all.Count == 0) return 0;

        var searchName = modelName?.ToUpperInvariant() ?? "";
        if (string.IsNullOrEmpty(searchName))
            return all.Values.FirstOrDefault();

        foreach (var kv in all)
        {
            var hwName = kv.Key.ToUpperInvariant();
            if (hwName.Contains(searchName) || searchName.Contains(hwName))
                return kv.Value;
        }
        return 0;
    }
    
    /// <summary>
    /// Get all storage temperatures (short TTL cache — SMART UI often asks per-drive).
    /// </summary>
    public static Dictionary<string, int> GetAllStorageTemperatures()
    {
        lock (_lock)
        {
            if (_tempCache != null && DateTime.UtcNow - _tempCacheUtc < TempCacheTtl)
                return new Dictionary<string, int>(_tempCache);
        }

        var temps = HardwareMonitorProvider.Shared.Execute(computer =>
        {
            var found = new Dictionary<string, int>();
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType != HardwareType.Storage)
                    continue;

                hardware.Update();
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                    {
                        found[hardware.Name ?? "Unknown"] = (int)sensor.Value.Value;
                        break;
                    }
                }
            }
            return found;
        }, new Dictionary<string, int>());

        lock (_lock)
        {
            _tempCache = temps;
            _tempCacheUtc = DateTime.UtcNow;
        }
        return temps;
    }

    public static SmartData? GetSmartData(string driveLetter)
    {
        try
        {
            // Find physical disk for this drive letter
            var diskIndex = GetPhysicalDiskIndex(driveLetter);
            if (diskIndex < 0) return null;

            var data = new SmartData();
            
            // Get disk info from Win32_DiskDrive
            GetDiskDriveInfo(diskIndex, data);
            
            // Try to get SMART data based on drive type
            GetSmartAttributes(diskIndex, data);
            
            // For NVMe: try LibreHardwareMonitor for extended SMART data
            if (data.IsNVMe && !string.IsNullOrEmpty(data.Model))
            {
                GetNVMeDataFromLibreHardwareMonitor(data);
            }
            
            // Try to get temperature from LibreHardwareMonitor if WMI failed
            if (data.Temperature == 0 && !string.IsNullOrEmpty(data.Model))
            {
                data.Temperature = GetStorageTemperature(data.Model);
            }
            
            // Calculate overall health score
            CalculateHealthScore(data);
            
            return data;
        }
        catch
        {
            return null;
        }
    }
    
    /// <summary>
    /// Get all drives with their SMART data
    /// </summary>
    public static List<SmartData> GetAllDrivesSmartData()
    {
        var results = new List<SmartData>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive");
            foreach (ManagementObject disk in searcher.Get())
            {
                var index = Convert.ToInt32(disk["Index"] ?? -1);
                if (index < 0) continue;
                
                var data = new SmartData();
                data.Model = disk["Model"]?.ToString()?.Trim() ?? "Unknown";
                data.SerialNumber = disk["SerialNumber"]?.ToString()?.Trim() ?? "Unknown";
                data.FirmwareRevision = disk["FirmwareRevision"]?.ToString()?.Trim() ?? "Unknown";
                data.InterfaceType = disk["InterfaceType"]?.ToString() ?? "Unknown";
                data.MediaType = disk["MediaType"]?.ToString() ?? "Unknown";
                data.Size = Convert.ToInt64(disk["Size"] ?? 0);
                data.DiskIndex = index;
                data.PnpDeviceId = disk["PNPDeviceID"]?.ToString();
                
                // Detect NVMe
                var model = data.Model.ToUpperInvariant();
                var iface = data.InterfaceType.ToUpperInvariant();
                data.IsNVMe = iface.Contains("NVME") || iface.Contains("PCIE") || 
                              model.Contains("NVME") || model.Contains("NV");
                
                // Get SMART data
                GetSmartAttributes(index, data);
                CalculateHealthScore(data);
                
                results.Add(data);
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
        return results;
    }

    /// <summary>
    /// Map drive letter → Win32_DiskDrive.Index.
    /// Prefer MSFT_Partition.DiskNumber (Storage namespace), then classic LogicalDisk→Partition chain.
    /// </summary>
    private static int GetPhysicalDiskIndex(string driveLetter)
    {
        var letter = (driveLetter ?? "").Trim().TrimEnd(':', '\\');
        if (letter.Length == 0) return -1;
        letter = char.ToUpperInvariant(letter[0]).ToString();

        // Path 1: MSFT_Partition (most reliable on modern Windows / NVMe)
        try
        {
            using var partSearcher = new ManagementObjectSearcher(
                @"root\Microsoft\Windows\Storage",
                $"SELECT DiskNumber, DriveLetter FROM MSFT_Partition WHERE DriveLetter = '{letter}'");
            foreach (ManagementObject part in partSearcher.Get())
            {
                var num = Convert.ToInt32(part["DiskNumber"] ?? -1);
                if (num >= 0) return num;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmartDataService] MSFT_Partition map: {ex.Message}");
        }

        // Path 2: ASSOCIATORS LogicalDisk → Partition (classic)
        try
        {
            using var searcher = new ManagementObjectSearcher(
                $"ASSOCIATORS OF {{Win32_LogicalDisk.DeviceID='{letter}:'}} WHERE AssocClass=Win32_LogicalDiskToPartition");

            foreach (ManagementObject partition in searcher.Get())
            {
                var partitionName = partition["Name"]?.ToString()
                                    ?? partition["DeviceID"]?.ToString()
                                    ?? "";
                // "Disk #0, Partition #0" or "Disk #0, Partition #1"
                var match = System.Text.RegularExpressions.Regex.Match(partitionName, @"Disk\s*#\s*(\d+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (match.Success)
                    return int.Parse(match.Groups[1].Value);

                // Fallback: partition → disk drive association
                var partId = partition["DeviceID"]?.ToString();
                if (!string.IsNullOrEmpty(partId))
                {
                    var diskIdx = ResolveDiskIndexFromPartitionId(partId);
                    if (diskIdx >= 0) return diskIdx;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmartDataService] LogicalDisk map: {ex.Message}");
        }

        // Path 3: Win32_LogicalDiskToPartition query (some systems fail ASSOCIATORS)
        try
        {
            using var mapSearcher = new ManagementObjectSearcher(
                "SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition");
            foreach (ManagementObject map in mapSearcher.Get())
            {
                var dependent = map["Dependent"]?.ToString() ?? "";
                if (!dependent.Contains($"DeviceID=\"{letter}:\"", StringComparison.OrdinalIgnoreCase) &&
                    !dependent.Contains($"DeviceID='{letter}:'", StringComparison.OrdinalIgnoreCase))
                    continue;

                var antecedent = map["Antecedent"]?.ToString() ?? "";
                var match = System.Text.RegularExpressions.Regex.Match(antecedent, @"Disk\s*#\s*(\d+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (match.Success)
                    return int.Parse(match.Groups[1].Value);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmartDataService] LogicalDiskToPartition map: {ex.Message}");
        }

        return -1;
    }

    private static int ResolveDiskIndexFromPartitionId(string partitionDeviceId)
    {
        try
        {
            // Escape single quotes in WQL
            var escaped = partitionDeviceId.Replace("'", "\\'");
            using var searcher = new ManagementObjectSearcher(
                $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{escaped}'}} WHERE AssocClass=Win32_DiskDriveToDiskPartition");
            foreach (ManagementObject disk in searcher.Get())
            {
                var idx = Convert.ToInt32(disk["Index"] ?? -1);
                if (idx >= 0) return idx;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmartDataService] Partition→Disk: {ex.Message}");
        }
        return -1;
    }

    private static void GetDiskDriveInfo(int diskIndex, SmartData data)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                $"SELECT * FROM Win32_DiskDrive WHERE Index={diskIndex}");
            
            foreach (ManagementObject disk in searcher.Get())
            {
                data.Model = disk["Model"]?.ToString()?.Trim() ?? "Unknown";
                data.SerialNumber = disk["SerialNumber"]?.ToString()?.Trim() ?? "Unknown";
                data.FirmwareRevision = disk["FirmwareRevision"]?.ToString()?.Trim() ?? "Unknown";
                data.InterfaceType = disk["InterfaceType"]?.ToString() ?? "Unknown";
                data.MediaType = disk["MediaType"]?.ToString() ?? "Unknown";
                data.Size = Convert.ToInt64(disk["Size"] ?? 0);
                data.DiskIndex = diskIndex;
                data.PnpDeviceId = disk["PNPDeviceID"]?.ToString();
                
                // Detect if NVMe based on interface or model
                var model = data.Model.ToUpperInvariant();
                var iface = data.InterfaceType.ToUpperInvariant();
                data.IsNVMe = iface.Contains("NVME") || iface.Contains("PCIE") || 
                              model.Contains("NVME") || model.Contains("NV");
            }
            
            // Try MSFT_PhysicalDisk for better NVMe info (FW, SN)
            if (data.SerialNumber == "Unknown" || data.FirmwareRevision == "Unknown")
            {
                TryGetPhysicalDiskInfo(diskIndex, data);
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }
    
    private static void TryGetPhysicalDiskInfo(int diskIndex, SmartData data)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "root\\Microsoft\\Windows\\Storage",
                "SELECT * FROM MSFT_PhysicalDisk");
            
            foreach (ManagementObject disk in searcher.Get())
            {
                var deviceId = disk["DeviceId"]?.ToString() ?? "";
                if (deviceId == diskIndex.ToString())
                {
                    // Get better serial number
                    var sn = disk["SerialNumber"]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(sn) && sn != "Unknown")
                        data.SerialNumber = sn;
                    
                    // Get firmware version
                    var fw = disk["FirmwareVersion"]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(fw) && fw != "Unknown")
                        data.FirmwareRevision = fw;
                    
                    // Get model if missing
                    var model = disk["FriendlyName"]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(model) && data.Model == "Unknown")
                        data.Model = model;
                    
                    // Bus type for interface
                    var busType = Convert.ToInt32(disk["BusType"] ?? 0);
                    if (busType == 17) // NVMe
                    {
                        data.IsNVMe = true;
                        data.InterfaceType = "NVMe";
                    }
                    else if (busType == 11) // SATA
                    {
                        data.InterfaceType = "SATA";
                    }
                    
                    break;
                }
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }

    private static void GetSmartAttributes(int diskIndex, SmartData data)
    {
        try
        {
            // Try MSStorageDriver for NVMe
            if (data.IsNVMe)
            {
                GetNVMeSmartData(diskIndex, data);
            }
            else
            {
                GetATASmartData(diskIndex, data);
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }

    private static void GetNVMeSmartData(int diskIndex, SmartData data)
    {
        try
        {
            // Query MSFT_PhysicalDisk for NVMe health info (requires admin)
            using var searcher = new ManagementObjectSearcher(
                "root\\Microsoft\\Windows\\Storage",
                "SELECT * FROM MSFT_PhysicalDisk");
            
            foreach (ManagementObject disk in searcher.Get())
            {
                var deviceId = disk["DeviceId"]?.ToString() ?? "";
                if (deviceId == diskIndex.ToString())
                {
                    // Health status
                    var healthStatus = Convert.ToInt32(disk["HealthStatus"] ?? 0);
                    data.HealthStatus = healthStatus == 0 ? "Healthy" : healthStatus == 1 ? "Warning" : "Unhealthy";
                    
                    // Operational status — recorded as a hint; CalculateHealthScore
                    // applies it as a cap (direct HealthPercent writes are
                    // overwritten by the score recomputation).
                    var opStatus = disk["OperationalStatus"] as ushort[];
                    if (opStatus != null && opStatus.Length > 0)
                    {
                        data.WmiHealthPercentHint = opStatus[0] == 2 ? 100 : opStatus[0] == 3 ? 70 : 50;
                    }
                    
                    // Media type
                    var mediaType = Convert.ToInt32(disk["MediaType"] ?? 0);
                    if (mediaType == 4) data.IsNVMe = true; // SSD
                    
                    break;
                }
            }
            
            // Try to get temperature from MSFT_Disk
            using var diskSearcher = new ManagementObjectSearcher(
                "root\\Microsoft\\Windows\\Storage",
                $"SELECT * FROM MSFT_Disk WHERE Number={diskIndex}");
            
            foreach (ManagementObject disk in diskSearcher.Get())
            {
                // Get reliability counters
                try
                {
                    var result = disk.InvokeMethod("GetReliabilityCounter", null, null);
                }
                catch {
                    // Intentionally empty - exception swallowed
                }
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
        
        // Fallback: try WMI SMART
        GetATASmartData(diskIndex, data);
    }
    
    
    /// <summary>
    /// Get NVMe SMART data from LibreHardwareMonitor sensors
    /// LibreHardwareMonitor reads NVMe health info log directly
    /// </summary>
    private static void GetNVMeDataFromLibreHardwareMonitor(SmartData data)
    {
        var modelSearch = data.Model?.ToUpperInvariant() ?? "";
        HardwareMonitorProvider.Shared.Execute(computer =>
        {
            foreach (var hardware in computer.Hardware)
            {
                if (hardware.HardwareType != HardwareType.Storage) continue;
                
                var hwName = hardware.Name?.ToUpperInvariant() ?? "";
                
                // Match by model name
                if (!string.IsNullOrEmpty(modelSearch) && 
                    !hwName.Contains(modelSearch) && !modelSearch.Contains(hwName))
                    continue;
                
                hardware.Update();
                
                foreach (var sensor in hardware.Sensors)
                {
                    var sensorName = sensor.Name?.ToUpperInvariant() ?? "";
                    
                    // Data sensors (bytes written/read)
                    if (sensor.SensorType == SensorType.Data)
                    {
                        if (sensorName.Contains("WRITTEN") || sensorName.Contains("HOST WRITE"))
                        {
                            // Value is in GB, convert to bytes
                            if (sensor.Value.HasValue)
                                data.TotalBytesWritten = (long)(sensor.Value.Value * 1024 * 1024 * 1024);
                        }
                        else if (sensorName.Contains("READ") || sensorName.Contains("HOST READ"))
                        {
                            if (sensor.Value.HasValue)
                                data.TotalBytesRead = (long)(sensor.Value.Value * 1024 * 1024 * 1024);
                        }
                    }
                    
                    // Level/percentage sensors (percentage used, available spare)
                    // Search ALL sensor types - LibreHardwareMonitor reports differently per drive
                    
                    // Available Spare (not threshold!) - typically 100% for healthy drives
                    if ((sensorName.Contains("SPARE") || sensorName.Contains("RESERVE")) && 
                        !sensorName.Contains("THRESHOLD"))
                    {
                        if (sensor.Value.HasValue && data.AvailableSpare == 0)
                        {
                            data.AvailableSpare = (int)sensor.Value.Value;
                            System.Diagnostics.Debug.WriteLine($"  -> AvailableSpare = {data.AvailableSpare} from [{sensor.SensorType}] {sensor.Name}");
                        }
                    }
                    
                    // Percentage Used - NVMe attribute 0x05
                    // Match: "Percentage Used", "Used Endurance Indicator", "Percent Used"
                    // Don't match: "Lifetime", "Data Units Written", etc.
                    if ((sensorName.Contains("PERCENTAGE") && sensorName.Contains("USED")) ||
                        (sensorName.Contains("PERCENT") && sensorName.Contains("USED")) ||
                        sensorName.Contains("ENDURANCE INDICATOR") ||
                        sensorName == "USED")
                    {
                        if (sensor.Value.HasValue && data.PercentageUsed == 0)
                        {
                            data.PercentageUsed = (int)sensor.Value.Value;
                            System.Diagnostics.Debug.WriteLine($"  -> PercentageUsed = {data.PercentageUsed} from [{sensor.SensorType}] {sensor.Name}");
                        }
                    }
                    
                    // Available Spare Threshold
                    if (sensorName.Contains("THRESHOLD") && sensor.Value.HasValue)
                    {
                        data.AvailableSpareThreshold = (int)sensor.Value.Value;
                    }
                    
                    // Raw sensors (power on hours, power cycles, etc.)
                    // Check ALL sensor types - different drivers report differently
                    if (sensorName.Contains("POWER ON") || sensorName.Contains("POWER-ON") || 
                        sensorName.Contains("HOURS") || sensorName.Contains("POH"))
                    {
                        if (sensor.Value.HasValue && data.PowerOnHours == 0)
                            data.PowerOnHours = (int)sensor.Value.Value;
                    }
                    
                    if (sensorName.Contains("POWER CYCLE") || sensorName.Contains("POWER-CYCLE") ||
                        sensorName.Contains("POWER_CYCLE") || sensorName.Contains("CYCLES"))
                    {
                        if (sensor.Value.HasValue && data.PowerCycleCount == 0)
                            data.PowerCycleCount = (int)sensor.Value.Value;
                    }
                    
                    if (sensorName.Contains("UNSAFE SHUTDOWN") || sensorName.Contains("UNSAFE_SHUTDOWN"))
                    {
                        if (sensor.Value.HasValue)
                            data.UnsafeShutdowns = (int)sensor.Value.Value;
                    }
                    
                    if (sensorName.Contains("MEDIA ERROR") || sensorName.Contains("MEDIA_ERROR"))
                    {
                        if (sensor.Value.HasValue)
                            data.MediaErrors = (int)sensor.Value.Value;
                    }
                    
                    // Temperature
                    if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue)
                    {
                        if (data.Temperature == 0)
                            data.Temperature = (int)sensor.Value.Value;
                        
                        // Get warning/critical thresholds if available
                        if (sensorName.Contains("WARNING"))
                            data.WarningTemp = (int)sensor.Value.Value;
                        else if (sensorName.Contains("CRITICAL"))
                            data.CriticalTemp = (int)sensor.Value.Value;
                    }
                }
                
                // Found matching drive, stop searching
                break;
            }
            return true;
        }, false);
    }

    private static void GetATASmartData(int diskIndex, SmartData data)
    {
        try
        {
            // Get SMART data from WMI
            using var searcher = new ManagementObjectSearcher(
                "root\\WMI",
                "SELECT * FROM MSStorageDriver_ATAPISmartData");
            
            var smart = FindSmartWmiInstance(searcher.Get(), data.PnpDeviceId);
            if (smart != null)
            {
                var vendorSpecific = smart["VendorSpecific"] as byte[];
                if (vendorSpecific != null && vendorSpecific.Length >= 362)
                {
                    // Parse SMART attributes (CrystalDiskInfo style)
                    // Each attribute is 12 bytes starting at offset 2
                    for (int i = 2; i < vendorSpecific.Length - 12; i += 12)
                    {
                        var attrId = vendorSpecific[i];
                        if (attrId == 0) continue;
                        
                        // Get current, worst, threshold values
                        var current = vendorSpecific[i + 3];
                        var worst = vendorSpecific[i + 4];
                        
                        // Get raw value (6 bytes)
                        var rawValue = BitConverter.ToInt64(
                            new byte[] { 
                                vendorSpecific[i + 5], vendorSpecific[i + 6], 
                                vendorSpecific[i + 7], vendorSpecific[i + 8],
                                vendorSpecific[i + 9], vendorSpecific[i + 10], 0, 0 
                            }, 0);
                        
                        // Store attribute for detailed view
                        data.SmartAttributes[attrId] = new SmartAttribute
                        {
                            Id = attrId,
                            Current = current,
                            Worst = worst,
                            RawValue = rawValue
                        };
                        
                        switch (attrId)
                        {
                            case SMART_ID_RAW_READ_ERROR_RATE:
                                data.RawReadErrorRate = (int)rawValue;
                                break;
                            case SMART_ID_REALLOCATED_SECTORS_COUNT:
                                data.ReallocatedSectors = (int)rawValue;
                                break;
                            case SMART_ID_POWER_ON_HOURS:
                                data.PowerOnHours = (int)rawValue;
                                break;
                            case SMART_ID_POWER_CYCLE_COUNT:
                                data.PowerCycleCount = (int)rawValue;
                                break;
                            case SMART_ID_TEMPERATURE_CELSIUS:
                            case 190: // Airflow Temperature
                                data.Temperature = (int)(rawValue & 0xFF);
                                break;
                            case SMART_ID_REALLOCATION_EVENT_COUNT:
                                data.ReallocationEventCount = (int)rawValue;
                                break;
                            case SMART_ID_CURRENT_PENDING_SECTOR:
                                data.PendingSectors = (int)rawValue;
                                break;
                            case SMART_ID_UNCORRECTABLE_SECTOR_COUNT:
                                data.UncorrectableSectors = (int)rawValue;
                                break;
                            case SMART_ID_UDMA_CRC_ERROR_COUNT:
                                data.CrcErrorCount = (int)rawValue;
                                break;
                            case SMART_ID_TOTAL_LBA_WRITTEN:
                                data.TotalBytesWritten = rawValue * 512; // Convert to bytes
                                break;
                            case SMART_ID_TOTAL_LBA_READ:
                                data.TotalBytesRead = rawValue * 512;
                                break;
                            case SMART_ID_SPIN_RETRY_COUNT:
                                data.SpinRetryCount = (int)rawValue;
                                break;
                        }
                    }
                }
            }
            
            // Get threshold data for health calculation
            GetSmartThresholds(diskIndex, data);
            
            // Get failure prediction status
            GetFailurePrediction(diskIndex, data);
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
        
        // Set health status based on percent
        if (string.IsNullOrEmpty(data.HealthStatus) || data.HealthStatus == "Unknown")
        {
            data.HealthStatus = data.HealthPercent >= 90 ? "Good" : 
                               data.HealthPercent >= 70 ? "Caution" : 
                               data.HealthPercent >= 50 ? "Bad" : "Critical";
        }
    }
    
    private static void GetSmartThresholds(int diskIndex, SmartData data)
    {
        try
        {
            using var thresholdSearcher = new ManagementObjectSearcher(
                "root\\WMI",
                "SELECT * FROM MSStorageDriver_FailurePredictThresholds");
            
            var threshold = FindSmartWmiInstance(thresholdSearcher.Get(), data.PnpDeviceId);
            if (threshold != null)
            {
                var thresholdData = threshold["VendorSpecific"] as byte[];
                if (thresholdData != null && thresholdData.Length >= 362)
                {
                    // Parse thresholds - each is 12 bytes
                    for (int i = 2; i < thresholdData.Length - 12; i += 12)
                    {
                        var attrId = thresholdData[i];
                        if (attrId == 0) continue;
                        
                        var thresholdValue = thresholdData[i + 1];
                        
                        if (data.SmartAttributes.TryGetValue(attrId, out var attr))
                        {
                            attr.Threshold = thresholdValue;
                            
                            // Check if current value is below threshold
                            if (attr.Current > 0 && thresholdValue > 0 && attr.Current <= thresholdValue)
                            {
                                data.HasCriticalAttribute = true;
                            }
                        }
                    }
                }
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }
    
    private static void GetFailurePrediction(int diskIndex, SmartData data)
    {
        try
        {
            using var statusSearcher = new ManagementObjectSearcher(
                "root\\WMI",
                "SELECT * FROM MSStorageDriver_FailurePredictStatus");
            
            var status = FindSmartWmiInstance(statusSearcher.Get(), data.PnpDeviceId);
            if (status != null)
            {
                var predictFailure = Convert.ToBoolean(status["PredictFailure"] ?? false);
                data.PredictFailure = predictFailure;

                if (predictFailure)
                {
                    data.HasCriticalAttribute = true;
                }
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }

    /// <summary>
    /// Match MSStorageDriver_* InstanceName to Win32_DiskDrive.PNPDeviceID.
    /// Sequential WMI order is not DiskIndex — never fall back to ordinal except
    /// when the namespace has exactly one instance.
    /// </summary>
    internal static bool SmartInstanceMatchesDisk(string? instanceName, string? pnpDeviceId)
    {
        if (string.IsNullOrWhiteSpace(instanceName) || string.IsNullOrWhiteSpace(pnpDeviceId))
            return false;

        static string Norm(string s)
        {
            s = s.Trim().ToUpperInvariant().Replace('/', '\\');
            if (s.EndsWith("_0", StringComparison.Ordinal))
                s = s[..^2];
            return s;
        }

        var inst = Norm(instanceName);
        var pnp = Norm(pnpDeviceId);
        if (inst.StartsWith(pnp, StringComparison.Ordinal) || pnp.StartsWith(inst, StringComparison.Ordinal))
            return true;

        var pnpTail = pnp.Split('\\', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        return !string.IsNullOrEmpty(pnpTail) && inst.Contains(pnpTail, StringComparison.Ordinal);
    }

    private static ManagementObject? FindSmartWmiInstance(ManagementObjectCollection collection, string? pnpDeviceId)
    {
        ManagementObject? only = null;
        var count = 0;
        foreach (ManagementObject obj in collection)
        {
            count++;
            only = obj;
            if (SmartInstanceMatchesDisk(obj["InstanceName"]?.ToString(), pnpDeviceId))
                return obj;
        }
        return count == 1 ? only : null;
    }
    
    /// <summary>
}
