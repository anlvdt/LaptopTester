using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Tests.Helpers;

/// <summary>
/// Pre-built hardware configurations for deterministic testing.
/// Each fixture represents a common real-world laptop configuration,
/// enabling tests to run without actual hardware dependencies.
/// </summary>
public static class HardwareFixtures
{
    #region === Laptop Profiles ===

    /// <summary>
    /// High-end gaming laptop: i9 + RTX 4070 + 32GB DDR5 + NVMe Gen4
    /// </summary>
    public static HardwareReport GamingLaptop() => new(
        System: new SystemInfo("ASUS", "ROG Strix G16", "SN-GAMING-001", "BIOS 3.0", "Windows 11 Pro"),
        Cpu: new CpuInfo("Intel Core i9-14900HX", "Intel", 24, 32, 5.8, "x64"),
        Ram: new RamInfo(34359738368L, 5600, "Samsung", 2), // 32GB
        Gpus: new List<GpuInfo>
        {
            new("NVIDIA GeForce RTX 4070", "NVIDIA", 8589934592L, "546.33"), // 8GB
            new("Intel UHD Graphics 770", "Intel", 0, "31.0.101.5234")
        },
        Storages: new List<StorageInfo>
        {
            new("Samsung 990 PRO 1TB", 1099511627776L, "NVMe", "PCIe 4.0", "S5XXNM0T123456")
        },
        Battery: new BatteryInfo(80000, 76000, 64000, 120, 95.0, "OK"),
        ScanTime: DateTime.Now
    );

    /// <summary>
    /// Budget ultrabook: i5 U-series + 8GB DDR4 + SATA SSD
    /// </summary>
    public static HardwareReport BudgetUltrabook() => new(
        System: new SystemInfo("Lenovo", "IdeaPad 3 15ITL6", "SN-BUDGET-001", "BIOS 1.2", "Windows 11 Home"),
        Cpu: new CpuInfo("Intel Core i5-1135G7", "Intel", 4, 8, 4.2, "x64"),
        Ram: new RamInfo(8589934592L, 3200, "SK Hynix", 1), // 8GB single channel
        Gpus: new List<GpuInfo>
        {
            new("Intel Iris Xe Graphics", "Intel", 0, "31.0.101.4091")
        },
        Storages: new List<StorageInfo>
        {
            new("WD Blue 500GB SSD", 536870912000L, "SSD", "SATA", "WD-BUDGET-SN001")
        },
        Battery: new BatteryInfo(45000, 38000, 17100, 350, 84.4, "OK"),
        ScanTime: DateTime.Now
    );

    /// <summary>
    /// Old office laptop: 8th gen i7 + 16GB DDR4 + HDD — aging but functional
    /// </summary>
    public static HardwareReport AgingOfficeLaptop() => new(
        System: new SystemInfo("HP", "ProBook 450 G5", "SN-OLD-001", "BIOS 1.0.8", "Windows 10 Pro"),
        Cpu: new CpuInfo("Intel Core i7-8550U", "Intel", 4, 8, 4.0, "x64"),
        Ram: new RamInfo(17179869184L, 2400, "Micron", 2), // 16GB
        Gpus: new List<GpuInfo>
        {
            new("Intel UHD Graphics 620", "Intel", 0, "27.20.100.8681")
        },
        Storages: new List<StorageInfo>
        {
            new("Seagate ST1000LM035", 1000204886016L, "HDD", "SATA", "WCC-12345")
        },
        Battery: new BatteryInfo(48000, 24000, 7200, 800, 50.0, "Degraded"),
        ScanTime: DateTime.Now
    );

    /// <summary>
    /// AMD workstation: Ryzen 9 + RX 7900 + 64GB — professional use
    /// </summary>
    public static HardwareReport AmdWorkstation() => new(
        System: new SystemInfo("Lenovo", "ThinkPad P16 Gen 2", "SN-AMD-001", "BIOS 2.5", "Windows 11 Pro"),
        Cpu: new CpuInfo("AMD Ryzen 9 7945HX", "AMD", 16, 32, 5.4, "x64"),
        Ram: new RamInfo(68719476736L, 5600, "Kingston", 2), // 64GB
        Gpus: new List<GpuInfo>
        {
            new("AMD Radeon RX 7900 XTX", "AMD", 25769803776L, "23.12.1"), // 24GB
            new("AMD Radeon 780M", "AMD", 0, "23.12.1")
        },
        Storages: new List<StorageInfo>
        {
            new("Samsung 990 PRO 2TB", 2199023255552L, "NVMe", "PCIe 4.0", "S5XXNM0T789012"),
            new("WD Black SN850X 1TB", 1099511627776L, "NVMe", "PCIe 4.0", "WD-BLK-SN001")
        },
        Battery: new BatteryInfo(94000, 91000, 81900, 50, 96.8, "OK"),
        ScanTime: DateTime.Now
    );

    /// <summary>
    /// Laptop without battery (desktop replacement mode or battery removed)
    /// </summary>
    public static HardwareReport NoBatteryDesktop() => new(
        System: new SystemInfo("Dell", "Precision 5570", "SN-DESKTOP-001", "BIOS 1.8", "Windows 11 Pro"),
        Cpu: new CpuInfo("Intel Core i7-12700H", "Intel", 14, 20, 4.7, "x64"),
        Ram: new RamInfo(34359738368L, 4800, "Samsung", 2), // 32GB
        Gpus: new List<GpuInfo>
        {
            new("NVIDIA GeForce RTX 3060", "NVIDIA", 6442450944L, "531.41")
        },
        Storages: new List<StorageInfo>
        {
            new("Intel 670p 512GB", 549755813888L, "NVMe", "PCIe 3.0", "INTEL-670P-SN001")
        },
        Battery: null, // No battery
        ScanTime: DateTime.Now
    );

    #endregion

    #region === Test Statuses ===

    /// <summary>All tests passed — expect 100% score.</summary>
    public static Dictionary<string, string> AllPassed() => new()
    {
        ["Hardware"] = "Passed", ["Storage"] = "Passed", ["Battery"] = "Passed",
        ["Display"] = "Passed", ["Keyboard"] = "Passed", ["Touchpad"] = "Passed",
        ["Speaker"] = "Passed", ["Microphone"] = "Passed", ["Camera"] = "Passed"
    };

    /// <summary>One component failed — expect DoNotBuy verdict.</summary>
    public static Dictionary<string, string> OneComponentFailed(string failedComponent = "Storage") =>
        AllPassed().Select(kv => new KeyValuePair<string, string>(
            kv.Key, kv.Key == failedComponent ? "Failed" : kv.Value
        )).ToDictionary(kv => kv.Key, kv => kv.Value);

    /// <summary>Multiple warnings — expect reduced score but still buyable.</summary>
    public static Dictionary<string, string> MultipleWarnings() => new()
    {
        ["Hardware"] = "Passed", ["Storage"] = "Warning", ["Battery"] = "Warning",
        ["Display"] = "Passed", ["Keyboard"] = "Passed", ["Touchpad"] = "Passed",
        ["Speaker"] = "Warning", ["Microphone"] = "Passed", ["Camera"] = "Passed"
    };

    /// <summary>All skipped except critical tests — minimal test run.</summary>
    public static Dictionary<string, string> MinimalRun() => new()
    {
        ["Hardware"] = "Passed", ["Storage"] = "Passed", ["Battery"] = "Skipped",
        ["Display"] = "Skipped", ["Keyboard"] = "Skipped", ["Touchpad"] = "Skipped",
        ["Speaker"] = "Skipped", ["Microphone"] = "Skipped", ["Camera"] = "Skipped"
    };

    #endregion
}
