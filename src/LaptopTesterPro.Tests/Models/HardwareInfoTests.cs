using FluentAssertions;
using LaptopTesterPro.Core.Models;
using Xunit;

namespace LaptopTesterPro.Tests.Models;

/// <summary>
/// Unit tests for Hardware models
/// </summary>
public class HardwareModelsTests
{
    [Fact]
    public void CpuInfo_ShouldInitializeCorrectly()
    {
        // Arrange & Act
        var cpu = new CpuInfo(
            Name: "Intel Core i7-12700H",
            Manufacturer: "Intel",
            Cores: 14,
            Threads: 20,
            MaxClockSpeed: 4.7,
            Architecture: "x64"
        );

        // Assert
        cpu.Should().NotBeNull();
        cpu.Name.Should().Be("Intel Core i7-12700H");
        cpu.Cores.Should().Be(14);
        cpu.Threads.Should().Be(20);
    }

    [Fact]
    public void RamInfo_ShouldInitializeCorrectly()
    {
        // Arrange & Act
        var ram = new RamInfo(
            TotalCapacity: 17179869184, // 16 GB
            Speed: 3200,
            Manufacturer: "Samsung",
            SlotCount: 2
        );

        // Assert
        ram.Should().NotBeNull();
        ram.TotalCapacity.Should().Be(17179869184);
        ram.Speed.Should().Be(3200);
        ram.SlotCount.Should().Be(2);
    }

    [Fact]
    public void GpuInfo_ShouldInitializeCorrectly()
    {
        // Arrange & Act
        var gpu = new GpuInfo(
            Name: "NVIDIA GeForce RTX 3060",
            Manufacturer: "NVIDIA",
            VideoMemory: 6442450944,
            DriverVersion: "531.41"
        );

        // Assert
        gpu.Should().NotBeNull();
        gpu.Name.Should().Be("NVIDIA GeForce RTX 3060");
        gpu.Manufacturer.Should().Be("NVIDIA");
    }

    [Fact]
    public void HardwareReport_ShouldContainAllComponents()
    {
        // Arrange
        var system = new SystemInfo("Dell", "XPS 15", "SN123", "1.0", "Windows 11");
        var cpu = new CpuInfo("i7", "Intel", 8, 16, 4.5, "x64");
        var ram = new RamInfo(16000000000, 3200, "Samsung", 2);
        var gpu = new GpuInfo("RTX 3060", "NVIDIA", 6000000000, "531");

        // Act
        var report = new HardwareReport(
            System: system,
            Cpu: cpu,
            Ram: ram,
            Gpus: new List<GpuInfo> { gpu },
            Storages: new List<StorageInfo>(),
            Battery: null,
            ScanTime: DateTime.Now
        );

        // Assert
        report.Should().NotBeNull();
        report.System.Should().NotBeNull();
        report.Cpu.Should().NotBeNull();
        report.Ram.Should().NotBeNull();
        report.Gpus.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(17179869184, 16)] // 16 GB
    [InlineData(8589934592, 8)]   // 8 GB
    [InlineData(34359738368, 32)] // 32 GB
    public void RamCapacity_ShouldConvertCorrectly(long bytes, int expectedGB)
    {
        // Arrange
        var ram = new RamInfo(bytes, 3200, "Test", 1);

        // Act
        var gb = ram.TotalCapacity / (1024.0 * 1024 * 1024);

        // Assert
        Math.Round(gb).Should().Be(expectedGB);
    }
}
