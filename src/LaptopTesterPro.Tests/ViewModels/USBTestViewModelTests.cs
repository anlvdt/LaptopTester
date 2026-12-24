using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class USBTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new USBTestViewModel();
        sut.Should().NotBeNull();
        sut.TotalPorts.Should().Be(0);
        sut.UsbPorts.Should().BeEmpty();
    }

    [Fact]
    public async Task Scan_builds_only_observed_connections_without_invented_position_or_power()
    {
        var usb = new Mock<IUSBTestService>();
        usb.Setup(s => s.GetConnectedDevicesAsync()).ReturnsAsync(new List<USBDeviceInfo>
        {
            new("USB Mouse", "USB\\VID_1", "USB", "Unknown", "VMware"),
            new("Flash Drive", "USB\\VID_2", "Port_#0002", "USB 3.x", "Acme")
        });
        var sut = new USBTestViewModel(usb.Object, new LocalizationService());

        await sut.ScanPortsCommand.ExecuteAsync(null);

        sut.TotalPorts.Should().Be(2);
        sut.WorkingPorts.Should().Be(2);
        sut.UsbPorts.Should().OnlyContain(p => p.IsWorking && p.PowerDelivery == "");
        sut.UsbPorts.Should().NotContain(p => p.Name.Contains("USB-A") || p.Name.Contains("USB-C"));
    }

    [Fact]
    public async Task ScanPortsAsync_WithBrokenUsbDeviceAndControllerDiagnostics_RecordsFailedOrWarningWithCrossVerification()
    {
        if (VmDetectionService.IsVirtualMachine)
            return;

        TestResultsStore.Instance.ClearAll();
        try
        {
            var usb = new Mock<IUSBTestService>();
            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            // Case 1: Broken USB device alongside a working USB device -> Warning + CrossVerification
            using var sutWarn = new USBTestViewModel(usb.Object, locMock.Object)
            {
                DiagnosticsLookup = () => new UsbDiagnosticsSnapshot(
                    Devices: new[]
                    {
                        new UsbDeviceDiagnostic(new USBDeviceInfo("Good Mouse", "USB\\VID_1", "Port 0001", "USB 2.0", "Logitech"), 0, "OK", true),
                        new UsbDeviceDiagnostic(new USBDeviceInfo("Unknown USB Device (Device Descriptor Request Failed)", "USB\\VID_0", "Port 0002", "Unknown", "Unknown"), 43, "Error", false)
                    },
                    Controllers: new[]
                    {
                        new UsbControllerDiagnostic(new USBControllerInfo("Intel xHCI", "USB 3.0", 4), 0, "OK", true)
                    })
            };

            await sutWarn.ScanPortsCommand.ExecuteAsync(null);
            sutWarn.TotalPorts.Should().Be(2);
            sutWarn.WorkingPorts.Should().Be(1);
            var warnEntry = TestResultsStore.Instance.GetResult(TestNames.USB);
            warnEntry.Should().NotBeNull();
            warnEntry!.Status.Should().Be(TestStatus.Warning);
            warnEntry.CrossVerification.Should().NotBeNull();
            warnEntry.CrossVerification!.DowngradedToNeedsVerification.Should().BeTrue();

            // Case 2: Broken USB controller (Code 28) -> Failed + CrossVerification
            using var sutFail = new USBTestViewModel(usb.Object, locMock.Object)
            {
                DiagnosticsLookup = () => new UsbDiagnosticsSnapshot(
                    Devices: Array.Empty<UsbDeviceDiagnostic>(),
                    Controllers: new[]
                    {
                        new UsbControllerDiagnostic(new USBControllerInfo("USB xHCI Host Controller", "USB 3.0", 4), 28, "Error", false)
                    })
            };

            await sutFail.ScanPortsCommand.ExecuteAsync(null);
            var failEntry = TestResultsStore.Instance.GetResult(TestNames.USB);
            failEntry.Should().NotBeNull();
            failEntry!.Status.Should().Be(TestStatus.Failed);
            failEntry.CrossVerification.Should().NotBeNull();
            failEntry.CrossVerification!.DowngradedToNeedsVerification.Should().BeTrue();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
