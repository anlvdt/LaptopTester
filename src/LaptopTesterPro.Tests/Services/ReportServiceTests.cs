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
            html.Should().NotContain($"color: {VerdictBands.ReportColorBad};");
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
        var decoded = System.Net.WebUtility.HtmlDecode(html);
        decoded.Should().Contain($"LaptopTester by {OfficialSources.AuthorName}");
        html.Should().Contain(OfficialSources.GitHubUrl);
    }

    [Fact]
    public async Task ExportToHtmlBWAsync_UsesGrayscaleColorsAndBranding()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-report-bw-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var sut = new ReportService(loc);
            var report = CreateSampleReport();

            var htmlPath = await sut.ExportToHtmlBWAsync(report, Path.Combine(tempDir, "report-bw.html"));
            var html = await File.ReadAllTextAsync(htmlPath);

            var decoded = System.Net.WebUtility.HtmlDecode(html);
            html.Should().Contain("@media print");
            html.Should().Contain("#000000");
            html.Should().NotContain("#059669");
            html.Should().NotContain("#dc2626");
            html.Should().NotContain("#d97706");
            decoded.Should().Contain($"LaptopTester by {OfficialSources.AuthorName}");
            html.Should().Contain(OfficialSources.GitHubUrl);
            html.Should().Contain(OfficialSources.FacebookUrl);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task ExportToPdfAndPdfBW_CreateValidNonEmptyPdfs()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-pdf-bw-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var sut = new ReportService(loc);
            var report = CreateSampleReport();

            var pdfPath = await sut.ExportToPdfAsync(report, Path.Combine(tempDir, "report.pdf"));
            var bwPdfPath = await sut.ExportToPdfBWAsync(report, Path.Combine(tempDir, "report-bw.pdf"));

            var pdfBytes = await File.ReadAllBytesAsync(pdfPath);
            var bwBytes = await File.ReadAllBytesAsync(bwPdfPath);

            pdfBytes.Length.Should().BeGreaterThan(500);
            bwBytes.Length.Should().BeGreaterThan(500);
            System.Text.Encoding.ASCII.GetString(bwBytes, 0, 5).Should().Be("%PDF-");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task ExportToJsonAsync_IncludesGeneratorAttributionMetadata()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-json-meta-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var sut = new ReportService(loc);
            var report = CreateSampleReport();

            var jsonPath = await sut.ExportToJsonAsync(report, Path.Combine(tempDir, "report.json"));
            var json = await File.ReadAllTextAsync(jsonPath);

            using var doc = JsonDocument.Parse(json);
            var gen = doc.RootElement.GetProperty("generator");
            gen.GetProperty("name").GetString().Should().Be("LaptopTester");
            gen.GetProperty("version").GetString().Should().Be(OfficialSources.AppVersion);
            gen.GetProperty("author").GetString().Should().Be(OfficialSources.AuthorDisplay);
            gen.GetProperty("url").GetString().Should().Be(OfficialSources.GitHubUrl);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task ExportStressTestHtmlAndBwHtml_RespectEnglishAndGrayscale()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-stress-i18n-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var sut = new ReportService(loc);

            var stress = new StressTestResultDto
            {
                StartTime = DateTime.UtcNow.AddMinutes(-15),
                LastUpdateTime = DateTime.UtcNow,
                ElapsedSeconds = 900,
                StartChargePercent = 100,
                CurrentChargePercent = 82,
                DrainedPercent = 18,
                AverageWattage = 14.5,
                CurrentWattage = 13.8,
                EstimatedTotalRuntimeMinutes = 300,
                EstimatedRemainingMinutes = 246,
                CurrentTask = "Stress Test",
                IsCompleted = true,
                LogEntries = new List<StressTestLogDto>
                {
                    new() { Time = DateTime.UtcNow.AddMinutes(-10), ChargePercent = 94, Wattage = 15.0, Task = "CPU Load" },
                    new() { Time = DateTime.UtcNow, ChargePercent = 82, Wattage = 13.8, Task = "CPU Load" }
                }
            };

            var htmlPath = await sut.ExportStressTestHtmlAsync(stress, Path.Combine(tempDir, "stress.html"));
            var bwPath = await sut.ExportStressTestHtmlBWAsync(stress, Path.Combine(tempDir, "stress-bw.html"));
            var html = await File.ReadAllTextAsync(htmlPath);
            var bwHtml = await File.ReadAllTextAsync(bwPath);

            var decoded = System.Net.WebUtility.HtmlDecode(html);
            html.Should().Contain("<html lang=\"en\">");
            html.Should().Contain("Battery Stress Test Report");
            html.Should().NotContain("Báo Cáo Stress Test Pin");
            decoded.Should().Contain($"LaptopTester by {OfficialSources.AuthorName}");
            html.Should().Contain(OfficialSources.GitHubUrl);

            bwHtml.Should().Contain("@media print");
            bwHtml.Should().Contain("#000000");
            bwHtml.Should().NotContain("#059669");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task EmbeddedLatoFontFallback_RegistersLatoAndGeneratesPdfWithoutDiskLatoFolder()
    {
        using var resourceStream = typeof(ReportService).Assembly.GetManifestResourceStream("Lato-Regular.ttf");
        resourceStream.Should().NotBeNull("Lato-Regular.ttf must be embedded in Core assembly for standalone WinPE PDF export");

        ReportService.RegisterBundledFonts(allowDiskScan: false).Should().BeTrue();
        ReportService.PdfFontFamily.Should().Be("Lato");

        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-pdf-embedded-font-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var sut = new ReportService(loc);
            var report = CreateSampleReport();

            var pdfPath = await sut.ExportToPdfAsync(report, Path.Combine(tempDir, "report-embedded.pdf"));
            var pdfBytes = await File.ReadAllBytesAsync(pdfPath);

            pdfBytes.Length.Should().BeGreaterThan(500);
            System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5).Should().Be("%PDF-");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
