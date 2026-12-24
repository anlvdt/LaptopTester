using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Integration tests for TemperatureService
/// </summary>
public class TemperatureServiceTests
{
    [Fact]
    public void TemperatureService_ShouldInstantiate()
    {
        // Act
        var service = new TemperatureService();

        // Assert
        service.Should().NotBeNull();
    }

    [Fact]
    public void Dispose_ShouldNotThrow()
    {
        // Arrange
        var service = new TemperatureService();

        // Act
        var action = () => service.Dispose();

        // Assert
        action.Should().NotThrow();
    }

    [Fact]
    public async Task GetGpuLoadPercentAsync_ShouldReturnNonNegative()
    {
        var service = new TemperatureService();
        var load = await service.GetGpuLoadPercentAsync();
        load.Should().BeGreaterThanOrEqualTo(0);
        service.Dispose();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, null)]
    [InlineData(2732, null)]
    [InlineData(2741, null)]  // 0.95°C (< 1.0°C filtered)
    [InlineData(4032, null)]  // 130.05°C (>= 130.0°C filtered)
    [InlineData(30000, null)]
    [InlineData(double.NaN, null)]
    [InlineData(double.PositiveInfinity, null)]
    [InlineData(3232, 50.05)]
    [InlineData(3100, 36.85)]
    public void ConvertTenthsKelvinToCelsius_FiltersSentinelsAndOutOfRangeValues(object? raw, double? expected)
    {
        var result = TemperatureService.ConvertTenthsKelvinToCelsius(raw);

        if (expected is null)
            result.Should().BeNull();
        else
            result.Should().BeApproximately(expected.Value, 0.01);
    }

    [Fact]
    public async Task GetTemperaturesAsync_WhenLegacyKernelSensorsDisabled_SetsLastReadUsedHardwareMonitorFalse()
    {
        HardwareSensorPolicy.LegacyKernelSensorsEnabled.Should().BeFalse();
        using var service = new TemperatureService();

        _ = await service.GetTemperaturesAsync();

        service.LastReadUsedHardwareMonitor.Should().BeFalse();
    }

    [Theory]
    [InlineData(3312, 325, 58.05)]   // HighPrecisionTemperature (tenths of Kelvin) takes precedence
    [InlineData(0, 325, 51.85)]      // Falls back to whole-Kelvin Temperature when HighPrecision is 0
    [InlineData(null, 325, 51.85)]   // Falls back to whole-Kelvin Temperature when HighPrecision is null
    [InlineData(2732, 273, null)]    // Dummy 0°C zone -> null
    [InlineData(0, 273, null)]       // Dummy 273K (~ -0.15°C) -> null
    [InlineData(0, 0, null)]         // Zero/sentinel -> null
    [InlineData(null, null, null)]   // Both null -> null
    public void ConvertThermalZoneCounterToCelsius_HandlesHighPrecisionWholeKelvinAndDummyZones(
        object? highPrecisionRaw, object? temperatureRaw, double? expected)
    {
        var result = TemperatureService.ConvertThermalZoneCounterToCelsius(highPrecisionRaw, temperatureRaw);

        if (expected is null)
            result.Should().BeNull();
        else
            result.Should().BeApproximately(expected.Value, 0.01);
    }
}
