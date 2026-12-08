using Hardware.Info;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Service to get detailed hardware information using Hardware.Info library
/// Provides comprehensive data about Battery, BIOS, CPU, RAM, Storage, Network, etc.
/// </summary>
public class HardwareInfoService
{
    private static readonly Lazy<HardwareInfo> _hardwareInfo = new(() =>
    {
        var hw = new HardwareInfo();
        return hw;
    });

    private static HardwareInfo HW => _hardwareInfo.Value;
    private static bool _isRefreshed = false;

    /// <summary>
    /// Refresh all hardware information (call once at startup or when needed)
    /// </summary>
    public static void RefreshAll()
    {
        try
        {
            // Refresh with performance settings to avoid 21-second delay
            HW.RefreshBatteryList();
            HW.RefreshBIOSList();
            HW.RefreshCPUList(false); // includePercentProcessorTime = false
            HW.RefreshMemoryList();
            HW.RefreshMotherboardList();
            HW.RefreshVideoControllerList();
            HW.RefreshNetworkAdapterList(false, false); // includeBytesPersec, includeNetworkAdapterConfiguration
            HW.RefreshDriveList();
            HW.RefreshMemoryStatus();
            _isRefreshed = true;
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
    }

    private static void EnsureRefreshed()
    {
        if (!_isRefreshed) RefreshAll();
    }

    #region Battery Information
    
    public static HwBatteryInfo? GetBatteryDetails()
    {
        try
        {
            EnsureRefreshed();
            var battery = HW.BatteryList.FirstOrDefault();
            if (battery == null) return null;

            return new HwBatteryInfo
            {
                Name = "Battery",
                Manufacturer = "Unknown",
                Chemistry = "Unknown",
                DesignCapacity = (int)battery.DesignCapacity,
                FullChargeCapacity = (int)battery.FullChargeCapacity,
                BatteryStatus = battery.BatteryStatus,
                EstimatedChargeRemaining = battery.EstimatedChargeRemaining,
                EstimatedRunTime = battery.EstimatedRunTime,
                MaxRechargeTime = battery.MaxRechargeTime
            };
        }
        catch
        {
            return null;
        }
    }

    #endregion

    #region BIOS Information

    public static HwBiosInfo? GetBiosDetails()
    {
        try
        {
            EnsureRefreshed();
            var bios = HW.BiosList.FirstOrDefault();
            if (bios == null) return null;

            DateTime? releaseDate = null;
            if (!string.IsNullOrEmpty(bios.ReleaseDate) && DateTime.TryParse(bios.ReleaseDate, out var parsed))
                releaseDate = parsed;

            return new HwBiosInfo
            {
                Manufacturer = bios.Manufacturer ?? "Unknown",
                Name = bios.Name ?? "Unknown",
                Version = bios.Version ?? "Unknown",
                ReleaseDate = releaseDate,
                SerialNumber = bios.SerialNumber ?? "Unknown",
                SoftwareElementID = bios.SoftwareElementID ?? "Unknown"
            };
        }
        catch
        {
            return null;
        }
    }

    #endregion

    #region CPU Information

    public static List<HwCpuInfo> GetCpuDetails()
    {
        try
        {
            EnsureRefreshed();
            return HW.CpuList.Select(cpu => new HwCpuInfo
            {
                Name = cpu.Name ?? "Unknown",
                Manufacturer = cpu.Manufacturer ?? "Unknown",
                Caption = cpu.Caption ?? "Unknown",
                Description = cpu.Description ?? "Unknown",
                NumberOfCores = cpu.NumberOfCores,
                NumberOfLogicalProcessors = cpu.NumberOfLogicalProcessors,
                MaxClockSpeed = cpu.MaxClockSpeed,
                CurrentClockSpeed = cpu.CurrentClockSpeed,
                L2CacheSize = cpu.L2CacheSize,
                L3CacheSize = cpu.L3CacheSize,
                SocketDesignation = cpu.SocketDesignation ?? "Unknown",
                ProcessorId = cpu.ProcessorId ?? "Unknown",
                PercentProcessorTime = cpu.PercentProcessorTime
            }).ToList();
        }
        catch
        {
            return new List<HwCpuInfo>();
        }
    }

    #endregion

    #region Memory/RAM Information

    public static HwMemoryInfo GetMemoryDetails()
    {
        try
        {
            EnsureRefreshed();
            var memStatus = HW.MemoryStatus;
            var memList = HW.MemoryList;

            return new HwMemoryInfo
            {
                TotalPhysical = memStatus.TotalPhysical,
                AvailablePhysical = memStatus.AvailablePhysical,
                TotalVirtual = memStatus.TotalVirtual,
                AvailableVirtual = memStatus.AvailableVirtual,
                Modules = memList.Select(m => new HwMemoryModuleInfo
                {
                    Manufacturer = m.Manufacturer ?? "Unknown",
                    PartNumber = m.PartNumber ?? "Unknown",
                    SerialNumber = m.SerialNumber ?? "Unknown",
                    Capacity = m.Capacity,
                    Speed = m.Speed,
                    FormFactor = m.FormFactor.ToString(),
                    BankLabel = m.BankLabel ?? "Unknown",
                    DeviceLocator = "Unknown" // Not available in this version
                }).ToList()
            };
        }
        catch
        {
            return new HwMemoryInfo();
        }
    }

    #endregion

    #region Motherboard Information

    public static HwMotherboardInfo? GetMotherboardDetails()
    {
        try
        {
            EnsureRefreshed();
            var mb = HW.MotherboardList.FirstOrDefault();
            if (mb == null) return null;

            return new HwMotherboardInfo
            {
                Manufacturer = mb.Manufacturer ?? "Unknown",
                Product = mb.Product ?? "Unknown",
                SerialNumber = mb.SerialNumber ?? "Unknown"
            };
        }
        catch
        {
            return null;
        }
    }

    #endregion

    #region GPU/Video Controller Information

    public static List<HwGpuInfo> GetGpuDetails()
    {
        try
        {
            EnsureRefreshed();
            return HW.VideoControllerList.Select(gpu => {
                DateTime? driverDate = null;
                if (!string.IsNullOrEmpty(gpu.DriverDate) && DateTime.TryParse(gpu.DriverDate, out var parsed))
                    driverDate = parsed;
                    
                return new HwGpuInfo
                {
                    Name = gpu.Name ?? "Unknown",
                    Manufacturer = gpu.Manufacturer ?? "Unknown",
                    Description = gpu.Description ?? "Unknown",
                    AdapterRAM = (uint)Math.Min(gpu.AdapterRAM, uint.MaxValue),
                    DriverVersion = gpu.DriverVersion ?? "Unknown",
                    DriverDate = driverDate,
                    VideoProcessor = gpu.VideoProcessor ?? "Unknown",
                    CurrentHorizontalResolution = gpu.CurrentHorizontalResolution,
                    CurrentVerticalResolution = gpu.CurrentVerticalResolution,
                    CurrentRefreshRate = gpu.CurrentRefreshRate,
                    CurrentBitsPerPixel = gpu.CurrentBitsPerPixel
                };
            }).ToList();
        }
        catch
        {
            return new List<HwGpuInfo>();
        }
    }

    #endregion

    #region Network Adapter Information

    public static List<HwNetworkAdapterInfo> GetNetworkAdapterDetails()
    {
        try
        {
            EnsureRefreshed();
            return HW.NetworkAdapterList.Select(nic => new HwNetworkAdapterInfo
            {
                Name = nic.Name ?? "Unknown",
                Description = nic.Description ?? "Unknown",
                Manufacturer = nic.Manufacturer ?? "Unknown",
                MACAddress = nic.MACAddress ?? "Unknown",
                Speed = nic.Speed,
                NetConnectionID = nic.NetConnectionID ?? "Unknown",
                AdapterType = nic.AdapterType ?? "Unknown",
                IPAddresses = nic.IPAddressList.Select(ip => ip.ToString()).ToList(),
                DefaultGateway = nic.DefaultIPGatewayList.Select(ip => ip.ToString()).ToList(),
                DNSServers = nic.DNSServerSearchOrderList.Select(ip => ip.ToString()).ToList()
            }).ToList();
        }
        catch
        {
            return new List<HwNetworkAdapterInfo>();
        }
    }

    #endregion

    #region Drive Information

    public static List<HwDriveInfo> GetDriveDetails()
    {
        try
        {
            EnsureRefreshed();
            return HW.DriveList.Select(drive => new HwDriveInfo
            {
                Model = drive.Model ?? "Unknown",
                SerialNumber = drive.SerialNumber ?? "Unknown",
                FirmwareRevision = drive.FirmwareRevision ?? "Unknown",
                Size = drive.Size,
                Partitions = drive.PartitionList.Select(p => new HwPartitionInfo
                {
                    Name = p.Name ?? "Unknown",
                    Size = p.Size,
                    VolumeList = p.VolumeList.Select(v => new HwVolumeInfo
                    {
                        Name = v.Name ?? "Unknown",
                        FileSystem = v.FileSystem ?? "Unknown",
                        Size = v.Size,
                        FreeSpace = v.FreeSpace,
                        VolumeName = v.VolumeName ?? "Unknown"
                    }).ToList()
                }).ToList()
            }).ToList();
        }
        catch
        {
            return new List<HwDriveInfo>();
        }
    }

    #endregion
}

#region Data Models

public class HwBatteryInfo
{
    public string Name { get; set; } = "Unknown";
    public string Manufacturer { get; set; } = "Unknown";
    public string Chemistry { get; set; } = "Unknown";
    public int DesignCapacity { get; set; }
    public int FullChargeCapacity { get; set; }
    public ushort BatteryStatus { get; set; }
    public ushort EstimatedChargeRemaining { get; set; }
    public uint EstimatedRunTime { get; set; }
    public uint MaxRechargeTime { get; set; }
    
