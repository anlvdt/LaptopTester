using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class ChargerTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new ChargerTestViewModel(new Moq.Mock<IChargerTestService>().Object, new LocalizationService());
        sut.Should().NotBeNull();
    }

    [Fact]
    public void No_battery_cannot_start_an_endless_measurement()
    {
        var service = new Mock<IChargerTestService>();
        service.Setup(s => s.GetPowerStatus())
            .Returns(new ChargerPowerStatus(false, false, 0, 0, 0));
        var sut = new ChargerTestViewModel(service.Object, new LocalizationService());

        sut.StartTestCommand.Execute(null);

        sut.HasBattery.Should().BeFalse();
        sut.IsTesting.Should().BeFalse();
        sut.IsStartButtonVisible.Should().BeTrue();
        sut.CurrentWattageText.Should().Be("-- W");
    }

    [Fact]
    public async Task ZeroWattOnAcBelow80Percent_RecordsFailedAndIsOnAcPowerInStore()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var service = new Mock<IChargerTestService>();
            var zeroAcStatus = new ChargerPowerStatus(
                HasBattery: true,
                IsCharging: true,
                BatteryPercent: 40,
                WattageW: 0,
                VoltageV: 11.2,
                IsActivelyCharging: false);
            service.Setup(s => s.GetBatteryCapacityWh()).Returns(45.0);
            service.Setup(s => s.GetPowerStatus()).Returns(zeroAcStatus);

            using var sut = new ChargerTestViewModel(service.Object, new LocalizationService());
            await sut.StartTestCommand.ExecuteAsync(null);

            // Feed 4 additional 0W samples (total 5) to trigger assessment
            var applyMethod = typeof(ChargerTestViewModel).GetMethod(
                "ApplyPowerStatus",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            for (int i = 0; i < 4; i++)
                applyMethod.Invoke(sut, new object[] { zeroAcStatus });

            sut.AdapterAssessmentColor.Should().Be("Error");
            TestResultsStore.Instance.GetContextSnapshot().IsOnAcPower.Should().BeTrue();
            var stored = TestResultsStore.Instance.GetResult(TestNames.Charger);
            stored.Should().NotBeNull();
            stored!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
