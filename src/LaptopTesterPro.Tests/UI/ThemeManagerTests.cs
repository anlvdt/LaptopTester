using FluentAssertions;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Views;
using Xunit;

namespace LaptopTesterPro.Tests.UI;

public class ThemeManagerTests
{
    [Theory]
    [InlineData("Dark", "Dark")]
    [InlineData("Light", "Light")]
    [InlineData("dark", "Dark")]
    [InlineData("LIGHT", "Light")]
    public void ResolveEffective_ForExplicitModes(string mode, string expected)
    {
        ThemeManager.ResolveEffective(mode).Should().Be(expected);
    }

    [Fact]
    public void ResolveEffective_System_ReturnsDarkOrLight()
    {
        var effective = ThemeManager.ResolveEffective(ThemeManager.System);
        effective.Should().BeOneOf(ThemeManager.Dark, ThemeManager.Light);
    }

    [Fact]
    public void WhatsNew_Highlights_ForCurrentLine_AreNonEmpty()
    {
        var items = WhatsNewDialog.GetHighlightsForVersion(UpdateService.CurrentVersion);
        items.Should().NotBeEmpty();
        items.Should().OnlyContain(s => !string.IsNullOrWhiteSpace(s));
    }

    [Fact]
    public void WhatsNew_3817_MentionsPanelAssessment()
    {
        var items = WhatsNewDialog.GetHighlightsForVersion("3.8.17");

        items.Should().Contain(item =>
            item.Contains("panel", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void WhatsNew_CurrentRelease_MentionsOpenSourceNonCommercial()
    {
        var items = WhatsNewDialog.GetHighlightsForVersion(UpdateService.CurrentVersion);

        items.Should().Contain(item =>
            item.Contains("PolyForm", StringComparison.OrdinalIgnoreCase));
        items.Should().Contain(item =>
            item.Contains("100%", StringComparison.OrdinalIgnoreCase));
    }
}