    public int HealthPercent => DesignCapacity > 0 
        ? Math.Min(100, (int)Math.Round(FullChargeCapacity * 100.0 / DesignCapacity)) 
        : 0;
}

public class HwBiosInfo
{
    public string Manufacturer { get; set; } = "Unknown";
    public string Name { get; set; } = "Unknown";
    public string Version { get; set; } = "Unknown";
    public DateTime? ReleaseDate { get; set; }
    public string SerialNumber { get; set; } = "Unknown";
    public string SoftwareElementID { get; set; } = "Unknown";
}

public class HwCpuInfo
{
    public string Name { get; set; } = "Unknown";
    public string Manufacturer { get; set; } = "Unknown";
    public string Caption { get; set; } = "Unknown";
    public string Description { get; set; } = "Unknown";
    public uint NumberOfCores { get; set; }
    public uint NumberOfLogicalProcessors { get; set; }
    public uint MaxClockSpeed { get; set; }
    public uint CurrentClockSpeed { get; set; }
    public uint L2CacheSize { get; set; }
    public uint L3CacheSize { get; set; }
    public string SocketDesignation { get; set; } = "Unknown";
    public string ProcessorId { get; set; } = "Unknown";
    public ulong PercentProcessorTime { get; set; }
    
    public string ClockSpeedFormatted => $"{MaxClockSpeed / 1000.0:F2} GHz";
    public string CacheFormatted => L3CacheSize > 0 
        ? $"L2: {L2CacheSize / 1024} MB, L3: {L3CacheSize / 1024} MB"
        : $"L2: {L2CacheSize} KB";
}

public class HwMemoryInfo
{
    public ulong TotalPhysical { get; set; }
    public ulong AvailablePhysical { get; set; }
    public ulong TotalVirtual { get; set; }
    public ulong AvailableVirtual { get; set; }
    public List<HwMemoryModuleInfo> Modules { get; set; } = new();
    
