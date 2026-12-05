using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// TDD: Battery Life Prediction Service Tests
/// Feature: Predict remaining battery lifespan based on health and cycle count
/// </summary>
public class BatteryLifePredictionServiceTests
{
    /// <summary>
    /// Li-ion degradation model: adjustedHealth = (health/100) × (1 - 0.2 × cycles/500)
    /// Expected months = round(adjustedHealth × 36)
    /// Values are continuous, not stepped — using range assertions
    /// </summary>
    [Theory]
    [InlineData(100, 0, 36, 36)]       // Perfect battery: exactly 36 months
    [InlineData(90, 100, 29, 33)]      // Good battery: ~31 months
    [InlineData(80, 300, 23, 27)]      // Decent battery: ~25 months
    [InlineData(70, 500, 18, 22)]      // Aging battery: ~20 months
    [InlineData(60, 700, 14, 18)]      // Worn battery: ~16 months
    [InlineData(50, 900, 10, 14)]      // Poor battery: ~12 months
    [InlineData(40, 1000, 7, 11)]      // Worn-out battery: ~9 months
    [InlineData(39, 500, 9, 13)]       // Low health but decent cycles: ~11 months
    [InlineData(0, 1500, 0, 0)]        // Dead battery: 0 months
    public void PredictLifespan_WithHealthAndCycles_ShouldReturnCorrectMonths(
        double healthPercent,
        int cycleCount,
        int expectedMinMonths,
        int expectedMaxMonths)
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: (int)(50000 * healthPercent / 100),
            CurrentCharge: 40000,
            CycleCount: cycleCount,
            HealthPercent: healthPercent,
            Status: "Charging"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert — continuous model, range-based
        prediction.RemainingMonths.Should().BeInRange(expectedMinMonths, expectedMaxMonths);
    }

    [Fact]
    public void PredictLifespan_WithCriticalHealth_ShouldMarkAsCritical()
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: 15000, // 30% health
            CurrentCharge: 10000,
            CycleCount: 1000,
            HealthPercent: 30,
            Status: "Discharging"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert
        prediction.IsCritical.Should().BeTrue();
        prediction.WarningMessage.Should().NotBeNullOrEmpty();
        prediction.WarningMessage.Should().Be("battery.criticalHealth");
    }

    [Fact]
    public void PredictLifespan_WithGoodHealth_ShouldNotBeCritical()
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: 45000, // 90% health
            CurrentCharge: 40000,
            CycleCount: 100,
            HealthPercent: 90,
            Status: "Charging"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert
        prediction.IsCritical.Should().BeFalse();
        prediction.WarningMessage.Should().BeNullOrEmpty();
    }

    [Fact]
    public void PredictLifespan_ShouldProvideConfidenceLevel()
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: 40000,
            CurrentCharge: 35000,
            CycleCount: 200,
            HealthPercent: 80,
            Status: "Charging"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert
        prediction.ConfidenceLevel.Should().BeGreaterThan(0);
        prediction.ConfidenceLevel.Should().BeLessOrEqualTo(1.0);
    }

    [Theory]
    [InlineData(50, 0.9)]      // Low cycles = high confidence
    [InlineData(300, 0.75)]    // Medium cycles = medium confidence
    [InlineData(800, 0.6)]     // High cycles = lower confidence
    public void PredictLifespan_ConfidenceShouldDecreaseWithCycles(
        int cycleCount,
        double expectedMinConfidence)
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: 40000,
            CurrentCharge: 35000,
            CycleCount: cycleCount,
            HealthPercent: 80,
            Status: "Charging"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert
        prediction.ConfidenceLevel.Should().BeGreaterOrEqualTo(expectedMinConfidence - 0.1);
    }

    [Fact]
    public void PredictLifespan_WithZeroHealth_ShouldReturnZeroMonths()
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: 0,
            CurrentCharge: 0,
            CycleCount: 1500,
            HealthPercent: 0,
            Status: "Unknown"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert
        prediction.RemainingMonths.Should().Be(0);
        prediction.IsCritical.Should().BeTrue();
    }
}
