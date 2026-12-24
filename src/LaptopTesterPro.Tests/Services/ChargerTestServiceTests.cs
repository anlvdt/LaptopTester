using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class ChargerTestServiceTests
{
    [Fact]
    public void GetPowerStatus_DoesNotThrowAndSanitizesBatteryPercent()
    {
        var sut = new ChargerTestService();
        var status = sut.GetPowerStatus();

        status.BatteryPercent.Should().BeInRange(0, 100);
        status.WattageW.Should().BeGreaterThanOrEqualTo(0);
        status.VoltageV.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public void EstimateWattageFromPercentChange_InitializesAndComputesDeltaWithoutDivideByZero()
    {
        var sut = new ChargerTestService();
        int lastPercent = -1;
        var lastTime = DateTime.MinValue;
        double estWattage = 0;

        // First sample only initializes baseline
        var initial = sut.EstimateWattageFromPercentChange(50, 50.0, ref lastPercent, ref lastTime, ref estWattage);
        initial.Should().Be(0);
        lastPercent.Should().Be(50);

        // Same percent must not divide or alter estimate
        var same = sut.EstimateWattageFromPercentChange(50, 50.0, ref lastPercent, ref lastTime, ref estWattage);
        same.Should().Be(0);

        // Simulate 10 minutes elapsed with +5% gain on 60 Wh battery => 3 Wh / (1/6 h) = 18 W
        lastTime = DateTime.Now.AddMinutes(-10);
        var updated = sut.EstimateWattageFromPercentChange(55, 60.0, ref lastPercent, ref lastTime, ref estWattage);
        updated.Should().BeApproximately(18.0, 1.0);
        lastPercent.Should().Be(55);
    }

    [Theory]
    [InlineData(120.0, "charger.adapterHigh", "Success")]
    [InlineData(65.0, "charger.adapterStandard", "Success")]
    [InlineData(45.0, "charger.adapterLow", "Warning")]
    [InlineData(25.0, "charger.adapterVeryLow", "Warning")]
    [InlineData(10.0, "charger.adapterTooLow", "Error")]
    public void AssessAdapter_CategorizesWattageBandsAccurately(double wattage, string expectedKey, string expectedColor)
    {
        var sut = new ChargerTestService();
        var readings = Enumerable.Repeat(wattage, 6).ToList();

        var assessment = sut.AssessAdapter(readings, batteryPercent: 40);

        assessment.AssessmentKey.Should().Be(expectedKey);
        assessment.AssessmentColor.Should().Be(expectedColor);
        assessment.IsUnstable.Should().BeFalse();
    }

    [Fact]
    public void AssessAdapter_WithFewerThanFiveReadings_ReturnsNeedData()
    {
        var sut = new ChargerTestService();
        var assessment = sut.AssessAdapter(new List<double> { 65, 65, 65, 65 }, batteryPercent: 50);

        assessment.AssessmentKey.Should().Be("charger.needData");
        assessment.AssessmentColor.Should().Be("Muted");
    }

    [Fact]
    public void ParseBatteryStatusRows_IgnoresSentinelsAndPreservesActiveDualBatteryCharging()
    {
        var rows = new List<Dictionary<string, object?>>
        {
            // Battery 1: sentinel ChargeRate (0xFFFFFFFF), sentinel Voltage (0xFFFF), absurd rate (> 500_000 mW)
            new()
            {
                ["Voltage"] = (uint)0xFFFF,
                ["ChargeRate"] = (uint)0xFFFFFFFF,
                ["DischargeRate"] = 600_000
            },
            // Battery 2: actively charging at 42.5W, 12.6V
            new()
            {
                ["Voltage"] = 12600,
                ["ChargeRate"] = 42500
            },
            // Battery 3: idle 0W row should NOT overwrite active wattage/voltage
            new()
            {
                ["Voltage"] = 11400,
                ["ChargeRate"] = 0
            }
        };

        var (wattage, voltage) = ChargerTestService.ParseBatteryStatusRows(rows);

        wattage.Should().BeApproximately(42.5, 0.01);
        voltage.Should().BeApproximately(12.6, 0.01);
        BatteryHealthMath.SanitizeChargePercent(255).Should().Be(-1);
        ChargerTestService.SanitizeWmiChargeRateW(600_000).Should().Be(0);
    }
}
