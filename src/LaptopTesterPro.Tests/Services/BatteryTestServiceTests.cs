using LaptopTesterPro.Tests.Helpers;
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

    [Theory]
    [InlineData(80, false, 7.6, false)]  // Healthy 2-cell 7.6V battery
    [InlineData(50, false, 7.4, false)]  // Healthy 2-cell 7.4V battery
    [InlineData(50, false, 5.5, true)]   // Critically low < 6.0V
    [InlineData(0, true, 11.4, false)]   // First 0%-on-AC sample: pending, not yet abnormal
    [InlineData(0, true, 5.5, true)]     // Low voltage is abnormal immediately
    public void IsAbnormalBatteryState_Supports2CellBatteriesAndFlagsBelow6V(
        int charge, bool onAc, double voltage, bool expectedAbnormal)
    {
        using var scope = ZeroChargeTestScope.Fresh();
        BatteryTestService.IsAbnormalBatteryState(charge, onAc, voltage).Should().Be(expectedAbnormal);
    }

    [Fact]
    public void IsAbnormalBatteryState_ZeroOnAc_AbnormalOnlyAfterConfirmationWindow()
    {
        using (ZeroChargeTestScope.Fresh())
        {
            BatteryTestService.IsAbnormalBatteryState(0, true, 6.735).Should().BeFalse();
            BatteryTestService.IsZeroChargePending(0, true, 6.735).Should().BeTrue();
        }

        using (ZeroChargeTestScope.Confirmed())
        {
            BatteryTestService.IsAbnormalBatteryState(0, true, 6.735).Should().BeTrue();
            BatteryTestService.IsZeroChargePending(0, true, 6.735).Should().BeFalse();
            // Confirmation only applies to a 0%-on-AC reading.
            BatteryTestService.IsAbnormalBatteryState(40, true, 7.6).Should().BeFalse();
            BatteryTestService.IsAbnormalBatteryState(0, false, 7.6).Should().BeFalse();
        }
    }

    [Fact]
    public async Task GetBatteryInfoAsync_GuardsUnknownWmiSentinelsWithoutOverflowOrMwSpikes()
    {
        var wmi = new Mock<IWmiService>();
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_Battery"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new()
                {
                    ["DesignCapacity"] = uint.MaxValue,
                    ["FullChargeCapacity"] = uint.MaxValue,
                    ["EstimatedRunTime"] = uint.MaxValue,
                    ["Chemistry"] = 6
                }
            });
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("BatteryStaticData")), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["DesignedCapacity"] = uint.MaxValue, ["ManufactureName"] = "OEM" }
            });
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("BatteryFullChargedCapacity")), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["FullChargedCapacity"] = uint.MaxValue }
            });
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("BatteryStatus")), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new()
                {
                    ["Voltage"] = uint.MaxValue,
                    ["DischargeRate"] = uint.MaxValue,
                    ["RemainingCapacity"] = uint.MaxValue,
                    ["ChargeRate"] = uint.MaxValue
                }
            });
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("BatteryCycleCount")), It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["CycleCount"] = ushort.MaxValue }
            });

        using var sut = new BatteryTestService(CreateLocMock().Object, wmiService: wmi.Object);
        var info = await sut.GetBatteryInfoAsync();

        info.Should().NotBeNull();
        info.DesignCapacityMWh.Should().Be(0);
        info.FullChargeCapacityMWh.Should().Be(0);
        info.CurrentChargeMWh.Should().Be(0);
        info.CycleCount.Should().Be(0);
        info.VoltageV.Should().Be(0);
        info.CurrentRateW.Should().Be(0);
    }
}
