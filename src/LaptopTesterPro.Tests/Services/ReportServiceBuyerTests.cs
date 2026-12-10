using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class ReportServiceBuyerTests
{
    private static FullTestReport BuildReport(int passed, int warning, int failed, string serial = "SN-ABCDEF123456")
    {
        var results = new List<TestResult>();
        for (var i = 0; i < passed; i++)
            results.Add(new TestResult($"Pass{i}", TestStatus.Passed, "ok", null, null, null));
        for (var i = 0; i < warning; i++)
            results.Add(new TestResult($"Warn{i}", TestStatus.Warning, "check", null, null, null));
        for (var i = 0; i < failed; i++)
            results.Add(new TestResult($"Fail{i}", TestStatus.Failed, "bad", null, null, null));

        var system = new SystemInfo("Dell", "Latitude 7420", serial, "1.2.3", "Windows 11");
        return new FullTestReport(DateTime.Now, system, results, passed + warning + failed, passed, failed, warning);
    }

    [Fact]
    public void BuyerVerdict_AllPassed_IsGreen()
    {
        var (text, color) = ReportService.BuyerVerdict(BuildReport(5, 0, 0));
        color.Should().Be(VerdictBands.ColorGood);
        text.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void BuyerVerdict_HasWarning_IsAmber()
    {
        ReportService.BuyerVerdict(BuildReport(4, 1, 0)).Color.Should().Be(VerdictBands.ColorFair);
    }

    [Fact]
    public void BuyerVerdict_NonCriticalFailure_IsAmber()
    {
        ReportService.BuyerVerdict(BuildReport(3, 1, 1)).Color.Should().Be(VerdictBands.ColorFair);
    }

    [Fact]
    public void BuyerVerdict_CriticalFailure_IsRed()
    {
        var report = BuildReport(3, 0, 0);
        report.TestResults.Add(new TestResult("Storage", TestStatus.Failed, "bad", null, null, null));
        var updated = report with
        {
            TotalTests = report.TotalTests + 1,
            FailedTests = 1
        };
        ReportService.BuyerVerdict(updated).Color.Should().Be(VerdictBands.ColorBad);
    }

    [Fact]
    public void BuyerVerdict_FailedBattery_IsFairNotRed()
    {
        var report = BuildReport(3, 0, 0);
        report.TestResults.Add(new TestResult("Battery", TestStatus.Failed, "0% · 6.7V", null, null, null));
        var updated = report with
        {
            TotalTests = report.TotalTests + 1,
            FailedTests = 1
        };
        var verdict = ReportService.BuyerVerdict(updated, isEnglish: true);
        verdict.Color.Should().Be(VerdictBands.ColorFair);
        verdict.Text.Should().Contain("battery");
    }

    [Fact]
    public void BuyerVerdict_NoTests_IsNeutral()
    {
        ReportService.BuyerVerdict(BuildReport(0, 0, 0)).Color.Should().Be("#6B7280");
    }

    [Fact]
    public void GenerateBuyerSummaryHtml_MasksSerialAndShowsKeyInfo()
    {
        var sut = new ReportService(new LocalizationService());
        var report = BuildReport(4, 1, 0, serial: "SN-ABCDEF123456");

        var html = sut.GenerateBuyerSummaryHtml(report);

        html.Should().Contain("Latitude 7420");           // model shown
        html.Should().Contain("Dell");                     // manufacturer shown
        html.Should().NotContain("SN-ABCDEF123456");       // raw serial masked out
        html.Should().Contain("4/5");                       // passed/total summary
    }

    [Fact]
    public void BuyerSummary_pass_rate_excludes_unrun_and_skipped_items()
    {
        var sut = new ReportService(new LocalizationService());
        var report = BuildReport(4, 1, 0);
        for (var i = 0; i < 12; i++)
            report.TestResults.Add(new TestResult($"Skipped{i}", TestStatus.Skipped, "not run", null, null, null));
        report = report with { TotalTests = 17 };

        var html = sut.GenerateBuyerSummaryHtml(report);

        html.Should().Contain("4/5");
        html.Should().Contain("80%");
        html.Should().NotContain("4/17");
    }
}
