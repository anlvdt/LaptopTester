using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class SpeakerTestServiceTests
{
    [Fact]
    public async Task GetSpeakerInfoAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var sut = new SpeakerTestService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.GetSpeakerInfoAsync(cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void Stop_ResetsBothChannelLevelsToZero_AndDisposeIsSafeRepeatedly()
    {
        var sut = new SpeakerTestService();
        double? left = null;
        double? right = null;
        sut.LeftLevelChanged += (_, v) => left = v;
        sut.RightLevelChanged += (_, v) => right = v;

        sut.Stop();
        left.Should().Be(0);
        right.Should().Be(0);

        sut.Dispose();
        var act = () => sut.Dispose();
        act.Should().NotThrow();
    }

    [Fact]
    public void DetectAudioJackStatus_FailsSoftWithoutThrowing()
    {
        var status = SpeakerTestService.DetectAudioJackStatus();
        status.Should().NotBeNull();
        status.DeviceName.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task PlayMethods_WhenPreCancelledOrPostDispose_ReturnCleanlyWithoutNullReference()
    {
        var sut = new SpeakerTestService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await sut.PlayTestToneAsync(AudioChannel.Left, 500, cts.Token);
        await sut.PlayFrequencySweepAsync(200, 800, 500, cts.Token);
        await sut.PlayPinkNoiseAsync(500, cts.Token);
        await sut.PlayStereoTestAsync(500, cts.Token);
        await sut.PlayDemoMusicAsync(500, cts.Token);

        sut.Dispose();

        await sut.PlayTestToneAsync(AudioChannel.Right, 500);
        await sut.PlayDemoMusicAsync(500);
    }

    [Fact]
    public async Task StopAndDispose_CalledConcurrently_NeverThrow()
    {
        var sut = new SpeakerTestService();
        var tasks = Enumerable.Range(0, 12).Select(i => Task.Run(() =>
        {
            if (i % 3 == 0) sut.Dispose();
            else sut.Stop();
        })).ToArray();

        var act = () => Task.WhenAll(tasks);
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public void ResolveSpeakerInfoWithProbes_ReturnsNotDefaultNone_WhenNoEndpointsExist()
    {
        var info = SpeakerTestService.ResolveSpeakerInfoWithProbes(
            coreAudioProbe: () => null,
            wmiProbe: () => null,
            waveOutProbe: () => null);

        info.IsDefault.Should().BeFalse();
        info.DeviceName.Should().Be("None");
        info.SampleRate.Should().Be(0);
        info.Channels.Should().Be(0);
    }

    [Theory]
    [InlineData("Speakers (Realtek(R) Audio)", SpeakerRenderEndpointKind.BuiltIn)]
    [InlineData("Headphones (Sony WH-1000XM5 Bluetooth)", SpeakerRenderEndpointKind.Bluetooth)]
    [InlineData("DELL U2723QE (NVIDIA High Definition Audio)", SpeakerRenderEndpointKind.Hdmi)]
    [InlineData("Monitor (DisplayPort Audio)", SpeakerRenderEndpointKind.Hdmi)]
    [InlineData("NVIDIA Broadcast", SpeakerRenderEndpointKind.Virtual)]
    [InlineData("CABLE Input (VB-Audio Virtual Cable)", SpeakerRenderEndpointKind.Virtual)]
    [InlineData("None", SpeakerRenderEndpointKind.Unknown)]
    public void ClassifyRenderEndpoint_DistinguishesBuiltInBluetoothHdmiAndVirtual(
        string friendlyName, SpeakerRenderEndpointKind expected)
    {
        SpeakerTestService.ClassifyRenderEndpoint(friendlyName).Should().Be(expected);
    }
}
