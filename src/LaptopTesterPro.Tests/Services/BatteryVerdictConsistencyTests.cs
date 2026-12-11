using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// P1-01: the same laptop must get the same kind of verdict on every path.
/// A failed battery (replaceable part) is "Fair / consider", never "Do Not Buy";
/// a failed deal-breaker (Storage, Keyboard, Hardware, Anti-Fake) is always "Do Not Buy".
/// </summary>
public class BatteryVerdictConsistencyTests
{
    private static readonly string[] QuickTestIds =
        { "Hardware", "Storage", "Battery", "Display", "Keyboard", "Touchpad", "Speaker", "Microphone", "Camera" };

    private static Dictionary<string, string> Statuses(string failed) =>
        QuickTestIds.ToDictionary(id => id, id => id == failed ? "Failed" : "Passed", StringComparer.OrdinalIgnoreCase);

    private static FullTestReport Report(string failed) =>
        new(
            DateTime.UtcNow,
            new SystemInfo("HP", "EliteBook 820 G3", "SN123", "N75", "Windows 10"),
            QuickTestIds.Select(id => new TestResult(
                id, id == failed ? TestStatus.Failed : TestStatus.Passed, "x", null, null, null)).ToList(),
            TotalTests: QuickTestIds.Length,
            PassedTests: QuickTestIds.Length - 1,
            FailedTests: 1,
            WarningTests: 0);

    // Buyer checklist needs its own item set to reach sufficient completion.
    private static readonly string[] ChecklistIds =
        { "Battery", "Storage", "Display", "Keyboard", "WiFi", "Camera", "Touchpad", "Charger", "Stress" };

    private static FullTestReport ChecklistReport(string failed) =>
        new(
            DateTime.UtcNow,
            new SystemInfo("HP", "EliteBook 820 G3", "SN123", "N75", "Windows 10"),
            ChecklistIds.Select(id => new TestResult(
                id, id == failed ? TestStatus.Failed : TestStatus.Passed, "x", null, null, null)).ToList(),
            TotalTests: ChecklistIds.Length,
            PassedTests: ChecklistIds.Length - 1,
            FailedTests: 1,
            WarningTests: 0);

    private static TestSession Session(string failed, bool quickNames) =>
        new()
        {
            TotalTests = QuickTestIds.Length,
            PassedTests = QuickTestIds.Length - 1,
            FailedTests = 1,
            Results = QuickTestIds.Select(id => new TestResultItem
            {
                // Non-quick branch: localized-style names that are not TestPoints keys.
                TestName = quickNames ? id : $"{id} check",
                Status = id == failed ? "Failed" : "Passed",
                Details = "x"
            }).ToList()
        };

    [Theory]
    [InlineData("Battery")]
    [InlineData("testName.battery")]
    [InlineData("Battery Health")]
    [InlineData("Pin")]
    [InlineData("Tình trạng Pin")]
    public void BatteryNames_AreFixableMajor_NotDealBreakers(string name)
    {
        VerdictBands.IsCriticalTestName(name).Should().BeTrue("battery must still be tested");
        VerdictBands.IsFixableMajorTestName(name).Should().BeTrue();
        VerdictBands.IsDealBreakerTestName(name).Should().BeFalse();
    }

    [Theory]
    [InlineData("Storage")]
    [InlineData("Ổ Cứng")]
    [InlineData("Keyboard")]
    [InlineData("Bàn phím")]
    [InlineData("Hardware")]
    [InlineData("Anti-Fake")]
    public void DealBreakerNames_StayDealBreakers(string name)
    {
        VerdictBands.IsDealBreakerTestName(name).Should().BeTrue();
    }

    [Fact]
    public void FailedBattery_IsFairOnEveryPath()
    {
        // Quick Test / EvaluationService (raw score 85 → verdict capped to Fair)
        var eval = new EvaluationService().Evaluate(Statuses("Battery"));
        eval.TotalScore.Should().Be(85);
        eval.Verdict.Should().Be("evaluation.verdictFair");
        eval.VerdictColor.Should().Be(VerdictBands.ColorFair);

        // History: both mapper branches
        TestSessionReportMapper.ToQuickTestSession(Session("Battery", quickNames: true))
            .Verdict.Should().NotBe("evaluation.verdictDoNotBuy");
        TestSessionReportMapper.ToQuickTestSession(Session("Battery", quickNames: false))
            .Verdict.Should().NotBe("evaluation.verdictDoNotBuy");

        // Exported buyer summary
        ReportService.BuyerVerdict(Report("Battery")).Color.Should().Be(VerdictBands.ColorFair);

        // Buyer checklist
        new BuyerChecklistService().GenerateChecklist(ChecklistReport("Battery"))
            .Verdict.Should().Be("evaluation.verdictFair");
    }

