using System.Buffers.Binary;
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
            foreach (var disk in NativeWmiClient.Query("SELECT * FROM Win32_DiskDrive"))
            {
                var index = Convert.ToInt32(disk.GetValueOrDefault("Index") ?? -1);
                if (index < 0) continue;

                var data = new SmartData();
                data.Model = disk.GetValueOrDefault("Model")?.ToString()?.Trim() ?? "Unknown";
                data.SerialNumber = disk.GetValueOrDefault("SerialNumber")?.ToString()?.Trim() ?? "Unknown";
                data.FirmwareRevision = disk.GetValueOrDefault("FirmwareRevision")?.ToString()?.Trim() ?? "Unknown";
                data.InterfaceType = disk.GetValueOrDefault("InterfaceType")?.ToString() ?? "Unknown";
                data.MediaType = disk.GetValueOrDefault("MediaType")?.ToString() ?? "Unknown";
                data.Size = Convert.ToInt64(disk.GetValueOrDefault("Size") ?? 0);
                data.DiskIndex = index;
                data.PnpDeviceId = disk.GetValueOrDefault("PNPDeviceID")?.ToString();

                // Detect NVMe (tightened: avoid matching unrelated "NV" substrings)
                data.IsNVMe = IsNvmeDrive(data.Model, data.InterfaceType);

                // Get SMART data
                GetSmartAttributes(index, data);
                if (data.IsNVMe && !string.IsNullOrEmpty(data.Model))
                {
                    GetNVMeDataFromLibreHardwareMonitor(data);
                }
                if (data.Temperature == 0 && !string.IsNullOrEmpty(data.Model))
                {
                    data.Temperature = GetStorageTemperature(data.Model);
                }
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
    /// Map drive letter → Win32_DiskDrive.Index using bulk MSFT_Partition lookup
    /// (with bulk Win32_LogicalDiskToPartition fallback). Zero N+1 ASSOCIATORS queries.
    /// </summary>
    private static int GetPhysicalDiskIndex(string driveLetter)
    {
        var letter = (driveLetter ?? "").Trim().TrimEnd(':', '\\');
        if (letter.Length == 0) return -1;
        var key = char.ToUpperInvariant(letter[0]) + ":";

        var map = GetDriveLetterToDiskIndexMap();
        return map.TryGetValue(key, out var idx) ? idx : -1;
    }

    internal static char? TryExtractDriveLetter(object? dlObj)
    {
        if (dlObj == null)
            return null;

        int code = dlObj switch
        {
            char ch => ch,
            ushort u16 => u16,
            short i16 when i16 > 0 => i16,
            int i32 when i32 > 0 => i32,
            uint u32 when u32 <= char.MaxValue => (int)u32,
            _ => -1
        };

        if (code >= 0)
        {
            if (code is >= 'A' and <= 'Z')
                return (char)code;
            if (code is >= 'a' and <= 'z')
                return char.ToUpperInvariant((char)code);
            return null;
        }

        var dlStr = dlObj.ToString()?.Trim().TrimEnd(':', '\\') ?? "";
        if (dlStr.Length >= 1 && char.IsLetter(dlStr[0]) &&
            (dlStr[0] is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z')))
        {
            return char.ToUpperInvariant(dlStr[0]);
        }

        return null;
    }

    internal static Dictionary<string, int> GetDriveLetterToDiskIndexMap()
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Path 1: Bulk MSFT_Partition query (single WMI call for all volumes)
        try
        {
            foreach (var part in NativeWmiClient.Query(
                "SELECT DiskNumber, DriveLetter FROM MSFT_Partition WHERE DriveLetter IS NOT NULL",
                @"root\Microsoft\Windows\Storage"))
            {
                var letter = TryExtractDriveLetter(part.GetValueOrDefault("DriveLetter"));
                if (letter is null) continue;

                var num = Convert.ToInt32(part.GetValueOrDefault("DiskNumber") ?? -1);
                if (num >= 0)
                    map[$"{letter.Value}:"] = num;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmartDataService] MSFT_Partition bulk map: {ex.Message}");
        }

        if (map.Count > 0)
            return map;

        // Path 2: Bulk Win32_LogicalDiskToPartition query (single WMI call fallback)
        try
        {
            foreach (var rel in NativeWmiClient.Query("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition"))
            {
                var dependent = rel.GetValueOrDefault("Dependent")?.ToString() ?? "";
                var antecedent = rel.GetValueOrDefault("Antecedent")?.ToString() ?? "";

                var driveMatch = System.Text.RegularExpressions.Regex.Match(
                    dependent, @"DeviceID=[""']([A-Za-z]:)[""']",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var diskMatch = System.Text.RegularExpressions.Regex.Match(
                    antecedent, @"Disk\s*#\s*(\d+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (driveMatch.Success && diskMatch.Success &&
                    int.TryParse(diskMatch.Groups[1].Value, out var diskIdx))
                {
                    map[driveMatch.Groups[1].Value.ToUpperInvariant()] = diskIdx;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmartDataService] LogicalDiskToPartition bulk map: {ex.Message}");
        }

        return map;
    }

    private static void GetDiskDriveInfo(int diskIndex, SmartData data)
    {
        try
        {
            foreach (var disk in NativeWmiClient.Query($"SELECT * FROM Win32_DiskDrive WHERE Index={diskIndex}"))
            {
                data.Model = disk.GetValueOrDefault("Model")?.ToString()?.Trim() ?? "Unknown";
                data.SerialNumber = disk.GetValueOrDefault("SerialNumber")?.ToString()?.Trim() ?? "Unknown";
                data.FirmwareRevision = disk.GetValueOrDefault("FirmwareRevision")?.ToString()?.Trim() ?? "Unknown";
                data.InterfaceType = disk.GetValueOrDefault("InterfaceType")?.ToString() ?? "Unknown";
                data.MediaType = disk.GetValueOrDefault("MediaType")?.ToString() ?? "Unknown";
                data.Size = Convert.ToInt64(disk.GetValueOrDefault("Size") ?? 0);
                data.DiskIndex = diskIndex;
                data.PnpDeviceId = disk.GetValueOrDefault("PNPDeviceID")?.ToString();

                // Detect if NVMe based on interface or model
                data.IsNVMe = IsNvmeDrive(data.Model, data.InterfaceType);
            }
            
            // Always enrich from MSFT_PhysicalDisk (firmware, serial, bus type)
            TryGetPhysicalDiskInfo(diskIndex, data);
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }
    
    private static void TryGetPhysicalDiskInfo(int diskIndex, SmartData data)
    {
        try
        {
            foreach (var disk in NativeWmiClient.Query("SELECT * FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage"))
            {
                var deviceId = disk.GetValueOrDefault("DeviceId")?.ToString() ?? "";
                if (deviceId == diskIndex.ToString())
                {
                    // Get better serial number
                    var sn = disk.GetValueOrDefault("SerialNumber")?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(sn) && sn != "Unknown")
                        data.SerialNumber = sn;

                    // Get firmware version
                    var fw = disk.GetValueOrDefault("FirmwareVersion")?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(fw) && fw != "Unknown")
                        data.FirmwareRevision = fw;

                    // Get model if missing
                    var model = disk.GetValueOrDefault("FriendlyName")?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(model) && data.Model == "Unknown")
                        data.Model = model;

                    // Bus type for interface
                    var busType = Convert.ToInt32(disk.GetValueOrDefault("BusType") ?? 0);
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
            // Always query MSFT_PhysicalDisk + MSFT_StorageReliabilityCounter for BOTH NVMe and SATA drives
            // (provides PowerOnHours, Wear, Temperature, HealthStatus in user mode without admin!)
            TryReadMsftPhysicalDiskAndReliability(diskIndex, data);

            if (data.IsNVMe)
            {
                // User-mode IOCTL_STORAGE_QUERY_PROPERTY NVMe log page 0x02 (SMART / Health Info)
                TryReadNvmeLogPageViaIoctl(diskIndex, data);
            }

            // ATA WMI SMART (admin or bridged NVMe/SATA drivers)
            GetATASmartData(diskIndex, data);
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }

    internal static bool IsNvmeDrive(string? model, string? interfaceType)
    {
        var iface = interfaceType?.ToUpperInvariant() ?? "";
        if (iface.Contains("NVME") || iface.Contains("PCIE") || iface.Contains("NVM EXPRESS"))
            return true;

        var modelUpper = model?.ToUpperInvariant() ?? "";
        return StorageTestService.IsNvmeByModelName(modelUpper);
    }

    internal static int ClampRawToInt32(long rawValue) =>
        rawValue <= 0 ? 0 : (int)Math.Min(rawValue, int.MaxValue);

    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
    private const uint GENERIC_READ = 0x80000000;
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ = 0x00000001;
    private const uint FILE_SHARE_WRITE = 0x00000002;
    private const uint OPEN_EXISTING = 3;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode,
        byte[] lpInBuffer, int nInBufferSize,
        byte[] lpOutBuffer, int nOutBufferSize, out int lpBytesReturned, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    private static void TryReadMsftPhysicalDiskAndReliability(int diskIndex, SmartData data)
    {
        try
        {
            // 1) Query MSFT_PhysicalDisk -> health status
            foreach (var disk in NativeWmiClient.Query("SELECT * FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage"))
            {
                var deviceId = disk.GetValueOrDefault("DeviceId")?.ToString() ?? "";
                if (deviceId != diskIndex.ToString())
                    continue;

                // HealthStatus: 0=Healthy, 1=Warning, 2=Unhealthy, 5=Unknown
                var healthStatus = Convert.ToInt32(disk.GetValueOrDefault("HealthStatus") ?? 5);
                var mappedStatus = healthStatus switch
                {
                    0 => "Healthy",
                    1 => "Warning",
                    2 => "Unhealthy",
                    _ => "Unknown"
                };
                data.WmiHealthStatus = mappedStatus;
                data.HealthStatus = mappedStatus;

                // OperationalStatus hint — never override "Unhealthy" back to 100
                if (disk.GetValueOrDefault("OperationalStatus") is Array opArr && opArr.Length > 0)
                {
                    var op0 = Convert.ToInt32(opArr.GetValue(0));
                    var opHint = op0 == 2 ? 100 : op0 == 3 ? 70 : 50;
                    if (string.Equals(mappedStatus, "Unhealthy", StringComparison.OrdinalIgnoreCase))
                        opHint = Math.Min(opHint, 30);
                    else if (string.Equals(mappedStatus, "Warning", StringComparison.OrdinalIgnoreCase))
                        opHint = Math.Min(opHint, 75);
                    data.WmiHealthPercentHint = opHint;
                }

                // BusType 17 = NVMe, 11 = SATA
                var busType = Convert.ToInt32(disk.GetValueOrDefault("BusType") ?? 0);
                if (busType == 17) data.IsNVMe = true;

                // Enrich FirmwareRevision if still missing
                var fw = disk.GetValueOrDefault("FirmwareVersion")?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(fw) && (string.IsNullOrEmpty(data.FirmwareRevision) || data.FirmwareRevision == "Unknown"))
                    data.FirmwareRevision = fw;

                break;
            }
        }
        catch {
            // Intentionally empty - WMI Storage namespace unavailable
        }

        // Query MSFT_StorageReliabilityCounter matching DeviceId
        if (!data.HasSmartData || data.PowerOnHours == 0)
        {
            try
            {
                foreach (var counter in NativeWmiClient.Query(
                    $"SELECT * FROM MSFT_StorageReliabilityCounter WHERE DeviceId = '{diskIndex}'",
                    @"root\Microsoft\Windows\Storage"))
                {
                    ApplyReliabilityCounterObject(counter, data);
                    break;
                }
            }
            catch { /* Reliability counters direct query unavailable */ }
        }
    }

    private static bool ApplyReliabilityCounterObject(Dictionary<string, object?> counter, SmartData data)
    {
        bool any = false;
        try
        {
            var temp = counter.GetValueOrDefault("Temperature");
            if (temp != null)
            {
                var t = Convert.ToInt32(temp);
                if (t > 0 && t < 150)
                {
                    if (data.Temperature == 0) data.Temperature = t;
                    any = true;
                }
            }

            var wear = counter.GetValueOrDefault("Wear");
            if (wear != null)
            {
                var w = Convert.ToInt32(wear);
                if (w >= 0 && w <= 255)
                {
                    if (data.PercentageUsed == 0) data.PercentageUsed = w;
                    any = true;
                }
            }

            var poh = counter.GetValueOrDefault("PowerOnHours");
            if (poh != null)
            {
                var h = ClampRawToInt32(Convert.ToInt64(poh));
                if (h > 0 && data.PowerOnHours == 0)
                    data.PowerOnHours = h;
                any = true;
            }

            var cycles = counter.GetValueOrDefault("StartStopCycleCount");
            if (cycles != null)
            {
                var c = ClampRawToInt32(Convert.ToInt64(cycles));
                if (c > 0 && data.PowerCycleCount == 0)
                    data.PowerCycleCount = c;
                any = true;
            }

            var readUncorrected = counter.GetValueOrDefault("ReadErrorsUncorrected") != null
                ? ClampRawToInt32(Convert.ToInt64(counter["ReadErrorsUncorrected"])) : 0;
            var writeUncorrected = counter.GetValueOrDefault("WriteErrorsUncorrected") != null
                ? ClampRawToInt32(Convert.ToInt64(counter["WriteErrorsUncorrected"])) : 0;
            if (readUncorrected > 0 || writeUncorrected > 0)
            {
                data.MediaErrors = Math.Max(data.MediaErrors, readUncorrected + writeUncorrected);
                any = true;
            }

            if (any)
                data.HasSmartData = true;
        }
        catch
        {
            // Ignore malformed WMI property
        }
        return any;
    }

    internal const int NvmeIoctlInputBufferSize = 560; // STORAGE_PROPERTY_QUERY (8) + STORAGE_PROTOCOL_SPECIFIC_DATA (40) + 512B log page buffer for stornvme.sys

    internal static byte[] BuildNvmeHealthLogQueryBuffer(int propertyId)
    {
        var inBuf = new byte[NvmeIoctlInputBufferSize];
        BinaryPrimitives.WriteInt32LittleEndian(inBuf.AsSpan(0, 4), propertyId);
        BinaryPrimitives.WriteInt32LittleEndian(inBuf.AsSpan(4, 4), 0); // PropertyStandardQuery
        BinaryPrimitives.WriteUInt32LittleEndian(inBuf.AsSpan(8, 4), 3); // ProtocolTypeNvme
        BinaryPrimitives.WriteUInt32LittleEndian(inBuf.AsSpan(12, 4), 2); // NVMeDataTypeLogPage
        BinaryPrimitives.WriteUInt32LittleEndian(inBuf.AsSpan(16, 4), 0x02); // SMART / Health Log Page
        BinaryPrimitives.WriteUInt32LittleEndian(inBuf.AsSpan(20, 4), 0xFFFFFFFF); // Controller-level
        BinaryPrimitives.WriteUInt32LittleEndian(inBuf.AsSpan(24, 4), 40); // ProtocolDataOffset
        BinaryPrimitives.WriteUInt32LittleEndian(inBuf.AsSpan(28, 4), 512); // ProtocolDataLength
        return inBuf;
    }

    private static bool TryReadNvmeLogPageViaIoctl(int diskIndex, SmartData data)
    {
        if (!OperatingSystem.IsWindows())
            return false;

        // Try user-mode read/0 access first (some storage stacks allow GENERIC_READ or 0, others require RW)
        uint[] accessModes = [GENERIC_READ, 0, GENERIC_READ | GENERIC_WRITE];
        foreach (var access in accessModes)
        {
            var handle = CreateFile(
                $"\\\\.\\PhysicalDrive{diskIndex}",
                access,
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                0,
                IntPtr.Zero);

            if (handle == IntPtr.Zero || handle == new IntPtr(-1))
                continue;

            try
            {
                // Try StorageAdapterProtocolSpecificProperty (49) and StorageDeviceProtocolSpecificProperty (50)
                int[] propertyIds = [49, 50];
                foreach (var propId in propertyIds)
                {
                    var inBuf = BuildNvmeHealthLogQueryBuffer(propId);
                    var outBuf = new byte[4096];
                    if (!DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, inBuf, inBuf.Length,
                        outBuf, outBuf.Length, out int bytesReturned, IntPtr.Zero))
                    {
                        continue;
                    }

                    if (bytesReturned < 8 + 40 + 512)
                        continue;

                    int dataOffset = BinaryPrimitives.ReadInt32LittleEndian(outBuf.AsSpan(24, 4));
                    int dataLength = BinaryPrimitives.ReadInt32LittleEndian(outBuf.AsSpan(28, 4));
                    int payloadStart = 8 + dataOffset;
                    if (dataOffset < 40 || dataLength < 512 || payloadStart < 48 || payloadStart + 512 > bytesReturned)
                        continue;

                    if (TryParseNvmeHealthLogPage(outBuf.AsSpan(payloadStart, 512), data))
                        return true;
                }
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        return false;
    }

    internal static bool TryParseNvmeHealthLogPage(ReadOnlySpan<byte> logPage, SmartData data)
    {
        if (logPage.Length < 192)
            return false;

        byte criticalWarning = logPage[0];
        if (criticalWarning != 0)
            data.HasCriticalAttribute = true;

        int tempKelvin = BinaryPrimitives.ReadUInt16LittleEndian(logPage.Slice(1, 2));
        if (tempKelvin > 273 && tempKelvin < 423)
            data.Temperature = tempKelvin - 273;

        byte availSpare = logPage[3];
        byte availSpareThresh = logPage[4];
        byte pctUsed = logPage[5];

        if (availSpare <= 100)
        {
            data.AvailableSpare = availSpare;
            data.HasAvailableSpare = true;
        }
        if (availSpareThresh <= 100)
            data.AvailableSpareThreshold = availSpareThresh;
        data.PercentageUsed = pctUsed;

        ulong dataUnitsRead = BinaryPrimitives.ReadUInt64LittleEndian(logPage.Slice(32, 8));
        ulong dataUnitsWritten = BinaryPrimitives.ReadUInt64LittleEndian(logPage.Slice(48, 8));
        // 1 NVMe data unit = 1000 * 512 bytes = 512,000 bytes
        const ulong bytesPerUnit = 512_000UL;
        if (dataUnitsRead > 0)
            data.TotalBytesRead = dataUnitsRead > (ulong)long.MaxValue / bytesPerUnit
                ? long.MaxValue
                : (long)(dataUnitsRead * bytesPerUnit);
        if (dataUnitsWritten > 0)
            data.TotalBytesWritten = dataUnitsWritten > (ulong)long.MaxValue / bytesPerUnit
                ? long.MaxValue
                : (long)(dataUnitsWritten * bytesPerUnit);

        ulong powerCycles = BinaryPrimitives.ReadUInt64LittleEndian(logPage.Slice(112, 8));
        ulong powerOnHours = BinaryPrimitives.ReadUInt64LittleEndian(logPage.Slice(128, 8));
        ulong unsafeShutdowns = BinaryPrimitives.ReadUInt64LittleEndian(logPage.Slice(144, 8));
        ulong mediaErrors = BinaryPrimitives.ReadUInt64LittleEndian(logPage.Slice(160, 8));
        ulong errorLogEntries = BinaryPrimitives.ReadUInt64LittleEndian(logPage.Slice(176, 8));

        data.PowerCycleCount = powerCycles > int.MaxValue ? int.MaxValue : (int)powerCycles;
        data.PowerOnHours = powerOnHours > int.MaxValue ? int.MaxValue : (int)powerOnHours;
        data.UnsafeShutdowns = unsafeShutdowns > int.MaxValue ? int.MaxValue : (int)unsafeShutdowns;
        data.MediaErrors = mediaErrors > int.MaxValue ? int.MaxValue : (int)mediaErrors;
        data.ErrorLogEntries = errorLogEntries > int.MaxValue ? int.MaxValue : (int)errorLogEntries;

        data.HasSmartData = true;
        return true;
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
                    ApplyLhmStorageSensor(data, sensor.SensorType, sensor.Name, sensor.Value);
                }
                
                // Found matching drive, stop searching
                break;
            }
            return true;
        }, false);
    }

    internal static void ApplyLhmStorageSensor(SmartData data, SensorType sensorType, string? name, float? value)
    {
        var sensorName = name?.ToUpperInvariant() ?? "";

        // Data sensors (bytes written/read)
        if (sensorType == SensorType.Data)
        {
            if (sensorName.Contains("WRITTEN") || sensorName.Contains("HOST WRITE"))
            {
                if (value.HasValue)
                {
                    data.TotalBytesWritten = (long)(value.Value * 1024 * 1024 * 1024);
                    data.HasSmartData = true;
                }
            }
            else if (sensorName.Contains("READ") || sensorName.Contains("HOST READ"))
            {
                if (value.HasValue)
                {
                    data.TotalBytesRead = (long)(value.Value * 1024 * 1024 * 1024);
                    data.HasSmartData = true;
                }
            }
        }

        // Available Spare (not threshold!) — track explicitly because AvailableSpare defaults to 100
        if ((sensorName.Contains("SPARE") || sensorName.Contains("RESERVE")) &&
            !sensorName.Contains("THRESHOLD"))
        {
            if (value.HasValue && !data.HasAvailableSpare)
            {
                var spare = (int)value.Value;
                if (spare >= 0 && spare <= 100)
                {
                    data.AvailableSpare = spare;
                    data.HasAvailableSpare = true;
                    data.HasSmartData = true;
                    System.Diagnostics.Debug.WriteLine($"  -> AvailableSpare = {data.AvailableSpare} from [{sensorType}] {name}");
                }
            }
        }

        // Percentage Used - NVMe attribute 0x05
        if ((sensorName.Contains("PERCENTAGE") && sensorName.Contains("USED")) ||
            (sensorName.Contains("PERCENT") && sensorName.Contains("USED")) ||
            sensorName.Contains("ENDURANCE INDICATOR") ||
            sensorName == "USED")
        {
            if (value.HasValue && data.PercentageUsed == 0)
            {
                data.PercentageUsed = (int)value.Value;
                data.HasSmartData = true;
                System.Diagnostics.Debug.WriteLine($"  -> PercentageUsed = {data.PercentageUsed} from [{sensorType}] {name}");
            }
        }

        // Available Spare Threshold — must be a spare/reserve threshold, never temperature threshold
        if ((sensorName.Contains("SPARE") || sensorName.Contains("RESERVE")) &&
            sensorName.Contains("THRESHOLD") &&
            !sensorName.Contains("TEMP") &&
            value.HasValue)
        {
            var thresh = (int)value.Value;
            if (thresh >= 0 && thresh <= 100)
                data.AvailableSpareThreshold = thresh;
        }

        // Raw sensors (power on hours, power cycles, etc.)
        if (sensorName.Contains("POWER ON") || sensorName.Contains("POWER-ON") ||
            sensorName.Contains("HOURS") || sensorName.Contains("POH"))
        {
            if (value.HasValue && data.PowerOnHours == 0)
            {
                data.PowerOnHours = (int)value.Value;
                data.HasSmartData = true;
            }
        }

        if (sensorName.Contains("POWER CYCLE") || sensorName.Contains("POWER-CYCLE") ||
            sensorName.Contains("POWER_CYCLE") || sensorName.Contains("CYCLES"))
        {
            if (value.HasValue && data.PowerCycleCount == 0)
            {
                data.PowerCycleCount = (int)value.Value;
                data.HasSmartData = true;
            }
        }

        if (sensorName.Contains("UNSAFE SHUTDOWN") || sensorName.Contains("UNSAFE_SHUTDOWN"))
        {
            if (value.HasValue)
            {
                data.UnsafeShutdowns = (int)value.Value;
                data.HasSmartData = true;
            }
        }

        if (sensorName.Contains("MEDIA ERROR") || sensorName.Contains("MEDIA_ERROR"))
        {
            if (value.HasValue)
            {
                data.MediaErrors = (int)value.Value;
                data.HasSmartData = true;
            }
        }

        // Temperature (exclude warning/critical threshold sensors from overwriting current temp)
        if (sensorType == SensorType.Temperature && value.HasValue)
        {
            if (sensorName.Contains("WARNING"))
            {
                data.WarningTemp = (int)value.Value;
            }
            else if (sensorName.Contains("CRITICAL"))
            {
                data.CriticalTemp = (int)value.Value;
            }
            else if (!sensorName.Contains("THRESHOLD") && data.Temperature == 0)
            {
                data.Temperature = (int)value.Value;
                data.HasSmartData = true;
            }
        }
    }

    private static void GetATASmartData(int diskIndex, SmartData data)
    {
        try
        {
            // Get SMART data from WMI
            var results = NativeWmiClient.Query("SELECT * FROM MSStorageDriver_ATAPISmartData", @"root\WMI");
            var smart = FindSmartWmiInstance(results, data.PnpDeviceId);
            if (smart != null)
            {
                var vendorSpecific = smart.GetValueOrDefault("VendorSpecific") as byte[];
                if (vendorSpecific != null)
                {
                    ParseAtaVendorSpecificAttributes(vendorSpecific, data);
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
    }

    internal static void ParseAtaVendorSpecificAttributes(byte[] vendorSpecific, SmartData data)
    {
        if (vendorSpecific.Length < 362) return;

        // Parse SMART attributes (CrystalDiskInfo style): 30 slots of 12 bytes starting at offset 2
        for (int i = 2; i + 12 <= vendorSpecific.Length; i += 12)
        {
            var attrId = vendorSpecific[i];
            if (attrId == 0) continue;

            var current = vendorSpecific[i + 3];
            var worst = vendorSpecific[i + 4];

            var rawValue = BitConverter.ToInt64(
                new byte[] {
                    vendorSpecific[i + 5], vendorSpecific[i + 6],
                    vendorSpecific[i + 7], vendorSpecific[i + 8],
                    vendorSpecific[i + 9], vendorSpecific[i + 10], 0, 0
                }, 0);

            // ID 188 (Command Timeout) packs 3x 16-bit vendor sub-counters in 48 bits; mask low 16 bits
            if (attrId == 188)
                rawValue &= 0xFFFF;

            data.SmartAttributes[attrId] = new SmartAttribute
            {
                Id = attrId,
                Current = current,
                Worst = worst,
                RawValue = rawValue
            };
            data.HasSmartData = true;

            switch (attrId)
            {
                case SMART_ID_RAW_READ_ERROR_RATE:
                    data.RawReadErrorRate = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_REALLOCATED_SECTORS_COUNT:
                    data.ReallocatedSectors = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_POWER_ON_HOURS:
                    data.PowerOnHours = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_POWER_CYCLE_COUNT:
                    data.PowerCycleCount = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_TEMPERATURE_CELSIUS:
                case 190: // Airflow Temperature
                    data.Temperature = (int)(rawValue & 0xFF);
                    break;
                case SMART_ID_REALLOCATION_EVENT_COUNT:
                    data.ReallocationEventCount = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_CURRENT_PENDING_SECTOR:
                    data.PendingSectors = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_UNCORRECTABLE_SECTOR_COUNT:
                    data.UncorrectableSectors = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_UDMA_CRC_ERROR_COUNT:
                    data.CrcErrorCount = ClampRawToInt32(rawValue);
                    break;
                case SMART_ID_TOTAL_LBA_WRITTEN:
                    data.TotalBytesWritten = rawValue > 0 ? rawValue * 512 : 0;
                    break;
                case SMART_ID_TOTAL_LBA_READ:
                    data.TotalBytesRead = rawValue > 0 ? rawValue * 512 : 0;
                    break;
                case SMART_ID_SPIN_RETRY_COUNT:
                    data.SpinRetryCount = ClampRawToInt32(rawValue);
                    break;
                case 177: // Wear Leveling Count (SATA SSD)
                case 202: // Percent Lifetime Remaining / Used (Crucial/Micron SATA SSD)
                case 231: // SSD Life Left (Kingston/Phison/SandForce SATA SSD)
                case 233: // Media Wearout Indicator (Intel/SanDisk SATA SSD)
                    if (!data.IsNVMe && (current > 0 || worst > 0 || (attrId == 202 && rawValue is > 0 and <= 100)))
                    {
                        int remaining = Math.Clamp((int)current, 0, 100);
                        if (attrId == 202 && rawValue is > 0 and <= 100)
                        {
                            int fromRaw = Math.Clamp(100 - (int)rawValue, 0, 100);
                            remaining = current > 0 ? Math.Min(remaining, fromRaw) : fromRaw;
                        }
                        int used = Math.Clamp(100 - remaining, 0, 100);
                        data.PercentageUsed = Math.Max(data.PercentageUsed, used);
                    }
                    break;
            }
        }
    }
    
    private static void GetSmartThresholds(int diskIndex, SmartData data)
    {
        try
        {
            var results = NativeWmiClient.Query("SELECT * FROM MSStorageDriver_FailurePredictThresholds", @"root\WMI");
            var threshold = FindSmartWmiInstance(results, data.PnpDeviceId);
            if (threshold != null)
            {
                var thresholdData = threshold.GetValueOrDefault("VendorSpecific") as byte[];
                if (thresholdData != null && thresholdData.Length >= 362)
                {
                    // Parse thresholds - 30 slots of 12 bytes starting at offset 2
                    for (int i = 2; i + 12 <= thresholdData.Length; i += 12)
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
            var results = NativeWmiClient.Query("SELECT * FROM MSStorageDriver_FailurePredictStatus", @"root\WMI");
            var status = FindSmartWmiInstance(results, data.PnpDeviceId);
            if (status != null)
            {
                var predictFailure = Convert.ToBoolean(status.GetValueOrDefault("PredictFailure") ?? false);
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

    private static Dictionary<string, object?>? FindSmartWmiInstance(
        List<Dictionary<string, object?>> collection, string? pnpDeviceId)
    {
        Dictionary<string, object?>? only = null;
        var count = 0;
        foreach (var obj in collection)
        {
            count++;
            if (SmartInstanceMatchesDisk(obj.GetValueOrDefault("InstanceName")?.ToString(), pnpDeviceId))
                return obj;

            if (count == 1)
                only = obj;
            else
                only = null;
        }
        return count == 1 ? only : null;
    }
    
    /// <summary>
}
