using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>Regression tests for the P2 findings in docs/audits/AUDIT_1d9b05f.md.</summary>
public class P2AuditFixTests
{
    // P2-11: one score formula everywhere
    [Theory]
    [InlineData(8, 0, 0, 100)] // skipped tests are excluded, not counted as misses
    [InlineData(1, 1, 0, 75)]  // warning = half credit
    [InlineData(0, 0, 1, 0)]
    [InlineData(0, 0, 0, 0)]
    public void ScoreFromCounts_MatchesWeightedScoreRules(int passed, int warning, int failed, int expected) =>
        VerdictBands.ScoreFromCounts(passed, warning, failed).Should().Be(expected);

    [Fact]
    public void HistoryNonQuickSession_SkippedTestsDoNotLowerTheScore()
    {
        var session = new TestSession
        {
            TotalTests = 10,
            PassedTests = 8,
            Results = Enumerable.Range(0, 10).Select(i => new TestResultItem
            {
                TestName = $"Check {i}",
                Status = i < 8 ? "Passed" : "Skipped"
            }).ToList()
        };

        TestSessionReportMapper.ToQuickTestSession(session).Score.Should().Be(100);
    }

    // P2-10: no "HP HP EliteBook"
    [Theory]
    [InlineData("HP", "HP EliteBook 820 G3", "HP EliteBook 820 G3")]
    [InlineData("Hewlett-Packard", "HP EliteBook 820 G3", "HP EliteBook 820 G3")]
    [InlineData("Dell Inc.", "Latitude 7490", "Dell Inc. Latitude 7490")]
    [InlineData("Dell Inc.", "Dell Latitude 7490", "Dell Latitude 7490")]
    [InlineData("LENOVO", "20L5CTO1WW", "LENOVO 20L5CTO1WW")]
    [InlineData("HP", "HPE Box", "HP HPE Box")]
    [InlineData("", "ThinkPad T480", "ThinkPad T480")]
    [InlineData("ASUS", "", "ASUS")]
    public void DeviceName_DoesNotRepeatTheVendor(string maker, string model, string expected)
    {
        DeviceName.Combine(maker, model).Should().Be(expected);
        new SystemInfo(maker, model, "SN", "BIOS", "OS").DisplayName.Should().Be(expected);
    }

    // P2-09: Code 10/43 are possible hardware faults and weigh double
    [Theory]
    [InlineData(10u, true)]
    [InlineData(43u, true)]
    [InlineData(28u, false)]
    [InlineData(22u, false)]
    [InlineData(1u, false)]
    public void DriverCodes_AreClassifiedAsHardwareOrSoftware(uint code, bool hardware) =>
        DriverHealthService.IsPossibleHardwareFaultCode(code).Should().Be(hardware);

    [Fact]
    public void DriverHealth_HardwareFaultWeighsTwiceASoftwareIssue()
    {
        DriverHealthService.CalculateHealthScore(50, 1, hardwareFaultCount: 1)
            .Should().Be(DriverHealthService.CalculateHealthScore(50, 2));
        DriverHealthService.CalculateHealthScore(50, 1).Should().Be(85);
    }

    [Fact]
    public void DriverHealthReport_SplitsHardwareAndSoftwareCounts()
    {
        var devices = new[]
        {
            new DriverDeviceIssue("Webcam", "USB\\1", "Camera", "x", "x", "Error", 43, ""),
            new DriverDeviceIssue("Bluetooth", "USB\\2", "Bluetooth", "x", "x", "Error", 28, "")
        };
        var report = new DriverHealthReport(100, 2, 61, "Fair", devices, DateTime.Now, null);

        report.HardwareFaultCount.Should().Be(1);
        report.SoftwareIssueCount.Should().Be(1);
    }

    // P2-08: charge power is graded against the pack, not adapter nameplate tiers
    [Theory]
    [InlineData(25.0, 40, 44.1, "charger.chargeFast", "Success")]   // genuine 45 W adapter on an EliteBook pack
    [InlineData(10.0, 40, 44.1, "charger.chargeNormal", "Success")]
    [InlineData(4.0, 40, 44.1, "charger.chargeSlow", "Warning")]
    [InlineData(1.0, 40, 44.1, "charger.chargeTooLow", "Error")]
    [InlineData(3.0, 90, 44.1, "charger.chargeNormal", "Success")]  // CV taper above 80 % is normal
    public void AssessAdapter_GradesByCRate(double watts, int percent, double capacityWh, string key, string color)
    {
        var a = new ChargerTestService().AssessAdapter(Enumerable.Repeat(watts, 6).ToList(), percent, capacityWh);
        a.AssessmentKey.Should().Be(key);
        a.AssessmentColor.Should().Be(color);
    }

    [Fact]
    public void AssessAdapter_UnknownCapacity_FallsBackToAdapterTiers() =>
        new ChargerTestService().AssessAdapter(Enumerable.Repeat(65.0, 6).ToList(), 40, 0)
            .AssessmentKey.Should().Be("charger.adapterStandard");

    // P2-06 / P2-05: advisor uses the gauge's thresholds and localized warnings
    [Fact]
    public void Advisor_ReferenceSataSsd_IsStandardNotBasic()
    {
        var advisor = new ExpertAdvisorService(new LocalizationService());
        advisor.AnalyzeStorage("SanDisk SD6SN1M", 256L << 30, "SSD", 380, 300, 95).Tier.Should().Be(StorageTier.Standard);
        advisor.AnalyzeStorage("x", 256L << 30, "SSD", 1600, 900, 95).Type.Should().Be(StorageType.SATA_SSD);
        StorageSpeedGrading.EvaluateSpeedVerdictLevel(380, true, null, isNvme: false, isHdd: false).Should().Be("Good");
    }

    [Fact]
    public void Advisor_StorageSpeedWarnings_AreLocalizationKeysNotHardcodedEnglish()
    {
        var advisor = new ExpertAdvisorService(new LocalizationService());
        var warnings = advisor.AnalyzeStorage("x", 256L << 30, "NVMe SSD", 400, 200, 95).Warnings;
        warnings.Should().Contain(w => w.Contains("400 MB/s"));
        warnings.Should().NotContain(w => w.StartsWith("advisor.", StringComparison.Ordinal));
    }

    // P1-01 regression with the P2-11 cutoff: an abnormal battery alone must not drop Shop Checkout to Red
    [Fact]
    public void ShopCheckout_AbnormalBatteryOnly_StaysFair()
    {
        var abnormal = new BatteryInfo(44574, 44141, 0, 13, 99.0, "OK") { VoltageV = 6.7, IsOnAcPower = true, IsAbnormal = true };
        var build = typeof(ShopCheckoutService).GetMethod("BuildSession",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var session = (ShopCheckoutSession)build.Invoke(null, new object?[]
        {
            "s", DateTime.Now, new ShopCheckoutRequest(ShopCheckoutMode.Buy), null, null, null, null,
            abnormal, null, new List<string>(), null, false, true
        })!;

        session.VerdictBand.Should().Be("Fair");
        session.OverallScore.Should().BeGreaterThanOrEqualTo(VerdictBands.PoorMin);
    }
}
