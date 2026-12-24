using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class WiFiTestServiceTests
{
    [Theory]
    [InlineData(5, "6 GHz", "802.11ax", 2402, "6 GHz")]
    [InlineData(36, "5 GHz", "802.11ac", 866, "5 GHz")]
    [InlineData(6, "2.4 GHz", "802.11n", 144, "2.4 GHz")]
    [InlineData(149, null, null, 866, "5 GHz")]
    [InlineData(11, null, null, 72, "2.4 GHz")]
    [InlineData(0, null, "802.11be", 0, "6 GHz (estimated)")]
    public void DetermineWiFiBand_PrioritizesAuthoritativeBandLineThenChannel(
        int channel, string? bandLine, string? radioType, int speedMbps, string expected)
    {
        WiFiTestService.DetermineWiFiBand(channel, bandLine, radioType, speedMbps).Should().Be(expected);
    }

    [Fact]
    public void ParseNetshInterfaceOutput_SupportsVietnameseOutputAnd24GhzWarning()
    {
        var viNetsh = """
                Tên                   : Wi-Fi
                Trạng thái            : connected
                SSID                   : CafeFree
                Loại phát thanh        : 802.11n
                Băng tần               : 2.4 GHz
                Kênh                   : 6
                Tốc độ nhận (Mbps)     : 144
                Tín hiệu               : 78%
            """;

        var info = WiFiTestService.ParseNetshInterfaceOutput(viNetsh, "192.168.1.10", "192.168.1.1");
        info.Should().NotBeNull();
        info!.Ssid.Should().Be("CafeFree");
        info.Band.Should().Be("2.4 GHz");
        info.SignalStrength.Should().Be(78);
        info.Channel.Should().Be(6);
        info.BandWarning.Should().Contain("2.4 GHz");
    }

    [Fact]
    public void ParseNetshInterfaceOutput_WhenDisconnected_ReturnsNull()
    {
        var disconnected = """
                Name                   : Wi-Fi
                State                  : disconnected
            """;

        WiFiTestService.ParseNetshInterfaceOutput(disconnected).Should().BeNull();
        WiFiTestService.ParseNetshNetworksOutput("", null).Should().BeEmpty();
    }

    [Fact]
    public async Task RunSpeedTestAsync_WhenPreCancelled_ReturnsOrCancelsCleanly()
    {
        var sut = new WiFiTestService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var adapter = await sut.GetAdapterInfoAsync();
        adapter.Should().NotBeNull();

        var result = await sut.RunSpeedTestAsync(cts.Token);
        result.Should().NotBeNull();
        result.DownloadMbps.Should().Be(0);
        result.UploadMbps.Should().Be(0);
    }

    [Fact]
    public void ParseNetshInterfaceOutput_MultiInterfaceBlocks_SkipsDisconnectedAndVirtualToFindActivePhysical()
    {
        var multiOutput = """
            There are 3 interfaces on the system:

                Name                   : Local Area Connection* 10
                Description            : Microsoft Wi-Fi Direct Virtual Adapter
                State                  : connected
                SSID                   : DIRECT-xy

                Name                   : Wi-Fi 2
                Description            : USB Wireless Adapter
                State                  : disconnected

                Name                   : Wi-Fi
                Description            : Intel(R) Wi-Fi 6E AX211 160MHz
                State                  : connected
                SSID                   : Office_5G
                Radio type             : 802.11ax
                Band                   : 5 GHz
                Channel                : 36
                Receive rate (Mbps)    : 1201
                Signal                 : 88%
            """;

        var info = WiFiTestService.ParseNetshInterfaceOutput(multiOutput, "10.0.0.5", "10.0.0.1");

        info.Should().NotBeNull();
        info!.Ssid.Should().Be("Office_5G");
        info.Band.Should().Be("5 GHz");
        info.SignalStrength.Should().Be(88);
        info.LinkSpeed.Should().Be(1201);
    }
}
