namespace LaptopTesterPro.Core.Models;

public record CpuInfo(
    string Name,
    string Manufacturer,
    int Cores,
    int Threads,
    double MaxClockSpeed,
    string Architecture
);

public record RamInfo(
    long TotalCapacity,
    int Speed,
    string Manufacturer,
    int SlotCount,
    string MemoryType = "Unknown"
)
{
    /// <summary>Number of populated modules reported by SMBIOS/WMI.</summary>
    public int UsedSlotCount { get; init; }

    /// <summary>Maximum array capacity reported by SMBIOS, in bytes; 0 means unknown.</summary>
    public long MaxCapacity { get; init; }

    public IReadOnlyList<RamModuleInfo> Modules { get; init; } = Array.Empty<RamModuleInfo>();

    /// <summary>True when Windows did not expose the physical slot count.</summary>
    public bool SlotCountUnknown { get; init; }
}

public record RamModuleInfo(
    string PartNumber,
    string Manufacturer,
    long Capacity,
    int Speed,
    int ConfiguredSpeed,
    string DeviceLocator,
    string BankLabel,
    string MemoryType
);

public record GpuInfo(
    string Name,
    string Manufacturer,
    long VideoMemory,
    string DriverVersion
);

public record StorageInfo(
    string Model,
    long Capacity,
    string MediaType,
    string InterfaceType,
    string SerialNumber
)
{
    public int DiskIndex { get; init; } = -1;
    public int BusType { get; init; }
    public string FirmwareRevision { get; init; } = "Unknown";
    public string PhysicalLocation { get; init; } = "Unknown";
    public string PnpDeviceId { get; init; } = "Unknown";
}

public record BatteryInfo(
    int DesignCapacity,
    int FullChargeCapacity,
    int CurrentCharge,
    int CycleCount,
    double HealthPercent,
    string Status
)
{
    public double VoltageV { get; init; }
    public bool IsOnAcPower { get; init; }
    public bool IsAbnormal { get; init; }
    /// <summary>0% on AC seen once but not yet confirmed as stuck (see <c>ZeroChargeConfirmation</c>).</summary>
    public bool IsZeroChargePending { get; init; }
}

public record SystemInfo(
    string Manufacturer,
    string Model,
    string SerialNumber,
    string BiosVersion,
    string OsVersion
)
{
    /// <summary>Manufacturer + model without a repeated vendor prefix.</summary>
    public string DisplayName => DeviceName.Combine(Manufacturer, Model);
}

public record HardwareReport(
    SystemInfo System,
    CpuInfo Cpu,
    RamInfo Ram,
    List<GpuInfo> Gpus,
    List<StorageInfo> Storages,
    BatteryInfo? Battery,
    DateTime ScanTime
);
