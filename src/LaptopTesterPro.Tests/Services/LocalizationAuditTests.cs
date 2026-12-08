using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit, Property 9: Localization Key Parity, Uniqueness, and Placeholder Safety
/// For any key in the Vietnamese localization dictionary, a corresponding English
/// translation should exist, contain no duplicate dictionary keys, and preserve
/// identical .NET format placeholders and precision specifiers.
/// </summary>
public class LocalizationAuditTests
{
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();
    private static readonly XNamespace XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly Regex FormatPlaceholderRegex = new(
        @"\{(\d+)(?:,([^}:]+))?(?::([^}]+))?\}",
        RegexOptions.Compiled);

    private sealed record ParsedEntry(string Key, string Value, int Line);
    private sealed record DuplicateKeyInfo(string Key, int FirstLine, int DuplicateLine);
    private sealed record ParsedDictionary(
        Dictionary<string, ParsedEntry> Entries,
        List<DuplicateKeyInfo> Duplicates);

    // ==================== Sub-task 5.3: XAML Resource Key Parity & Uniqueness ====================

    /// <summary>
    /// Feature: codebase-audit, Property 9: Localization Key Parity (XAML)
    /// Verify key parity between Strings.vi.xaml and Strings.en.xaml.
    /// </summary>
    [Fact]
    public void XamlResourceKeys_ShouldHaveParity_BetweenViAndEn()
    {
        var (viFile, enFile) = GetXamlLocalizationPaths();

        var viParsed = ParseXamlResourceEntries(viFile);
        var enParsed = ParseXamlResourceEntries(enFile);

        viParsed.Entries.Count.Should().BeGreaterThan(0, "Strings.vi.xaml should contain keys");
        enParsed.Entries.Count.Should().BeGreaterThan(0, "Strings.en.xaml should contain keys");

        var viKeys = viParsed.Entries.Keys;
        var enKeys = enParsed.Entries.Keys;

        var inViNotEn = viKeys.Except(enKeys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var inEnNotVi = enKeys.Except(viKeys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();

        inViNotEn.Should().BeEmpty(
            "XAML keys in Strings.vi.xaml without Strings.en.xaml translation: {0}",
            string.Join(", ", inViNotEn.Take(15)));
        inEnNotVi.Should().BeEmpty(
            "XAML keys in Strings.en.xaml without Strings.vi.xaml translation: {0}",
            string.Join(", ", inEnNotVi.Take(15)));
    }

    [Fact]
    public void XamlResourceKeys_ShouldNotContainDuplicateKeys()
    {
        var (viFile, enFile) = GetXamlLocalizationPaths();

        var viParsed = ParseXamlResourceEntries(viFile);
        var enParsed = ParseXamlResourceEntries(enFile);

        viParsed.Duplicates.Should().BeEmpty(
            "Strings.vi.xaml contains duplicate x:Key entries: {0}",
            FormatDuplicates(viParsed.Duplicates));
        enParsed.Duplicates.Should().BeEmpty(
            "Strings.en.xaml contains duplicate x:Key entries: {0}",
            FormatDuplicates(enParsed.Duplicates));
    }

    // ==================== Sub-task 5.3: C# LocalizationService Key Parity & Uniqueness ====================

    /// <summary>
    /// Feature: codebase-audit, Property 9: Localization Key Parity (C#)
    /// Verify key parity between LocalizationData.Vi.cs and LocalizationData.En.cs
    /// (dictionaries consumed by LocalizationService).
    /// </summary>
    [Fact]
    public void CSharpLocalizationKeys_ShouldHaveParity_BetweenViAndEn()
    {
        var (viFile, enFile) = GetCSharpLocalizationPaths();

        var viParsed = ParseCSharpLocalizationEntries(File.ReadAllText(viFile));
        var enParsed = ParseCSharpLocalizationEntries(File.ReadAllText(enFile));

        viParsed.Entries.Count.Should().BeGreaterThan(0, "LocalizationData.Vi should contain keys");
        enParsed.Entries.Count.Should().BeGreaterThan(0, "LocalizationData.En should contain keys");

        var viKeys = viParsed.Entries.Keys;
        var enKeys = enParsed.Entries.Keys;

        var inViNotEn = viKeys.Except(enKeys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var inEnNotVi = enKeys.Except(viKeys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();

        inViNotEn.Should().BeEmpty(
            "C# keys in LocalizationData.Vi.cs without LocalizationData.En.cs translation: {0}",
            string.Join(", ", inViNotEn.Take(15)));
        inEnNotVi.Should().BeEmpty(
            "C# keys in LocalizationData.En.cs without LocalizationData.Vi.cs translation: {0}",
            string.Join(", ", inEnNotVi.Take(15)));
    }

    [Fact]
    public void CSharpLocalizationKeys_ShouldNotContainDuplicateKeys()
    {
        var (viFile, enFile) = GetCSharpLocalizationPaths();

        var viParsed = ParseCSharpLocalizationEntries(File.ReadAllText(viFile));
        var enParsed = ParseCSharpLocalizationEntries(File.ReadAllText(enFile));

        viParsed.Duplicates.Should().BeEmpty(
            "LocalizationData.Vi.cs contains duplicate keys (silent dictionary overwrites): {0}",
            FormatDuplicates(viParsed.Duplicates));
        enParsed.Duplicates.Should().BeEmpty(
            "LocalizationData.En.cs contains duplicate keys (silent dictionary overwrites): {0}",
            FormatDuplicates(enParsed.Duplicates));
    }

    // ==================== Format Placeholder & Precision Parity ====================

    [Fact]
    public void FormatPlaceholders_ShouldHaveIndexAndPrecisionParity_BetweenViAndEn()
    {
        var (xamlViFile, xamlEnFile) = GetXamlLocalizationPaths();
        var xamlVi = ParseXamlResourceEntries(xamlViFile);
        var xamlEn = ParseXamlResourceEntries(xamlEnFile);

        var (csViFile, csEnFile) = GetCSharpLocalizationPaths();
        var csVi = ParseCSharpLocalizationEntries(File.ReadAllText(csViFile));
        var csEn = ParseCSharpLocalizationEntries(File.ReadAllText(csEnFile));

        var defects = new List<string>();
        CheckPlaceholderParity("Strings.*.xaml", xamlEn.Entries, xamlVi.Entries, defects);
        CheckPlaceholderParity("LocalizationData.*.cs", csEn.Entries, csVi.Entries, defects);

        defects.Should().BeEmpty(
            "Localization format placeholder/precision mismatches found: {0}",
            string.Join("; ", defects.Take(20)));
    }

    // ==================== Helpers ====================

    private static (string ViFile, string EnFile) GetXamlLocalizationPaths()
    {
        var resourceDir = Path.Combine(SourceRoot, "LaptopTesterPro.UI", "Resources");
        var viFile = Path.Combine(resourceDir, "Strings.vi.xaml");
        var enFile = Path.Combine(resourceDir, "Strings.en.xaml");

        File.Exists(viFile).Should().BeTrue("Strings.vi.xaml should exist at {0}", viFile);
        File.Exists(enFile).Should().BeTrue("Strings.en.xaml should exist at {0}", enFile);
        return (viFile, enFile);
    }

    private static (string ViFile, string EnFile) GetCSharpLocalizationPaths()
    {
        var svcDir = Path.Combine(SourceRoot, "LaptopTesterPro.Core", "Services");
        var viFile = Path.Combine(svcDir, "LocalizationData.Vi.cs");
        var enFile = Path.Combine(svcDir, "LocalizationData.En.cs");

        File.Exists(viFile).Should().BeTrue("LocalizationData.Vi.cs should exist at {0}", viFile);
        File.Exists(enFile).Should().BeTrue("LocalizationData.En.cs should exist at {0}", enFile);
        return (viFile, enFile);
    }

    private static string FormatDuplicates(IEnumerable<DuplicateKeyInfo> duplicates) =>
        string.Join(", ", duplicates.Take(15).Select(d => $"{d.Key} (lines {d.FirstLine} & {d.DuplicateLine})"));

    private static void CheckPlaceholderParity(
        string sourceLabel,
        Dictionary<string, ParsedEntry> enEntries,
        Dictionary<string, ParsedEntry> viEntries,
        List<string> defects)
    {
        foreach (var (key, enEntry) in enEntries.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!viEntries.TryGetValue(key, out var viEntry))
                continue;

            if (string.IsNullOrWhiteSpace(enEntry.Value) != string.IsNullOrWhiteSpace(viEntry.Value))
            {
                defects.Add($"[{sourceLabel}] '{key}' (en:{enEntry.Line}, vi:{viEntry.Line}) empty in one language");
            }

            if (HasUnbalancedBraces(enEntry.Value))
                defects.Add($"[{sourceLabel}] '{key}' (en:{enEntry.Line}) has unescaped/malformed braces");
            if (HasUnbalancedBraces(viEntry.Value))
                defects.Add($"[{sourceLabel}] '{key}' (vi:{viEntry.Line}) has unescaped/malformed braces");

            var (enIndices, enTokens) = ExtractPlaceholders(enEntry.Value);
            var (viIndices, viTokens) = ExtractPlaceholders(viEntry.Value);

            if (!enIndices.SequenceEqual(viIndices))
            {
                defects.Add(
                    $"[{sourceLabel}] '{key}' (en:{enEntry.Line}, vi:{viEntry.Line}) placeholder index mismatch: EN=[{string.Join(",", enIndices)}] vs VI=[{string.Join(",", viIndices)}]");
            }
            else if (!enTokens.SequenceEqual(viTokens, StringComparer.Ordinal))
            {
                defects.Add(
                    $"[{sourceLabel}] '{key}' (en:{enEntry.Line}, vi:{viEntry.Line}) format precision mismatch: EN=[{string.Join(",", enTokens)}] vs VI=[{string.Join(",", viTokens)}]");
            }
        }
    }

    private static bool HasUnbalancedBraces(string value)
    {
        var unescaped = value.Replace("{{", "", StringComparison.Ordinal).Replace("}}", "", StringComparison.Ordinal);
        var withoutValidTokens = FormatPlaceholderRegex.Replace(unescaped, "");
        return withoutValidTokens.Contains('{') || withoutValidTokens.Contains('}');
    }

    private static (List<int> Indices, List<string> FullTokens) ExtractPlaceholders(string value)
    {
        var unescaped = value.Replace("{{", "", StringComparison.Ordinal).Replace("}}", "", StringComparison.Ordinal);
        var matches = FormatPlaceholderRegex.Matches(unescaped);
        var indices = new SortedSet<int>();
        var tokens = new SortedSet<string>(StringComparer.Ordinal);
        foreach (Match m in matches)
        {
            if (int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var idx))
                indices.Add(idx);
            tokens.Add(m.Value);
        }
        return (indices.ToList(), tokens.ToList());
    }

    private static ParsedDictionary ParseXamlResourceEntries(string filePath)
    {
        var doc = XDocument.Load(filePath, LoadOptions.SetLineInfo);
        var entries = new Dictionary<string, ParsedEntry>(StringComparer.Ordinal);
        var duplicates = new List<DuplicateKeyInfo>();

        foreach (var element in doc.Descendants())
        {
            var keyAttr = element.Attribute(XamlNamespace + "Key");
            if (keyAttr is null)
                continue;

            var key = keyAttr.Value;
            var line = (element as IXmlLineInfo)?.LineNumber ?? 0;
            if (entries.TryGetValue(key, out var existing))
            {
                duplicates.Add(new DuplicateKeyInfo(key, existing.Line, line));
            }
            else
            {
                entries[key] = new ParsedEntry(key, element.Value, line);
            }
        }

        return new ParsedDictionary(entries, duplicates);
    }

    private enum TokenKind { StringLiteral, Symbol, Other }
    private readonly record struct LexToken(TokenKind Kind, string Text, int Line);

    /// <summary>
    /// Lex C# dictionary entries ["key.name"] = "value" (supporting comments,
    /// multi-entry lines, escaped chars, verbatim strings, and + concatenations).
    /// </summary>
    private static ParsedDictionary ParseCSharpLocalizationEntries(string content)
    {
        var tokens = LexCSharpTokens(content);
        var entries = new Dictionary<string, ParsedEntry>(StringComparer.Ordinal);
        var duplicates = new List<DuplicateKeyInfo>();

        var idx = 0;
        var count = tokens.Count;
        while (idx + 4 < count)
        {
            if (tokens[idx].Kind == TokenKind.Symbol && tokens[idx].Text == "["
                && tokens[idx + 1].Kind == TokenKind.StringLiteral
                && tokens[idx + 2].Kind == TokenKind.Symbol && tokens[idx + 2].Text == "]"
                && tokens[idx + 3].Kind == TokenKind.Symbol && tokens[idx + 3].Text == "=")
            {
                var key = tokens[idx + 1].Text;
                var keyLine = tokens[idx].Line;
                var sb = new StringBuilder();
                var k = idx + 4;
                var expectString = true;
                var hadString = false;

                while (k < count)
                {
                    var tok = tokens[k];
                    if (expectString && tok.Kind == TokenKind.StringLiteral)
                    {
                        sb.Append(tok.Text);
                        expectString = false;
                        hadString = true;
                        k++;
                    }
                    else if (!expectString && tok.Kind == TokenKind.Symbol && tok.Text == "+")
                    {
                        expectString = true;
                        k++;
                    }
                    else
                    {
                        break;
                    }
                }

                if (hadString)
                {
                    if (entries.TryGetValue(key, out var existing))
                    {
                        duplicates.Add(new DuplicateKeyInfo(key, existing.Line, keyLine));
                    }
                    entries[key] = new ParsedEntry(key, sb.ToString(), keyLine);
                    idx = k;
                    continue;
                }
            }
            idx++;
        }

        return new ParsedDictionary(entries, duplicates);
    }

    private static List<LexToken> LexCSharpTokens(string src)
    {
        var tokens = new List<LexToken>();
        var i = 0;
        var n = src.Length;
        var line = 1;

        while (i < n)
        {
            var ch = src[i];
            if (ch == '\n')
            {
                line++;
                i++;
                continue;
            }
            if (char.IsWhiteSpace(ch))
            {
                i++;
                continue;
            }
            if (ch == '/' && i + 1 < n && src[i + 1] == '/')
            {
                var nl = src.IndexOf('\n', i);
                i = nl == -1 ? n : nl;
                continue;
            }
            if (ch == '/' && i + 1 < n && src[i + 1] == '*')
            {
                var end = src.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end == -1) break;
                for (var p = i; p < end + 2; p++)
                    if (src[p] == '\n') line++;
                i = end + 2;
                continue;
            }
            if (ch == '@' && i + 1 < n && src[i + 1] == '"')
            {
                var startLine = line;
                var j = i + 2;
                var sb = new StringBuilder();
                while (j < n)
                {
                    var c = src[j];
                    if (c == '\n') line++;
                    if (c == '"')
                    {
                        if (j + 1 < n && src[j + 1] == '"')
                        {
                            sb.Append('"');
                            j += 2;
                            continue;
                        }
                        j++;
                        break;
                    }
                    sb.Append(c);
                    j++;
                }
                tokens.Add(new LexToken(TokenKind.StringLiteral, sb.ToString(), startLine));
                i = j;
                continue;
            }
            if (ch == '\'')
            {
                var startLine = line;
                var j = i + 1;
                while (j < n)
                {
                    var c = src[j];
                    if (c == '\n') line++;
                    if (c == '\\' && j + 1 < n)
                    {
                        j += 2;
                        continue;
                    }
                    j++;
                    if (c == '\'') break;
                }
                tokens.Add(new LexToken(TokenKind.Other, "'", startLine));
                i = j;
                continue;
            }
            if (ch == '"')
            {
                var startLine = line;
                var j = i + 1;
                var sb = new StringBuilder();
                while (j < n)
                {
                    var c = src[j];
                    if (c == '\n') line++;
                    if (c == '\\' && j + 1 < n)
                    {
                        var nxt = src[j + 1];
                        switch (nxt)
                        {
                            case 'n': sb.Append('\n'); j += 2; continue;
                            case 'r': sb.Append('\r'); j += 2; continue;
                            case 't': sb.Append('\t'); j += 2; continue;
                            case '\\': sb.Append('\\'); j += 2; continue;
                            case '"': sb.Append('"'); j += 2; continue;
                            case '\'': sb.Append('\''); j += 2; continue;
                            case '0': sb.Append('\0'); j += 2; continue;
                            case 'a': sb.Append('\a'); j += 2; continue;
                            case 'b': sb.Append('\b'); j += 2; continue;
                            case 'f': sb.Append('\f'); j += 2; continue;
                            case 'v': sb.Append('\v'); j += 2; continue;
                            case 'u' when j + 5 < n && int.TryParse(src.AsSpan(j + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var uc):
                                sb.Append((char)uc);
                                j += 6;
                                continue;
                            case 'x':
                            {
                                var hexLen = 0;
                                while (hexLen < 4 && j + 2 + hexLen < n && Uri.IsHexDigit(src[j + 2 + hexLen]))
                                    hexLen++;
                                if (hexLen > 0 && int.TryParse(src.AsSpan(j + 2, hexLen), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var xc))
                                {
                                    sb.Append((char)xc);
                                    j += 2 + hexLen;
                                    continue;
                                }
                                break;
                            }
                        }
                        sb.Append(nxt);
                        j += 2;
                        continue;
                    }
                    if (c == '"')
                    {
                        j++;
                        break;
                    }
                    sb.Append(c);
                    j++;
                }
                tokens.Add(new LexToken(TokenKind.StringLiteral, sb.ToString(), startLine));
                i = j;
                continue;
            }
            if (ch is '[' or ']' or '=' or ',' or ';' or '+')
            {
                tokens.Add(new LexToken(TokenKind.Symbol, ch.ToString(), line));
                i++;
                continue;
            }
            tokens.Add(new LexToken(TokenKind.Other, ch.ToString(), line));
            i++;
        }

        return tokens;
    }
}
