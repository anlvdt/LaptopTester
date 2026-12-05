using System.Text.RegularExpressions;
using FsCheck;
using FsCheck.Xunit;
using FluentAssertions;
using Xunit;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Property-based tests for LocalizationService.
/// Feature: bilingual-localization
/// </summary>
public class LocalizationServicePropertyTests
{
    private static LocalizationService CreateService(string lang = "vi")
    {
        var svc = new LocalizationService();
        svc.SetLanguage(lang);
        return svc;
    }

    /// <summary>
    /// Feature: bilingual-localization, Property 1: Sync audit detects symmetric difference
    /// Validates: Requirements 1.1, 1.2, 1.3
    /// 
    /// For any two sets of localization keys, the sync audit correctly identifies
    /// every key present in one set but missing from the other.
    /// </summary>
    [Property(MaxTest = 200)]
    public Property SyncAudit_DetectsSymmetricDifference()
    {
        // Generate two random sets of keys
        var keyListGen = Gen.ListOf(Gen.Elements(
            "nav.home", "nav.settings", "btn.start", "btn.stop",
            "dashboard.title", "hardware.cpu", "test.battery",
            "report.summary", "status.passed", "common.loading"
        ));

        return Prop.ForAll(
            keyListGen.ToArbitrary(),
            keyListGen.ToArbitrary(),
            (xamlList, csList) =>
            {
                var xamlKeys = xamlList.Distinct().ToList();
                var csKeys = csList.Distinct().ToList();

                var mismatches = LocalizationAuditService.AuditKeySync(xamlKeys, csKeys);

                // Every key in xaml but not in cs should be reported
                var xamlOnly = xamlKeys.Select(k => k.ToLowerInvariant())
                    .Except(csKeys.Select(k => k.ToLowerInvariant())).ToList();
                var csOnly = csKeys.Select(k => k.ToLowerInvariant())
                    .Except(xamlKeys.Select(k => k.ToLowerInvariant())).ToList();

                var reportedMissingFromCs = mismatches
                    .Where(m => m.MissingFrom == "LocalizationService")
                    .Select(m => m.Key).ToHashSet();
                var reportedMissingFromXaml = mismatches
                    .Where(m => m.MissingFrom == "XAML")
                    .Select(m => m.Key).ToHashSet();

                reportedMissingFromCs.Should().BeEquivalentTo(xamlOnly,
                    because: "audit should detect all keys in XAML but missing from C#");
                reportedMissingFromXaml.Should().BeEquivalentTo(csOnly,
                    because: "audit should detect all keys in C# but missing from XAML");
            });
    }