    public string TotalFormatted => $"{TotalPhysical / (1024 * 1024 * 1024.0):F1} GB";
    public string UsedFormatted => $"{(TotalPhysical - AvailablePhysical) / (1024 * 1024 * 1024.0):F1} GB";
    public int UsagePercent => TotalPhysical > 0 
        ? (int)((TotalPhysical - AvailablePhysical) * 100 / TotalPhysical) 
        : 0;
}

public class HwMemoryModuleInfo
{
    public string Manufacturer { get; set; } = "Unknown";
    public string PartNumber { get; set; } = "Unknown";
    public string SerialNumber { get; set; } = "Unknown";
    public ulong Capacity { get; set; }
    public uint Speed { get; set; }
    public string FormFactor { get; set; } = "Unknown";
    public string BankLabel { get; set; } = "Unknown";
    public string DeviceLocator { get; set; } = "Unknown";
    
    public string CapacityFormatted => $"{Capacity / (1024 * 1024 * 1024.0):F0} GB";
    public string SpeedFormatted => Speed > 0 ? $"{Speed} MHz" : "N/A";
}

public class HwMotherboardInfo
{
    public string Manufacturer { get; set; } = "Unknown";
    public string Product { get; set; } = "Unknown";
    public string SerialNumber { get; set; } = "Unknown";
}

public class HwGpuInfo
{
    public string Name { get; set; } = "Unknown";
    public string Manufacturer { get; set; } = "Unknown";
    public string Description { get; set; } = "Unknown";
    public uint AdapterRAM { get; set; }
    public string DriverVersion { get; set; } = "Unknown";
    public DateTime? DriverDate { get; set; }
    public string VideoProcessor { get; set; } = "Unknown";
    public uint CurrentHorizontalResolution { get; set; }
    public uint CurrentVerticalResolution { get; set; }
    public uint CurrentRefreshRate { get; set; }
    public uint CurrentBitsPerPixel { get; set; }
    
