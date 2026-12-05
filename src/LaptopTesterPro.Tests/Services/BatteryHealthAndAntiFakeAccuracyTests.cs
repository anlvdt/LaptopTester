using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class BatteryHealthMathTests
{
    [Fact]
    public void ComputePercent_WhenDesignZero_ReturnsUnknown()
    {
        BatteryHealthMath.ComputePercent(0, 50000).Should().Be(-1);
    }

    [Fact]
    public void ComputePercent_WhenFullZero_ReturnsUnknown()
    {
        BatteryHealthMath.ComputePercent(50000, 0).Should().Be(-1);
    }

    [Fact]
    public void ComputePercent_NormalWear_ReturnsRatio()
    {
        BatteryHealthMath.ComputePercent(50000, 40000).Should().Be(80.0);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(255, -1)] // Win32 unknown
    [InlineData(101, -1)]
    [InlineData(-1, -1)]
    public void SanitizeChargePercent_ClampsUnknown(int raw, int expected)
    {
        BatteryHealthMath.SanitizeChargePercent(raw).Should().Be(expected);
    }

    [Fact]
    public void IsKnownChargePercent_Rejects255()
    {
        BatteryHealthMath.IsKnownChargePercent(255).Should().BeFalse();
        BatteryHealthMath.IsKnownChargePercent(BatteryHealthMath.SanitizeChargePercent(255)).Should().BeFalse();
        BatteryHealthMath.IsKnownChargePercent(87).Should().BeTrue();
    }
}

public class AntiFakeUnknownSourceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("N/A")]
    [InlineData("n/a")]
    [InlineData("Unknown")]
    [InlineData("To Be Filled By O.E.M.")]
    [InlineData("Default string")]
    public void IsUnknownSource_Placeholders_AreUnknown(string? value)
    {
        AntiFakeService.IsUnknownSource(value).Should().BeTrue();
    }

    [Theory]
    [InlineData("Intel Core i7-1165G7")]
    [InlineData("HP ProBook 430 G8")]
    [InlineData("PF3ABCDE")]
    public void IsUnknownSource_RealValues_AreKnown(string value)
    {
        AntiFakeService.IsUnknownSource(value).Should().BeFalse();
    }
}
