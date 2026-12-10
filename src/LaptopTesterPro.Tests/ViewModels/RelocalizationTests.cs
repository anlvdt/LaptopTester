using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

/// <summary>P2-04: singleton view models must follow a VI ↔ EN switch without being recreated.</summary>
public class RelocalizationTests
{
    private static LocalizationService Loc(string lang)
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify(lang);
        return loc;
    }

    [Fact]
    public void Tracker_RebuildsTrackedTextOnLanguageChange()
    {
        var loc = Loc("vi");
        string? value = null;
        using var tracker = new LocalizedTextTracker(loc);
        tracker.Set("Status", () => loc.Get("charger.subtitle"), v => value = v);
        value.Should().Be("Cắm sạc để bắt đầu đo công suất");

        loc.SetLanguage("en");

        value.Should().Be("Plug in charger to start measuring power");
    }

    [Fact]
    public void Tracker_LaterSetReplacesEarlierBuilder()
    {
        var loc = Loc("vi");
        string? value = null;
        using var tracker = new LocalizedTextTracker(loc);
        tracker.Set("Status", () => loc.Get("charger.subtitle"), v => value = v);
        tracker.Set("Status", () => "42%", v => value = v);

        loc.SetLanguage("en");

        value.Should().Be("42%");
    }

    [Fact]
    public void Tracker_StopsAfterDispose()
    {
        var loc = Loc("vi");
        string? value = null;
        var tracker = new LocalizedTextTracker(loc);
        tracker.Set("Status", () => loc.Get("charger.subtitle"), v => value = v);
        tracker.Dispose();

        loc.SetLanguage("en");

        value.Should().Be("Cắm sạc để bắt đầu đo công suất");
    }

    [Fact]
    public void ChargerTestViewModel_FollowsLanguageSwitch()
    {
        var loc = Loc("vi");
        using var vm = new ChargerTestViewModel(new Mock<IChargerTestService>().Object, loc);
        vm.StatusText.Should().Be("Cắm sạc để bắt đầu đo công suất");

        loc.SetLanguage("en");

        vm.StatusText.Should().Be("Plug in charger to start measuring power");
    }
}
