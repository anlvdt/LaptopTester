using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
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

    [Fact]
    public void SwitchingLanguage_UpdatesEdidProvenanceQualityAndPanelSubtitlesLive()
    {
        var displayService = new Mock<IDisplayTestService>();
        displayService
            .Setup(service => service.GetAllDisplaysAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new DisplayInfo(
                    "Panel",
                    1920,
                    1080,
                    60,
                    32,
                    true,
                    new PanelInfo("BOE", "BOE Technology", "0691", "", 2016, 1, ModelName: "BOE0691"))
            ]);

        var lang = "en";
        var locMock = new Mock<ILocalizationService>();
        locMock.SetupGet(l => l.CurrentLanguage).Returns(() => lang);
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string key) => (lang, key) switch
        {
            ("en", "display.provenance.identity") => "Panel identified through EDID",
            ("vi", "display.provenance.identity") => "Đã nhận diện thông số gốc màn hình",
            ("en", "display.quality.excellent") => "Excellent configuration",
            ("vi", "display.quality.excellent") => "Cấu hình rất tốt",
            ("en", "display.quality.good") => "Good configuration",
            ("vi", "display.quality.good") => "Cấu hình tốt",
            ("en", "display.quality.average") => "Average configuration",
            ("vi", "display.quality.average") => "Cấu hình trung bình",
            ("en", "display.quality.basic") => "Basic",
            ("vi", "display.quality.basic") => "Cơ bản",
            ("en", "display.quality.limited") => "Limited",
            ("vi", "display.quality.limited") => "Hạn chế",
            ("en", "display.confidence.high") => "high confidence",
            ("vi", "display.confidence.high") => "độ tin cậy cao",
            ("en", "display.confidence.medium") => "medium confidence",
            ("vi", "display.confidence.medium") => "độ tin cậy trung bình",
            ("en", "display.confidence.low") => "low confidence",
            ("vi", "display.confidence.low") => "độ tin cậy thấp",
            ("en", "display.panelWithVendor") => "Panel ({0})",
            ("vi", "display.panelWithVendor") => "Tấm nền ({0})",
            _ => key
        });

        using var sut = new DisplayTestViewModel(
            displayService.Object,
            localization: locMock.Object,
            displaySessionProvider: () => new DisplaySessionContext(false, "", false));

        sut.HasPanelInfo.Should().BeTrue();
        sut.HasQuality.Should().BeTrue();
        sut.ProvenanceSummary.Should().Be("Panel identified through EDID");
        sut.PanelType.Should().Be("Panel (BOE)");
        var enQuality = sut.QualitySummary;

        lang = "vi";
        locMock.Raise(l => l.LanguageChanged += null);

        sut.ProvenanceSummary.Should().Be("Đã nhận diện thông số gốc màn hình");
        sut.QualitySummary.Should().NotBe(enQuality);
        sut.PanelType.Should().Be("Tấm nền (BOE)");
    }

    [Fact]
    public void GpuDriverErrorLookup_AttachesVerifyDisplayAndFlagsNeedsVerification()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var displayService = new Mock<IDisplayTestService>();
            displayService
                .Setup(service => service.GetAllDisplaysAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync([
                    new DisplayInfo(
                        "Microsoft Basic Display Adapter",
                        1920,
                        1080,
                        60,
                        32,
                        true,
                        new PanelInfo("BOE", "BOE Technology", "0876", "", 2022, 22, ModelName: "NT140FHM-N41"))
                ]);

            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            using var sut = new DisplayTestViewModel(
                displayService.Object,
                localization: locMock.Object,
                displaySessionProvider: () => new DisplaySessionContext(false, "", false))
            {
                GpuDriverErrorLookup = () => true
            };

            sut.ExitFullScreenCommand.Execute(null);

            var entry = TestResultsStore.Instance.GetResult(TestNames.Display);
            entry.Should().NotBeNull();
            entry!.Status.Should().Be(TestStatus.Passed);
            entry.CrossVerification.Should().NotBeNull();
            entry.CrossVerification!.DowngradedToNeedsVerification.Should().BeTrue();
            entry.CrossVerification.Sources.Should().Contain(s =>
                s.SourceName == "GPU Driver" && s.Status == "Warning" && s.ValueSummary == "Basic/Error");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
