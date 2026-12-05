using System.Text.RegularExpressions;
using FsCheck;
using FsCheck.Xunit;
using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Property-based tests for keyboard localization keys.
/// Feature: keyboard-test-audit
/// </summary>
public class KeyboardLocalizationPropertyTests
{
    /// <summary>
    /// The 10 new keyboard keys added by the keyboard-test-audit spec.
    /// XAML uses PascalCase dot notation, LocalizationService uses lowercase dot notation.
    /// </summary>
    private static readonly string[] NewKeyboardXamlKeys = new[]
    {
        "Keyboard.FnLockTitle",
        "Keyboard.FnLockDesc",
        "Keyboard.NKey",
        "Keyboard.Held",
        "Keyboard.Response",
        "Keyboard.NKeyRollover",
        "Keyboard.ResponseTime",
        "Keyboard.FnLock",
        "Keyboard.FnLockOn",
        "Keyboard.FnLockOff"
    };

    private static readonly string[] NewKeyboardCsKeys = new[]
    {
        "keyboard.fnlocktitle",
        "keyboard.fnlockdesc",
        "keyboard.nkey",
        "keyboard.held",
        "keyboard.response",
        "keyboard.nkeyrollover",
        "keyboard.responsetime",
        "keyboard.fnlock",
        "keyboard.fnlockon",
        "keyboard.fnlockoff"
    };

    private static string FindSolutionRoot()
    {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        for (int i = 0; i < 6; i++)
            dir = Path.GetDirectoryName(dir)!;
        return dir;
    }

    private static HashSet<string> ParseXamlKeys(string relativePath)
    {
        var filePath = Path.Combine(FindSolutionRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"XAML resource file not found: {filePath}");
        var content = File.ReadAllText(filePath);
        var matches = Regex.Matches(content, @"x:Key=""([^""]+)""");
        return new HashSet<string>(matches.Select(m => m.Groups[1].Value), StringComparer.Ordinal);
    }

    private static Dictionary<string, string> GetCsDictionary(string lang)
    {
        var svc = new LocalizationService();
        var field = typeof(LocalizationService)
            .GetField("_translations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var translations = (Dictionary<string, Dictionary<string, string>>)field!.GetValue(svc)!;
        return translations[lang];
    }

    /// <summary>
    /// Feature: keyboard-test-audit, Property 1: New keyboard localization keys have both English and Vietnamese translations
    /// Validates: Requirements 1.6, 2.5
    ///
    /// For any newly added keyboard localization key in XAML_Resources,
    /// both Strings.en.xaml and Strings.vi.xaml SHALL contain a non-empty value for that key.
    /// </summary>
    [Property(MaxTest = 100)]
    public Property NewKeyboardKeys_HaveBothEnAndViTranslations()
    {
        var enXamlKeys = ParseXamlKeys("src/LaptopTesterPro.UI/Resources/Strings.en.xaml");
        var viXamlKeys = ParseXamlKeys("src/LaptopTesterPro.UI/Resources/Strings.vi.xaml");

        // Read actual values from XAML files to check non-empty
        var enContent = File.ReadAllText(
            Path.Combine(FindSolutionRoot(), "src", "LaptopTesterPro.UI", "Resources", "Strings.en.xaml"));
        var viContent = File.ReadAllText(
            Path.Combine(FindSolutionRoot(), "src", "LaptopTesterPro.UI", "Resources", "Strings.vi.xaml"));

        var enValues = ParseXamlKeyValues(enContent);
        var viValues = ParseXamlKeyValues(viContent);

        var keyGen = Gen.Elements(NewKeyboardXamlKeys);

        return Prop.ForAll(keyGen.ToArbitrary(), key =>
        {
            enXamlKeys.Should().Contain(key,
                because: $"Strings.en.xaml must contain keyboard key '{key}'");
            viXamlKeys.Should().Contain(key,
                because: $"Strings.vi.xaml must contain keyboard key '{key}'");

            enValues.Should().ContainKey(key);
            enValues[key].Should().NotBeNullOrWhiteSpace(
                because: $"English translation for '{key}' must be non-empty");

            viValues.Should().ContainKey(key);
            viValues[key].Should().NotBeNullOrWhiteSpace(
                because: $"Vietnamese translation for '{key}' must be non-empty");
        });
    }

    /// <summary>
    /// Feature: keyboard-test-audit, Property 2: New keyboard keys in LocalizationService are synchronized with XAML Resources
    /// Validates: Requirements 4.1, 4.2, 4.3
    ///
    /// For any newly added keyboard localization key in XAML_Resources (matching pattern Keyboard.*),
    /// a corresponding lowercase dot notation key SHALL exist in LocalizationService
    /// with non-empty values in both ["en"] and ["vi"] dictionaries.
    /// </summary>
    [Property(MaxTest = 100)]
    public Property NewKeyboardKeys_SynchronizedBetweenXamlAndLocalizationService()
    {
        var enCsDict = GetCsDictionary("en");
        var viCsDict = GetCsDictionary("vi");

        var keyGen = Gen.Elements(NewKeyboardXamlKeys);

        return Prop.ForAll(keyGen.ToArbitrary(), xamlKey =>
        {
            // Convert XAML PascalCase key to LocalizationService lowercase key
            var csKey = xamlKey.ToLowerInvariant();

            enCsDict.Should().ContainKey(csKey,
                because: $"LocalizationService en dictionary must contain '{csKey}' corresponding to XAML key '{xamlKey}'");
            enCsDict[csKey].Should().NotBeNullOrWhiteSpace(
                because: $"English value for LocalizationService key '{csKey}' must be non-empty");

            viCsDict.Should().ContainKey(csKey,
                because: $"LocalizationService vi dictionary must contain '{csKey}' corresponding to XAML key '{xamlKey}'");
            viCsDict[csKey].Should().NotBeNullOrWhiteSpace(
                because: $"Vietnamese value for LocalizationService key '{csKey}' must be non-empty");
        });
    }

    /// <summary>
    /// Parse XAML key-value pairs from file content.
    /// </summary>
    private static Dictionary<string, string> ParseXamlKeyValues(string content)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var matches = Regex.Matches(content, @"x:Key=""([^""]+)"">([^<]*)</system:String>");
        foreach (Match m in matches)
        {
            result[m.Groups[1].Value] = m.Groups[2].Value;
        }
        return result;
    }
}
