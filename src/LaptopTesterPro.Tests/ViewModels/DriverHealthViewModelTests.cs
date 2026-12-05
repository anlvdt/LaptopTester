using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;

namespace LaptopTesterPro.Tests.ViewModels;

public class DriverHealthViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new DriverHealthViewModel(
            new Mock<IDriverHealthService>().Object,
            new LocalizationService());

        sut.Should().NotBeNull();
        sut.IsBusy.Should().BeFalse();
        sut.HasResult.Should().BeFalse();
        sut.ProblemDevices.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeCommand_AppliesReportFromService()
    {
        var report = new DriverHealthReport(
            TotalDevicesScanned: 10,
            ProblemDeviceCount: 1,
            HealthScore: 85,
            Verdict: "Good",
            ProblemDevices: new List<DriverDeviceIssue>
            {
                new("Broken Webcam", "USB\\VID_0000", "Camera", "Acme", "usbvideo",
                    "Error", 28, "Drivers not installed")
            },
            ScannedAt: DateTime.Now,
            Error: null);

        var mock = new Mock<IDriverHealthService>();
        mock.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var sut = new DriverHealthViewModel(mock.Object, new LocalizationService());

        await sut.AnalyzeCommand.ExecuteAsync(null);

        sut.HasResult.Should().BeTrue();
        sut.IsBusy.Should().BeFalse();
        sut.HealthScore.Should().Be(85);
        sut.Verdict.Should().BeOneOf("Good", "Tốt");
        sut.TotalDevices.Should().Be(10);
        sut.ProblemCount.Should().Be(1);
        sut.HasProblems.Should().BeTrue();
        sut.ProblemDevices.Should().ContainSingle(d =>
            d.Name == "Broken Webcam" && d.ConfigManagerErrorCode == 28);
    }

    [Fact]
    public async Task AnalyzeCommand_WhenServiceReturnsHealthy_SetsEmptyProblems()
    {
        var report = new DriverHealthReport(
            TotalDevicesScanned: 5,
            ProblemDeviceCount: 0,
            HealthScore: 100,
            Verdict: "Healthy",
            ProblemDevices: Array.Empty<DriverDeviceIssue>(),
            ScannedAt: DateTime.Now,
            Error: null);

        var mock = new Mock<IDriverHealthService>();
        mock.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(report);

        var sut = new DriverHealthViewModel(mock.Object, new LocalizationService());

        await sut.AnalyzeCommand.ExecuteAsync(null);

        sut.HasProblems.Should().BeFalse();
        sut.ProblemDevices.Should().BeEmpty();
        sut.HealthScore.Should().Be(100);
        sut.Verdict.Should().BeOneOf("Healthy", "Khỏe mạnh");
    }
}
