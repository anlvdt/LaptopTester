using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Core.Models;
using System.Reflection;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Integration tests for AntiFakeService
/// These are integration tests as they interact with real system resources
/// </summary>
public class AntiFakeServiceTests
{
    private readonly AntiFakeService _service;
    private readonly HardwareService _hardwareService;

    public AntiFakeServiceTests()
    {
        _service = new AntiFakeService();
        _hardwareService = new HardwareService();
    }

    [Fact]
    public async Task ScanForSpoofingAsync_ShouldReturnReport()
    {
        // Arrange
        var hardwareReport = await _hardwareService.GetFullReportAsync();

        // Act
        var result = await _service.ScanForSpoofingAsync(hardwareReport);

        // Assert
        result.Should().NotBeNull();
        result.Indicators.Should().NotBeNull();
        result.DetectedSpoofingSoftware.Should().NotBeNull();
    }

    [Fact]
    public async Task ScanForSpoofingAsync_ShouldHaveScanTime()
    {
        // Arrange
        var hardwareReport = await _hardwareService.GetFullReportAsync();

        // Act
        var result = await _service.ScanForSpoofingAsync(hardwareReport);

        // Assert
        result.ScanTime.Should().BeCloseTo(DateTime.Now, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task DetectSpoofingSoftwareAsync_ShouldReturnList()
    {
        // Act
        var result = await _service.DetectSpoofingSoftwareAsync();

        // Assert
        result.Should().NotBeNull();
    }

    [Theory]
    [InlineData(1985, 2026, false)]
    [InlineData(1990, 2026, true)]
    [InlineData(2015, 2026, true)]
    [InlineData(2027, 2026, true)]
    [InlineData(2028, 2026, false)]
    public void IsPlausiblePanelManufactureYear_ValidatesMetadataInsteadOfPanelAge(
        int panelYear,
        int currentYear,
        bool expected)
    {
        AntiFakeService.IsPlausiblePanelManufactureYear(panelYear, currentYear).Should().Be(expected);
    }

    [Theory]
    [InlineData("Intel(R) Core(TM) i9-8950HK CPU @ 2.90GHz", 6, 12)]
    [InlineData("Intel(R) Core(TM) i9-8950HK CPU @ 2.90GHz", 2, 4)]
    public void CrossValidateCpuSpecs_DoesNotInferCoreCountFromI9Tier(
        string name, int cores, int threads)
    {
        var cpu = new CpuInfo(name, "GenuineIntel", cores, threads, 4800, "x64");
        var method = typeof(AntiFakeService).GetMethod(
            "CrossValidateCpuSpecs", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var result = method.Invoke(_service, new object[] { cpu });

        result.Should().BeNull("tier labels do not establish an exact SKU topology");
    }
}
