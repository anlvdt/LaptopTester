using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit
/// Security scanning: hardcoded credentials, HTTP endpoints, plaintext license keys.
/// Requirements: 7.1, 7.2, 7.3
/// </summary>
public class SecurityAuditTests
{
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();

    private static IEnumerable<string> GetAllSourceFiles()
    {
        var coreFiles = AuditHelper.GetCSharpFiles(Path.Combine(SourceRoot, "LaptopTesterPro.Core"));
        var uiFiles = AuditHelper.GetCSharpFiles(Path.Combine(SourceRoot, "LaptopTesterPro.UI"));
        return coreFiles.Concat(uiFiles);
    }

    /// <summary>
    /// Scan for hardcoded API keys and Firebase credentials in source files.
    /// Requirements: 7.1
    /// </summary>
    [Fact]
    public void SourceFiles_ShouldNotContainHardcodedApiKeys()
    {
        var allFiles = GetAllSourceFiles();

        // Patterns for common API key / credential formats
        var patterns = new[]
        {
            @"AIza[0-9A-Za-z\-_]{35}",                    // Firebase API key
            @"firebase[a-zA-Z]*\s*[:=]\s*""[^""]{10,}""", // Firebase config
            @"api[_-]?key\s*[:=]\s*""[^""]{10,}""",       // Generic API key assignment
            @"secret\s*[:=]\s*""[^""]{10,}""",             // Secret assignment
            @"password\s*[:=]\s*""[^""]{3,}""",            // Hardcoded password
        };

        var findings = new List<string>();
        foreach (var pattern in patterns)
        {
            var matches = AuditHelper.ScanFilesForPattern(allFiles, pattern);
            foreach (var (file, line, content) in matches)
            {
                // Skip test files, comments, and known safe patterns
                if (file.Contains("Tests") || content.TrimStart().StartsWith("//"))
                    continue;
                findings.Add($"{Path.GetFileName(file)}:{line} - {content[..Math.Min(80, content.Length)]}");
            }
        }

        // Ratchet: zero tolerance for new hardcoded credentials
        const int knownBaselineCount = 0;
        findings.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New hardcoded credentials detected (baseline: {knownBaselineCount}): " +
            $"{string.Join("; ", findings.Take(10))}");
    }

    /// <summary>
    /// Scan for HTTP (non-HTTPS) endpoints in source files.
    /// Requirements: 7.2
    /// </summary>
    [Fact]
    public void SourceFiles_ShouldUseHttpsEndpoints()
    {
        var allFiles = GetAllSourceFiles();

        // Match http:// but not https:// and not http://localhost, http://127.0.0.1, xmlns, or w3.org
        var matches = AuditHelper.ScanFilesForPattern(allFiles, @"http://(?!localhost|127\.0\.0\.1|schemas\.|www\.w3\.org|speedtest\.|ipv4\.download\.|proof\.ovh)");

        var findings = matches
            .Where(m => !m.File.Contains("Tests") && !m.Content.TrimStart().StartsWith("//"))
            .Select(m => $"{Path.GetFileName(m.File)}:{m.Line} - {m.Content[..Math.Min(80, m.Content.Length)]}")
            .ToList();

        // Ratchet: zero tolerance for new non-HTTPS endpoints
        const int knownBaselineCount = 0;
        findings.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New non-HTTPS endpoints detected (baseline: {knownBaselineCount}): " +
            $"{string.Join("; ", findings.Take(10))}");
    }

    /// <summary>
    /// Scan for plaintext license key storage patterns.
    /// Requirements: 7.3
    /// </summary>
    [Fact]
    public void SourceFiles_ShouldNotStoreLicenseKeysInPlaintext()
    {
        var allFiles = GetAllSourceFiles();

        var patterns = new[]
        {
            @"licenseKey\s*=\s*""[A-Z0-9\-]{10,}""",  // Hardcoded license key
            @"File\.WriteAllText.*license",             // Writing license to file
            @"Registry\.SetValue.*license",             // Writing license to registry
        };

        var findings = new List<string>();
        foreach (var pattern in patterns)
        {
            var matches = AuditHelper.ScanFilesForPattern(allFiles, pattern);
            foreach (var (file, line, content) in matches)
            {
                if (file.Contains("Tests") || content.TrimStart().StartsWith("//"))
                    continue;
                findings.Add($"{Path.GetFileName(file)}:{line} - {content[..Math.Min(80, content.Length)]}");
            }
        }

        // Ratchet: zero tolerance for new plaintext license storage
        const int knownBaselineCount = 0;
        findings.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New plaintext license storage detected (baseline: {knownBaselineCount}): " +
            $"{string.Join("; ", findings.Take(10))}");
    }
}
