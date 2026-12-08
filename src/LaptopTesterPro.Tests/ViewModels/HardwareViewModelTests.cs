using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class HardwareViewModelTests
{
    [Fact]
    public async Task ScanHardwareAsync_PopulatesReportGpuRamUpgradeAndStorages()
    {
        var report = new HardwareReport(
            new SystemInfo("Lenovo", "ThinkPad T14", "PF1234", "1.2", "Win11"),
            new CpuInfo("Core i7-1365U", "Intel", 10, 12, 5200, "x64"),
            new RamInfo(16L * 1024 * 1024 * 1024, 4800, "Samsung", 2, "DDR5")
            {
                UsedSlotCount = 1,
                MaxCapacity = 32L * 1024 * 1024 * 1024
            },
            new List<GpuInfo> { new("Intel Iris Xe", "Intel", 1024L * 1024 * 1024, "31.0.101") },
            new List<StorageInfo>
            {
                new("Samsung PM9A1", 512L * 1024 * 1024 * 1024, "SSD", "NVMe", "S1"),
                new("SanDisk USB", 64L * 1024 * 1024 * 1024, "USB", "USB 3.0", "U1")
            },
            null,
            DateTime.Now);

        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetFullReportAsync()).ReturnsAsync(report);

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) =>
            k == "Hardware.RamDetectedDetails" ? "Slots {0}/{1} max {2}" :
            k == "Hardware.StorageDetectedUpgradeable" ? "Upgradeable: {0}" : k);

        var sut = new HardwareViewModel(hwMock.Object, localization: locMock.Object);

        await sut.ScanHardwareCommand.ExecuteAsync(null);

        sut.IsLoading.Should().BeFalse();
        sut.ErrorMessage.Should().BeNull();
        sut.Report.Should().BeSameAs(report);
        sut.GpuName.Should().Be("Intel Iris Xe");
        sut.RamUpgradeStatus.Should().Be("upgradeable");
        sut.RamUpgradeInfo.Should().Contain("Slots 1/2 max 32");
        sut.StorageUpgradeStatus.Should().Be("upgradeable");
        sut.StorageUpgradeInfo.Should().Contain("Upgradeable:");
        sut.InternalStorages.Should().ContainSingle();
        sut.ExternalStorages.Should().ContainSingle();
        sut.HasExternalStorages.Should().BeTrue();
    }
}
