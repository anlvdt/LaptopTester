using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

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
}
