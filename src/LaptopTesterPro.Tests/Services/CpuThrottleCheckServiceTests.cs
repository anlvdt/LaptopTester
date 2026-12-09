using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CpuThrottleCheckServiceTests
{
    [Theory]
    [InlineData(3000f, 1200f, 65f, false, "Normal")]   // Low temp must never trigger thermal throttle
    [InlineData(3000f, 2400f, 88f, false, "Normal")]   // Ratio 0.80 >= 0.60 at 88C -> Normal
    [InlineData(3000f, 1500f, 88f, true, "Severe")]    // Ratio < 0.60 and temp > 85C -> Severe
    [InlineData(3000f, 2100f, 92f, true, "Moderate")]  // Ratio < 0.80 and temp > 90C -> Moderate
    [InlineData(3000f, 2500f, 96f, true, "Light")]     // Ratio < 0.85 and temp > 95C -> Light
    [InlineData(3000f, 2700f, 96f, false, "Warning")]  // Temp > 95C without clock drop -> Warning
    [InlineData(3000f, 0f, 98f, false, "Unknown")]     // Unknown clock -> cannot confirm throttle
    public void EvaluateQuickThrottle_EnforcesTemperatureGatedTiers(
        float baseClock, float currentClock, float temp, bool expectedThrottling, string expectedSeverity)
    {
        var (isThrottling, severity, warning) = CpuThrottleCheckService.EvaluateQuickThrottle(baseClock, currentClock, temp);

        isThrottling.Should().Be(expectedThrottling);
        severity.Should().Be(expectedSeverity);
        if (expectedThrottling)
            warning.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("Current AC Power Setting Index: 0x00000064\nCurrent DC Power Setting Index: 0x0000004b", false, 100)]
    [InlineData("Current AC Power Setting Index: 0x00000064\nCurrent DC Power Setting Index: 0x0000004b", true, 75)]
    [InlineData("unrecognized output", false, null)]
    public void ParsePowerPlanProcessorMaxPercent_ParsesHexValuesOrReturnsNull(
        string output, bool isOnBattery, int? expected)
    {
        CpuThrottleCheckService.ParsePowerPlanProcessorMaxPercent(output, isOnBattery).Should().Be(expected);
    }

    [Fact]
    public async Task RunFullCheckAsync_CompletesGracefullyAndDisposeIsIdempotent()
    {
        using var sut = new CpuThrottleCheckService();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(40));

        var report = await sut.RunFullCheckAsync(ct: cts.Token);

        report.Should().NotBeNull();
        report.Verdict.Should().NotBeNullOrWhiteSpace();

        var act = () =>
        {
            sut.Dispose();
            sut.Dispose();
        };
        act.Should().NotThrow();
    }

    [Fact]
    public async Task RunFullCheckAsync_WhenCancelledImmediately_ThrowsOperationCanceledException()
    {
        using var sut = new CpuThrottleCheckService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.RunFullCheckAsync(ct: cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void ComputeClockMetrics_UsesTrailingWindowMean_NotSingleNoisyEndSample()
    {
        var samples = new float[] { 4200, 4200, 4100, 4100, 3800, 3800, 3800, 3800, 3400 };
        var (sustained, trailingEnd, dropPct) = CpuThrottleCheckService.ComputeClockMetrics(
            samples, warmupSkip: 4, trailingWindow: 4);

        sustained.Should().BeApproximately(3720f, 1f);
        trailingEnd.Should().BeApproximately(3700f, 1f);
        dropPct.Should().BeLessThan(2f);
    }

    [Fact]
    public void ComputeRecoveryThreshold_AllowsValidReboostWithoutFalseSlowRecovery()
    {
        float threshold = CpuThrottleCheckService.ComputeRecoveryThreshold(
            effectiveMaxClockMHz: 4500f, specMaxClockMHz: 2600u, sustainedClockMHz: 3400f);

        threshold.Should().BeLessThanOrEqualTo(2600f * 0.85f);
        threshold.Should().BeGreaterThan(0);
    }
}
