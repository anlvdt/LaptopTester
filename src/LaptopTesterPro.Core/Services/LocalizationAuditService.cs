using System.Text.RegularExpressions;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Utility class to detect key mismatches between XAML Resources and LocalizationService.
/// Feature: bilingual-localization
/// </summary>
public class LocalizationAuditService
{
    /// <summary>
    /// Result of a key sync audit between two localization systems.
    /// </summary>
    public record KeyMismatch(string Key, string MissingFrom);

    /// <summary>
    /// Result of a key convention audit.
    /// </summary>
    public record ConventionViolation(string Key, string System, string ExpectedPattern);

    /// <summary>
    /// Detect key mismatches between XAML and C# localization systems.
    /// Returns all keys present in one set but missing from the other.
    /// Keys are compared case-insensitively (XAML PascalCase vs C# lowercase).
    /// </summary>
    public static List<KeyMismatch> AuditKeySync(
        IEnumerable<string> xamlKeys,
        IEnumerable<string> csKeys)
    {
        var mismatches = new List<KeyMismatch>();

        var xamlSet = new HashSet<string>(
            xamlKeys.Select(k => k.ToLowerInvariant()),
            StringComparer.Ordinal);
        var csSet = new HashSet<string>(
            csKeys.Select(k => k.ToLowerInvariant()),
            StringComparer.Ordinal);

        // Keys in XAML but missing from C#
        foreach (var key in xamlSet)
        {
            if (!csSet.Contains(key))
                mismatches.Add(new KeyMismatch(key, "LocalizationService"));
        }

        // Keys in C# but missing from XAML
        foreach (var key in csSet)
        {
            if (!xamlSet.Contains(key))
                mismatches.Add(new KeyMismatch(key, "XAML"));
        }

        return mismatches;
    }

    /// <summary>
    /// Audit key convention compliance for a given system.
    /// XAML: PascalCase dot notation (e.g., Nav.Home)
    /// C#: lowercase dot notation (e.g., nav.home)
    /// </summary>
    public static List<ConventionViolation> AuditConvention(
        IEnumerable<string> keys,
        string system)
    {
        var violations = new List<ConventionViolation>();

        Regex pattern;
        string patternDesc;

        if (system.Equals("xaml", StringComparison.OrdinalIgnoreCase))
        {
            // PascalCase dot notation: each segment starts with uppercase
            pattern = new Regex(@"^[A-Z][a-zA-Z0-9]*(\.[A-Z][a-zA-Z0-9]*)*$");
            patternDesc = "PascalCase dot notation (e.g., Nav.Home)";
        }
        else
        {
            // lowercase dot notation: each segment starts with lowercase
            pattern = new Regex(@"^[a-z][a-zA-Z0-9]*(\.[a-z][a-zA-Z0-9]*)*$");
            patternDesc = "lowercase dot notation (e.g., nav.home)";
        }

        foreach (var key in keys)
        {
            if (!pattern.IsMatch(key))
                violations.Add(new ConventionViolation(key, system, patternDesc));
        }

        return violations;
    }
}
