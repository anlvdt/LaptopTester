using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

using LaptopTesterPro.Core.Models;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class SpeakerTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        using var sut = new SpeakerTestViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task LevelEventsAndStopAsync_WorkHeadlessAndDisposeIdempotently()
    {
        var speakerMock = new Mock<ISpeakerTestService>();
        speakerMock.Setup(s => s.GetSpeakerInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SpeakerInfo("Realtek Audio", 48000, 2, true));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new SpeakerTestViewModel(speakerMock.Object, locMock.Object);
        speakerMock.Raise(s => s.LeftLevelChanged += null, speakerMock.Object, 0.75);
        speakerMock.Raise(s => s.RightLevelChanged += null, speakerMock.Object, 0.5);

        sut.LeftLevel.Should().Be(0.75);
        sut.RightLevel.Should().Be(0.5);

        await sut.StopAsync();
        sut.IsPlaying.Should().BeFalse();
        sut.LeftLevel.Should().Be(0);
        sut.RightLevel.Should().Be(0);

        sut.Dispose();
        sut.Dispose();
    }

    [Fact]
    public async Task MarkFailedCommand_RecordsFailedOrSoftBlockedWarningInStore()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var speakerMock = new Mock<ISpeakerTestService>();
            speakerMock.Setup(s => s.GetSpeakerInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new SpeakerInfo("Realtek Audio", 48000, 2, true));

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new SpeakerTestViewModel(speakerMock.Object, locMock.Object);
            await Task.Delay(50);

            sut.MarkFailedCommand.Execute(null);

            var entry = TestResultsStore.Instance.GetResult(TestNames.Speaker);
            entry.Should().NotBeNull();
            entry!.CrossVerification.Should().NotBeNull();
            var expectedStatus = entry.CrossVerification!.DowngradedToNeedsVerification
                ? TestStatus.Warning
                : TestStatus.Failed;
            entry.Status.Should().Be(expectedStatus);
            sut.LeftSpeakerOk.Should().BeFalse();
            sut.RightSpeakerOk.Should().BeFalse();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
