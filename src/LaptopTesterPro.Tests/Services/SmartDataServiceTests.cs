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

    [Fact]
    public void CalculateHealthScore_NvmePercentageUsed_ClampsLinearly()
    {
        var data = new SmartData
        {
            Model = "NVMe Drive",
            IsNVMe = true,
            HasSmartData = true,
            PercentageUsed = 25
        };

        SmartDataService.CalculateHealthScore(data);
        data.HealthPercent.Should().BeLessThanOrEqualTo(75);
        data.HealthPercent.Should().Be(75);
    }

    [Fact]
    public void BuildNvmeHealthLogQueryBuffer_HasAtLeast560BytesForStorNvme()
    {
        var buf = SmartDataService.BuildNvmeHealthLogQueryBuffer(49);
        buf.Length.Should().BeGreaterThanOrEqualTo(560);
    }

    [Fact]
    public void ParseAtaVendorSpecificAttributes_MasksId188PackedRawAndClampsSataWear()
    {
        var buffer = new byte[362];
        // Slot 0: ID 188 Command Timeout with packed upper 32-bit vendor counters and low16 = 2
        int s0 = 2;
        buffer[s0] = 188;
        buffer[s0 + 3] = 100;
        buffer[s0 + 4] = 100;
        buffer[s0 + 5] = 0x02;
        buffer[s0 + 6] = 0x00;
        buffer[s0 + 9] = 0x01; // upper packed bytes

        // Slot 1: ID 231 SSD Life Left = 68%
        int s1 = 2 + 12;
        buffer[s1] = 231;
        buffer[s1 + 3] = 68;
        buffer[s1 + 4] = 100;

        var data = new SmartData { Model = "Kingston SATA SSD", IsNVMe = false };
        SmartDataService.ParseAtaVendorSpecificAttributes(buffer, data);
        SmartDataService.CalculateHealthScore(data);

        data.SmartAttributes[188].RawValue.Should().Be(2);
        data.PercentageUsed.Should().Be(32);
        data.HealthPercent.Should().BeLessThanOrEqualTo(68);
    }

    [Theory]
    [InlineData(177)]
    [InlineData(202)]
    [InlineData(231)]
    [InlineData(233)]
    public void CalculateHealthScore_ClampsSataSsdWearAttributes_ZeroToHundred(byte attrId)
    {
        var worn = new SmartData { Model = "SATA SSD", IsNVMe = false, HasSmartData = true };
        worn.SmartAttributes[attrId] = new SmartAttribute { Id = attrId, Current = 55, Worst = 100 };
        SmartDataService.CalculateHealthScore(worn);
        worn.HealthPercent.Should().Be(55);

        var overMax = new SmartData { Model = "SATA SSD", IsNVMe = false, HasSmartData = true };
        overMax.SmartAttributes[attrId] = new SmartAttribute { Id = attrId, Current = 200, Worst = 200 };
        SmartDataService.CalculateHealthScore(overMax);
        overMax.HealthPercent.Should().Be(100);
    }

    [Fact]
    public void CalculateHealthScore_AppliesAfrClampForIds187And188()
    {
        var uncorr = new SmartData { Model = "HDD", HasSmartData = true };
        uncorr.SmartAttributes[187] = new SmartAttribute { Id = 187, Current = 95, Worst = 95, RawValue = 50 };
        SmartDataService.CalculateHealthScore(uncorr);
        uncorr.HealthPercent.Should().BeLessThanOrEqualTo(20);

        var timeouts = new SmartData { Model = "HDD", HasSmartData = true };
        timeouts.SmartAttributes[188] = new SmartAttribute { Id = 188, Current = 100, Worst = 100, RawValue = 250 };
        SmartDataService.CalculateHealthScore(timeouts);
        timeouts.HealthPercent.Should().BeLessThanOrEqualTo(75);
    }

    [Fact]
    public void TryExtractDriveLetter_HandlesShortAsciiCodesAndRejectsDigits()
    {
        SmartDataService.TryExtractDriveLetter((short)67).Should().Be('C');
        SmartDataService.TryExtractDriveLetter((ushort)68).Should().Be('D');
        SmartDataService.TryExtractDriveLetter('e').Should().Be('E');
        SmartDataService.TryExtractDriveLetter("f:").Should().Be('F');
        SmartDataService.TryExtractDriveLetter("67").Should().BeNull();
        SmartDataService.TryExtractDriveLetter((short)0).Should().BeNull();
        SmartDataService.TryExtractDriveLetter(null).Should().BeNull();
    }
}
