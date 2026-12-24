using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class KeyboardTestViewModelTests
{
    [Fact]
    public void KeyDisplayInfo_StatusChanged_RaisesStatusColorPropertyChanged()
    {
        var item = new KeyDisplayInfo("A", 0x41, KeyStatus.NotTested);
        var changed = new List<string?>();
        item.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        item.Status = KeyStatus.Working;

        changed.Should().Contain(nameof(KeyDisplayInfo.Status));
        changed.Should().Contain(nameof(KeyDisplayInfo.StatusColor));
        item.StatusColor.Should().Be("Success");
    }

    [Fact]
    public void QuickTestCommandsAndDispose_ReportResultAndUnsubscribeCleanly()
    {
        var kbMock = new Mock<IKeyboardTestService>();
        kbMock.Setup(k => k.GetCurrentReport()).Returns(new KeyboardTestReport(
            new List<KeyTestResult>
            {
                new(0x41, "A", KeyStatus.Working, DateTime.Now),
                new(0x42, "B", KeyStatus.NotTested, null)
            },
            TotalKeys: 2,
            TestedKeys: 1,
            WorkingKeys: 1,
            FailedKeys: 0,
            StartTime: DateTime.Now,
            EndTime: null));

        var quickMock = new Mock<IQuickTestNavigationService>();
        quickMock.Setup(q => q.IsInQuickTestMode).Returns(true);
        quickMock.Setup(q => q.CurrentTestType).Returns(QuickTestType.Keyboard);

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var sut = new KeyboardTestViewModel(kbMock.Object, locMock.Object, quickMock.Object);

        sut.IsInQuickTestMode.Should().BeTrue();
        sut.ConfirmPassedCommand.Execute(null);
        quickMock.Verify(q => q.ReportTestResult(It.Is<QuickTestResult>(r =>
            r.TestType == QuickTestType.Keyboard && r.Passed && !r.Skipped)), Times.Once);

        sut.SkipTestCommand.Execute(null);
        quickMock.Verify(q => q.ReportTestResult(It.Is<QuickTestResult>(r =>
            r.TestType == QuickTestType.Keyboard && r.Skipped)), Times.Once);

        sut.Dispose();
        sut.Dispose();
    }

    [Fact]
    public void KeyBounceCountPositive_RecordsWarning_AndFailedKeysStayFailedOnPartialStopTest()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            // Case 1: All keys tested, KeyBounceCount > 0 -> Warning
            var chatterKb = new Mock<IKeyboardTestService>();
            chatterKb.Setup(k => k.GetCurrentReport()).Returns(new KeyboardTestReport(
                new List<KeyTestResult>
                {
                    new(0x41, "A", KeyStatus.Working, DateTime.Now),
                    new(0x42, "B", KeyStatus.Working, DateTime.Now)
                },
                TotalKeys: 2,
                TestedKeys: 2,
                WorkingKeys: 2,
                FailedKeys: 0,
                StartTime: DateTime.Now,
                EndTime: DateTime.Now,
                KeyBounceCount: 2,
                ChatteredKeyNames: new List<string> { "A" }));

            using var sutChatter = new KeyboardTestViewModel(chatterKb.Object, locMock.Object);
            var updateReport = typeof(KeyboardTestViewModel).GetMethod(
                "UpdateReport",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            updateReport.Invoke(sutChatter, new object[] { false });

            var chatterEntry = TestResultsStore.Instance.GetResult(TestNames.Keyboard);
            chatterEntry.Should().NotBeNull();
            chatterEntry!.Status.Should().Be(TestStatus.Warning);
            chatterEntry.Details.Should().Contain("Chatter");

            // Case 2: Partial test (1/2) with FailedKeys > 0 -> StopTest stays Failed (not Warning)
            var partialFailKb = new Mock<IKeyboardTestService>();
            partialFailKb.Setup(k => k.GetCurrentReport()).Returns(new KeyboardTestReport(
                new List<KeyTestResult>
                {
                    new(0x41, "A", KeyStatus.NotResponding, DateTime.Now),
                    new(0x42, "B", KeyStatus.NotTested, null)
                },
                TotalKeys: 2,
                TestedKeys: 1,
                WorkingKeys: 0,
                FailedKeys: 1,
                StartTime: DateTime.Now,
                EndTime: null));

            using var sutFail = new KeyboardTestViewModel(partialFailKb.Object, locMock.Object);
            sutFail.StopTestCommand.Execute(null);

            var failEntry = TestResultsStore.Instance.GetResult(TestNames.Keyboard);
            failEntry.Should().NotBeNull();
            failEntry!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
