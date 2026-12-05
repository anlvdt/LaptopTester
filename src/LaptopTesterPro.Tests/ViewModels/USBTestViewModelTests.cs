using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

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
}
