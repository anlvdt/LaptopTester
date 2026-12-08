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

        var (wear10, remaining10, lifespan10) = sut.CalculateBatteryLifespan(
            designCapacityMWh: 60_000,
            fullChargeCapacityMWh: 54_000,
            cycleCount: 150,
            chemistry: "Lithium-ion");

        wear10.Should().BeApproximately(10.0, 0.1);
        remaining10.Should().Be(250); // min(500 - 150, (20 - 10) / 20 * 500)
        lifespan10.Should().NotBeNullOrWhiteSpace();

        var (wear20, remaining20, _) = sut.CalculateBatteryLifespan(
            designCapacityMWh: 60_000,
            fullChargeCapacityMWh: 48_000,
            cycleCount: 150,
            chemistry: "Lithium-ion");

        wear20.Should().BeApproximately(20.0, 0.1);
        remaining20.Should().Be(0); // 20% wear reaches replacement threshold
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