    [Fact]
    public void FailedStorage_IsDoNotBuyOnEveryPath()
    {
        new EvaluationService().Evaluate(Statuses("Storage")).Verdict.Should().Be("evaluation.verdictDoNotBuy");
        TestSessionReportMapper.ToQuickTestSession(Session("Storage", quickNames: true))
            .Verdict.Should().Be("evaluation.verdictDoNotBuy");
        TestSessionReportMapper.ToQuickTestSession(Session("Storage", quickNames: false))
            .Verdict.Should().Be("evaluation.verdictDoNotBuy");
        ReportService.BuyerVerdict(Report("Storage")).Color.Should().Be(VerdictBands.ColorBad);
        new BuyerChecklistService().GenerateChecklist(ChecklistReport("Storage"))
            .Verdict.Should().Be("evaluation.verdictDoNotBuy");
    }

    [Fact]
    public void GuidedCheckExport_AbnormalBattery_MatchesOnScreenYellow()
    {
        // The exact P1-01 repro: GuidedCheck/ShopCheckout export of a 0%-on-AC battery.
        var abnormal = new BatteryInfo(44574, 44141, 0, 13, 99.0, "OK")
        {
            VoltageV = 6.7,
            IsOnAcPower = true,
            IsAbnormal = true
        };
        var session = new ShopCheckoutSession(
            SessionId: "p1-01",
            StartedAt: DateTime.UtcNow.AddSeconds(-30),
            CompletedAt: DateTime.UtcNow,
            Mode: ShopCheckoutMode.Buy,
            Note: "",
            Drivers: null,
            Startup: null,
            AntiFake: null,
            Battery: abnormal,
            Hardware: null,
            OverallScore: 74,
            VerdictBand: "Fair",
            VerdictBrushKey: "WarningLight",
            RiskBullets: Array.Empty<string>(),
            ModuleErrors: Array.Empty<string>());

        var baseReport = ShopCheckoutViewModel.BuildBuyerReport(session);
        baseReport.TestResults.Should().Contain(r => r.TestName == "Battery" && r.Status == TestStatus.Failed);

        // GuidedCheck appends passed peripheral checks before exporting (BuildCombinedReport).
        var results = baseReport.TestResults.Concat(new[] { "Keyboard", "Display", "Touchpad", "Speaker" }
            .Select(n => new TestResult(n, TestStatus.Passed, "OK", null, null, null))).ToList();
        var report = baseReport with
        {
            TestResults = results,
            TotalTests = results.Count,
            PassedTests = results.Count(r => r.Status == TestStatus.Passed),
            FailedTests = results.Count(r => r.Status == TestStatus.Failed),
            WarningTests = results.Count(r => r.Status == TestStatus.Warning)
        };

        var verdict = ReportService.BuyerVerdict(report, isEnglish: true);
        verdict.Color.Should().Be(VerdictBands.ColorFair);
        verdict.Text.Should().NotContain("Not recommended");
    }

    [Fact]
    public void PendingZeroCharge_ExportsAsWarningNotFailed()
    {
        var pending = new BatteryInfo(44574, 44141, 0, 13, 99.0, "OK")
        {
            VoltageV = 7.2,
            IsOnAcPower = true,
            IsZeroChargePending = true
        };
        var session = new ShopCheckoutSession(
            "p1-02", DateTime.UtcNow, DateTime.UtcNow, ShopCheckoutMode.Buy, "", null, null, null,
            pending, null, 90, "Healthy", "Success", Array.Empty<string>(), Array.Empty<string>());

        ShopCheckoutService.HasFixableMajorWarning(pending, null).Should().BeFalse();
        // Same band everywhere: checkout never shows "Healthy" while GuidedCheck/export say re-check.
        ShopCheckoutService.GetVerdictBand(90, null, pending).Should().Be("Fair");
        ShopCheckoutViewModel.BuildBuyerReport(session).TestResults
            .Should().Contain(r => r.TestName == "Battery" && r.Status == TestStatus.Warning);
        ShopCheckoutService.BuildRiskBullets(null, null, null, pending)
            .Should().Contain(b => b.Contains("re-check", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void HistorySessionCardSeverity_IsWarningForBatteryOnlyFailure_AndErrorForDealBreaker()
    {
        var batteryOnly = new TestSession
        {
            PassedTests = 4,
            WarningTests = 2,
            FailedTests = 1,
            Results = new List<TestResultItem>
            {
                new() { TestName = "Hardware", Status = "Passed" },
                new() { TestName = "Storage", Status = "Passed" },
                new() { TestName = "Battery", Status = "Failed" }
            }
        };
        batteryOnly.CardSeverity.Should().Be("Warning");

        var dealBreaker = new TestSession
        {
            PassedTests = 5,
            FailedTests = 1,
            Results = new List<TestResultItem>
            {
                new() { TestName = "testName.storage", Status = "Failed" }
            }
        };
        dealBreaker.CardSeverity.Should().Be("Error");

        var allGreen = new TestSession
        {
            PassedTests = 6,
            Results = new List<TestResultItem>
            {
                new() { TestName = "Battery", Status = "Passed" }
            }
        };
        allGreen.CardSeverity.Should().Be("Normal");
    }
}
