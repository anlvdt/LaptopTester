using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class LicenseCheckServiceTests
{
    [Fact]
    public void SelectBestLicensingRow_SkipsEmptyKeysAndPrefersLicensedRow()
    {
        var rows = new[]
        {
            new LicenseCheckService.LicensingProductRow("Empty", "RETAIL", 1, "", 0),
            new LicenseCheckService.LicensingProductRow("Win Unlicensed", "VOLUME_KMSCLIENT", 0, "11111", 0),
            new LicenseCheckService.LicensingProductRow("Win Licensed", "RETAIL", 1, "22222", 0)
        };

        var best = LicenseCheckService.SelectBestLicensingRow(rows);
        best.Should().NotBeNull();
        best!.PartialProductKey.Should().Be("22222");
    }

    [Fact]
    public void ParseActivationStatus_DetectsPermanentVolumeAndUnlicensedStates()
    {
        var loc = new LocalizationService();
        var sut = new LicenseCheckService(loc);
        var parseStatus = typeof(LicenseCheckService).GetMethod(
            "ParseActivationStatus", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var perm = new LicenseInfo();
        parseStatus.Invoke(sut, new object[] { "The machine is permanently activated.", perm });
        perm.IsActivated.Should().BeTrue();
        perm.IsPermanent.Should().BeTrue();
        perm.LicenseType.Should().Be("Retail/OEM");

        var vol = new LicenseInfo();
        parseStatus.Invoke(sut, new object[] { "Volume activation will expire 2027-06-15", vol });
        vol.IsActivated.Should().BeTrue();
        vol.IsPermanent.Should().BeFalse();
        vol.ExpirationDate.Should().Be("2027-06-15");
        vol.LicenseType.Should().Be("Volume/KMS");

        var notAct = new LicenseInfo();
        parseStatus.Invoke(sut, new object[] { "Windows is in Notification mode", notAct });
        notAct.IsActivated.Should().BeFalse();
    }

    [Fact]
    public void ParseDetailedLicenseInfo_ExtractsPartialKeyAndLicensedState()
    {
        var sut = new LicenseCheckService(new LocalizationService());
        var parseDetails = typeof(LicenseCheckService).GetMethod(
            "ParseDetailedLicenseInfo", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var info = new LicenseInfo();
        parseDetails.Invoke(sut, new object[]
        {
            "Name: Windows(R), Core edition\nPartial Product Key: X9Y8Z\nLicense Status: Licensed",
            info
        });

        info.IsActivated.Should().BeTrue();
        info.ProductKey.Should().Be("*****-*****-*****-*****-X9Y8Z");
    }

    [Theory]
    [InlineData("License Status: Unlicensed")]
    [InlineData("License Status: Not licensed")]
    public void ParseDetailedLicenseInfo_DoesNotTreatUnlicensedAsActivated(string output)
    {
        var sut = new LicenseCheckService(new LocalizationService());
        var parseDetails = typeof(LicenseCheckService).GetMethod(
            "ParseDetailedLicenseInfo", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var info = new LicenseInfo { IsActivated = false };
        parseDetails.Invoke(sut, new object[] { output, info });

        info.IsActivated.Should().BeFalse();
    }

    [Fact]
    public void TryParseMsdmProductKey_Extracts29CharOemKeyFromMockedAcpiTable()
    {
        const string expectedKey = "ABCDE-12345-FGHIJ-67890-KLMNO";
        var table = new byte[56 + 29];
        table[0] = (byte)'M';
        table[1] = (byte)'S';
        table[2] = (byte)'D';
        table[3] = (byte)'M';
        BitConverter.GetBytes(29u).CopyTo(table, 52);
        System.Text.Encoding.ASCII.GetBytes(expectedKey).CopyTo(table, 56);

        var ok = LicenseCheckService.TryParseMsdmProductKey(table, out var key);
        ok.Should().BeTrue();
        key.Should().Be(expectedKey);

        var mockReader = new MockFirmwareReader(table);
        var sut = new LicenseCheckService(new LocalizationService(), mockReader);
        sut.TryReadFirmwareMsdmKey().Should().Be(expectedKey);
    }

    private sealed class MockFirmwareReader(byte[]? msdmTable) : IFirmwareTableReader
    {
        public byte[]? ReadAcpiTable(string tableSignature) =>
            string.Equals(tableSignature, "MSDM", StringComparison.OrdinalIgnoreCase) ? msdmTable : null;
    }

    [Fact]
    public void ParseActivationStatus_AndLocalizationKeys_RespectEnVsViLanguage()
    {
        var enLoc = new LocalizationService();
        enLoc.SetLanguage("en");
        var viLoc = new LocalizationService();
        viLoc.SetLanguage("vi");

        var parseStatus = typeof(LicenseCheckService).GetMethod(
            "ParseActivationStatus", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var enSut = new LicenseCheckService(enLoc);
        var viSut = new LicenseCheckService(viLoc);

        var enNotAct = new LicenseInfo();
        var viNotAct = new LicenseInfo();
        parseStatus.Invoke(enSut, new object[] { "Windows is in Notification mode", enNotAct });
        parseStatus.Invoke(viSut, new object[] { "Windows is in Notification mode", viNotAct });

        enNotAct.Status.Should().Be(enLoc.Get("license.status.notActivated"));
        viNotAct.Status.Should().Be(viLoc.Get("license.status.notActivated"));
        enNotAct.Status.Should().NotBe(viNotAct.Status);

        var enUnknown = new LicenseInfo();
        var viUnknown = new LicenseInfo();
        parseStatus.Invoke(enSut, new object[] { "unrecognized output", enUnknown });
        parseStatus.Invoke(viSut, new object[] { "unrecognized output", viUnknown });

        enUnknown.Status.Should().Be(enLoc.Get("license.status.unknown"));
        viUnknown.Status.Should().Be(viLoc.Get("license.status.unknown"));
        enUnknown.Status.Should().NotBe(viUnknown.Status);

        enLoc.Get("license.status.oemMsdmAvailable").Should().NotBe("license.status.oemMsdmAvailable");
        viLoc.Get("license.status.oemMsdmAvailable").Should().NotBe("license.status.oemMsdmAvailable");
        enLoc.Get("license.status.checkError").Should().Contain("{0}");
        viLoc.Get("license.status.checkError").Should().Contain("{0}");
    }

    [Fact]
    public async Task GraceMinutesClamp_HandlesLongMaxValueWithoutOverflow_AndCheckSurfacesOemMsdmKey()
    {
        var row = LicenseCheckService.SelectBestLicensingRow(new[]
        {
            new LicenseCheckService.LicensingProductRow("Win KMS", "VOLUME_KMSCLIENT", 1, "ABC12", long.MaxValue)
        });
        row.Should().NotBeNull();
        var clampedMinutes = Math.Clamp(row!.GracePeriodRemaining, 0L, 525_600L * 10L);
        var act = () => DateTime.Now.AddMinutes(clampedMinutes);
        act.Should().NotThrow();

        const string expectedKey = "ABCDE-12345-FGHIJ-67890-KLMNO";
        var table = new byte[56 + 29];
        table[0] = (byte)'M';
        table[1] = (byte)'S';
        table[2] = (byte)'D';
        table[3] = (byte)'M';
        BitConverter.GetBytes(29u).CopyTo(table, 52);
        System.Text.Encoding.ASCII.GetBytes(expectedKey).CopyTo(table, 56);

        var enLoc = new LocalizationService();
        enLoc.SetLanguage("en");
        var sut = new LicenseCheckService(enLoc, new MockFirmwareReader(table));
        var result = await sut.CheckWindowsLicenseAsync();

        result.HasFirmwareOemKey.Should().BeTrue();
        result.ProductKey.Should().StartWith("*****-*****-*****-*****-");
        result.Status.Should().NotBeNullOrWhiteSpace();
    }
}
