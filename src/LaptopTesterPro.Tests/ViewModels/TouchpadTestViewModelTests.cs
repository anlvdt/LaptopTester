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

    [Fact]
    public async Task NotPresent_WithMissingPnpDriver_ReportsMissingDriverCodeAndName()
    {
        var tcs = new TaskCompletionSource<TouchpadInfo>();
        var tpMock = new Mock<ITouchpadTestService>();
        tpMock.Setup(t => t.GetTouchpadInfoAsync()).Returns(tcs.Task);

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new TouchpadTestViewModel(tpMock.Object, locMock.Object)
        {
            MissingDriverLookup = () => new MissingDriverDevice(
                "Synaptics SMBus TouchPad", @"ACPI\SYN3025", "Mouse", 28, "Drivers not installed")
        };

        tcs.SetResult(new TouchpadInfo("Not Detected", false, false, 0));
        await Task.Delay(80);

        sut.IsPresent.Should().BeFalse();
        sut.TouchpadInfo.Should().Be("Synaptics SMBus TouchPad");
        sut.TouchpadDriver.Should().Be("common.noDriverCode");
        sut.StatusMessage.Should().Contain("touchpad.noDriverWarning");
    }

    [Fact]
    public async Task NotPresent_WithoutPnpDriverIssue_ReportsNoDriverInsteadOfHidCompliantDriver()
    {
        var tcs = new TaskCompletionSource<TouchpadInfo>();
        var tpMock = new Mock<ITouchpadTestService>();
        tpMock.Setup(t => t.GetTouchpadInfoAsync()).Returns(tcs.Task);

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new TouchpadTestViewModel(tpMock.Object, locMock.Object)
        {
            MissingDriverLookup = () => null
        };

        tcs.SetResult(new TouchpadInfo("Not Detected", false, false, 0));
        await Task.Delay(80);

        sut.IsPresent.Should().BeFalse();
        sut.TouchpadInfo.Should().Be("touchpad.notDetected");
        sut.TouchpadDriver.Should().Be("common.noDriver");
        sut.TouchpadDriver.Should().NotBe("HID-compliant Driver");
        sut.StatusMessage.Should().Contain("touchpad.noTouchpadOrDriver");
    }

    [Fact]
    public async Task NotPresent_StopTest_RecordsFailedOrWarningInsteadOfNotStarted()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var tpMock = new Mock<ITouchpadTestService>();
            tpMock.Setup(t => t.GetTouchpadInfoAsync())
                .ReturnsAsync(new TouchpadInfo("Not Detected", false, false, 0));

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sutNoDriver = new TouchpadTestViewModel(tpMock.Object, locMock.Object)
            {
                MissingDriverLookup = () => new MissingDriverDevice("Synaptics TouchPad", @"ACPI\SYN", "Mouse", 28, "No driver")
            };
            await Task.Delay(60);
            sutNoDriver.StopTestCommand.Execute(null);

            var warnEntry = TestResultsStore.Instance.GetResult(TestNames.Touchpad);
            warnEntry.Should().NotBeNull();
            warnEntry!.Status.Should().Be(TestStatus.Warning);
            warnEntry.CrossVerification.Should().NotBeNull();

            using var sutMissing = new TouchpadTestViewModel(tpMock.Object, locMock.Object)
            {
                MissingDriverLookup = () => null
            };
            await Task.Delay(60);
            sutMissing.StopTestCommand.Execute(null);

            var failEntry = TestResultsStore.Instance.GetResult(TestNames.Touchpad);
            failEntry.Should().NotBeNull();
            failEntry!.Status.Should().Be(TestStatus.Failed);
            failEntry.CrossVerification.Should().NotBeNull();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
