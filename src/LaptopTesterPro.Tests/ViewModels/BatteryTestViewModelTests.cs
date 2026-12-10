using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class BatteryTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new BatteryTestViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task NoCapacity_SuppressesBatteryOriginWarning()
    {
        var batteryService = new Mock<IBatteryTestService>();
        batteryService.Setup(x => x.DetectInstalledApps())
            .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
        batteryService.Setup(x => x.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BatteryDetailInfo(
                "Unknown", "Unknown", 0, 0, 0, 0, 0, 0,
                0, 0, "Không có pin", null,
                BatteryOriginWarning: "Suspicious battery detected"));

        var sut = new BatteryTestViewModel(batteryService.Object);
        await sut.RunBatteryTestCommand.ExecuteAsync(null);

        sut.HasBatteryOriginWarning.Should().BeFalse();
        sut.BatteryOriginWarning.Should().BeNull();
    }

    [Fact]
    public async Task StartStressTestAsync_WhenDialogDeclined_DoesNotStartStressTest()
    {
        var batteryService = new Mock<IBatteryTestService>();
        batteryService.Setup(x => x.DetectInstalledApps())
            .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
        batteryService.Setup(x => x.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BatteryDetailInfo("OEM", "Li-ion", 50000, 45000, 40000, 80, 100, 90.0, 12.0, 15.0, "Discharging", null));
        batteryService.Setup(x => x.IsOnAcPower()).Returns(false);

        var dialogMock = new Mock<LaptopTesterPro.UI.Services.IDialogService>();
        dialogMock.Setup(d => d.ShowConfirmDialog(It.IsAny<string>(), It.IsAny<string>())).Returns(false);

        using var sut = new BatteryTestViewModel(
            batteryService.Object,
            dialogService: dialogMock.Object);

        await sut.StartStressTestCommand.ExecuteAsync(null);

        sut.IsStressTesting.Should().BeFalse();
        batteryService.Verify(x => x.StartStressTestAsync(
            It.IsAny<BatteryStressTestConfig>(),
            It.IsAny<Action<BatteryStressTestProgress>>(),
            It.IsAny<CancellationToken>()), Times.Never);

        sut.Dispose();
        sut.Dispose();
    }
}
