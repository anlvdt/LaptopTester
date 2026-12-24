using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class USBTestServiceTests
{
    [Theory]
    [InlineData("Intel(R) USB4 Host Router", "USB4/Thunderbolt 4")]
    [InlineData("Thunderbolt 3 Controller", "Thunderbolt 3")]
    [InlineData("AMD USB 3.2 eXtensible Host Controller", "USB 3.2")]
    [InlineData("Intel(R) USB 3.0 eXtensible Host Controller (xHCI)", "USB 3.0")]
    [InlineData("Standard Enhanced PCI to USB Host Controller (EHCI)", "USB 2.0")]
    public void DetectUSBType_IdentifiesControllerStandards(string name, string expectedType)
    {
        var method = typeof(USBTestService).GetMethod(
            "DetectUSBType", BindingFlags.Static | BindingFlags.NonPublic)!;

        ((string)method.Invoke(null, new object[] { name })!).Should().Be(expectedType);
    }

    [Theory]
    [InlineData(@"USB\VID_1234&PID_5678\Port_#0003.Hub_#0001", "Port 0003")]
    [InlineData(@"USB\VID_1234&PID_5678\RAW", "USB")]
    public void DetectPortName_ExtractsPortNumberWhenPresent(string deviceId, string expectedPort)
    {
        var method = typeof(USBTestService).GetMethod(
            "DetectPortName", BindingFlags.Static | BindingFlags.NonPublic)!;

        ((string)method.Invoke(null, new object[] { deviceId })!).Should().Be(expectedPort);
    }

    [Theory]
    [InlineData(@"USB\VID_0000", "USB4 Host Device", "USB4 (40 Gbps)")]
    [InlineData(@"USB\VID_0000", "NVMe USB 3.2 Gen 2x2 Enclosure", "USB 3.2 Gen 2x2 (20 Gbps)")]
    [InlineData(@"USB\VID_0000", "SanDisk USB 3.0 SuperSpeed", "USB 3.2 Gen 1 (5 Gbps)")]
    [InlineData(@"USB\VID_0000", "USB 2.0 Flash Drive", "USB 2.0 (480 Mbps)")]
    public void DetectUSBSpeed_ParsesGenerationNamesWhenRegistryUnavailable(
        string deviceId, string name, string expectedSpeed)
    {
        var method = typeof(USBTestService).GetMethod(
            "DetectUSBSpeed", BindingFlags.Static | BindingFlags.NonPublic)!;

        ((string)method.Invoke(null, new object[] { deviceId, name })!).Should().Be(expectedSpeed);
    }

    [Fact]
    public async Task AsyncQueriesAndDispose_FailSoftOnNonWindows()
    {
        using var sut = new USBTestService();

        var controllers = await sut.GetControllersAsync();
        var devices = await sut.GetConnectedDevicesAsync();

        controllers.Should().NotBeNull();
        devices.Should().NotBeNull();

        var act = () => sut.Dispose();
        act.Should().NotThrow();
    }

    [Fact]
    public void Constructor_DoesNotAllocateManagementEventWatchers_UntilSubscribed()
    {
        using var sut = new USBTestService();

        var insertField = typeof(USBTestService).GetField("_insertWatcher", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var removeField = typeof(USBTestService).GetField("_removeWatcher", BindingFlags.Instance | BindingFlags.NonPublic)!;

        insertField.GetValue(sut).Should().BeNull();
        removeField.GetValue(sut).Should().BeNull();

        EventHandler<USBDeviceInfo> handler = (_, _) => { };
        sut.DeviceConnected += handler;

        if (OperatingSystem.IsWindows())
        {
            // On Windows with WMI available, lazy setup allocates watchers on first subscription.
            // Unsubscribing the last handler must stop and release both watchers.
            sut.DeviceConnected -= handler;
            insertField.GetValue(sut).Should().BeNull();
            removeField.GetValue(sut).Should().BeNull();
        }
    }

    [Theory]
    [InlineData(@"USB\VID_8087&PID_0029\0001", "3.20", "USB 3.2 (actual)")]
    [InlineData(@"USB\VID_8087&PID_0029\0001", "3.10", "USB 3.2 Gen 2 (10 Gbps, actual)")]
    [InlineData(@"USB\VID_8087&PID_0029\0001", "3.00", "USB 3.2 Gen 1 (5 Gbps, actual)")]
    [InlineData(@"USB\VID_8087&PID_0029\0001", "2.00", "USB 2.0 (480 Mbps, actual)")]
    [InlineData(@"USB\VID_8087&PID_0029\0001", "1.10", "USB 1.1 (12 Mbps, actual)")]
    public void LookupHubSpeedFromSnapshot_MatchesBulkHubSnapshotWithoutExtraWmiQueries(
        string deviceId, string usbVersion, string expectedSpeed)
    {
        var snapshot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [deviceId] = usbVersion
        };

        var result = USBTestService.LookupHubSpeedFromSnapshot(deviceId, snapshot);

        result.Should().Be(expectedSpeed);
    }

    [Fact]
    public void LookupHubSpeedFromSnapshot_ReturnsNullForUnknownOrNonUsbDevice()
    {
        var snapshot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [@"USB\ROOT_HUB30\4&12345&0&0"] = "3.00"
        };

        USBTestService.LookupHubSpeedFromSnapshot(@"PCI\VEN_8086&DEV_1234", snapshot).Should().BeNull();
        USBTestService.LookupHubSpeedFromSnapshot(@"USB\VID_9999&PID_0001\RAW", snapshot).Should().BeNull();
    }

    [Theory]
    [InlineData(0u, "OK", true)]
    [InlineData(0u, "", true)]
    [InlineData(43u, "Error", false)]
    [InlineData(28u, "OK", false)]
    [InlineData(0u, "Error", false)]
    [InlineData(0u, "Degraded", false)]
    public void ClassifyPnpWorking_RequiresZeroErrorCodeAndOkOrBlankStatus(
        uint errorCode, string status, bool expectedWorking)
    {
        USBTestService.ClassifyPnpWorking(errorCode, status).Should().Be(expectedWorking);
    }
}
