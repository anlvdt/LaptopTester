using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class DashboardViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new DashboardViewModel(new LocalizationService());
        sut.Should().NotBeNull();
    }

    [Fact]
    public void StartsInLoadingState_WithLocalizedScanStatus()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        var sut = new DashboardViewModel(loc);

        sut.IsLoading.Should().BeTrue();
        sut.HasHardwareScan.Should().BeFalse();
        sut.ScanStatusText.Should().NotBeNullOrWhiteSpace();
        sut.ScanStatusText.Should().NotBe("dashboard.scanStatusLoading");
    }

    [Fact]
    public void NavigateToWorkflowCommand_IsAvailable()
    {
        var sut = new DashboardViewModel(new LocalizationService());
        sut.NavigateToWorkflowCommand.Should().NotBeNull();
        sut.NavigateToShopCheckoutCommand.Should().NotBeNull();
    }

    [Fact]
    public async Task LanguageChanged_RefreshesCachedStorageAndBatteryLabels()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("vi");

        var hwMock = new Mock<IHardwareService>();
        var hwVm = new HardwareViewModel(hwMock.Object, localization: loc);
        hwVm.StorageCount = 1;
        hwVm.TotalStorageGB = 256;
        hwVm.StorageTypes = "SATA SSD 256 GB";
        hwVm.Report = new HardwareReport(
            new SystemInfo("HP", "EliteBook 820 G3", "5CG", "N75", "Windows 11 Pro"),
            new CpuInfo("Core i7-6600U", "Intel", 2, 4, 2600, "x64"),
            new RamInfo(24L * 1024 * 1024 * 1024, 2133, "HP", 2, "DDR4"),
            new List<GpuInfo> { new("Intel HD 520", "Intel", 1024, "31.0") },
            new List<StorageInfo> { new("SanDisk", 256L * 1024 * 1024 * 1024, "SSD", "SATA", "123") },
            new BatteryInfo(44600, 44100, 0, 13, 0, "Charging")
            {
                IsOnAcPower = true,
                IsAbnormal = true,
                VoltageV = 6.7
            },
            DateTime.UtcNow);

        var winPeMock = new Mock<IWinPeEnvironment>();
        winPeMock.SetupGet(w => w.IsWinPe).Returns(false);

        using var sut = new DashboardViewModel(loc, hwVm, winPe: winPeMock.Object);
        await Task.Delay(100);

        sut.StorageInfo.Should().Be("256 GB (1 ổ: SATA SSD 256 GB)");
        sut.BatteryInfo.Should().Contain(loc.Get("dashboard.batteryFault"));

        loc.SetLanguage("en");

        sut.StorageInfo.Should().Be("256 GB (1 drive(s): SATA SSD 256 GB)");
        sut.BatteryInfo.Should().Contain("Battery faulty");
        sut.BatteryInfo.Should().NotContain("Pin lỗi");
    }
}
