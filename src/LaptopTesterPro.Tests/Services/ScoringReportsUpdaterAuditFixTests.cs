using System.Globalization;
using System.IO;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class ScoringReportsUpdaterAuditFixTests
{
    // ==================== 1. UpdateService (P0) ====================

    [Fact]
    public void UpdateService_ParseGitHubReleaseJson_NeverFallsBackToHtmlUrl()
    {
        const string json = """
        {
          "tag_name": "v3.9.0",
          "published_at": "2026-10-01T12:00:00Z",
          "html_url": "https://github.com/anlvdt/LaptopTester/releases/tag/v3.9.0",
          "assets": [
            { "name": "SHA256SUMS.txt", "browser_download_url": "https://github.com/anlvdt/LaptopTester/releases/download/v3.9.0/SHA256SUMS.txt" }
          ]
        }
        """;

        var parsed = UpdateService.ParseGitHubReleaseJson(json, isArm64: false);

        parsed.Should().NotBeNull();
        parsed!.DownloadUrl.Should().BeEmpty();
    }

    [Fact]
    public void UpdateService_ParseGitHubReleaseJson_AllowsExeFallbackWithoutHtmlUrl()
    {
        const string json = """
        {
          "tag_name": "v3.9.0",
          "html_url": "https://github.com/anlvdt/LaptopTester/releases/tag/v3.9.0",
          "assets": [
            { "name": "LaptopTester-v3.9.0-win-x64.exe", "browser_download_url": "https://github.com/anlvdt/LaptopTester/releases/download/v3.9.0/LaptopTester-v3.9.0-win-x64.exe" }
          ]
        }
        """;

        var parsed = UpdateService.ParseGitHubReleaseJson(json, isArm64: false);

        parsed.Should().NotBeNull();
        parsed!.DownloadUrl.Should().EndWith(".exe");
    }

    [Fact]
    public async Task UpdateService_DownloadAndScheduleRestartAsync_FailsClosedWithoutChecksumsOrBinaryAsset()
    {
        var sut = new UpdateService();

        var missingSums = await sut.DownloadAndScheduleRestartAsync(
            "https://github.com/anlvdt/LaptopTester/releases/download/v3.9.0/app.zip",
            checksumsUrl: null);
        missingSums.Success.Should().BeFalse();

        var htmlUrl = await sut.DownloadAndScheduleRestartAsync(
            "https://github.com/anlvdt/LaptopTester/releases/tag/v3.9.0",
            checksumsUrl: "https://github.com/anlvdt/LaptopTester/releases/download/v3.9.0/SHA256SUMS.txt");
        htmlUrl.Success.Should().BeFalse();
    }

    [Fact]
    public void UpdateService_IsValidPeExecutable_ChecksMzMagicBytes()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-pe-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var goodExe = Path.Combine(tempDir, "good.exe");
            File.WriteAllBytes(goodExe, [0x4D, 0x5A, 0x90, 0x00]);
            var badExe = Path.Combine(tempDir, "bad.exe");
            File.WriteAllText(badExe, "<html>not an exe</html>");

            UpdateService.IsValidPeExecutable(goodExe).Should().BeTrue();
            UpdateService.IsValidPeExecutable(badExe).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void UpdateService_BuildApplyPowerShell_CopiesFullTreeAndGuardsStopProcess()
    {
        var script = UpdateService.BuildApplyPowerShell(
            1234,
            "LaptopTester-v3.8.20",
            @"C:\Apps\LaptopTester",
            @"C:\Staging\extract",
            "LaptopTester-v3.9.0.exe");

        script.Should().Contain("-Recurse -Force");
        script.Should().Contain("$WaitProcName = 'LaptopTester-v3.8.20'");
        script.Should().Contain("if (-not $exited)");
        script.Should().Contain("$p.ProcessName -eq $WaitProcName");
    }

    // ==================== 2. VmDetectionService (P0) & ThemeManager (P1) ====================

    [Theory]
    [InlineData("Microsoft Corporation", "Surface Laptop 5", false, "")]
    [InlineData("Microsoft Corporation", "Surface Pro 9", false, "")]
    [InlineData("Microsoft Corporation", "Virtual Machine", true, "Hyper-V")]
    [InlineData("VMware, Inc.", "VMware Virtual Platform", true, "VMware")]
    [InlineData("innotek GmbH", "VirtualBox", true, "VirtualBox")]
    public void VmDetectionService_ClassifyMachine_DoesNotMisclassifySurfaceLaptops(
        string manufacturer, string model, bool expectedIsVm, string expectedType)
    {
        var (isVm, vmType) = VmDetectionService.ClassifyMachine(manufacturer, model);
        isVm.Should().Be(expectedIsVm);
        vmType.Should().Be(expectedType);
    }

    [Fact]
    public void ThemeManager_ApplyAndDetachSystemEvents_DoNotThrowWithoutApplication()
    {
        ThemeManager.Apply(ThemeManager.System);
        ThemeManager.CurrentEffective.Should().BeOneOf(ThemeManager.Dark, ThemeManager.Light);
        ThemeManager.Apply(ThemeManager.Dark);
        ThemeManager.CurrentEffective.Should().Be(ThemeManager.Dark);
        ThemeManager.DetachSystemEvents();
    }

    // ==================== 3. Scoring & Verdict Unification ====================

    [Fact]
    public void EvaluationService_NormalizesStatusesCaseInsensitively_AndUsesAllNineForCompletionRate()
    {
        var sut = new EvaluationService();
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "passed",
            ["Storage"] = "WARNING",
            ["Battery"] = "Passed"
        };

        var result = sut.Evaluate(statuses);

        result.TestedCount.Should().Be(3);
        result.CompletionRate.Should().BeApproximately(3.0 / 9.0 * 100.0, 0.01);
        result.Verdict.Should().Be("evaluation.verdictInsufficientData");
        result.HasWarningTests.Should().BeTrue();
    }

    [Fact]
    public void QuickTestScoreEngine_MatchesEvaluationServiceOddWeightWarningDeduction()
    {
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "warning", // weight 15 -> earned 7 -> deduction 8
            ["Storage"] = "Passed",
            ["Battery"] = "Passed",
            ["Display"] = "Passed",
            ["Keyboard"] = "Passed",
            ["Touchpad"] = "Passed",
            ["Speaker"] = "Passed",
            ["Microphone"] = "Passed",
            ["Camera"] = "Passed"
        };

        var eval = new EvaluationService().Evaluate(statuses);
        var quick = new QuickTestScoreEngine().Calculate(statuses);

        eval.TotalScore.Should().Be(92);
        quick.TotalScore.Should().Be(92);
        quick.Deductions.Should().ContainSingle(d => d.TestName == "Hardware" && d.PointsDeducted == 8);
    }

    [Theory]
    [InlineData(-1, "Warning")]
    [InlineData(0, "Warning")]
    [InlineData(59.9, "Failed")]
    [InlineData(60, "Warning")]
    [InlineData(79.9, "Warning")]
    [InlineData(80, "Passed")]
    [InlineData(95, "Passed")]
    public void VerdictBands_EvaluateBatteryHealthStatus_MatchesUnifiedThresholds(double health, string expected)
    {
        VerdictBands.EvaluateBatteryHealthStatus(health).Should().Be(expected);
    }

    [Fact]
    public void BuyerChecklistService_DoesNotMatchBareHealthAsBattery_OrClaimOriginalPanel_OrEmitFailureNotesForUntested()
    {
        var report = new FullTestReport(
            DateTime.UtcNow,
            new SystemInfo("Dell", "XPS", "SN123", "1.0", "Win11"),
            new List<TestResult>
            {
                new("Storage Health", TestStatus.Failed, "SMART bad", null, null, null)
            },
            TotalTests: 1,
            PassedTests: 0,
            FailedTests: 1,
            WarningTests: 0);

        var antiFake = new AntiFakeReport(
            IsSuspicious: false,
            OverallRisk: SpoofingRisk.Low,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.UtcNow);

        var checklist = new BuyerChecklistService().GenerateChecklist(report, antiFake);

        // Battery item must still be untested, NOT matched by "Storage Health"
        var batteryItem = checklist.Items.Single(i => i.Name.Contains("Pin"));
        batteryItem.Detail.Should().Be("Chưa kiểm tra");
        batteryItem.Note.Should().NotContain("Pin đã chai đáng kể");
        batteryItem.Note.Should().Contain("Kiểm tra");

        // Panel item must never claim "Panel nguyên bản"
        var panelItem = checklist.Items.Single(i => i.Name.Contains("Panel"));
        panelItem.Detail.Should().NotContain("Panel nguyên bản");

        // Storage critical failure should drive VerdictBands DoNotBuy (or InsufficientData if < 50% completion)
        checklist.Verdict.Should().Be("evaluation.verdictInsufficientData");
    }

    [Fact]
    public void BuyerChecklistService_CriticalFailWithSufficientCompletion_ReturnsDoNotBuy()
    {
        var report = new FullTestReport(
            DateTime.UtcNow,
            new SystemInfo("Dell", "XPS", "SN123", "1.0", "Win11"),
            new List<TestResult>
            {
                new("Battery", TestStatus.Passed, "OK", null, null, null),
                new("Storage", TestStatus.Failed, "SMART critical", null, null, null),
                new("Display", TestStatus.Passed, "OK", null, null, null),
                new("Keyboard", TestStatus.Passed, "OK", null, null, null),
                new("WiFi", TestStatus.Passed, "OK", null, null, null),
                new("Camera", TestStatus.Passed, "OK", null, null, null),
                new("Touchpad", TestStatus.Passed, "OK", null, null, null),
                new("Charger", TestStatus.Passed, "OK", null, null, null),
                new("Stress", TestStatus.Passed, "OK", null, null, null)
            },
            TotalTests: 9,
            PassedTests: 8,
            FailedTests: 1,
            WarningTests: 0);

        var checklist = new BuyerChecklistService().GenerateChecklist(report);
        checklist.Verdict.Should().Be("evaluation.verdictDoNotBuy");
    }

    [Fact]
    public void BuyerChecklistService_FailedBatteryOnly_IsNotDoNotBuy()
    {
        var report = new FullTestReport(
            DateTime.UtcNow,
            new SystemInfo("HP", "EliteBook 820 G3", "SN123", "1.0", "Win10"),
            new List<TestResult>
            {
                new("Battery", TestStatus.Failed, "0% · 6.7V", null, null, null),
                new("Storage", TestStatus.Passed, "OK", null, null, null),
                new("Display", TestStatus.Passed, "OK", null, null, null),
                new("Keyboard", TestStatus.Passed, "OK", null, null, null),
                new("WiFi", TestStatus.Passed, "OK", null, null, null),
                new("Camera", TestStatus.Passed, "OK", null, null, null),
                new("Touchpad", TestStatus.Passed, "OK", null, null, null),
                new("Charger", TestStatus.Passed, "OK", null, null, null),
                new("Stress", TestStatus.Passed, "OK", null, null, null)
            },
            TotalTests: 9,
            PassedTests: 8,
            FailedTests: 1,
            WarningTests: 0);

        var checklist = new BuyerChecklistService().GenerateChecklist(report);
        checklist.Verdict.Should().NotBe("evaluation.verdictDoNotBuy");
        checklist.Verdict.Should().NotBe("evaluation.verdictGood").And.NotBe("evaluation.verdictExcellent");
    }

    [Fact]
    public void TestSessionReportMapper_PopulatesPointsAndAlignsVerdictWithVerdictBands()
    {
        var session = new TestSession
        {
            TotalTests = 9,
            PassedTests = 8,
            FailedTests = 1,
            WarningTests = 0,
            Results =
            [
                new TestResultItem { TestName = "Hardware", Status = "passed", Details = "OK" },
                new TestResultItem { TestName = "Storage", Status = "Passed", Details = "OK" },
                new TestResultItem { TestName = "Battery", Status = "failed", Details = "Wear" },
                new TestResultItem { TestName = "Display", Status = "Passed", Details = "OK" },
                new TestResultItem { TestName = "Keyboard", Status = "Passed", Details = "OK" },
                new TestResultItem { TestName = "Touchpad", Status = "Passed", Details = "OK" },
                new TestResultItem { TestName = "Speaker", Status = "Passed", Details = "OK" },
                new TestResultItem { TestName = "Microphone", Status = "Passed", Details = "OK" },
                new TestResultItem { TestName = "Camera", Status = "Passed", Details = "OK" }
            ]
        };

        var quick = TestSessionReportMapper.ToQuickTestSession(session);

        quick.Results.Should().Contain(r => r.TestName == "Hardware" && r.MaxPoints == 15 && r.EarnedPoints == 15);
        quick.Results.Should().Contain(r => r.TestName == "Battery" && r.MaxPoints == 15 && r.EarnedPoints == 0);
        // Failed battery is a replaceable part: raw 85 points, verdict capped to the Fair band.
        quick.Verdict.Should().Be("evaluation.verdictFair");
    }

    // ==================== 4. Report Exports & Privacy ====================

    [Fact]
    public async Task ReportService_StressSvg_UsesInvariantCultureUnderCommaDecimalLocale()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-stress-svg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            CultureInfo.CurrentCulture = vi;
            CultureInfo.CurrentUICulture = vi;

            var start = DateTime.UtcNow;
            var dto = new StressTestResultDto
            {
                StartTime = start,
                LastUpdateTime = start.AddMinutes(5),
                ElapsedSeconds = 300,
                StartChargePercent = 90,
                CurrentChargePercent = 82,
                DrainedPercent = 8,
                AverageWattage = 24.5,
                IsCompleted = true,
                LogEntries =
                [
                    new StressTestLogDto { Time = start, ChargePercent = 90, Wattage = 20.5, Task = "Idle" },
                    new StressTestLogDto { Time = start.AddSeconds(150), ChargePercent = 86, Wattage = 25.3, Task = "Load" },
                    new StressTestLogDto { Time = start.AddSeconds(300), ChargePercent = 82, Wattage = 27.7, Task = "Load" }
                ]
            };

            var svc = new ReportService(new LocalizationService());
            var outPath = await svc.ExportStressTestHtmlAsync(dto, Path.Combine(tempDir, "stress.html"));
            var html = await File.ReadAllTextAsync(outPath);

            html.Should().Contain("points=\"40.0,");
            html.Should().NotContain("40,0,");
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ReportService_BuyerHtml_FixesLangAttributeAndInsufficientDataVerdict()
    {
        var loc = new LocalizationService();
        loc.SetLanguage("en");
        var svc = new ReportService(loc);

        var allSkipped = new FullTestReport(
            DateTime.UtcNow,
            new SystemInfo("Dell", "XPS 13", "SN987654", "1.0", "Win11"),
            new List<TestResult>
            {
                new("Battery", TestStatus.Skipped, "Skipped", null, null, null),
                new("Storage", TestStatus.Skipped, "Skipped", null, null, null)
            },
            TotalTests: 9,
            PassedTests: 0,
            FailedTests: 0,
            WarningTests: 0);

        var html = svc.GenerateBuyerSummaryHtml(allSkipped);
        var (_, color) = ReportService.BuyerVerdict(allSkipped);

        html.Should().Contain("<html lang=\"en\">");
        html.Should().NotContain("{(_localization");
        color.Should().Be(VerdictBands.ColorInsufficient);
    }

    [Fact]
    public async Task ReportService_QuickHtml_LocalizesDeductionsAndColorsCriticalFailureRed()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-quick-html-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var svc = new ReportService(loc);

            var session = new QuickTestSession
            {
                Score = 85,
                Verdict = "evaluation.verdictDoNotBuy",
                Results =
                [
                    new QuickTestResultItem { TestName = "Battery", Status = "Passed", Details = "OK", MaxPoints = 15, EarnedPoints = 15 },
                    new QuickTestResultItem { TestName = "Hardware", Status = "Passed", Details = "OK", MaxPoints = 15, EarnedPoints = 15 },
                    new QuickTestResultItem { TestName = "Storage", Status = "Failed", Details = "SMART critical", MaxPoints = 15, EarnedPoints = 0 },
                    new QuickTestResultItem { TestName = "Display", Status = "Passed", Details = "OK", MaxPoints = 10, EarnedPoints = 10 },
                    new QuickTestResultItem { TestName = "Keyboard", Status = "Passed", Details = "OK", MaxPoints = 10, EarnedPoints = 10 },
                    new QuickTestResultItem { TestName = "Touchpad", Status = "Passed", Details = "OK", MaxPoints = 10, EarnedPoints = 10 },
                    new QuickTestResultItem { TestName = "Speaker", Status = "Passed", Details = "OK", MaxPoints = 10, EarnedPoints = 10 },
                    new QuickTestResultItem { TestName = "Microphone", Status = "Passed", Details = "OK", MaxPoints = 8, EarnedPoints = 8 },
                    new QuickTestResultItem { TestName = "Camera", Status = "Passed", Details = "OK", MaxPoints = 7, EarnedPoints = 7 }
                ],
                Deductions =
                [
                    new ScoreDeduction
                    {
                        // A deal-breaker (Storage) must still render red; a failed battery is Fair since P1-01.
                        TestName = "Storage",
                        Status = "Failed",
                        MaxPoints = 15,
                        PointsDeducted = 15,
                        Reason = "evaluation.deduction.failed|Storage|15"
                    }
                ]
            };

            var htmlPath = await svc.GenerateQuickReportHtmlAsync(session, Path.Combine(tempDir, "quick.html"));
            var html = await File.ReadAllTextAsync(htmlPath);

            html.Should().Contain(VerdictBands.ReportColorBad); // AA-contrast report shade (P3-20)
            html.Should().NotContain($"color: {VerdictBands.ReportColorGood};");
            html.Should().NotContain("evaluation.deduction.failed|");
            html.Should().Contain("Storage failed (-15 pts)");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ReportPrivacyHelper_MasksMacStorageSerialsMachineNameAndMessageDetails()
    {
        var storage = new StorageInfo("Samsung 980", 512L * 1024 * 1024 * 1024, "SSD", "NVMe", "S6B2NS0R123456");
        var report = new FullTestReport(
            DateTime.UtcNow,
            new SystemInfo("Dell", "XPS", "SYS998877", "1.0", "Win11"),
            new List<TestResult>
            {
                new(
                    "WiFi",
                    TestStatus.Passed,
                    "Connected MAC AA:BB:CC:DD:EE:FF on S/N: S6B2NS0R123456",
                    new Dictionary<string, object>
                    {
                        ["MacAddress"] = "11-22-33-44-55-66",
                        ["DriveSerial"] = "S6B2NS0R123456",
                        ["Storage"] = storage,
                        ["Notes"] = "Adapter BSSID AA:BB:CC:DD:EE:FF"
                    },
                    null,
                    null)
            },
            1, 1, 0, 0);

        var masked = ReportPrivacyHelper.ApplyMasking(report);

        masked.System.SerialNumber.Should().Be("SY*****77");
        masked.TestResults[0].Message.Should().Contain("AA:BB:CC:**:**:**");
        masked.TestResults[0].Message.Should().NotContain("S6B2NS0R123456");
        masked.TestResults[0].Details!["MacAddress"].Should().Be("11-22-33-**-**-**");
        masked.TestResults[0].Details!["DriveSerial"].Should().Be("S6**********56");
        ((StorageInfo)masked.TestResults[0].Details!["Storage"]).SerialNumber.Should().Be("S6**********56");
        masked.TestResults[0].Details!["Notes"].ToString().Should().Contain("AA:BB:CC:**:**:**");

        var session = new QuickTestSession
        {
            MachineName = "CORP-LAPTOP-99",
            Hardware = new HardwareSummary { SerialNumber = "SYS998877" },
            Results = [new QuickTestResultItem { TestName = "WiFi", Status = "Passed", Details = "MAC AA:BB:CC:DD:EE:FF" }]
        };
        var maskedSession = ReportPrivacyHelper.ApplyMasking(session);
        maskedSession.MachineName.Should().Be("CO**********99");
        maskedSession.Results[0].Details.Should().Contain("AA:BB:CC:**:**:**");
    }

    // ==================== 5. AI, Settings, Telemetry, Workflow, Evaluators ====================

    [Fact]
    public void AiResponseParser_DoesNotMatchOrdinarySentencesAsHeaders()
    {
        var input =
            "[OVERALL ASSESSMENT]\n" +
            "The CPU runs very smoothly and RAM capacity is plenty for gaming.\n" +
            "Program compatibility and cooling work well.\n" +
            "\n" +
            "### RAM\n" +
            "16GB DDR5 dual channel.\n";

        var sections = AiResponseParser.Parse(input);

        sections.Should().HaveCount(2);
        sections[0].Title.Should().Be("OVERALL ASSESSMENT");
        sections[0].Content.Should().Contain("CPU runs very smoothly");
        sections[0].Content.Should().Contain("Program compatibility");
        sections[1].Title.Should().Be("RAM");
    }

    [Fact]
    public async Task UsageMetricsService_WhenSettingsServiceNull_IsDisabledByDefault()
    {
        var sut = new UsageMetricsService(settingsService: null);
        var result = await sut.SyncAsync("free", ["session-1"]);
        result.Should().BeNull();
    }

    [Fact]
    public void DisplayQualityEvaluator_AwardsAtMost5ForNullCapability_AndBonusesForHdrAndBrightness()
    {
        var baseDisplay = new DisplayInfo(
            "Primary", 1920, 1080, 60, 32, true,
            new PanelInfo("BOE", "BOE", "001", "", 2023, 1, "IPS", "NV156FHM", DiagonalInches: 15.6, Capability: null));
        var sdrDisplay = baseDisplay with
        {
            Panel = baseDisplay.Panel! with
            {
                Capability = new DisplayCapability(8, "RGB", false, 0.64f, 0.33f, 0.30f, 0.60f, 0.15f, 0.06f, 0.3127f, 0.329f, 0.1f, 250f, 250f)
            }
        };
        var brightDisplay = baseDisplay with
        {
            Panel = baseDisplay.Panel! with
            {
                Capability = new DisplayCapability(8, "RGB", false, 0.64f, 0.33f, 0.30f, 0.60f, 0.15f, 0.06f, 0.3127f, 0.329f, 0.1f, 400f, 400f)
            }
        };
        var hdrDisplay = baseDisplay with
        {
            Panel = baseDisplay.Panel! with
            {
                Capability = new DisplayCapability(8, "RGB", true, 0.64f, 0.33f, 0.30f, 0.60f, 0.15f, 0.06f, 0.3127f, 0.329f, 0.05f, 650f, 650f)
            }
        };

        var noCap = DisplayQualityEvaluator.Evaluate(baseDisplay);
        var sdr = DisplayQualityEvaluator.Evaluate(sdrDisplay);
        var bright = DisplayQualityEvaluator.Evaluate(brightDisplay);
        var hdr = DisplayQualityEvaluator.Evaluate(hdrDisplay);

        noCap.Score.Should().BeLessThan(sdr.Score);
        bright.Score.Should().BeGreaterThan(sdr.Score);
        hdr.Score.Should().BeGreaterThan(bright.Score);
    }

    [Fact]
    public void ValuationService_FixesUnknownBatteryCoreM3AndGenOrdering()
    {
        var sut = new ValuationService();

        var withUnknownBattery = sut.EstimateValue("Intel Core i5-12500H", "Integrated", 16, 512, -1);
        var withHealthyBattery = sut.EstimateValue("Intel Core i5-12500H", "Integrated", 16, 512, 100);
        withUnknownBattery.AvgPrice.Should().Be(withHealthyBattery.AvgPrice);

        var coreM3 = sut.EstimateValue("Intel Core m3-8100Y", "Integrated", 8, 256, 90);
        var appleM3 = sut.EstimateValue("Apple M3", "Integrated", 8, 256, 90);
        coreM3.AvgPrice.Should().BeLessThan(appleM3.AvgPrice);

        var gen8 = sut.EstimateValue("Intel Core i7-8750H", "Integrated", 16, 512, 90);
        var gen7 = sut.EstimateValue("Intel Core i7-7700HQ", "Integrated", 16, 512, 90);
        gen8.AvgPrice.Should().BeGreaterThan(gen7.AvgPrice);
    }

    [Fact]
    public void GameCompatibilityService_MatchesSpecificRyzenApuBeforeGenericRyzen()
    {
        var sut = new GameCompatibilityService(new LocalizationService());

        sut.EstimateCpuScore("AMD Ryzen 7 8845HS").Should().Be(28000);
        sut.EstimateCpuScore("AMD Ryzen 7 7840HS").Should().Be(25000);
        sut.EstimateCpuScore("AMD Ryzen 5 5600H").Should().Be(17000);
    }

    [Fact]
    public void ExpertAdvisorService_TreatsUnavailableHealthGently_AndRemovesDuplicate1335U()
    {
        var sut = new ExpertAdvisorService(new LocalizationService());

        var lookup = sut.LookupCpuFromDatabase("Intel Core i5-1335U");
        lookup.Should().NotBeNull();
        lookup!.Value.Category.Should().Be("Intel 13th Gen U");

        var batteryUnavailable = sut.AnalyzeBattery(0, 0, 0, "Li-ion");
        batteryUnavailable.ShouldReplace.Should().BeFalse();
        batteryUnavailable.Tier.Should().NotBe(BatteryTier.Critical);

        var storageUnavailable = sut.AnalyzeStorage("TestSSD", 512L * 1024 * 1024 * 1024, "NVMe SSD", 3000, 2000, healthPercent: -1);
        storageUnavailable.ShouldReplace.Should().BeFalse();
    }

    [Fact]
    public void QrCodeHelper_GenerateVerificationString_ExcludesSkippedTestsFromPassRate()
    {
        var report = new FullTestReport(
            new DateTime(2026, 6, 1, 12, 0, 0),
            new SystemInfo("Dell", "Latitude", "SN123456", "1.0", "Win11"),
            new List<TestResult>(),
            TotalTests: 9,
            PassedTests: 4,
            FailedTests: 0,
            WarningTests: 1);

        var verification = QrCodeHelper.GenerateVerificationString(report, maskSensitiveData: true);

        // Tested = 4 + 0 + 1 = 5 -> 4/5 = 80%, matching ReportService.CalculatePassRate
        verification.Should().Contain("|80%|");
        verification.Should().NotContain("SN123456");
    }
}
