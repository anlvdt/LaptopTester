using FluentAssertions;
using Xunit;

namespace LaptopTesterPro.Tests.UI;

public class ThemeResourceTests
{
    [Fact]
    public void AnimatedFadeIn_ReferencedByViews_IsDefinedInTheApplicationTheme()
    {
        var root = FindSolutionRoot();
        var stylesDir = Path.Combine(root, "src", "LaptopTesterPro.UI", "Styles");
        var theme = string.Join("\n",
            Directory.EnumerateFiles(stylesDir, "Theme.*.xaml")
                .Select(file => File.ReadAllText(file)));
        var viewsPath = Path.Combine(root, "src", "LaptopTesterPro.UI", "Views");
        theme.Should().Contain("x:Key=\"AnimatedFadeIn\"");

        var references = Directory.EnumerateFiles(viewsPath, "*.xaml", SearchOption.AllDirectories)
            .Where(path =>
            {
                var text = File.ReadAllText(path);
                return text.Contains("{StaticResource AnimatedFadeIn}", StringComparison.Ordinal)
                    || text.Contains("{DynamicResource AnimatedFadeIn}", StringComparison.Ordinal);
            })
            .ToList();

        references.Should().NotBeEmpty("the shared animation must stay defined while views use it");
    }

    [Theory]
    [InlineData("EmptyStatePanel")]
    [InlineData("EmptyStateIcon")]
    [InlineData("EmptyStateTitle")]
    [InlineData("EmptyStateDescription")]
    [InlineData("StatusChip")]
    [InlineData("StatusChipSuccess")]
    [InlineData("MetricLabel")]
    [InlineData("MetricValue")]
    [InlineData("RecommendCard")]
    [InlineData("StatusBarText")]
    public void UxPrimitives_AreDefinedInTheme(string resourceKey)
    {
        var root = FindSolutionRoot();
        var stylesDir = Path.Combine(root, "src", "LaptopTesterPro.UI", "Styles");
        var theme = string.Join("\n",
            Directory.EnumerateFiles(stylesDir, "Theme.*.xaml")
                .Select(file => File.ReadAllText(file)));
        theme.Should().Contain($"x:Key=\"{resourceKey}\"",
            because: "shared UX primitives must remain available to views");
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "src", "LaptopTesterPro.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the LaptopTesterPro solution root.");
    }
}
