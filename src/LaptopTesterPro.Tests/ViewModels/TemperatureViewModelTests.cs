using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class TemperatureViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new TemperatureViewModel(new TemperatureService());
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task RefreshOnceAsync_Headless_PopulatesReadingsMaxCpuAndFanInfo()
    {
        var tempMock = new Mock<ITemperatureService>();
        tempMock.Setup(t => t.GetTemperaturesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, float>
            {
                ["CPU Package"] = 72.5f,
                ["CPU Core #0"] = 68.0f
            });
        tempMock.Setup(t => t.GetFanSpeedsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, float>
            {
                ["Fan #1"] = 2400f
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new TemperatureViewModel(tempMock.Object, locMock.Object);

        await sut.RefreshOnceCommand.ExecuteAsync(null);
        await Task.Delay(50);

        sut.Readings.Should().Contain(r => r.Name == "CPU Package" && Math.Abs(r.Value - 72.5f) < 0.01f);
        sut.Readings.Should().Contain(r => r.Name.Contains("Intel iGPU"));
        sut.MaxCpuTemp.Should().BeApproximately(72.5, 0.01);
        sut.HasFanData.Should().BeTrue();
        sut.FanSpeedInfo.Should().Contain("2400 RPM");
        sut.MonitoringStatus.Should().Be("temperature.updated");
    }

    [Fact]
    public void DeactivateAndDispose_AreIdempotent()
    {
        var tempMock = new Mock<ITemperatureService>();
        var sut = new TemperatureViewModel(tempMock.Object);

        var act = () =>
        {
            sut.Deactivate();
            sut.Activate();
            sut.Dispose();
            sut.Dispose();
        };

        act.Should().NotThrow();
    }
}
