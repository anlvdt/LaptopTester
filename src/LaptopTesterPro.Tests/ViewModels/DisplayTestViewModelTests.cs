using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class DisplayTestViewModelTests
{
    [Fact]
    public void ShouldInstantiate()
    {
        var sut = new DisplayTestViewModel();
        sut.Should().NotBeNull();
    }

    [Fact]
    public async Task RefreshDisplayInfo_ClearsPanelAndQualityStateWhenNoDisplayRemains()
    {
        var displayService = new Mock<IDisplayTestService>();
        displayService
            .SetupSequence(service => service.GetAllDisplaysAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new DisplayInfo(
                    "Panel",
                    1920,
                    1080,
                    60,
                    32,
                    true,
                    new PanelInfo("BOE", "BOE Technology", "0876", "", 2022, 22, ModelName: "NT140FHM-N41"))
            ])
            .ReturnsAsync([]);

        var sut = new DisplayTestViewModel(
            displayService.Object,
            displaySessionProvider: () => new DisplaySessionContext(false, "", false));
        sut.HasPanelInfo.Should().BeTrue();
        sut.HasQuality.Should().BeTrue();

        await sut.RefreshDisplayInfoCommand.ExecuteAsync(null);

        sut.Displays.Should().BeEmpty();
        sut.HasPanelInfo.Should().BeFalse();
        sut.PanelManufacturer.Should().BeEmpty();
        sut.PanelType.Should().BeEmpty();
        sut.PanelWarning.Should().BeEmpty();
        sut.HasQuality.Should().BeFalse();
        sut.QualitySummary.Should().BeEmpty();
        sut.HasProvenance.Should().BeFalse();
        sut.ProvenanceSummary.Should().BeEmpty();
    }

    [Fact]
    public void LoadDisplayInfo_VmwareSuppressesPhysicalPanelQualityAndIdentity()
    {
        var displayService = new Mock<IDisplayTestService>();
        displayService
            .Setup(service => service.GetAllDisplaysAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new DisplayInfo(
                    "Unknown",
                    3306,
                    2092,
                    60,
                    32,
                    true,
                    new PanelInfo("Unknown", "Unknown", "", "", 0, 0))
            ]);

        var sut = new DisplayTestViewModel(
            displayService.Object,
            displaySessionProvider: () => new DisplaySessionContext(true, "VMware", false));

        sut.HasPanelInfo.Should().BeFalse();
        sut.HasQuality.Should().BeFalse();
        sut.HasProvenance.Should().BeTrue();
        sut.ProvenanceSummary.Should().Contain("display.provenance.vm");
        sut.ResolutionLabel.Should().Be("display.resolution.virtual");
    }
}
