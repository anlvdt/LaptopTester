using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class OnboardingViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new OnboardingViewModel(new SettingsService(), new LocalizationService());
        sut.Should().NotBeNull();
    }
}
