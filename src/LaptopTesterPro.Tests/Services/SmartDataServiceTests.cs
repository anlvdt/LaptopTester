using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class SmartDataServiceTests
{
    [Fact]
    public void GetSmartData_WithInvalidDrive_DoesNotThrow()
    {
        var act = () => SmartDataService.GetSmartData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ");

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(
        @"SCSI\DISK&VEN_SAMSUNG&PROD_SSD_870\4&1234&0&000000_0",
        @"SCSI\DISK&VEN_SAMSUNG&PROD_SSD_870\4&1234&0&000000",
        true)]
    [InlineData(
        @"SCSI\Disk&Ven_Samsung&Prod_SSD_870\4&AAAA&0&000000_0",
        @"SCSI\DISK&VEN_WD&PROD_BLUE\4&BBBB&0&000000",
        false)]
    [InlineData(null, @"SCSI\DISK\4&1", false)]
    [InlineData(@"SCSI\DISK\4&1_0", null, false)]
    public void SmartInstanceMatchesDisk_uses_pnp_not_ordinal(string? instance, string? pnp, bool expected)
    {
        SmartDataService.SmartInstanceMatchesDisk(instance, pnp).Should().Be(expected);
    }

    [Fact]
    public void ApplyLhmStorageSensor_IgnoresTemperatureThresholdsAndUpdatesAvailableSpare()
    {
        var data = new SmartData { Model = "WD Black SN850X", IsNVMe = true };

        // Must ignore non-spare threshold sensors (e.g. Warning Temperature Threshold = 85C)
        SmartDataService.ApplyLhmStorageSensor(data, LibreHardwareMonitor.Hardware.SensorType.Temperature, "Temperature Warning Threshold", 85f);
        data.AvailableSpareThreshold.Should().Be(10);
        data.Temperature.Should().Be(0);

        // Must update AvailableSpare even though default is 100
        SmartDataService.ApplyLhmStorageSensor(data, LibreHardwareMonitor.Hardware.SensorType.Level, "Available Spare", 82f);
        data.AvailableSpare.Should().Be(82);

        // Must accept genuine Available Spare Threshold
        SmartDataService.ApplyLhmStorageSensor(data, LibreHardwareMonitor.Hardware.SensorType.Level, "Available Spare Threshold", 12f);
        data.AvailableSpareThreshold.Should().Be(12);

        SmartDataService.CalculateHealthScore(data);
        data.HasCriticalAttribute.Should().BeFalse();
        data.HealthPercent.Should().BeGreaterThan(50);
    }

    [Fact]
    public void CalculateHealthScore_WhenNvmeAvailableSpareIsZero_MarksCritical()
    {
        var data = new SmartData
        {
            Model = "Worn NVMe",
            IsNVMe = true,
            HasSmartData = true,
            AvailableSpare = 0,
            AvailableSpareThreshold = 10
        };

        SmartDataService.CalculateHealthScore(data);

        data.HasCriticalAttribute.Should().BeTrue();
        data.HealthPercent.Should().BeLessThanOrEqualTo(10);
    }

    [Fact]
    public void ParseAtaVendorSpecificAttributes_Parses30thAttributeSlotAtOffset350()
    {
        var buffer = new byte[362];
        const int lastSlotOffset = 2 + 29 * 12; // 350
        buffer[lastSlotOffset] = 194;           // Temperature
        buffer[lastSlotOffset + 3] = 65;        // Current
        buffer[lastSlotOffset + 4] = 55;        // Worst
        buffer[lastSlotOffset + 5] = 35;        // 35°C

        var data = new SmartData { Model = "SATA SSD" };
        SmartDataService.ParseAtaVendorSpecificAttributes(buffer, data);

        data.SmartAttributes.Should().ContainKey(194);
        data.Temperature.Should().Be(35);
    }
}
