using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LaptopTesterPro.Tests.Services;

public class HardwareServiceTests
{
    private readonly Mock<IWmiService> _wmiServiceMock;
    private readonly HardwareService _hardwareService;

    public HardwareServiceTests()
    {
        _wmiServiceMock = new Mock<IWmiService>();
        // Default: empty for any scope query so parallel paths don't NRE
        _wmiServiceMock.Setup(x => x.QueryAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>());
        _wmiServiceMock.Setup(x => x.QueryAsync(It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>());
        _hardwareService = new HardwareService(_wmiServiceMock.Object);
    }

    private void SetupQueryContains(string fragment, List<Dictionary<string, object?>> result)
    {
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q => q.Contains(fragment))))
            .ReturnsAsync(result);
    }

    private void SetupQueryContains(string fragment, string scope, List<Dictionary<string, object?>> result)
    {
        _wmiServiceMock.Setup(x => x.QueryAsync(
                It.Is<string>(q => q.Contains(fragment)),
                It.Is<string>(s => s.Contains(scope))))
            .ReturnsAsync(result);
    }

    [Fact]
    public async Task GetCpuInfoAsync_ShouldReturnCorrectInfo_WhenWmiReturnsData()
    {
        SetupQueryContains("Win32_Processor", new List<Dictionary<string, object?>>
        {
            new()
            {
                { "Name", "Intel Core i9-13900K" },
                { "Manufacturer", "Intel" },
                { "NumberOfCores", 24 },
                { "NumberOfLogicalProcessors", 32 },
                { "MaxClockSpeed", 3000 },
                { "Architecture", 9 }
            }
        });

        var result = await _hardwareService.GetCpuInfoAsync();

        result.Name.Should().Be("Intel Core i9-13900K");
        result.Manufacturer.Should().Be("Intel");
        result.Cores.Should().Be(24);
        result.Threads.Should().Be(32);
        result.MaxClockSpeed.Should().Be(3000);
        result.Architecture.Should().Be("x64");
    }

    [Fact]
    public async Task GetRamInfoAsync_ShouldCalculateTotalCapacity_FromWmi()
    {
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q =>
                q.Contains("Win32_PhysicalMemory") && !q.Contains("Array"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { { "Capacity", 17179869184L }, { "Speed", 4800 }, { "Manufacturer", "Corsair" } },
                new() { { "Capacity", 17179869184L }, { "Speed", 4800 }, { "Manufacturer", "Corsair" } }
            });
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q => q.Contains("PhysicalMemoryArray"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { { "MemoryDevices", 2 } }
            });

        var result = await _hardwareService.GetRamInfoAsync();

        result.TotalCapacity.Should().Be(34359738368L);
        result.SlotCount.Should().Be(2);
        result.Manufacturer.Should().Be("Corsair");
    }

    [Fact]
    public async Task GetStorageInfoAsync_PhysicalDiskSaysSsd_DoesNotUseAmbiguousHardDiskMediaType()
    {
        SetupQueryContains("MSFT_PhysicalDisk", "Storage", new List<Dictionary<string, object?>>
        {
            new() { ["DeviceId"] = "0", ["MediaType"] = 4, ["SpindleSpeed"] = 0u, ["BusType"] = 11 }
        });
        SetupQueryContains("Win32_DiskDrive", new List<Dictionary<string, object?>>
        {
            new()
            {
                ["Index"] = 0,
                ["Model"] = "OEM Storage Device",
                ["InterfaceType"] = "IDE",
                ["MediaType"] = "Fixed hard disk media",
                ["Size"] = 512L * 1024 * 1024 * 1024
            }
        });

        var result = await _hardwareService.GetStorageInfoAsync();

        result.Should().ContainSingle();
        result[0].InterfaceType.Should().Be("SATA SSD");
    }

    [Fact]
    public async Task GetRamInfoAsync_reports_module_model_used_slots_bus_and_smbios_maximum()
    {
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q =>
                q.Contains("Win32_PhysicalMemory") && !q.Contains("Array"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new()
                {
                    ["Capacity"] = 16L * 1024 * 1024 * 1024,
                    ["Speed"] = 5600,
                    ["ConfiguredClockSpeed"] = 5200,
                    ["Manufacturer"] = "Samsung",
                    ["PartNumber"] = "M425R2GA3BB0-CWM",
                    ["DeviceLocator"] = "DIMM 0",
                    ["BankLabel"] = "BANK 0",
                    ["SMBIOSMemoryType"] = 34
                }
            });
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q => q.Contains("PhysicalMemoryArray"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["MemoryDevices"] = 2, ["MaxCapacityEx"] = 100663296L }
            });

        var result = await _hardwareService.GetRamInfoAsync();

        result.MemoryType.Should().Be("DDR5");
        result.Speed.Should().Be(5200);
        result.UsedSlotCount.Should().Be(1);
        result.SlotCount.Should().Be(2);
        result.MaxCapacity.Should().Be(96L * 1024 * 1024 * 1024);
        result.Modules.Should().ContainSingle(module => module.PartNumber == "M425R2GA3BB0-CWM");
    }

    [Fact]
    public async Task GetRamInfoAsync_does_not_present_virtual_smbios_as_physical_ram_specs()
    {
        SetupSystemInfoMocks(manufacturer: "VMware, Inc.", model: "VMware Virtual Platform");
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q =>
                q.Contains("Win32_PhysicalMemory") && !q.Contains("Array"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new()
                {
                    ["Capacity"] = 4L * 1024 * 1024 * 1024,
                    ["Speed"] = 4800,
                    ["ConfiguredClockSpeed"] = 4800,
                    ["Manufacturer"] = "VMware",
                    ["PartNumber"] = "Virtual RAM",
                    ["SMBIOSMemoryType"] = 34
                }
            });

        await _hardwareService.GetSystemInfoAsync();
        var result = await _hardwareService.GetRamInfoAsync();

        result.TotalCapacity.Should().Be(4L * 1024 * 1024 * 1024);
        result.MemoryType.Should().Be("Unknown");
        result.Speed.Should().Be(0);
        result.SlotCount.Should().Be(0);
        result.UsedSlotCount.Should().Be(0);
        result.MaxCapacity.Should().Be(0);
        result.Modules.Should().BeEmpty();
        result.Manufacturer.Should().Be("Virtual (VMware)");
    }

    [Fact]
    public async Task GetGpuInfoAsync_ShouldReturnVirtualGpuInfo_WhenRunningInVM()
    {
        SetupSystemInfoMocks(manufacturer: "VMware, Inc.", model: "VMware Virtual Platform");
        SetupQueryContains("Win32_VideoController", new List<Dictionary<string, object?>>
        {
            new()
            {
                { "Name", "VMware SVGA 3D" },
                { "AdapterCompatibility", "VMware" },
                { "AdapterRAM", 1073741824L },
                { "DriverVersion", "1.0" }
            }
        });

        await _hardwareService.GetSystemInfoAsync();
        var result = await _hardwareService.GetGpuInfoAsync();

        result.Should().HaveCount(1);
        result[0].Name.Should().Be("VMware SVGA 3D");
    }

    [Fact]
    public async Task GetSystemInfoAsync_ShouldDetectVM_WhenManufacturerIsTwitchy()
    {
        SetupSystemInfoMocks(manufacturer: "Microsoft Corporation", model: "Virtual Machine");

        var result = await _hardwareService.GetSystemInfoAsync();

        result.Model.Should().Be("Virtual Machine");
    }

    [Fact]
    public async Task GetBatteryInfoAsync_IncludesCycleCount_FromRootWmi()
    {
        SetupQueryContains("Win32_Battery", new List<Dictionary<string, object?>>
        {
            new()
            {
                ["EstimatedChargeRemaining"] = 80,
                ["Status"] = "OK",
                ["DesignCapacity"] = 50000,
                ["FullChargeCapacity"] = 45000
            }
        });
        SetupQueryContains("BatteryStaticData", "WMI", new List<Dictionary<string, object?>>
        {
            new() { ["DesignedCapacity"] = 50000 }
        });
        SetupQueryContains("BatteryFullChargedCapacity", "WMI", new List<Dictionary<string, object?>>
        {
            new() { ["FullChargedCapacity"] = 45000 }
        });
        SetupQueryContains("BatteryCycleCount", "WMI", new List<Dictionary<string, object?>>
        {
            new() { ["CycleCount"] = 312 }
        });

        var result = await _hardwareService.GetBatteryInfoAsync();

        result.Should().NotBeNull();
        result!.CycleCount.Should().Be(312);
        result.HealthPercent.Should().Be(90.0);
    }

    [Fact]
    public async Task GetSystemInfoAsync_HP_ShouldUseProductName_WhenVersionIsOemCode()
    {
        SetupSystemInfoMocks(
            manufacturer: "Hewlett-Packard",
            model: "HP ProBook 4540s",
            version: "103C_5335FK",
            productName: "HP ProBook 4540s",
            baseboardProduct: "1845");

        var result = await _hardwareService.GetSystemInfoAsync();
        result.Model.Should().Be("HP ProBook 4540s");
    }

    [Fact]
    public async Task GetSystemInfoAsync_Lenovo_ShouldUseVersion_WhenItIsReadable()
    {
        SetupSystemInfoMocks(
            manufacturer: "LENOVO",
            model: "20Y1S02400",
            version: "ThinkPad T14 Gen 6",
            productName: "20Y1S02400",
            baseboardProduct: "20Y1");

        var result = await _hardwareService.GetSystemInfoAsync();
        result.Model.Should().Be("ThinkPad T14 Gen 6");
    }

    [Fact]
    public async Task GetSystemInfoAsync_Dell_ShouldUseSystemFamily_WhenOtherFieldsAreGeneric()
    {
        SetupSystemInfoMocks(
            manufacturer: "Dell Inc.",
            model: "Latitude 5540",
            version: "Not Specified",
            productName: "Latitude 5540",
            systemFamily: "Latitude",
            baseboardProduct: "0ABCD");

        var result = await _hardwareService.GetSystemInfoAsync();
        result.Model.Should().Be("Latitude 5540");
    }

    [Fact]
    public async Task GetSystemInfoAsync_ShouldUseBaseboard_WhenAllOtherFieldsAreOemCodes()
    {
        SetupSystemInfoMocks(
            manufacturer: "HP",
            model: "83B3",
            version: "103C_5335FK",
            productName: "83B3",
            baseboardProduct: "ProBook 450 G9");

        var result = await _hardwareService.GetSystemInfoAsync();
        result.Model.Should().Be("ProBook 450 G9");
    }

    private void SetupSystemInfoMocks(
        string manufacturer = "Unknown", string model = "Unknown",
        string version = "", string productName = "",
        string systemFamily = "", string baseboardProduct = "")
    {
        SetupQueryContains("Win32_ComputerSystem", new List<Dictionary<string, object?>>
        {
            new() { { "Manufacturer", manufacturer }, { "Model", model }, { "SystemFamily", systemFamily } }
        });
        SetupQueryContains("Win32_BIOS", new List<Dictionary<string, object?>> { new() });
        SetupQueryContains("Win32_ComputerSystemProduct", new List<Dictionary<string, object?>>
        {
            new() { { "Version", version }, { "Name", productName } }
        });
        SetupQueryContains("Win32_BaseBoard", new List<Dictionary<string, object?>>
        {
            new() { { "Product", baseboardProduct } }
        });
    }

    [Fact]
    public async Task GetCpuInfoAsync_DoesNotAppendDiagnosticProseToShortIntelName()
    {
        SetupQueryContains("Win32_Processor", new List<Dictionary<string, object?>>
        {
            new()
            {
                ["Name"] = "Intel(R) Core(TM) i5",
                ["Manufacturer"] = "GenuineIntel",
                ["NumberOfCores"] = 10,
                ["NumberOfLogicalProcessors"] = 12,
                ["MaxClockSpeed"] = 1300,
                ["Architecture"] = 9
            }
        });

        var cpu = await _hardwareService.GetCpuInfoAsync();
        cpu.Name.Should().Be("Intel Core i5");
        cpu.Name.Should().NotContain("Detection may be limited");
    }

    [Fact]
    public async Task GetRamInfoAsync_SkipsEmptySlotEntriesWhenResolvingSpeedAndType()
    {
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q =>
                q.Contains("Win32_PhysicalMemory") && !q.Contains("Array"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["Capacity"] = 0L, ["Speed"] = 0, ["ConfiguredClockSpeed"] = 0, ["SMBIOSMemoryType"] = 0 },
                new() { ["Capacity"] = 16L * 1024 * 1024 * 1024, ["Speed"] = 5600, ["ConfiguredClockSpeed"] = 5200, ["Manufacturer"] = "SK Hynix", ["SMBIOSMemoryType"] = 34 }
            });
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q => q.Contains("PhysicalMemoryArray"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["MemoryDevices"] = 2 }
            });

        var ram = await _hardwareService.GetRamInfoAsync();
        ram.UsedSlotCount.Should().Be(1);
        ram.Speed.Should().Be(5200);
        ram.MemoryType.Should().Be("DDR5");
    }

    [Fact]
    public async Task GetRamInfoAsync_CalledStandaloneOnVm_MasksVirtualMemorySpecs()
    {
        SetupSystemInfoMocks(manufacturer: "VMware, Inc.", model: "VMware Virtual Platform");
        _wmiServiceMock.Setup(x => x.QueryAsync(It.Is<string>(q =>
                q.Contains("Win32_PhysicalMemory") && !q.Contains("Array"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["Capacity"] = 8L * 1024 * 1024 * 1024, ["Speed"] = 4800, ["SMBIOSMemoryType"] = 34 }
            });

        var ram = await _hardwareService.GetRamInfoAsync();
        ram.SlotCount.Should().Be(0);
        ram.Manufacturer.Should().Be("Virtual (VMware)");
    }

    [Fact]
    public void HwMemoryModuleInfo_SpeedFormatted_SuppressesZeroMHz()
    {
        var unknown = new HwMemoryModuleInfo { Speed = 0 };
        var ddr5 = new HwMemoryModuleInfo { Speed = 5600 };

        unknown.SpeedFormatted.Should().Be("N/A");
        ddr5.SpeedFormatted.Should().Be("5600 MHz");
    }
}
