using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class ConnectivityViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new ConnectivityViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public void BluetoothDeviceDisplay_IsConnectedChanged_NotifiesStatusText()
    {
        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        var item = new BluetoothDeviceDisplay("Mouse", "Peripheral", isConnected: false, -50, locMock.Object);
        var changedProps = new List<string?>();
        item.PropertyChanged += (_, e) => changedProps.Add(e.PropertyName);

        item.IsConnected = true;

        changedProps.Should().Contain(nameof(BluetoothDeviceDisplay.IsConnected));
        changedProps.Should().Contain(nameof(BluetoothDeviceDisplay.StatusText));
        item.StatusText.Should().Be("bluetooth.connected");
    }

    [Fact]
    public async Task StopTest_CancelsActiveScanWithoutSettingErrorStatus()
    {
        var wifiMock = new Mock<IWiFiTestService>();
        wifiMock.Setup(w => w.ScanNetworksAsync()).ReturnsAsync(new List<WiFiNetworkInfo>());

        var btMock = new Mock<IBluetoothTestService>();
        btMock.Setup(b => b.GetPairedDevicesAsync()).ReturnsAsync(new List<BluetoothDeviceInfo>());
        btMock.Setup(b => b.ScanNearbyDevicesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(async (int _, CancellationToken ct) =>
            {
                await Task.Delay(5000, ct);
                return new List<BluetoothDeviceInfo>();
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new ConnectivityViewModel(wifiMock.Object, btMock.Object, locMock.Object);
        await Task.Delay(50);

        sut.StopTestCommand.Execute(null);
        await Task.Delay(100);

        sut.BluetoothAdapterName.Should().NotStartWith("Error:");
        sut.IsScanning.Should().BeFalse();

        sut.Dispose();
        sut.Dispose();
    }
}
