using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class OnboardingViewModelTests
{
    [Fact]
    public void NavigationPersonaAndSkip_UpdateStateAndPersistSettings()
    {
        var appSettings = new AppSettings { ShowOnboarding = true };
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(appSettings);

        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");

        using var sut = new OnboardingViewModel(settingsMock.Object, loc);

        sut.CurrentStep.Should().Be(0);
        sut.CanGoBack.Should().BeFalse();
        sut.IsLastStep.Should().BeFalse();

        sut.SelectPersonaCommand.Execute("shop");
        sut.SelectedPersona.Should().Be("shop");
        sut.IsShopPersona.Should().BeTrue();
        sut.IsBuyerPersona.Should().BeFalse();
        appSettings.OnboardingPersona.Should().Be("shop");

        sut.NextCommand.Execute(null);
        sut.CurrentStep.Should().Be(1);
        sut.CanGoBack.Should().BeTrue();

        sut.BackCommand.Execute(null);
        sut.CurrentStep.Should().Be(0);

        sut.GoToStepCommand.Execute(4);
        sut.IsLastStep.Should().BeTrue();

        sut.SkipCommand.Execute(null);
        appSettings.ShowOnboarding.Should().BeFalse();
        appSettings.ShowPageUsageHints.Should().BeFalse();
        sut.CurrentStep.Should().Be(0);
        settingsMock.Verify(s => s.Save(), Times.AtLeast(2));

        sut.Dispose();
        sut.Dispose();
    }
}
