using System.Text.RegularExpressions;
using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit, Property 9: Localization Key Parity
/// For any key in the Vietnamese localization dictionary, a corresponding English
/// translation should exist and be non-empty.
/// </summary>
public class LocalizationAuditTests
{
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();

    // ==================== Sub-task 5.3: XAML Resource Key Parity ====================

    /// <summary>
    /// Feature: codebase-audit, Property 9: Localization Key Parity (XAML)
    /// Verify key parity between Strings.vi.xaml and Strings.en.xaml.
    /// </summary>
    [Fact]
    public void XamlResourceKeys_ShouldHaveParity_BetweenViAndEn()
    {
        var resourceDir = Path.Combine(SourceRoot, "LaptopTesterPro.UI", "Resources");
        var viFile = Path.Combine(resourceDir, "Strings.vi.xaml");
        var enFile = Path.Combine(resourceDir, "Strings.en.xaml");

        File.Exists(viFile).Should().BeTrue($"Strings.vi.xaml should exist at {viFile}");
        File.Exists(enFile).Should().BeTrue($"Strings.en.xaml should exist at {enFile}");

        var viKeys = ExtractXamlKeys(viFile);
        var enKeys = ExtractXamlKeys(enFile);

        var inViNotEn = viKeys.Except(enKeys).ToList();
        var inEnNotVi = enKeys.Except(viKeys).ToList();

        // Ratchet: new XAML keys must exist in both languages
        const int knownViNotEnBaseline = 0;
        const int knownEnNotViBaseline = 0;
        inViNotEn.Count.Should().BeLessOrEqualTo(knownViNotEnBaseline,
            $"New XAML keys in VI without EN translation: {string.Join(", ", inViNotEn.Take(10))}");
        inEnNotVi.Count.Should().BeLessOrEqualTo(knownEnNotViBaseline,
            $"New XAML keys in EN without VI translation: {string.Join(", ", inEnNotVi.Take(10))}");
    }

    // ==================== Sub-task 5.3: C# LocalizationService Key Parity ====================

    /// <summary>
    /// Feature: codebase-audit, Property 9: Localization Key Parity (C#)
    /// Verify key parity between LocalizationData.Vi.cs and LocalizationData.En.cs
    /// (dictionaries consumed by LocalizationService).
    /// </summary>
    [Fact]
    public void CSharpLocalizationKeys_ShouldHaveParity_BetweenViAndEn()
    {
        var svcDir = Path.Combine(SourceRoot, "LaptopTesterPro.Core", "Services");
        var viFile = Path.Combine(svcDir, "LocalizationData.Vi.cs");
        var enFile = Path.Combine(svcDir, "LocalizationData.En.cs");

        File.Exists(viFile).Should().BeTrue($"LocalizationData.Vi.cs should exist at {viFile}");
        File.Exists(enFile).Should().BeTrue($"LocalizationData.En.cs should exist at {enFile}");

        var viKeys = ExtractBracketKeys(File.ReadAllText(viFile));
        var enKeys = ExtractBracketKeys(File.ReadAllText(enFile));

        viKeys.Count.Should().BeGreaterThan(0, "LocalizationData.Vi should contain keys");
        enKeys.Count.Should().BeGreaterThan(0, "LocalizationData.En should contain keys");

        var inViNotEn = viKeys.Except(enKeys).ToList();
        var inEnNotVi = enKeys.Except(viKeys).ToList();

        // Ratchet: new C# localization keys must exist in both languages
        const int knownViNotEnBaseline = 0;
        const int knownEnNotViBaseline = 0;
        inViNotEn.Count.Should().BeLessOrEqualTo(knownViNotEnBaseline,
            $"New C# keys in VI without EN translation: {string.Join(", ", inViNotEn.Take(10))}");
        inEnNotVi.Count.Should().BeLessOrEqualTo(knownEnNotViBaseline,
            $"New C# keys in EN without VI translation: {string.Join(", ", inEnNotVi.Take(10))}");
    }

    // ==================== Helpers ====================

    private static HashSet<string> ExtractXamlKeys(string filePath)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var content = File.ReadAllText(filePath);
        var matches = Regex.Matches(content, @"x:Key=""([^""]+)""");
        foreach (Match m in matches)
            keys.Add(m.Groups[1].Value);
        return keys;
    }

    /// <summary>Extract dictionary entry keys: ["key.name"] = "value".</summary>
    private static HashSet<string> ExtractBracketKeys(string content)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var keyMatches = Regex.Matches(content, @"\[""([^""]+)""\]\s*=");
        foreach (Match m in keyMatches)
            keys.Add(m.Groups[1].Value);
        return keys;
    }
}
