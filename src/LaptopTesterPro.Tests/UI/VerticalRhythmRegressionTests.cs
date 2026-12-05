using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.UI;

public class VerticalRhythmRegressionTests
{
    [Fact]
    public void SharedPageHeader_KeepsReadableVerticalRhythm()
    {
        var sourceRoot = AuditHelper.GetSourceRoot();
        var density = File.ReadAllText(Path.Combine(
            sourceRoot,
            "LaptopTesterPro.UI",
            "Services",
            "UiLayoutDensity.cs"));
        var typography = File.ReadAllText(Path.Combine(
            sourceRoot,
            "LaptopTesterPro.UI",
            "Styles",
            "Theme.Typography.xaml"));

        density.Should().Contain("content = new Thickness(10, 10, 10, 6)");
        density.Should().Contain("content = new Thickness(14, 11, 14, 7)");
        typography.Should().Contain("<Thickness x:Key=\"PageContentMargin\">14,11,14,7</Thickness>");
        typography.Should().Contain("<Setter Property=\"Margin\" Value=\"0,4,0,0\"/>");
    }
}
