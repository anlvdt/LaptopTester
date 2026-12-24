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

    [Fact]
    public void IsSustainedDigitalSilenceOrTransientClick_IgnoresOpenClickPop_AndPassesSustainedSpeech()
    {
        const int sampleRate = 44100;
        const int totalSamples = sampleRate; // 1 second = 20 windows of 50ms
        var clickThenZero = new byte[totalSamples * 2];

        // Inject a brief < 5ms (100 samples ≈ 2.3ms) DC click pop in the very first 50ms window
        for (int s = 0; s < 100; s++)
        {
            short pop = 12000;
            clickThenZero[s * 2] = (byte)(pop & 0xFF);
            clickThenZero[s * 2 + 1] = (byte)((pop >> 8) & 0xFF);
        }

        MicrophoneTestService.IsSustainedDigitalSilenceOrTransientClick(
            clickThenZero, clickThenZero.Length, sampleRate).Should().BeTrue();

        // Now place sustained speech signal across interior windows (samples 4000..24000)
        var speech = new byte[totalSamples * 2];
        for (int s = 4000; s < 24000; s++)
        {
            short val = (short)(8000 * Math.Sin(2 * Math.PI * 300 * s / sampleRate));
            speech[s * 2] = (byte)(val & 0xFF);
            speech[s * 2 + 1] = (byte)((val >> 8) & 0xFF);
        }

        MicrophoneTestService.IsSustainedDigitalSilenceOrTransientClick(
            speech, speech.Length, sampleRate).Should().BeFalse();
    }

    [Theory]
    [InlineData("Microphone (NVIDIA Broadcast)", true)]
    [InlineData("Stereo Mix (Realtek(R) Audio)", true)]
    [InlineData("CABLE Output (VB-Audio Virtual Cable)", true)]
    [InlineData("Microphone Array (Realtek(R) Audio)", false)]
    [InlineData("Internal Microphone (Conexant ISST Audio)", false)]
    public void IsVirtualAudioDevice_FlagsVirtualCaptureDevicesOnly(string deviceName, bool expectedVirtual)
    {
        MicrophoneTestService.IsVirtualAudioDevice(deviceName).Should().Be(expectedVirtual);
    }

    [Fact]
    public void IsSustainedDigitalSilenceOrTransientClick_MiddleClickQuantizationNoiseAndStereoWindowing()
    {
        const int sampleRate = 44100;
        const int totalFrames = sampleRate; // 1 second

        // 1) Middle-of-buffer < 5ms (20-sample) click pop in silent buffer -> true (silence)
        var midClick = new byte[totalFrames * 2];
        int midStart = totalFrames / 2;
        for (int s = midStart; s < midStart + 20; s++)
        {
            short pop = 15000;
            midClick[s * 2] = (byte)(pop & 0xFF);
            midClick[s * 2 + 1] = (byte)((pop >> 8) & 0xFF);
        }
        MicrophoneTestService.IsSustainedDigitalSilenceOrTransientClick(
            midClick, midClick.Length, sampleRate).Should().BeTrue();

        // 2) 16+ samples of low-level quantization noise (abs <= 16, e.g. 5 / -76 dBFS) -> true (silence)
        var quantNoise = new byte[totalFrames * 2];
        for (int s = 5000; s < 5500; s++)
        {
            short q = (short)(s % 2 == 0 ? 5 : -5);
            quantNoise[s * 2] = (byte)(q & 0xFF);
            quantNoise[s * 2 + 1] = (byte)((q >> 8) & 0xFF);
        }
        MicrophoneTestService.IsSustainedDigitalSilenceOrTransientClick(
            quantNoise, quantNoise.Length, sampleRate).Should().BeTrue();

        // 3) Stereo (channels: 2): short < 5ms click -> true, sustained stereo speech -> false
        var stereoClick = new byte[totalFrames * 4];
        for (int f = 10000; f < 10020; f++)
        {
            short pop = 14000;
            int byteIdx = f * 4;
            stereoClick[byteIdx] = (byte)(pop & 0xFF);
            stereoClick[byteIdx + 1] = (byte)((pop >> 8) & 0xFF);
        }
        MicrophoneTestService.IsSustainedDigitalSilenceOrTransientClick(
            stereoClick, stereoClick.Length, sampleRate, channels: 2).Should().BeTrue();

        var stereoSpeech = new byte[totalFrames * 4];
        for (int f = 4000; f < 24000; f++)
        {
            short val = (short)(8000 * Math.Sin(2 * Math.PI * 300 * f / sampleRate));
            int byteIdx = f * 4;
            stereoSpeech[byteIdx] = (byte)(val & 0xFF);
            stereoSpeech[byteIdx + 1] = (byte)((val >> 8) & 0xFF);
            stereoSpeech[byteIdx + 2] = (byte)(val & 0xFF);
            stereoSpeech[byteIdx + 3] = (byte)((val >> 8) & 0xFF);
        }
        MicrophoneTestService.IsSustainedDigitalSilenceOrTransientClick(
            stereoSpeech, stereoSpeech.Length, sampleRate, channels: 2).Should().BeFalse();
    }
}
