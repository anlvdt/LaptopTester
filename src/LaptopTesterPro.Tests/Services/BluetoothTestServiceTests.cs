using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class BluetoothTestServiceTests
{
    [Theory]
    [InlineData(@"BTHENUM\DEV_AABBCCDDEEFF\7&1234&0&BluetoothDevice_AABBCCDDEEFF", "AA:BB:CC:DD:EE:FF")]
    [InlineData(@"USB\VID_8087&PID_0033\001122334455", "00:11:22:33:44:55")]
    [InlineData(@"PCI\VEN_8086\INVALID", "N/A")]
    public void ExtractMacFromDeviceId_Parses12CharHexTokens(string deviceId, string expected)
    {
        var method = typeof(BluetoothTestService).GetMethod(
            "ExtractMacFromDeviceId", BindingFlags.Static | BindingFlags.NonPublic)!;

        var actual = (string)method.Invoke(null, new object[] { deviceId })!;
        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("5.3", true)]
    [InlineData("5.2+", true)]
    [InlineData("5.0", false)]
    [InlineData("4.2", false)]
    [InlineData("Unknown", false)]
    public void GetLeAudioInfo_RequiresBluetooth52OrHigher(string version, bool expectedSupportsLe)
    {
        var method = typeof(BluetoothTestService).GetMethod(
            "GetLeAudioInfo", BindingFlags.Static | BindingFlags.NonPublic)!;

        var result = ((bool SupportsLeAudio, string? Note))method.Invoke(null, new object[] { version })!;
        result.SupportsLeAudio.Should().Be(expectedSupportsLe);
    }

    [Fact]
    public void DetectDeviceType_MapsCommonDeviceNamesToLocalizedCategories()
    {
        var loc = new LocalizationService();
        var sut = new BluetoothTestService(loc);
        var method = typeof(BluetoothTestService).GetMethod(
            "DetectDeviceType", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var headphone = (string)method.Invoke(sut, new object[] { "Sony WH-1000XM5 Headphones" })!;
        var mouse = (string)method.Invoke(sut, new object[] { "Logitech MX Master Mouse" })!;
        var keyboard = (string)method.Invoke(sut, new object[] { "Keychron K2 Keyboard" })!;

        headphone.Should().Be(loc.Get("bluetooth.headphone"));
        mouse.Should().Be(loc.Get("bluetooth.mouse"));
        keyboard.Should().Be(loc.Get("bluetooth.keyboard"));
    }

    [Fact]
    public async Task AsyncQueries_FailSoftOnNonWindowsOrMissingAdapter()
    {
        var sut = new BluetoothTestService(new LocalizationService());

        var adapter = await sut.GetAdapterInfoAsync();
        var paired = await sut.GetPairedDevicesAsync();
        var enabled = await sut.IsBluetoothEnabledAsync();

        adapter.Should().NotBeNull();
        paired.Should().NotBeNull();
        (enabled == true || enabled == false).Should().BeTrue();
    }
}
