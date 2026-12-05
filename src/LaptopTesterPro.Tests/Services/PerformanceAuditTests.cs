using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Feature: codebase-audit
/// Performance scanning: blocking calls in ViewModels, DispatcherTimer intervals.
/// Requirements: 8.1, 8.3
/// </summary>
public class PerformanceAuditTests
{
    private static readonly string SourceRoot = AuditHelper.GetSourceRoot();

    private static IEnumerable<string> GetViewModelFiles()
    {
        var vmDir = Path.Combine(SourceRoot, "LaptopTesterPro.UI", "ViewModels");
        return AuditHelper.GetCSharpFiles(vmDir);
    }

    /// <summary>
    /// Scan ViewModel files for blocking calls: .Result, .Wait(), Thread.Sleep().
    /// Requirements: 8.1
    /// </summary>
    [Fact]
    public void ViewModelFiles_ShouldNotContainBlockingCalls()
    {
        var vmFiles = GetViewModelFiles();

        var patterns = new[]
        {
            @"\.Result\b",
            @"\.Wait\(\)",
            @"Thread\.Sleep\(",
        };

        var findings = new List<string>();
        foreach (var pattern in patterns)
        {
            var matches = AuditHelper.ScanFilesForPattern(vmFiles, pattern);
            foreach (var (file, line, content) in matches)
            {
                if (content.TrimStart().StartsWith("//"))
                    continue;
                // Exclude false positives: localization keys and string literals containing ".result" or ".Result"
                // e.g. L("connectivity.result.failed"), L("Report.Result"), TestStatus.Passed
                var trimmed = content.Trim();
                if (pattern == @"\.Result\b" && 
                    (trimmed.Contains(".result.") || trimmed.Contains("\"Report.Result\"") ||
                     trimmed.Contains(".UpdateResult(") || trimmed.Contains("TestResultsStore")))
                    continue;
                findings.Add($"{Path.GetFileName(file)}:{line} [{pattern}] - {content[..Math.Min(80, content.Length)]}");
            }
        }

        // Ratchet: prevent new blocking calls in ViewModels
        const int knownBaselineCount = 0; // Target: no blocking calls
        findings.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New blocking calls in ViewModels (baseline: {knownBaselineCount}): " +
            $"{string.Join("; ", findings.Take(15))}");
    }

    /// <summary>
    /// Scan for DispatcherTimer intervals less than 100ms across all source files.
    /// Requirements: 8.3
    /// </summary>
    [Fact]
    public void SourceFiles_ShouldNotHaveAggressiveTimerIntervals()
    {
        var coreFiles = AuditHelper.GetCSharpFiles(Path.Combine(SourceRoot, "LaptopTesterPro.Core"));
        var uiFiles = AuditHelper.GetCSharpFiles(Path.Combine(SourceRoot, "LaptopTesterPro.UI"));
        var allFiles = coreFiles.Concat(uiFiles);

        // Match DispatcherTimer or Timer interval assignments
        var patterns = new[]
        {
            @"TimeSpan\.FromMilliseconds\(\s*[1-9]\d?\s*\)",   // 1-99ms
            @"Interval\s*=\s*TimeSpan\.FromMilliseconds\(\s*[1-9]\d?\s*\)", // Interval = TimeSpan.FromMilliseconds(1-99)
        };

        var findings = new List<string>();
        foreach (var pattern in patterns)
        {
            var matches = AuditHelper.ScanFilesForPattern(allFiles, pattern);
            foreach (var (file, line, content) in matches)
            {
                if (content.TrimStart().StartsWith("//"))
                    continue;
                findings.Add($"{Path.GetFileName(file)}:{line} - {content[..Math.Min(80, content.Length)]}");
            }
        }

        // Ratchet: prevent new aggressive timer intervals
        const int knownBaselineCount = 0; // Target: no timers < 100ms
        findings.Count.Should().BeLessOrEqualTo(knownBaselineCount,
            $"New aggressive timer intervals <100ms (baseline: {knownBaselineCount}): " +
            $"{string.Join("; ", findings.Take(10))}");
    }
}
