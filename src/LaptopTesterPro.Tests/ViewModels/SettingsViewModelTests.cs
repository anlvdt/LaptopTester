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

    [Fact]
    public void SetTheme_And_SetLanguage_UpdateBooleansSettingsAndLocalization()
    {
        var appSettings = new AppSettings { Theme = "Dark", Language = "vi" };
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(appSettings);
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("vi");

        using var sut = new SettingsViewModel(settingsMock.Object, loc);

        sut.SetThemeCommand.Execute("Light");
        sut.IsThemeLight.Should().BeTrue();
        sut.IsThemeDark.Should().BeFalse();
        sut.IsThemeSystem.Should().BeFalse();
        appSettings.Theme.Should().Be("Light");

        sut.SetThemeCommand.Execute("System");
        sut.IsThemeSystem.Should().BeTrue();
        appSettings.Theme.Should().Be("System");

        sut.SetThemeCommand.Execute("Dark");
        sut.IsThemeDark.Should().BeTrue();
        appSettings.Theme.Should().Be("Dark");

        sut.SetLanguageCommand.Execute("en");
        sut.IsEnglish.Should().BeTrue();
        sut.IsVietnamese.Should().BeFalse();
        appSettings.Language.Should().Be("en");
        loc.CurrentLanguage.Should().Be("en");

        sut.SetLanguageCommand.Execute("vi");
        sut.IsVietnamese.Should().BeTrue();
        sut.IsEnglish.Should().BeFalse();
        appSettings.Language.Should().Be("vi");
        loc.CurrentLanguage.Should().Be("vi");
    }
}
