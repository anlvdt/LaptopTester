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
}
