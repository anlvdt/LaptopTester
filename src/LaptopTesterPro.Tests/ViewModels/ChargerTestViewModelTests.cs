using FluentAssertions;
using LaptopTesterPro.Core.Services;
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
}
