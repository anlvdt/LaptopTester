using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class BIOSCheckViewModelTests
{
    [Fact]
    public void InitialState_IsNotChecked()
    {
        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        var sut = new BIOSCheckViewModel(locMock.Object);

        sut.IsChecked.Should().BeFalse();
        sut.HasRecommendation.Should().BeFalse();
        sut.StatusMessage.Should().Be("bios.notChecked");
    }

    [Fact]
    public void SetBiosOk_And_SetBiosFail_UpdateFlagsAndLocalizedRecommendations()
    {
        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);
        var sut = new BIOSCheckViewModel(locMock.Object);

        sut.SetBiosOk();
        sut.BiosOk.Should().BeTrue();
        sut.IsChecked.Should().BeTrue();
        sut.HasRecommendation.Should().BeTrue();
        sut.StatusMessage.Should().Contain("bios.okStatus");
        sut.Recommendation.Should().Contain("bios.okRecommendation");

        sut.SetBiosFail();
        sut.BiosOk.Should().BeFalse();
        sut.IsChecked.Should().BeTrue();
        sut.StatusMessage.Should().Contain("bios.failStatus");
        sut.Recommendation.Should().Contain("bios.failRecommendation");
    }
}
