using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class MicrophoneTestServiceTests
{
    [Fact]
    public void CalculateLevel_ComputesNormalizedRmsAndHandlesInvalidBuffers()
    {
        MicrophoneTestService.CalculateLevel(Array.Empty<byte>(), 0).Should().Be(0);
        MicrophoneTestService.CalculateLevel(new byte[4], 10).Should().Be(0);

        // 16-bit full-scale sample 32767 -> clamped to 1.0
        var loud = new byte[] { 0xFF, 0x7F, 0xFF, 0x7F };
        MicrophoneTestService.CalculateLevel(loud, loud.Length).Should().Be(1.0);
    }

    [Fact]
    public void CalculateSNR_ReturnsPositiveDbWhenSignalExceedsNoise_AndZeroOtherwise()
    {
        using var sut = new MicrophoneTestService();

        var signal = new byte[100];
        for (int i = 0; i < signal.Length; i += 2)
        {
            signal[i] = 0x00;
            signal[i + 1] = 0x40; // sample = 16384 (~0.5 normalized)
        }

        sut.CalculateSNR(null, 0.01).Should().Be(0);
        sut.CalculateSNR(signal, 0).Should().Be(0);
        sut.CalculateSNR(signal, 0.8).Should().Be(0);
        sut.CalculateSNR(signal, 0.01).Should().BeGreaterThan(20);
    }

    [Fact]
    public async Task MeasureNoiseFloorAsync_WhenPreCancelled_ThrowsOperationCanceledException()
    {
        using var sut = new MicrophoneTestService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.MeasureNoiseFloorAsync(cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ConcurrentStopAndDispose_DoNotThrowAndPlayRecordingWithoutFileReturnsCleanly()
    {
        var sut = new MicrophoneTestService();

        await sut.PlayRecordingAsync();
        sut.StopRecording();
        sut.StopPlayback();
        sut.Dispose();

        // Post-dispose operations should remain safe no-ops
        await sut.StartRecordingAsync();
        await sut.PlayRecordingAsync();
        var act = () => sut.Dispose();
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(false, true, false, false, 0.8f, false, MicrophoneMuteState.DeviceDisabled)]
    [InlineData(false, false, false, false, 0.8f, false, MicrophoneMuteState.Unavailable)]
    [InlineData(true, false, true, true, 0.0f, true, MicrophoneMuteState.PrivacyBlocked)]
    [InlineData(true, false, false, true, 0.8f, false, MicrophoneMuteState.EndpointMuted)]
    [InlineData(true, false, false, false, 0.005f, false, MicrophoneMuteState.VolumeZero)]
    [InlineData(true, false, false, false, 0.8f, true, MicrophoneMuteState.SuspectedHardwareMute)]
    [InlineData(true, false, false, false, 0.8f, false, MicrophoneMuteState.Unmuted)]
    public void ClassifyMicrophoneState_EnforcesAccuratePrecedence(
        bool deviceFound, bool deviceDisabled, bool privacyBlocked, bool endpointMuted,
        float volumeScalar, bool digitalSilence, MicrophoneMuteState expected)
    {
        MicrophoneTestService.ClassifyMicrophoneState(
            deviceFound, deviceDisabled, privacyBlocked, endpointMuted, volumeScalar, digitalSilence)
            .Should().Be(expected);
    }

    [Theory]
    [InlineData("Allow", "Allow", "Allow", "Allow", null, false)]
    [InlineData("Deny", "Allow", "Allow", "Allow", null, true)]
    [InlineData("Allow", "deny", "Allow", "Allow", null, true)]
    [InlineData(null, null, "Deny", null, null, true)]
    [InlineData(null, null, null, "Deny", 0, true)]
    [InlineData("Allow", "Allow", "Allow", "Allow", 2, true)]
    [InlineData("Allow", "Allow", "Allow", "Allow", 1, false)]
    public void IsPrivacyValueDenied_DetectsRegistryAndPolicyDenials(
        string? hkcuRoot, string? hkcuNonPackaged, string? hklmRoot, string? hklmNonPackaged,
        int? policy, bool expected)
    {
        MicrophoneTestService.IsPrivacyValueDenied(
            hkcuRoot, hkcuNonPackaged, hklmRoot, hklmNonPackaged, policy)
            .Should().Be(expected);
    }

    [Fact]
    public void IsAllZeroDigitalSilence_DetectsTrueSilenceAndRejectsShortOrNoisyBuffers()
    {
        var zeros = new byte[10000];
        MicrophoneTestService.IsAllZeroDigitalSilence(zeros, zeros.Length, minSamples: 4410).Should().BeTrue();
        MicrophoneTestService.IsAllZeroDigitalSilence(zeros, 4000, minSamples: 4410).Should().BeFalse();

        var withNoise = new byte[10000];
        withNoise[500] = 1;
        MicrophoneTestService.IsAllZeroDigitalSilence(withNoise, withNoise.Length, minSamples: 4410).Should().BeFalse();
        MicrophoneTestService.IsAllZeroDigitalSilence(null, 10000, minSamples: 4410).Should().BeFalse();
    }
}
