using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class PnpDriverProbeTests
{
    private static Dictionary<string, object?> MakeRow(
        string name,
        string deviceId,
        string pnpClass,
        string status,
        uint errorCode,
        string service = "") =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Name"] = name,
            ["DeviceID"] = deviceId,
            ["PNPClass"] = pnpClass,
            ["Status"] = status,
            ["ConfigManagerErrorCode"] = errorCode,
            ["Service"] = service
        };

    [Fact]
    public void FindMissingDriverInRows_DetectsHpHdCameraWithEmptyClassAndErr18()
    {
        var rows = new[]
        {
            MakeRow("HP HD Camera", @"USB\VID_04F2&PID_B52C\0001", "", "Error", 18)
        };

        var result = PnpDriverProbe.FindMissingDriverInRows(rows, PnpDeviceCategory.Camera);

        result.Should().NotBeNull();
        result!.DeviceName.Should().Be("HP HD Camera");
        result.ErrorCode.Should().Be(18u);
        result.ErrorDescription.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void FindMissingDriverInRows_ExcludesAudioFromCameraCategory()
    {
        var rows = new[]
        {
            MakeRow("Camera Audio Input Microphone", @"SWD\MMDEVAPI\CAM_MIC", "AudioEndpoint", "Error", 28)
        };

        var result = PnpDriverProbe.FindMissingDriverInRows(rows, PnpDeviceCategory.Camera);

        result.Should().BeNull();
    }

    [Fact]
    public void FindMissingDriverInRows_DetectsTouchpadMissingDriverCode28()
    {
        var rows = new[]
        {
            MakeRow("Synaptics SMBus TouchPad", @"ACPI\SYN3025\4&1234", "Mouse", "Error", 28)
        };

        var result = PnpDriverProbe.FindMissingDriverInRows(rows, PnpDeviceCategory.Touchpad);

        result.Should().NotBeNull();
        result!.DeviceName.Should().Contain("Synaptics");
        result.ErrorCode.Should().Be(28u);
    }

    [Fact]
    public void FindMissingDriverInRows_DetectsAudioWifiAndBluetoothMissingDrivers()
    {
        var rows = new[]
        {
            MakeRow("High Definition Audio Controller", @"PCI\VEN_8086&DEV_9D70", "MEDIA", "Error", 28),
            MakeRow("Intel(R) Dual Band Wireless-AC 8260", @"PCI\VEN_8086&DEV_24F3", "Net", "Error", 28),
            MakeRow("Intel(R) Wireless Bluetooth(R)", @"USB\VID_8087&PID_0A2B", "Bluetooth", "Error", 18)
        };

        PnpDriverProbe.FindMissingDriverInRows(rows, PnpDeviceCategory.Audio)!.ErrorCode.Should().Be(28u);
        PnpDriverProbe.FindMissingDriverInRows(rows, PnpDeviceCategory.WiFi)!.ErrorCode.Should().Be(28u);
        PnpDriverProbe.FindMissingDriverInRows(rows, PnpDeviceCategory.Bluetooth)!.ErrorCode.Should().Be(18u);
    }

    [Fact]
    public void FindMissingDriverInRows_IgnoresHealthyAndUserDisabledDevices()
    {
        var rows = new[]
        {
            MakeRow("Integrated Camera", @"USB\VID_0001", "Camera", "OK", 0, "usbvideo"),
            MakeRow("Disabled Webcam", @"USB\VID_0002", "Camera", "Error", 22, "")
        };

        var result = PnpDriverProbe.FindMissingDriverInRows(rows, PnpDeviceCategory.Camera);

        result.Should().BeNull();
    }
}
