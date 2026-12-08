using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class DeviceHubViewModelTests
{
    [Fact]
    public void LanguageChanged_UpdatesLabels_UntilDisposed()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");

        using var sut = new DeviceHubViewModel(loc);
        var enTitle = sut.Title;
        enTitle.Should().NotBeNullOrWhiteSpace().And.NotBe("device.title");

        loc.SetLanguage("vi");
        var viTitle = sut.Title;
        viTitle.Should().NotBe(enTitle);

        sut.Dispose();
        sut.Dispose(); // idempotent

        loc.SetLanguage("en");
        sut.Title.Should().Be(viTitle);
    }
}
