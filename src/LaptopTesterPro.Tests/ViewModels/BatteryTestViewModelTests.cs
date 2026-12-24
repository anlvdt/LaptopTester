using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Tests.Helpers;
using LaptopTesterPro.UI.Services;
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

    [Fact]
    public async Task ZeroChargePending_SetsPendingKeySuppressesSecondaryWarning_AndActivateTransitionsToAbnormalAfterWindow()
    {
        long nowMs = 0;
        var tracker = new ZeroChargeConfirmation(() => nowMs);
        using var scope = ZeroChargeConfirmation.UseScoped(tracker);

        // Observe 0%-on-AC without charge current (matches real Hardware/Battery reading at T0)
        tracker.Observe(chargePercent: 0, isOnAcPower: true, isAcceptingCharge: false);

        var batteryService = new Mock<IBatteryTestService>();
        batteryService.Setup(x => x.DetectInstalledApps())
            .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
        batteryService.Setup(x => x.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new BatteryDetailInfo(
                "OEM", "Li-ion", 44574, 44141, 0, 0, 13, 99.0, 6.735, 0,
                "Charging", null, BatteryOriginWarning: "Pending 0%-on-AC warning"));

        using var sut = new BatteryTestViewModel(batteryService.Object);
        await sut.RunBatteryTestCommand.ExecuteAsync(null);

        sut.IsZeroChargePending.Should().BeTrue();
        sut.IsAbnormalBattery.Should().BeFalse();
        sut.HealthStatusKey.Should().Be("Pending");
        sut.ShowSecondaryOriginWarning.Should().BeFalse("primary card already shows pending warning");

        // Advance past the 2-minute confirmation window and re-activate view model (singleton re-entry)
        nowMs += (long)tracker.Window.TotalMilliseconds;
        sut.Activate();

        var deadline = DateTime.UtcNow.AddSeconds(3);
        while ((!sut.IsAbnormalBattery || sut.IsTesting) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        sut.IsAbnormalBattery.Should().BeTrue();
        sut.IsZeroChargePending.Should().BeFalse();
        sut.HealthStatusKey.Should().Be("Poor");
    }

    [Fact]
    public async Task AbnormalBattery_WithZeroCapacityAndVoltagePresent_RecordsFailedInsteadOfSkipped()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var batteryService = new Mock<IBatteryTestService>();
            batteryService.Setup(x => x.DetectInstalledApps())
                .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
            batteryService.Setup(x => x.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatteryDetailInfo(
                    "HP", "Li-Ion", 0, 0, 0, 0, 20, 0.0, 4.2, 0,
                    "Discharging", null));
            batteryService.Setup(x => x.IsOnAcPower()).Returns(true);

            using var sut = new BatteryTestViewModel(batteryService.Object);
            await sut.RunBatteryTestCommand.ExecuteAsync(null);

            sut.IsAbnormalBattery.Should().BeTrue();
            sut.HealthStatusKey.Should().Be("Poor");
            var stored = TestResultsStore.Instance.GetResult(TestNames.Battery);
            stored.Should().NotBeNull();
            stored!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task ZeroChargePending_WithZeroDesignCapacityAndPresentVoltage_StaysPendingWarningNotSkipped()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            using var scope = ZeroChargeConfirmation.UseScoped(new ZeroChargeConfirmation(() => 0));

            var batteryService = new Mock<IBatteryTestService>();
            batteryService.Setup(x => x.DetectInstalledApps())
                .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
            batteryService.Setup(x => x.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatteryDetailInfo(
                    "HP", "Li-Ion", DesignCapacityMWh: 0, FullChargeCapacityMWh: 44095,
                    CurrentChargeMWh: 0, ChargePercent: 0, CycleCount: 13, HealthPercent: 0.0,
                    VoltageV: 6.563, CurrentRateW: 0, Status: "Charging", EstimatedRuntime: null));
            batteryService.Setup(x => x.IsOnAcPower()).Returns(true);

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new BatteryTestViewModel(batteryService.Object, localization: locMock.Object);
            await sut.RunBatteryTestCommand.ExecuteAsync(null);

            sut.IsZeroChargePending.Should().BeTrue();
            sut.HealthStatusKey.Should().Be("Pending");
            sut.ChargingStatus.Should().NotBe("quickTest.battery.noBattery");

            var stored = TestResultsStore.Instance.GetResult(TestNames.Battery);
            stored.Should().NotBeNull();
            stored!.Status.Should().Be(TestStatus.Warning);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
