using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.UI;

public class ResourceScopeRegressionTests
{
    [Fact]
    public void ThemeMisc_ControlTemplates_DoNotUseCrossDictionaryStaticGeometryTokens()
    {
        var sourceRoot = AuditHelper.GetSourceRoot();
        var themeMisc = File.ReadAllText(Path.Combine(
            sourceRoot,
            "LaptopTesterPro.UI",
            "Styles",
            "Theme.Misc.xaml"));

        themeMisc.Should().NotContain("{StaticResource AppCornerRadius}",
            "deferred ControlTemplates cannot reliably resolve a static resource from a sibling dictionary in single-file builds");
    }

    [Fact]
    public void DeferredFocusStyles_AreAvailableAtApplicationRoot()
    {
        var sourceRoot = AuditHelper.GetSourceRoot();
        var app = File.ReadAllText(Path.Combine(
            sourceRoot,
            "LaptopTesterPro.UI",
            "App.xaml"));

        app.Should().Contain("x:Key=\"FocusVisual\"");
        app.Should().Contain("x:Key=\"FocusVisualRounded\"");
    }

    [Fact]
    public void FocusVisualReferences_AreResolvedDynamically()
    {
        var uiRoot = Path.Combine(AuditHelper.GetSourceRoot(), "LaptopTesterPro.UI");
        var staticReferences = Directory.EnumerateFiles(uiRoot, "*.xaml", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("{StaticResource FocusVisual"))
            .Select(path => Path.GetRelativePath(uiRoot, path))
            .ToArray();

        staticReferences.Should().BeEmpty(
            "deferred focus creation must not retain an unresolved cross-dictionary StaticResource");
    }
}
