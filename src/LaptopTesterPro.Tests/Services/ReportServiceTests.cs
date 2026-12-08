using System.Text.Json;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class ReportServiceTests
{
    private static FullTestReport CreateSampleReport() => new(
        GeneratedAt: new DateTime(2026, 6, 1, 10, 30, 0),
        System: new SystemInfo("Lenovo", "ThinkPad T14", "PF998877", "1.0", "Windows 11 Pro"),
        TestResults: new List<TestResult>
        {
            new("Hardware", TestStatus.Passed, "OK", null, DateTime.UtcNow.AddSeconds(-1), DateTime.UtcNow),
            new("Battery", TestStatus.Warning, "75% health", null, DateTime.UtcNow.AddSeconds(-2), DateTime.UtcNow),
            new("Speaker", TestStatus.Skipped, "Skipped", null, null, null)
        },
        TotalTests: 3,
        PassedTests: 1,
        FailedTests: 0,
        WarningTests: 1);

    [Fact]
    public async Task ExportToHtmlAndJson_CreateValidMaskedOutputsWhenRequested()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-report-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var sut = new ReportService(loc);
            var report = CreateSampleReport();

            var htmlPath = await sut.ExportToHtmlAsync(report, Path.Combine(tempDir, "report.html"), maskSensitiveData: true);
            var jsonPath = await sut.ExportToJsonAsync(report, Path.Combine(tempDir, "report.json"), maskSensitiveData: true);

            var html = await File.ReadAllTextAsync(htmlPath);
            var json = await File.ReadAllTextAsync(jsonPath);

            html.Should().Contain("ThinkPad T14").And.NotContain("PF998877");
            using var doc = JsonDocument.Parse(json);
            doc.RootElement.GetProperty("system").GetProperty("serialNumber").GetString()
                .Should().NotBe("PF998877");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task GenerateQuickReportHtmlAsync_EmptyResultsColorsInsufficientAndRespectsEnglish()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-quick-empty-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var sut = new ReportService(loc);

            var emptySession = new QuickTestSession
            {
                Score = 0,
                Verdict = "evaluation.verdictInsufficientData",
                Results = new List<QuickTestResultItem>()
            };

            var outPath = await sut.GenerateQuickReportHtmlAsync(emptySession, Path.Combine(tempDir, "quick-empty.html"));
            var html = await File.ReadAllTextAsync(outPath);

            html.Should().Contain("<html lang=\"en\">");
            html.Should().Contain(VerdictBands.ColorInsufficient);
            html.Should().NotContain($"color: {VerdictBands.ColorBad};");
            html.Should().Contain("EVALUATION SCORE");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void GenerateBuyerSummaryHtml_UsesEnglishTextWhenLanguageIsEn()
    {
        var loc = new LocalizationService();
        loc.SetLanguage("en");
        var sut = new ReportService(loc);

        var report = new FullTestReport(
            DateTime.UtcNow,
            new SystemInfo("Dell", "XPS 13", "SN123456", "1.0", "Win11"),
            new List<TestResult>
            {
                new("Hardware", TestStatus.Passed, "OK", null, null, null),
                new("Storage", TestStatus.Passed, "OK", null, null, null),
                new("Battery", TestStatus.Passed, "OK", null, null, null),
                new("Display", TestStatus.Passed, "OK", null, null, null),
                new("Keyboard", TestStatus.Passed, "OK", null, null, null)
            },
            TotalTests: 5, PassedTests: 5, FailedTests: 0, WarningTests: 0);

        var html = sut.GenerateBuyerSummaryHtml(report);

        html.Should().Contain("<html lang=\"en\">");
        html.Should().Contain("Buyer Summary");
        html.Should().Contain("Device Information");
        html.Should().Contain("Good — all tested items passed");
    }
}
