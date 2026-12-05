using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class SmartThresholdsTests
{
    [Fact]
    public void ReallocatedSectors_Zero_IsLowRisk()
    {
        var afr = SmartThresholds.GetAnnualFailureRate(5, 0);
        afr.Should().BeApproximately(0.0252, 0.0001);
        SmartThresholds.GetRiskLevel(afr).Should().Be("Low");
    }

    [Fact]
    public void ReallocatedSectors_HighRaw_IsCritical()
    {
        // Bucket 1100–4500 has AFR ~1.5 (150%)
        var afr = SmartThresholds.GetAnnualFailureRate(5, 1500);
        afr.Should().BeGreaterThan(0.5);
        SmartThresholds.GetRiskLevel(afr).Should().Be("Critical");
    }

    [Fact]
    public void UnknownAttribute_ReturnsZeroAfr()
    {
        SmartThresholds.GetAnnualFailureRate(999, 42).Should().Be(0.0);
        SmartThresholds.GetRiskLevel(0).Should().Be("Low");
    }

    [Theory]
    [InlineData(0.01, "Low")]
    [InlineData(0.10, "Moderate")]
    [InlineData(0.30, "High")]
    [InlineData(0.80, "Critical")]
    public void GetRiskLevel_Buckets(double afr, string expected)
    {
        SmartThresholds.GetRiskLevel(afr).Should().Be(expected);
    }

    [Fact]
    public void PendingSector_AnyNonZero_ElevatedRisk()
    {
        // ID 197: raw=1 → AFR 0.535 → Critical
        var afr = SmartThresholds.GetAnnualFailureRate(197, 1);
        SmartThresholds.GetRiskLevel(afr).Should().Be("Critical");
    }
}