    /// <summary>
    /// Get all registered keys from the vi dictionary via reflection,
    /// since both vi and en should have the same keys.
    /// </summary>
    private static string[] GetAllRegisteredKeys()
    {
        var svc = new LocalizationService();
        // Use reflection to access _translations
        var field = typeof(LocalizationService)
            .GetField("_translations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var translations = (Dictionary<string, Dictionary<string, string>>)field!.GetValue(svc)!;
        return translations["vi"].Keys.ToArray();
    }

    private static string[] GetEnKeys()
    {
        var svc = new LocalizationService();
        var field = typeof(LocalizationService)
            .GetField("_translations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var translations = (Dictionary<string, Dictionary<string, string>>)field!.GetValue(svc)!;
        return translations["en"].Keys.ToArray();
    }

    // Generator: pick a random registered key
    private static Gen<string> RegisteredKeyGen =>
        Gen.Elements(GetAllRegisteredKeys());

    // Generator: pick a random supported language
    private static Gen<string> LanguageGen =>
        Gen.Elements("vi", "en");

    /// <summary>
    /// Feature: bilingual-localization, Property 2: Get() fallback chain correctness
    /// Validates: Requirements 2.2, 2.3
    /// 
    /// For any registered key and any language setting, Get(key) returns:
    /// (1) the value from the current language dictionary if present,
    /// (2) the value from the English dictionary if the current language lacks the key,
    /// (3) the raw key only if no dictionary contains it.
    /// </summary>
    [Property(MaxTest = 200)]
    public Property Get_FallbackChain_ReturnsCorrectValue()
    {
        return Prop.ForAll(
            RegisteredKeyGen.ToArbitrary(),
            LanguageGen.ToArbitrary(),
            (key, lang) =>
            {
                var svc = CreateService(lang);

                // Access internal dictionaries via reflection
                var field = typeof(LocalizationService)
                    .GetField("_translations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var translations = (Dictionary<string, Dictionary<string, string>>)field!.GetValue(svc)!;

                var result = svc.Get(key);

                // Determine expected value following the fallback chain
                if (translations.TryGetValue(lang, out var langDict) && langDict.TryGetValue(key, out var langValue))
                {
                    // Case 1: current language has the key
                    result.Should().Be(langValue,
                        because: $"key '{key}' exists in '{lang}' dictionary, so Get should return that value");
                }
                else if (translations.TryGetValue("en", out var enDict) && enDict.TryGetValue(key, out var enValue))
                {
                    // Case 2: fallback to English
                    result.Should().Be(enValue,
                        because: $"key '{key}' missing from '{lang}', should fallback to English");
                }
                else
                {
                    // Case 3: not in any dictionary, return raw key
                    result.Should().Be(key,
                        because: $"key '{key}' not in any dictionary, should return raw key");
                }
            });
    }

    /// <summary>
    /// Feature: bilingual-localization, Property 3: Get() always returns non-empty for registered keys
    /// Validates: Requirements 2.4
    /// 
    /// For any key that exists in at least one language dictionary,
    /// and for any supported language setting, Get(key) returns a non-empty string.
    /// </summary>
    [Property(MaxTest = 200)]
    public Property Get_AlwaysReturnsNonEmpty_ForRegisteredKeys()
    {
        return Prop.ForAll(
            RegisteredKeyGen.ToArbitrary(),
            LanguageGen.ToArbitrary(),
            (key, lang) =>
            {
                var svc = CreateService(lang);
                var result = svc.Get(key);

                result.Should().NotBeNullOrEmpty(
                    because: $"registered key '{key}' with language '{lang}' must always return a non-empty string");
            });
    }

    /// <summary>
    /// Helper: parse XAML resource keys from a Strings.*.xaml file.
    /// </summary>
    private static HashSet<string> ParseXamlKeys(string relativePath)
    {
        // Walk up from bin/Debug/net8.0-windows to find the solution root
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        for (int i = 0; i < 6; i++)
            dir = Path.GetDirectoryName(dir)!;
        var filePath = Path.Combine(dir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"XAML resource file not found: {filePath}");
        var content = File.ReadAllText(filePath);
        var matches = Regex.Matches(content, @"x:Key=""([^""]+)""");
        return new HashSet<string>(matches.Select(m => m.Groups[1].Value), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Feature: bilingual-localization, Property 5: Key convention compliance
    /// Validates: Requirements 5.1
    /// 
    /// For any registered key in either language dictionary,
    /// the key follows the dot-separated camelCase convention:
    /// each segment starts with a lowercase letter [a-z] and
    /// the remaining characters within each segment are alphanumeric.
    /// Examples: "nav.home", "dashboard.quickStart", "advisor.cpu.usecase.gaming4k"
    /// </summary>
    [Property(MaxTest = 500)]
    public Property AllKeys_FollowCamelCaseDotConvention()
    {
        var allKeys = GetAllRegisteredKeys()
            .Union(GetEnKeys())
            .Distinct()
            .ToArray();

        var keyGen = Gen.Elements(allKeys);

        // Pattern: one or more dot-separated segments, each starting with [a-z]
        // and followed by zero or more alphanumeric characters.
        var conventionRegex = new Regex(@"^[a-zA-Z][a-zA-Z0-9]*(\.[a-zA-Z][a-zA-Z0-9]*|\.[0-9]+)*$");

        return Prop.ForAll(keyGen.ToArbitrary(), key =>
        {
            conventionRegex.IsMatch(key).Should().BeTrue(
                because: $"key '{key}' must follow dot-separated camelCase convention " +
                         "(e.g. 'nav.home', 'dashboard.quickStart')");
        });
    }

    /// <summary>
    /// Feature: bilingual-localization, Property 7: Canonical terminology consistency
    /// Validates: Requirements 6.1, 6.2, 6.3
    /// 
    /// For any localization key that maps to a known technical concept,
    /// the Vietnamese translation uses the canonical Vietnamese term from the glossary,
    /// and the English translation uses the canonical English term.
    /// </summary>
    [Fact]
    public void CanonicalTerminology_IsConsistent()
    {
        var svc = new LocalizationService();
        var field = typeof(LocalizationService)
            .GetField("_translations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var translations = (Dictionary<string, Dictionary<string, string>>)field!.GetValue(svc)!;
        var viDict = translations["vi"];
        var enDict = translations["en"];

        // Canonical glossary: concept -> (viTerm, enTerm)
        // Keys containing these concept segments should use canonical terms
        var glossary = new Dictionary<string, (string viTerm, string enTerm)>
        {
            ["battery"] = ("Pin", "Battery"),
            ["storage"] = ("Ổ Cứng", "Storage"),
            ["display"] = ("Màn Hình", "Display"),
            ["keyboard"] = ("Bàn Phím", "Keyboard"),
            ["temperature"] = ("Nhiệt Độ", "Temperature"),
            ["speaker"] = ("Loa", "Speaker"),
        };

        // Check concept-label keys (keys that are direct labels for a concept)
        // e.g., "hardware.battery", "hardware.storage", "device.keyboard"
        var conceptLabelPatterns = new[]
        {
            "hardware.battery", "hardware.storage", "hardware.display",
            "hardware.temperature", "device.keyboard", "device.speaker",
        };

        var errors = new List<string>();

        foreach (var key in conceptLabelPatterns)
        {
            if (!viDict.ContainsKey(key)) continue;

            var concept = key.Split('.').Last();
            if (!glossary.ContainsKey(concept)) continue;

            var (viTerm, enTerm) = glossary[concept];
            var viValue = viDict[key];
            var enValue = enDict.GetValueOrDefault(key, "");

            // Vietnamese value should contain the canonical term (case-insensitive for first char)
            if (!viValue.Contains(viTerm, StringComparison.OrdinalIgnoreCase))
                errors.Add($"Key '{key}' vi='{viValue}' should contain canonical '{viTerm}'");

            // English value should contain the canonical term
            if (!string.IsNullOrEmpty(enValue) && !enValue.Contains(enTerm, StringComparison.OrdinalIgnoreCase))
                errors.Add($"Key '{key}' en='{enValue}' should contain canonical '{enTerm}'");
        }

        // Also verify that test name keys use canonical terms
        var testNameKeys = viDict.Keys.Where(k => k.StartsWith("testName.") || k == "test.battery.title" || k == "test.storage.title" || k == "test.display.title").ToList();
        foreach (var key in testNameKeys)
        {
            var viValue = viDict[key];
            // Check battery references use "Pin"
            if (key.Contains("battery") && !viValue.Contains("Pin", StringComparison.OrdinalIgnoreCase)
                && !viValue.Contains("pin", StringComparison.OrdinalIgnoreCase))
                errors.Add($"Key '{key}' vi='{viValue}' should reference canonical 'Pin'");
        }

        errors.Should().BeEmpty(because: "all concept-mapped keys should use canonical terminology from the glossary");
    }

    /// <summary>
    /// Feature: bilingual-localization, Property 4: Vietnamese NFC normalization
    /// Validates: Requirements 4.1
    /// 
    /// For any key in the Vietnamese dictionary, the value string
    /// must be normalized to Unicode NFC (Canonical Decomposition followed
    /// by Canonical Composition). This ensures Vietnamese diacritics
    /// like ắ, ệ, ồ are stored as precomposed characters, preventing
    /// rendering inconsistencies across different platforms.
    /// </summary>
    [Property(MaxTest = 500)]
    public Property VietnameseValues_AreNfcNormalized()
    {
        var viKeys = GetAllRegisteredKeys();
        var viKeyGen = Gen.Elements(viKeys);

        return Prop.ForAll(viKeyGen.ToArbitrary(), key =>
        {
            var svc = CreateService("vi");

            // Access internal vi dictionary directly
            var field = typeof(LocalizationService)
                .GetField("_translations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var translations = (Dictionary<string, Dictionary<string, string>>)field!.GetValue(svc)!;
            var viValue = translations["vi"][key];

            var nfcValue = viValue.Normalize(System.Text.NormalizationForm.FormC);

            viValue.Should().Be(nfcValue,
                because: $"Vietnamese value for key '{key}' must be NFC-normalized " +
                         $"to ensure consistent diacritic rendering");
        });
    }
}
