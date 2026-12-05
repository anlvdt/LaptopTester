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
}
