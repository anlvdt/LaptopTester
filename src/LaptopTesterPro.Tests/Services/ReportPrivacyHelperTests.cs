using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class ReportPrivacyHelperTests
{
    // ---------- MaskSerial ----------

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void MaskSerial_EmptyOrNull_ReturnsEmpty(string? input, string expected)
    {
        ReportPrivacyHelper.MaskSerial(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("A", "****")]
    [InlineData("AB", "****")]
    [InlineData("ABC", "****")]
    [InlineData("ABCD", "****")]
    public void MaskSerial_ShortValues_ReturnFourStars(string input, string expected)
    {
        ReportPrivacyHelper.MaskSerial(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("ABCDE", "AB*DE")]
    [InlineData("ABCDEF", "AB**EF")]
    [InlineData("PF2ABC123", "PF*****23")]
    [InlineData("1234567890", "12******90")]
    public void MaskSerial_LongValues_KeepFirstTwoAndLastTwo(string input, string expected)
    {
        ReportPrivacyHelper.MaskSerial(input).Should().Be(expected);
    }

    [Fact]
    public void MaskSerial_DoesNotMutateConcept_RepeatedCallsStable()
    {
        var serial = "SERIAL12345";
        var once = ReportPrivacyHelper.MaskSerial(serial);
        var twice = ReportPrivacyHelper.MaskSerial(serial);
        once.Should().Be(twice);
        once.Should().NotBe(serial);
        once.Should().StartWith("SE").And.EndWith("45");
    }

    // ---------- MaskMac ----------

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void MaskMac_EmptyOrNull_ReturnsEmpty(string? input, string expected)
    {
        ReportPrivacyHelper.MaskMac(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("AA:BB:CC:DD:EE:FF", "AA:BB:CC:**:**:**")]
    [InlineData("aa:bb:cc:dd:ee:ff", "aa:bb:cc:**:**:**")]
    [InlineData("AA-BB-CC-DD-EE-FF", "AA-BB-CC-**-**-**")]
    public void MaskMac_MacLike_MasksLastThreeOctets(string input, string expected)
    {
        ReportPrivacyHelper.MaskMac(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("not-a-mac", "no*****ac")] // length 9 → first2 + 5* + last2
    [InlineData("ABC", "****")]
    [InlineData("ABCDEFGH", "AB****GH")]
    public void MaskMac_NonMac_UsesPartialMask(string input, string expected)
    {
        ReportPrivacyHelper.MaskMac(input).Should().Be(expected);
    }

    // ---------- ApplyMasking FullTestReport ----------

    [Fact]
    public void ApplyMasking_FullTestReport_ClonesAndMasksSerial_DoesNotMutateOriginal()
    {
        var system = new SystemInfo("Dell", "XPS", "SN12345678", "1.0", "Windows 11");
        var original = new FullTestReport(
            DateTime.UtcNow, system, new List<TestResult>(), 0, 0, 0, 0);

        var masked = ReportPrivacyHelper.ApplyMasking(original);

        original.System.SerialNumber.Should().Be("SN12345678");
        masked.System.SerialNumber.Should().Be("SN******78");
        masked.System.Manufacturer.Should().Be("Dell");
        masked.Should().NotBeSameAs(original);
    }

    [Fact]
    public void MaybeMask_False_ReturnsSameInstance()
    {
        var system = new SystemInfo("Dell", "XPS", "SN12345678", "1.0", "Windows 11");
        var original = new FullTestReport(
            DateTime.UtcNow, system, new List<TestResult>(), 0, 0, 0, 0);

        var result = ReportPrivacyHelper.MaybeMask(original, mask: false);
        result.Should().BeSameAs(original);
    }

    [Fact]
    public void ApplyMasking_QuickTestSession_ClonesHardwareSerial()
    {
        var session = new QuickTestSession
        {
            Hardware = new HardwareSummary { SerialNumber = "SERIAL9999", Manufacturer = "HP" },
            Score = 90
        };

        var masked = ReportPrivacyHelper.ApplyMasking(session);

        session.Hardware.SerialNumber.Should().Be("SERIAL9999");
        masked.Hardware.SerialNumber.Should().Be("SE******99");
        masked.Hardware.Manufacturer.Should().Be("HP");
        masked.Score.Should().Be(90);
        masked.Hardware.Should().NotBeSameAs(session.Hardware);
    }

    [Fact]
    public void MaskSystemInfo_MasksSerialOnly()
    {
        var system = new SystemInfo("Lenovo", "T14", "PF2XYZ", "BIOS", "Win11");
        var masked = ReportPrivacyHelper.MaskSystemInfo(system);

        masked.SerialNumber.Should().Be("PF**YZ");
        masked.Manufacturer.Should().Be("Lenovo");
        system.SerialNumber.Should().Be("PF2XYZ");
    }
}
