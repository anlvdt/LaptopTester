using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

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
}
