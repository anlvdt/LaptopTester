using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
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

    [Theory]
    [InlineData("Amber Wireless Adapter", "Unknown")]
    [InlineData("Broadcom 802.11 Network Adapter", "Unknown")]
    [InlineData("Intel(R) Wi-Fi 7 BE200 320MHz", "WiFi 7 (802.11be)")]
    [InlineData("Intel(R) Wi-Fi 6E AX211 160MHz", "WiFi 6E (802.11ax)")]
    public void DetectWiFiStandard_AvoidsFalseBeMatchesAndUnknownFallback(string adapterName, string expected)
    {
        ConnectivityViewModel.DetectWiFiStandard(adapterName).Should().Be(expected);
    }

    [Fact]
    public async Task DisabledBluetoothWithValidVersion_DoesNotPassBtWorking()
    {
        if (VmDetectionService.IsVirtualMachine)
            return;

        TestResultsStore.Instance.ClearAll();
        try
        {
            var wifiMock = new Mock<IWiFiTestService>();
            wifiMock.Setup(w => w.ScanNetworksAsync()).ReturnsAsync(new List<WiFiNetworkInfo>());

            var btMock = new Mock<IBluetoothTestService>();
            btMock.Setup(b => b.GetAdapterInfoAsync())
                .ReturnsAsync(new BluetoothAdapterInfo(
                    Name: "Intel(R) Wireless Bluetooth(R)",
                    Version: "5.3",
                    MacAddress: "AA:BB:CC:DD:EE:FF",
                    IsEnabled: false));
            btMock.Setup(b => b.GetPairedDevicesAsync()).ReturnsAsync(new List<BluetoothDeviceInfo>());

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new ConnectivityViewModel(wifiMock.Object, btMock.Object, locMock.Object);
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while ((!sut.HasScannedOnce || sut.IsScanning) && DateTime.UtcNow < deadline)
                await Task.Delay(25);
            if (!sut.HasScannedOnce)
                await sut.ScanAllCommand.ExecuteAsync(null);

            sut.HasBluetooth.Should().BeTrue();
            sut.BluetoothVersionLabel.Should().Be("Bluetooth 5.3+");
            sut.BluetoothEnabled.Should().BeFalse();

            var btResult = TestResultsStore.Instance.GetResult(TestNames.Bluetooth);
            btResult.Should().NotBeNull();
            btResult!.Status.Should().Be(TestStatus.Warning);
            btResult.CrossVerification.Should().NotBeNull();
            btResult.CrossVerification!.Sources.Should().Contain(s =>
                s.SourceName == "Bluetooth Radio" && s.Status == "Failed");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Theory]
    [InlineData("Qualcomm FastConnect 7800 BE", "WiFi 7 (802.11be)")]
    [InlineData("Intel(R) Centrino(R) Advanced-N 6205 Dual Band", "WiFi 4 (802.11n)")]
    public void DetectWiFiStandard_HandlesFastConnectBeAndCentrinoDualBandN(string adapterName, string expected)
    {
        ConnectivityViewModel.DetectWiFiStandard(adapterName).Should().Be(expected);
    }

    [Fact]
    public void ParseConnectedSsidFromNetshOutput_SkipsVirtualAdapterAndPreservesColonsInSsid()
    {
        var netsh = """
            There are 2 interfaces on the system:

                Name                   : Local Area Connection* 10
                Description            : Microsoft Wi-Fi Direct Virtual Adapter
                State                  : connected
                SSID                   : DIRECT-virtual

                Name                   : Wi-Fi
                Description            : Intel(R) Wi-Fi 6E AX211 160MHz
                State                  : connected
                SSID                   : My:WiFi:Home
                BSSID                  : aa:bb:cc:dd:ee:ff
            """;

        ConnectivityViewModel.ParseConnectedSsidFromNetshOutput(netsh).Should().Be("My:WiFi:Home");
    }
}
