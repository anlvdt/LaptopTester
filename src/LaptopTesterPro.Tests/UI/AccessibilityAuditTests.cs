using System.Reflection;
using System.Xml;
using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.UI;

/// <summary>
/// Static XAML accessibility audit (ratchet-style, mirrors
/// Services/ResilienceAuditTests.cs). These tests do NOT require the app to
/// run — they parse the source XAML files and enforce instrumentation rules
/// that keep the AccessibilityProperties pass from the 2026-08 audit green.
///
/// Feature: codebase-audit, C-2 Accessibility instrumentation
/// Ratchet: new views/controls must meet the established baselines.
/// </summary>
public class AccessibilityAuditTests
{
    private static readonly string ViewsRoot =
        Path.Combine(AuditHelper.GetSourceRoot(), "LaptopTesterPro.UI", "Views");

    private static IEnumerable<string> EnumerateXamlFiles()
    {
        if (!Directory.Exists(ViewsRoot)) yield break;
        foreach (var f in Directory.EnumerateFiles(ViewsRoot, "*.xaml", SearchOption.AllDirectories))
        {
            if (f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                continue;
            yield return f;
        }
    }

    /// <summary>
    /// Every view root element (Window / UserControl / Page) must declare an
    /// AutomationProperties.AutomationId so the view has a stable anchor in the
    /// UI Automation tree (automation tooling + screen-reader landmarks).
    ///
    /// Ratchet: the set of views that legitimately lack a root AutomationId is
    /// frozen to the list below (established 2026-08 audit). NEW view files
    /// that are not in this allow-list MUST declare a root AutomationId —
    /// otherwise this test fails with an explicit, actionable message.
    /// </summary>
    [Fact]
    public void RootElement_DeclaresAutomationId_NoNewViolations()
    {
        // Frozen allow-list (2026-08 audit). Only add entries after deliberate
        // review — never to silence a new file.
        // 2026-08-13 polish: all production views now declare a root or
        // descendant AutomationId. Keep this set empty unless a view is
        // deliberately decorative and reviewed.
        var legacyAllowList = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var violations = new List<string>();
        foreach (var file in EnumerateXamlFiles())
        {
            var content = File.ReadAllText(file);
            var rootTag = ParseRootTag(content);
            if (rootTag is null) continue;
            if (!IsViewRoot(rootTag)) continue;

            var fileName = Path.GetFileName(file);
            if (legacyAllowList.Contains(fileName)) continue;

            var hasAutomationId = content.Contains(
                "AutomationProperties.AutomationId=", StringComparison.Ordinal);
            if (!hasAutomationId)
                violations.Add(fileName);
        }

        violations.Count.Should().Be(0,
            "every NEW view (files not in the 2026-08 frozen allow-list) must " +
            $"declare a root AutomationProperties.AutomationId: {string.Join(", ", violations)}");
    }

    /// <summary>
    /// Any control whose content is an icon font glyph (e.g.
    /// TextBlock Text="&#xE721;" Segoe MDL2 Assets) must be wrapped in a
    /// parent that declares AutomationProperties.Name (or carry one itself),
    /// because screen readers would otherwise read the raw glyph code point.
    /// Ratchet baseline: 0 new icon-only controls without a Name.
    /// </summary>
    [Fact]
    public void IconOnlyControl_MustHaveAutomationName_NoNewViolations()
    {
        var glyphRegex = new System.Text.RegularExpressions.Regex(
            @"<(?<tag>\w+)[^>]*>(?<inner>[^<]*&#x[0-9A-F]{3,4};[^<]*)</\k<tag>>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var nameAttrRegex = new System.Text.RegularExpressions.Regex(
            @"AutomationProperties\.Name=""[^""]+""",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var violations = new List<string>();
        foreach (var file in EnumerateXamlFiles())
        {
            var content = File.ReadAllText(file);
            foreach (System.Text.RegularExpressions.Match m in glyphRegex.Matches(content))
            {
                // Skip glyphs inside resource/style dictionaries or raw
                // TextBlocks that only exist as visual decoration: those are
                // flagged only when no surrounding parent names the group.
                if (nameAttrRegex.IsMatch(m.Value)) continue;
                var preceding = content.Substring(
                    Math.Max(0, m.Index - 300), Math.Min(300, m.Index));
                var parentNames = preceding.Split('\n').Reverse()
                    .Where(l => l.Contains("AutomationProperties.Name=", StringComparison.Ordinal))
                    .Take(1)
                    .Any();
                if (!parentNames)
                    violations.Add($"{Path.GetFileName(file)}:{m.Groups["tag"].Value}");
            }
        }

        // Baseline set after the 2026-08 accessibility pass: icon buttons in
        // MainWindow chrome and the primary navigation already declare a Name
        // (Settings, Minimize, Maximize, Close, CommandPalette, nav items).
        // New icon-only controls MUST declare a Name.
        const int baselineViolations = 0;
        violations.Count.Should().BeLessOrEqualTo(baselineViolations,
            $"Icon-only controls without a parent or own AutomationProperties.Name " +
            $"(baseline: {baselineViolations}): {string.Join(", ", violations)}");
    }

    /// <summary>
    /// Informational: coverage ratio of view XAML files carrying any
    /// AutomationProperties instrumentation.
    /// </summary>
    [Fact]
    public void AuditInfo_AutomationInstrumentationCoverage_IsStable()
    {
        var files = EnumerateXamlFiles().ToList();
        var instrumented = files.Count(f =>
            File.ReadAllText(f).Contains("AutomationProperties.", StringComparison.Ordinal));

        files.Count.Should().BeGreaterThan(0, "the Views tree should contain XAML files");

        // Raised 2026-08-13 after shell + allow-list views were instrumented.
        const double baselineCoverage = 0.90;
        ((double)instrumented / files.Count).Should().BeGreaterOrEqualTo(baselineCoverage,
            $"at least {baselineCoverage:P0} of XAML files should carry " +
            "AutomationProperties instrumentation");
    }

    private static string? ParseRootTag(string content)
    {
        try
        {
            using var reader = XmlReader.Create(
                new StringReader(content),
                new XmlReaderSettings { IgnoreComments = true });
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element)
                    return reader.LocalName;
            }
        }
        catch { /* malformed or unsupported file */ }
        return null;
    }

    private static bool IsViewRoot(string rootTag) =>
        rootTag is "Window" or "UserControl" or "Page";
}
