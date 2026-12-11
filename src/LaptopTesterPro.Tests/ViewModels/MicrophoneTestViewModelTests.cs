using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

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
}