    public string VRAMFormatted => AdapterRAM > 0 
        ? $"{AdapterRAM / (1024 * 1024 * 1024.0):F1} GB" 
        : "Shared";
    public string ResolutionFormatted => $"{CurrentHorizontalResolution}x{CurrentVerticalResolution} @ {CurrentRefreshRate}Hz";
}

public class HwNetworkAdapterInfo
{
    public string Name { get; set; } = "Unknown";
    public string Description { get; set; } = "Unknown";
    public string Manufacturer { get; set; } = "Unknown";
    public string MACAddress { get; set; } = "Unknown";
    public ulong Speed { get; set; }
    public string NetConnectionID { get; set; } = "Unknown";
    public string AdapterType { get; set; } = "Unknown";
    public List<string> IPAddresses { get; set; } = new();
    public List<string> DefaultGateway { get; set; } = new();
    public List<string> DNSServers { get; set; } = new();
    
    public string SpeedFormatted => Speed >= 1_000_000_000 
        ? $"{Speed / 1_000_000_000.0:F1} Gbps" 
        : $"{Speed / 1_000_000.0:F0} Mbps";
}

public class HwDriveInfo
{
    public string Model { get; set; } = "Unknown";
    public string SerialNumber { get; set; } = "Unknown";
    public string FirmwareRevision { get; set; } = "Unknown";
    public ulong Size { get; set; }
    public List<HwPartitionInfo> Partitions { get; set; } = new();
    
    public string SizeFormatted => $"{Size / (1024 * 1024 * 1024.0):F0} GB";
}

public class HwPartitionInfo
{
    public string Name { get; set; } = "Unknown";
    public ulong Size { get; set; }
    public List<HwVolumeInfo> VolumeList { get; set; } = new();
}

public class HwVolumeInfo
{
    public string Name { get; set; } = "Unknown";
    public string FileSystem { get; set; } = "Unknown";
    public ulong Size { get; set; }
    public ulong FreeSpace { get; set; }
    public string VolumeName { get; set; } = "Unknown";
    
    public string SizeFormatted => $"{Size / (1024 * 1024 * 1024.0):F1} GB";
    public string FreeSpaceFormatted => $"{FreeSpace / (1024 * 1024 * 1024.0):F1} GB";
    public int UsagePercent => Size > 0 ? (int)((Size - FreeSpace) * 100 / Size) : 0;
}

#endregion
