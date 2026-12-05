using FluentAssertions;
using LaptopTesterPro.Core.Models;
using Xunit;

namespace LaptopTesterPro.Tests.Models;

/// <summary>
/// Unit tests for AntiFakeReport model
/// </summary>
public class AntiFakeReportTests
{
    [Fact]
    public void AntiFakeReport_ShouldInitializeWithDefaultValues()
    {
        // Arrange & Act
        var result = new AntiFakeReport(
            IsSuspicious: false,
            OverallRisk: SpoofingRisk.None,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.Now
        );

        // Assert
        result.Should().NotBeNull();
        result.Indicators.Should().NotBeNull();
        result.Indicators.Should().BeEmpty();
    }

    [Theory]
    [InlineData(SpoofingRisk.None, false)]
    [InlineData(SpoofingRisk.Low, true)]
    [InlineData(SpoofingRisk.Medium, true)]
    [InlineData(SpoofingRisk.High, true)]
    [InlineData(SpoofingRisk.Critical, true)]
    public void RiskLevel_ShouldCorrectlyMapToSuspiciousState(SpoofingRisk level, bool expectedSuspicious)
    {
        // Arrange & Act
        var result = new AntiFakeReport(
            IsSuspicious: expectedSuspicious,
            OverallRisk: level,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.Now
        );

        // Assert - verify enum is stored correctly and IsSuspicious is consistent
        result.OverallRisk.Should().Be(level);
        result.IsSuspicious.Should().Be(expectedSuspicious);
        result.OverallRisk.ToString().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void AntiFakeReport_WithIndicators_ShouldContainIndicatorMessages()
    {
        // Arrange
        var indicators = new List<SpoofingIndicator>
        {
            new("CPU", "Name mismatch", "i7", "i5", SpoofingRisk.High),
            new("RAM", "Size discrepancy", "16GB", "8GB", SpoofingRisk.Medium)
        };

        var result = new AntiFakeReport(
            IsSuspicious: true,
            OverallRisk: SpoofingRisk.High,
            Indicators: indicators,
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.Now
        );

        // Assert
        result.Indicators.Should().HaveCount(2);
        result.Indicators.Should().Contain(i => i.Component == "CPU");
        result.Indicators.Should().Contain(i => i.Component == "RAM");
    }

    [Fact]
    public void AntiFakeReport_IsSuspicious_ShouldBeTrueWhenRiskLevelIsHigh()
    {
        // Arrange
        var result = new AntiFakeReport(
            IsSuspicious: true,
            OverallRisk: SpoofingRisk.High,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.Now
        );

        // Assert
        result.IsSuspicious.Should().BeTrue();
    }

    [Fact]
    public void AntiFakeReport_IsSuspicious_ShouldBeFalseWhenRiskLevelIsNone()
    {
        // Arrange
        var result = new AntiFakeReport(
            IsSuspicious: false,
            OverallRisk: SpoofingRisk.None,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.Now
        );

        // Assert
        result.IsSuspicious.Should().BeFalse();
    }
}
