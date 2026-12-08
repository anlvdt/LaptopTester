using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

using Moq;

namespace LaptopTesterPro.Tests.ViewModels;

public class SettingsViewModelTests
{
    [Fact]
    public void Type_ShouldBeDefined()
    {
        typeof(SettingsViewModel).Should().NotBeNull();
    }

    [Fact]
    public void Dispose_UnsubscribesLanguageAndHistoryEventsIdempotently()
    {
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new AppSettings());
        var loc = new LocalizationService();
        var historyMock = new Mock<ITestHistoryService>();
        historyMock.Setup(h => h.GetAllSessions()).Returns(new List<TestSession>());

        var sut = new SettingsViewModel(settingsMock.Object, loc, historyMock.Object);
        var initialTitle = sut.Title;

        sut.Dispose();
        sut.Dispose();

        loc.SetLanguage(loc.CurrentLanguage == "vi" ? "en" : "vi");
        historyMock.Raise(h => h.HistoryChanged += null, EventArgs.Empty);

        sut.Title.Should().Be(initialTitle);
    }
}
