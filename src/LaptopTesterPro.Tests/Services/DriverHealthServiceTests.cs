using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Moq;

namespace LaptopTesterPro.Tests.Services;

public class DriverHealthServiceTests
{
    private readonly Mock<IWmiService> _wmi = new();
    private readonly DriverHealthService _sut;

    public DriverHealthServiceTests()
    {
        _sut = new DriverHealthService(_wmi.Object);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenAllDevicesHealthy_ReturnsPerfectScore()
    {
        _wmi.Setup(w => w.QueryAsync(It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                Device("Intel(R) UHD Graphics", error: 0, status: "OK"),
                Device("Realtek Audio", error: 0, status: "OK"),
            });

        var report = await _sut.AnalyzeAsync();

        report.Error.Should().BeNull();
        report.TotalDevicesScanned.Should().Be(2);
        report.ProblemDeviceCount.Should().Be(0);
        report.HealthScore.Should().Be(100);
        report.Verdict.Should().Be("Healthy");
        report.ProblemDevices.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeAsync_WhenDeviceHasErrorCode_ReportsProblem()
    {
        _wmi.Setup(w => w.QueryAsync(It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                Device("Good NIC", error: 0, status: "OK"),
                Device("Broken Webcam", error: 28, status: "Error", pnpClass: "Camera"),
            });

        var report = await _sut.AnalyzeAsync();

        report.ProblemDeviceCount.Should().Be(1);
        report.HealthScore.Should().BeLessThan(100);
        report.Verdict.Should().NotBe("Healthy");
        report.ProblemDevices.Should().ContainSingle(d =>
            d.Name == "Broken Webcam" &&
            d.ConfigManagerErrorCode == 28 &&
            d.ErrorDescription.Contains("Drivers not installed", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(21u)]
    [InlineData(45u)]
    [InlineData(47u)]
    public async Task AnalyzeAsync_WhenDeviceIsInTransientState_DoesNotReportDriverProblem(uint errorCode)
    {
        _wmi.Setup(x => x.QueryAsync(It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                Device("Temporarily unavailable device", errorCode, status: "Error")
            });

        var report = await _sut.AnalyzeAsync();

        report.ProblemDeviceCount.Should().Be(0);
        report.ProblemDevices.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeAsync_WhenWmiThrows_ReturnsErrorReport()
    {
        _wmi.Setup(w => w.QueryAsync(It.IsAny<string>()))
            .ThrowsAsync(new InvalidOperationException("WMI down"));

        var report = await _sut.AnalyzeAsync();

        report.Error.Should().Contain("WMI down");
        report.Verdict.Should().Be("Error");
        report.ProblemDevices.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeAsync_RespectsCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => _sut.AnalyzeAsync(cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 85)]  // 100 - 15
    [InlineData(2, 72)]  // 100 - 15 - 13
    public void CalculateHealthScore_AppliesExpectedPenalty(int problems, int expected)
    {
        DriverHealthService.CalculateHealthScore(totalDevices: 50, problemCount: problems)
            .Should().Be(expected);
    }

    [Theory]
    [InlineData(0u, "Working properly")]
    [InlineData(28u, "Drivers not installed")]
    [InlineData(43u, "Windows stopped the device")]
    public void DescribeConfigManagerError_MapsKnownCodes(uint code, string contains)
    {
        DriverHealthService.DescribeConfigManagerError(code)
            .Should().Contain(contains);
    }

    private static Dictionary<string, object?> Device(
        string name,
        uint error,
        string status,
        string pnpClass = "Unknown") =>
        new()
        {
            ["Name"] = name,
            ["DeviceID"] = $"PCI\\VEN_TEST\\{name.GetHashCode():X}",
            ["Status"] = status,
            ["ConfigManagerErrorCode"] = error,
            ["PNPClass"] = pnpClass,
            ["Manufacturer"] = "Test",
            ["Service"] = "test"
        };
}
