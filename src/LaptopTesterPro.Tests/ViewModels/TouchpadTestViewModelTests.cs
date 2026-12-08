using System.Windows;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class TouchpadTestViewModelTests
{
    [Fact]
    public async Task AllGesturesRecorded_UpdatesTestResultsStoreAndStopsTesting()
    {
        var tpMock = new Mock<ITouchpadTestService>();
        tpMock.Setup(t => t.GetTouchpadInfoAsync())
            .ReturnsAsync(new TouchpadInfo("Precision Touchpad", true, true, 5));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        TestResultsStore.Instance.ClearAll();
        try
        {
            using var sut = new TouchpadTestViewModel(tpMock.Object, locMock.Object);
            await Task.Delay(50);

            sut.IsPresent.Should().BeTrue();
            sut.StartTestCommand.Execute(null);
            sut.IsTesting.Should().BeTrue();

            sut.AddTouchPoint(new Point(10, 20));
            sut.TouchCount.Should().Be(1);

            sut.RecordLeftClickCommand.Execute(null);
            sut.RecordRightClickCommand.Execute(null);
            sut.RecordScrollCommand.Execute(null);
            sut.RecordDragCommand.Execute(null);
            sut.RecordPinchZoomCommand.Execute(null);
            sut.RecordThreeFingerSwipeCommand.Execute(null);

            sut.IsTesting.Should().BeFalse();
            sut.StatusMessage.Should().Be("touchpad.allWorking");
            TestResultsStore.Instance.GetResult(TestNames.Touchpad)!.Status.Should().Be(TestStatus.Passed);

            sut.ResetTestCommand.Execute(null);
            sut.TouchCount.Should().Be(0);
            sut.LeftClickOk.Should().BeFalse();
            sut.ThreeFingerSwipeOk.Should().BeFalse();

            sut.Dispose();
            sut.Dispose();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
