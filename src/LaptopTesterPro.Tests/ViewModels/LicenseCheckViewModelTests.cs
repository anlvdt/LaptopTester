using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class LicenseCheckViewModelTests
{
    [Fact]
    public async Task CheckLicenseAsync_WhenPermanentlyActivated_SetsSuccessStatus()
    {
        var licenseMock = new Mock<ILicenseCheckService>();
        licenseMock.Setup(l => l.CheckWindowsLicenseAsync())
            .ReturnsAsync(new LicenseInfo
            {
                Status = "Licensed",
                LicenseType = "Retail",
                Edition = "Windows 11 Pro",
                IsActivated = true,
                IsPermanent = true
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        var sut = new LicenseCheckViewModel(licenseMock.Object, locMock.Object);

        await sut.CheckLicenseCommand.ExecuteAsync(null);

        sut.IsChecking.Should().BeFalse();
        sut.HasResult.Should().BeTrue();
        sut.IsActivated.Should().BeTrue();
        sut.IsPermanent.Should().BeTrue();
        sut.StatusColor.Should().Be("Success");
        sut.StatusMessage.Should().Be("license.permanentMessage");
    }

    [Fact]
    public async Task CheckLicenseAsync_WhenNotActivated_SetsErrorStatus_AndHandlesNullService()
    {
        var licenseMock = new Mock<ILicenseCheckService>();
        licenseMock.Setup(l => l.CheckWindowsLicenseAsync())
            .ReturnsAsync(new LicenseInfo
            {
                Status = "Unlicensed",
                IsActivated = false,
                IsPermanent = false
            });

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        var sut = new LicenseCheckViewModel(licenseMock.Object, locMock.Object);
        await sut.CheckLicenseCommand.ExecuteAsync(null);

        sut.StatusColor.Should().Be("Error");
        sut.StatusMessage.Should().Be("license.notActivatedMessage");

        var nullSut = new LicenseCheckViewModel(null, locMock.Object);
        await nullSut.CheckLicenseCommand.ExecuteAsync(null);
        nullSut.IsChecking.Should().BeFalse();
        nullSut.HasResult.Should().BeFalse();
        nullSut.StatusColor.Should().Be("Error");
    }
}
