using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CpuThrottleCheckServiceTests
{
    [Theory]
    [InlineData(3000f, 1200f, 65f, false, "None")]   // Low temp must never trigger thermal throttle
    [InlineData(3000f, 2400f, 88f, true, "Mild")]    // 85-95C with >=10% drop -> Mild
    [InlineData(3000f, 2100f, 96f, true, "Severe")]  // >95C with >20% drop -> Severe
    [InlineData(3000f, 2500f, 96f, true, "Moderate")]// >95C with 10-20% drop -> Moderate
    [InlineData(3000f, 0f, 98f, false, "None")]      // Unknown clock -> cannot confirm throttle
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
    [InlineData("unrecognized output", false, -1)]
    public void ParsePowerPlanProcessorMaxPercent_ParsesHexValuesOrReturnsMinusOne(
        string output, bool isOnBattery, int expected)
    {
        CpuThrottleCheckService.ParsePowerPlanProcessorMaxPercent(output, isOnBattery).Should().Be(expected);
    }

    [Fact]
    public async Task RunFullCheckAsync_CompletesGracefullyAndDisposeIsIdempotent()
    {
        using var sut = new CpuThrottleCheckService();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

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
}
