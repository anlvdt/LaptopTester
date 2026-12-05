using System.Text.RegularExpressions;
using System.Xml.Linq;
using FluentAssertions;

namespace LaptopTesterPro.Tests.UI;

/// <summary>
/// Every dotted {DynamicResource Foo.Bar} in UI XAML must exist in both language dictionaries.
/// Prevents shipping raw key names (cpuThrottle.title, FreeTierBanner.Label, …).
/// </summary>
public class XamlLocalizationKeyTests
{
    private static readonly Regex DynamicResourceKey = new(
        @"\{DynamicResource\s+([A-Za-z][A-Za-z0-9]*\.[A-Za-z0-9_.]+)\}",
        RegexOptions.Compiled);

    [Fact]
    public void DottedDynamicResourceKeys_ExistInBothLanguageFiles()
    {
        var repo = FindRepoRoot();
        var ui = Path.Combine(repo, "src", "LaptopTesterPro.UI");
        var enKeys = LoadStringKeys(Path.Combine(ui, "Resources", "Strings.en.xaml"));
        var viKeys = LoadStringKeys(Path.Combine(ui, "Resources", "Strings.vi.xaml"));

        var used = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var xaml in Directory.EnumerateFiles(ui, "*.xaml", SearchOption.AllDirectories))
        {
            if (xaml.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                xaml.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                xaml.EndsWith(".backup", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (Match m in DynamicResourceKey.Matches(File.ReadAllText(xaml)))
                used.Add(m.Groups[1].Value);
        }

        used.Should().NotBeEmpty("UI XAML should reference dotted localization keys");

        var missingEn = used.Where(k => !enKeys.Contains(k)).ToList();
        var missingVi = used.Where(k => !viKeys.Contains(k)).ToList();

        missingEn.Should().BeEmpty($"missing from Strings.en.xaml: {string.Join(", ", missingEn)}");
        missingVi.Should().BeEmpty($"missing from Strings.vi.xaml: {string.Join(", ", missingVi)}");
    }

    private static HashSet<string> LoadStringKeys(string path)
    {
        var doc = XDocument.Load(path);
        XNamespace sys = "clr-namespace:System;assembly=mscorlib";
        return doc.Descendants(sys + "String")
            .Select(e => (string?)e.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml")))
            .Where(k => !string.IsNullOrEmpty(k))
            .Select(k => k!)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VERSION")) &&
                Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not find repo root from " + AppContext.BaseDirectory);
    }
}
