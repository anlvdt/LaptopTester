using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class BatteryTestServiceTests
{
    private static Mock<ILocalizationService> CreateLocMock()
    {
        var loc = new Mock<ILocalizationService>();
        loc.Setup(l => l.Get(It.IsAny<string>())).Returns<string>(k => k);
        return loc;
    }

    [Fact]
    public void CalculateBatteryLifespan_ReturnsValidWearAndCyclesForDegradedBattery()
    {
        using var sut = new BatteryTestService(CreateLocMock().Object);

        var (wear, remainingCycles, lifespan) = sut.CalculateBatteryLifespan(
            designCapacityMWh: 60_000,
            fullChargeCapacityMWh: 48_000,
            cycleCount: 150,
            chemistry: "Lithium-ion");

        wear.Should().BeApproximately(20.0, 0.1);
        remainingCycles.Should().Be(350); // 500 typical Li-ion cycles - 150
        lifespan.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetBatteryInfoAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var sut = new BatteryTestService(CreateLocMock().Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.GetBatteryInfoAsync(cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task StartDrainTestAsync_ExitsPromptlyWhenCancelled()
    {
        var wmi = new Mock<IWmiService>();
        wmi.Setup(w => w.QueryAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>());

        using var sut = new BatteryTestService(CreateLocMock().Object, wmiService: wmi.Object);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));

        var readings = new List<BatteryDrainReading>();
        await sut.StartDrainTestAsync(r => readings.Add(r), cts.Token);

        readings.Should().NotBeEmpty();
        readings.All(r => r.ChargePercent >= 0 && r.ChargePercent <= 100).Should().BeTrue();
    }

    [Fact]
    public void DetectInstalledApps_AndDispose_DoNotThrowOnAnyPlatform()
    {
        var sut = new BatteryTestService(CreateLocMock().Object);

        var apps = sut.DetectInstalledApps();
        apps.Should().NotBeNull();
        apps.Browsers.Should().NotBeNull();
        apps.OfficeApps.Should().NotBeNull();

        var act = () =>
        {
            sut.Dispose();
            sut.Dispose();
        };
        act.Should().NotThrow();
    }
}
