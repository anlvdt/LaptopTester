using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class MicrophoneTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new MicrophoneTestViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task InputLevelChangedAndPlayRecordingError_WorkHeadlessAndDisposeIdempotently()
    {
        var micMock = new Mock<IMicrophoneTestService>();
        micMock.Setup(m => m.GetMicrophoneInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MicrophoneInfo("Mic Array", 48000, 2, true));
        micMock.Setup(m => m.PlayRecordingAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("playback failed"));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new MicrophoneTestViewModel(micMock.Object, locMock.Object);
        micMock.Raise(m => m.InputLevelChanged += null, micMock.Object, 0.8);

        sut.InputLevel.Should().Be(0.8);
        sut.PeakLevel.Should().Be(0.8);

        sut.HasRecording = true;
        await sut.PlayRecordingCommand.ExecuteAsync(null);
        sut.IsPlaying.Should().BeFalse();
        sut.StatusMessage.Should().Contain("playback failed");

        sut.Deactivate();
        sut.Dispose();
        sut.Dispose();
    }

    [Fact]
    public async Task QuietRoomCapture_RecordsWarningInsteadOfFailed()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var micMock = new Mock<IMicrophoneTestService>();
            micMock.Setup(m => m.GetMicrophoneInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MicrophoneInfo("Mic Array", 48000, 2, true));
            micMock.Setup(m => m.StartRecordingAsync(It.IsAny<CancellationToken>()))
                .Returns(async (CancellationToken ct) => await Task.Delay(650, ct));

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new MicrophoneTestViewModel(micMock.Object, locMock.Object);
            await sut.StartRecordingCommand.ExecuteAsync(null);

            sut.HasRecording.Should().BeTrue();
            sut.MicrophoneWorking.Should().BeFalse();

            var entry = TestResultsStore.Instance.GetResult(TestNames.Microphone);
            entry.Should().NotBeNull();
            entry!.Status.Should().Be(TestStatus.Warning);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task CaptureException_RecordsFailedInStore()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var micMock = new Mock<IMicrophoneTestService>();
            micMock.Setup(m => m.GetMicrophoneInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MicrophoneInfo("Mic Array", 48000, 2, true));
            micMock.Setup(m => m.StartRecordingAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("audio device disconnected"));

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new MicrophoneTestViewModel(micMock.Object, locMock.Object);
            await sut.StartRecordingCommand.ExecuteAsync(null);

            var entry = TestResultsStore.Instance.GetResult(TestNames.Microphone);
            entry.Should().NotBeNull();
            entry!.Status.Should().Be(TestStatus.Failed);
            entry.Details.Should().Contain("audio device disconnected");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task StatusChanged_And_TryUnmuteCommand_HandleLiveMuteAndHardwareLatch()
    {
        var micMock = new Mock<IMicrophoneTestService>();
        micMock.Setup(m => m.GetMicrophoneInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MicrophoneInfo("Mic Array", 48000, 2, true));
        micMock.Setup(m => m.GetMicrophoneStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MicrophoneStatusSnapshot(
                MicrophoneMuteState.EndpointMuted, true, 0.8f, false, true, true, "Mic Array"));
        micMock.Setup(m => m.TryUnmuteEndpoint()).Returns(false);

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new MicrophoneTestViewModel(micMock.Object, locMock.Object);
        await Task.Delay(30);

        micMock.Raise(m => m.StatusChanged += null, micMock.Object,
            new MicrophoneStatusSnapshot(MicrophoneMuteState.EndpointMuted, true, 0.8f, false, true, true, "Mic Array"));

        sut.IsMicBlockedOrMuted.Should().BeTrue();
        sut.CanTryUnmute.Should().BeTrue();
        sut.MuteWarningTitle.Should().Be("microphone.mute.endpointTitle");

        // Hardware/EC latch prevents Windows from unmuting
        await sut.TryUnmuteCommand.ExecuteAsync(null);
        sut.IsMicBlockedOrMuted.Should().BeTrue();
        sut.MuteWarningMessage.Should().Be("microphone.mute.unmuteFailedHw");

        // Now unmute succeeds
        micMock.Setup(m => m.TryUnmuteEndpoint()).Returns(true);
        micMock.Setup(m => m.GetMicrophoneStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MicrophoneStatusSnapshot(
                MicrophoneMuteState.Unmuted, false, 0.8f, false, true, false, "Mic Array"));
        await sut.TryUnmuteCommand.ExecuteAsync(null);
        sut.IsMicBlockedOrMuted.Should().BeFalse();
        sut.StatusMessage.Should().Be("microphone.mute.unmutedOk");
    }

    [Fact]
    public async Task StartRecording_WithDigitalSilence_PublishesWarningNotFailed()
    {
        var micMock = new Mock<IMicrophoneTestService>();
        micMock.Setup(m => m.GetMicrophoneInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MicrophoneInfo("Mic Array", 48000, 2, true));
        micMock.Setup(m => m.GetMicrophoneStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MicrophoneStatusSnapshot(
                MicrophoneMuteState.Unmuted, false, 0.8f, false, true, false, "Mic Array"));
        micMock.Setup(m => m.LastRecordingWasDigitalSilence).Returns(true);
        micMock.Setup(m => m.StartRecordingAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken ct) => { await Task.Delay(600, ct); });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new MicrophoneTestViewModel(micMock.Object, locMock.Object);
        await sut.QuickTestCommand.ExecuteAsync(null);

        sut.MuteState.Should().Be(MicrophoneMuteState.SuspectedHardwareMute);
        sut.IsMicBlockedOrMuted.Should().BeTrue();
        var result = TestResultsStore.Instance.GetResult(TestNames.Microphone);
        result.Should().NotBeNull();
        result!.Status.Should().Be(TestStatus.Warning);
    }

    [Fact]
    public async Task RecordingExceptionOrMissingDriver_UpdatesStoreWithCrossVerification()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var micMock = new Mock<IMicrophoneTestService>();
            micMock.Setup(m => m.GetMicrophoneInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MicrophoneInfo("None", 0, 0, false));
            micMock.Setup(m => m.GetMicrophoneStatusAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MicrophoneStatusSnapshot(
                    MicrophoneMuteState.PrivacyBlocked, false, 1f, true, false, true, "Mic"));
            micMock.Setup(m => m.StartRecordingAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new UnauthorizedAccessException("Access denied by privacy"));

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new MicrophoneTestViewModel(micMock.Object, locMock.Object)
            {
                MissingDriverLookup = () => new MissingDriverDevice("Conexant Audio", @"PCI\AUDIO", "MEDIA", 28, "No driver")
            };
            await sut.StartRecordingCommand.ExecuteAsync(null);

            var entry = TestResultsStore.Instance.GetResult(TestNames.Microphone);
            entry.Should().NotBeNull();
            entry!.Status.Should().Be(TestStatus.Warning);
            entry.CrossVerification.Should().NotBeNull();
            entry.CrossVerification!.DowngradedToNeedsVerification.Should().BeTrue();
            entry.CrossVerification.Sources.Should().Contain(s => s.SourceName == "PnP Audio Driver" && s.Status == "Error #28");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task ShortMissingMicRecording_RecordsFailedAndCrossVerificationInStore()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var micMock = new Mock<IMicrophoneTestService>();
            micMock.Setup(m => m.GetMicrophoneInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MicrophoneInfo("None", 0, 0, false));
            micMock.Setup(m => m.GetMicrophoneStatusAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new MicrophoneStatusSnapshot(
                    MicrophoneMuteState.Unavailable, false, -1f, false, false, false, null, "No capture endpoint"));
            micMock.Setup(m => m.StartRecordingAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask); // Immediate exit -> RecordingDuration <= 0.5 -> !HasRecording

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new MicrophoneTestViewModel(micMock.Object, locMock.Object)
            {
                MissingDriverLookup = () => null
            };
            await sut.StartRecordingCommand.ExecuteAsync(null);

            var entry = TestResultsStore.Instance.GetResult(TestNames.Microphone);
            entry.Should().NotBeNull();
            entry!.Status.Should().Be(TestStatus.Failed);
            entry.CrossVerification.Should().NotBeNull();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
