using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class DashboardViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new DashboardViewModel(new LocalizationService());
        sut.Should().NotBeNull();
    }

    [Fact]
    public void StartsInLoadingState_WithLocalizedScanStatus()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        var sut = new DashboardViewModel(loc);

        sut.IsLoading.Should().BeTrue();
        sut.HasHardwareScan.Should().BeFalse();
        sut.ScanStatusText.Should().NotBeNullOrWhiteSpace();
        sut.ScanStatusText.Should().NotBe("dashboard.scanStatusLoading");
    }

    [Fact]
    public void NavigateToWorkflowCommand_IsAvailable()
    {
        var sut = new DashboardViewModel(new LocalizationService());
        sut.NavigateToWorkflowCommand.Should().NotBeNull();
        sut.NavigateToShopCheckoutCommand.Should().NotBeNull();
    }
}
