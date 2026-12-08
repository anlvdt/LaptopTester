using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class HardwareHubViewModelTests
{
    [Fact]
    public void LanguageChanged_UpdatesLabels_UntilDisposed()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");

        using var sut = new HardwareHubViewModel(loc);
        var enTitle = sut.Title;
        enTitle.Should().NotBeNullOrWhiteSpace().And.NotBe("hardware.title");

        loc.SetLanguage("vi");
        var viTitle = sut.Title;
        viTitle.Should().NotBe(enTitle);

        sut.Dispose();
        sut.Dispose(); // idempotent

        loc.SetLanguage("en");
        sut.Title.Should().Be(viTitle);
    }
}
