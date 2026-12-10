using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>Regression tests for the P3 findings in docs/audits/AUDIT_1d9b05f.md.</summary>
public class P3AuditFixTests
{
    // P3-12: a confirmed SATA bus is never NVMe, whatever the model-name heuristics say
    [Theory]
    [InlineData("SK hynix HFS256G39TND-N210A", 0)]  // "HFS" matches the NVMe pattern list
    [InlineData("SAMSUNG MZ7LN256HAJQ PM871", 0)]   // "PM8"
    [InlineData("KINGSTON NV2 SATA", 0)]            // "NV"+digit
    [InlineData("SK hynix HFS256G39TND-N210A", 4)]
    public void DetectDriveType_SataBus_NeverNvme(string model, int msftMediaType)
    {
        StorageTestService.DetectDriveType(model, "Fixed hard disk media", "SCSI", msftMediaType, 0, busType: 11)
            .Should().Be("SATA SSD");
    }

    [Fact]
    public void DetectDriveType_NvmeBusAndUnknownBus_Unchanged()
    {
        StorageTestService.DetectDriveType("SK hynix HFS256G39TND-N210A", "", "SCSI", 0, 0, busType: 17).Should().Be("NVMe SSD");
        StorageTestService.DetectDriveType("SK hynix HFS256G39TND-N210A", "", "SCSI", 0, 0, busType: 0).Should().Be("NVMe SSD");
    }

    // P3-14: a VM is "can't judge a physical purchase", not spoofing
    [Fact]
    public void ShopCheckout_VirtualMachine_IsNotCriticalAndGetsANotice()
    {
        var vmReport = new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.Now) { IsVirtualMachine = true };

        ShopCheckoutService.HasCriticalFailure(null, vmReport, null, null).Should().BeFalse();
        ShopCheckoutService.BuildRiskBullets(null, null, vmReport, null)
            .Should().Contain(b => b.Contains("virtual machine", StringComparison.OrdinalIgnoreCase));
    }

    // P3-20: report verdict colors meet WCAG AA (4.5:1) on white
    [Theory]
    [InlineData(VerdictBands.ColorGood, VerdictBands.ReportColorGood)]
    [InlineData(VerdictBands.ColorFair, VerdictBands.ReportColorFair)]
    [InlineData(VerdictBands.ColorBad, VerdictBands.ReportColorBad)]
    [InlineData("#F59E0B", VerdictBands.ReportColorWarnAccent)]
    [InlineData(VerdictBands.ColorInsufficient, VerdictBands.ColorInsufficient)]
    public void ToReportTextColor_MapsToAaShades(string screen, string report)
    {
        VerdictBands.ToReportTextColor(screen).Should().Be(report);
        ContrastOnWhite(report).Should().BeGreaterThanOrEqualTo(4.5);
    }

    private static double ContrastOnWhite(string hex)
    {
        static double Channel(int v)
        {
            var c = v / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        var r = Convert.ToInt32(hex.Substring(1, 2), 16);
        var g = Convert.ToInt32(hex.Substring(3, 2), 16);
        var b = Convert.ToInt32(hex.Substring(5, 2), 16);
        var lum = 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
        return 1.05 / (lum + 0.05);
    }
}
