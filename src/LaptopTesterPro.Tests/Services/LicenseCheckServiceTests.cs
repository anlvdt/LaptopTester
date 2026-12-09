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
}
