using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

[Collection("TestResultsStore")]
public class CrossCheckUiIntegrationTests
{
    private sealed class StubCheckoutService : IShopCheckoutService
    {
        public Task<ShopCheckoutSession> RunAsync(
            ShopCheckoutRequest request,
            IProgress<ShopCheckoutProgress>? progress = null,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }

    [Fact]
    public void ReportViewModel_DowngradesChargerFailedWhenBatteryIsAbnormal()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            store.UpdateContext(ctx =>
            {
                ctx.Battery = new BatteryInfo(44600, 44600, 0, 13, 0, "Charging") { IsOnAcPower = true, VoltageV = 6.6 };
                ctx.IsOnAcPower = true;
            });
            store.UpdateResult(TestNames.Battery, TestStatus.Failed, "0% 6.6V", TestSource.Manual);
            store.UpdateResult(TestNames.Charger, TestStatus.Failed, "0W", TestSource.Manual);

            var loc = new LocalizationService();
            loc.SetLanguage("vi");
            using var vm = new ReportViewModel(null, null, localization: loc);

            var chargerRow = vm.TestResults.FirstOrDefault(r => r.TestKey == TestNames.Charger);
            chargerRow.Should().NotBeNull();
            chargerRow!.Status.Should().Be(TestStatus.Warning);
            vm.HasCrossCheckFindings.Should().BeTrue();
            vm.CrossCheckFindings.Should().Contain(f => f.RuleId == "CT-01");
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public void GuidedCheckViewModel_DowngradesExplainedPeripheralFailureToYellow()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            store.UpdateContext(ctx =>
            {
                ctx.MicrophoneStatus = new MicrophoneStatusSnapshot(
                    MicrophoneMuteState.PrivacyBlocked, false, 1f, true, false, true);
            });

            var loc = new LocalizationService();
            loc.SetLanguage("en");
            using var vm = new GuidedCheckViewModel(new StubCheckoutService(), localization: loc);

            // Inject a clean session directly via private field so we test BuildPlainSummaryAndVerdict deterministically
            var sessionField = typeof(GuidedCheckViewModel).GetField("_session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            sessionField.Should().NotBeNull();
            sessionField!.SetValue(vm, new ShopCheckoutSession(
                SessionId: "s1",
                StartedAt: DateTime.UtcNow,
                CompletedAt: DateTime.UtcNow,
                Mode: ShopCheckoutMode.Buy,
                Note: null,
                Drivers: null,
                Startup: null,
                AntiFake: null,
                Battery: null,
                Hardware: null,
                OverallScore: 95,
                VerdictBand: "Healthy",
                VerdictBrushKey: "Success",
                RiskBullets: Array.Empty<string>(),
                ModuleErrors: Array.Empty<string>(),
                Storage: null));

            var micItem = vm.PeripheralItems.First(p => p.TestNameKey == TestNames.Microphone);
            micItem.Status = TestStatus.Failed;

            vm.BuildPlainSummaryAndVerdict();

            vm.HasCrossCheckFindings.Should().BeTrue();
            vm.CrossCheckFindings.Should().Contain(f => f.RuleId == "CT-03");
            vm.VerdictLevel.Should().Be("Yellow");
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public void SettingsViewModel_StarButtonText_FollowsLanguageSwitch()
    {
        var loc = new LocalizationService();
        loc.SetLanguage("vi");
        var settings = new SettingsService();
        using var vm = new SettingsViewModel(settings, loc);

        var viText = vm.StarButtonText;
        loc.SetLanguage("en");
        var enText = vm.StarButtonText;

        viText.Should().Be("Tặng sao GitHub");
        enText.Should().Be("Star on GitHub");
    }

    [Fact]
    public void ReportViewModel_UpdateSummary_UpdatesAndNotifiesAllThreeCollections()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            using var vm = new ReportViewModel(null, null, localization: loc);

            // Seed Hardware (Storage) and Device (Camera) items as Failed first
            store.UpdateResult(TestNames.Storage, TestStatus.Failed, "SMART conflict raw", TestSource.Manual);
            store.UpdateResult(TestNames.Camera, TestStatus.Failed, "Blocked raw", TestSource.Manual);

            var hwStorage = vm.HardwareResults.Single(r => r.TestKey == TestNames.Storage);
            var devCamera = vm.DeviceResults.Single(r => r.TestKey == TestNames.Camera);
            var allStorage = vm.TestResults.Single(r => r.TestKey == TestNames.Storage);
            var allCamera = vm.TestResults.Single(r => r.TestKey == TestNames.Camera);

            var changedPropsHw = new List<string?>();
            var changedPropsDev = new List<string?>();
            hwStorage.PropertyChanged += (_, e) => changedPropsHw.Add(e.PropertyName);
            devCamera.PropertyChanged += (_, e) => changedPropsDev.Add(e.PropertyName);

            // Now add context that triggers CT-02 (storage conflict) and CT-04 (camera privacy)
            store.UpdateContext(ctx =>
            {
                ctx.SmartData = new SmartData
                {
                    HealthPercent = 95,
                    VerificationConfidence = SmartVerificationConfidence.Conflict
                };
                ctx.CameraPrivacyBlocked = true;
            });

            // Re-run UpdateSummary via another UpdateResult or RefreshLocalization
            var updateSummary = typeof(ReportViewModel).GetMethod(
                "UpdateSummary",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            updateSummary.Invoke(vm, Array.Empty<object>());

            foreach (var item in new[] { hwStorage, allStorage, devCamera, allCamera })
            {
                item.Status.Should().Be(TestStatus.Warning);
                item.HasCrossCheckNote.Should().BeTrue();
                item.CrossCheckNote.Should().NotBeNullOrWhiteSpace();
            }

            foreach (var props in new[] { changedPropsHw, changedPropsDev })
            {
                props.Should().Contain(nameof(TestResultDisplay.Status));
                props.Should().Contain(nameof(TestResultDisplay.StatusIcon));
                props.Should().Contain(nameof(TestResultDisplay.StatusColor));
                props.Should().Contain(nameof(TestResultDisplay.StatusText));
                props.Should().Contain(nameof(TestResultDisplay.HasCrossCheckNote));
                props.Should().Contain(nameof(TestResultDisplay.DiagnosisText));
            }
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public void GuidedCheckViewModel_PublishAndBuildCombinedReport_PreservesCrossVerificationFindingsAndAdjustedStatuses()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            using var vm = new GuidedCheckViewModel(new StubCheckoutService(), localization: loc);

            var session = new ShopCheckoutSession(
                SessionId: "s-guided",
                StartedAt: DateTime.UtcNow,
                CompletedAt: DateTime.UtcNow,
                Mode: ShopCheckoutMode.Buy,
                Note: null,
                Drivers: new DriverHealthReport(100, 1, 80, "Fair",
                    new[] { new DriverDeviceIssue("Integrated Camera", "USB\\CAM", "Camera", "Realtek", "usbvideo", "Error", 28, "No driver") },
                    DateTime.Now, null),
                Startup: null,
                AntiFake: null,
                Battery: new BatteryInfo(50000, 45000, 90, 50, 80, "Charging") { IsOnAcPower = true },
                Hardware: null,
                OverallScore: 88,
                VerdictBand: "Good",
                VerdictBrushKey: "Info",
                RiskBullets: Array.Empty<string>(),
                ModuleErrors: Array.Empty<string>(),
                Storage: new StorageHealthInfo("C:", 98, 40, 200, "Good", SmartVerificationConfidence.High));

            // Publish auto results first, then mark Camera peripheral as Failed
            vm.ApplySession(session);
            store.GetContextSnapshot().IsOnAcPower.Should().BeTrue();
            store.GetResult(TestNames.Battery)!.CrossVerification.Should().NotBeNull();
            store.GetResult(TestNames.Storage)!.CrossVerification.Should().NotBeNull();

            var camItem = vm.PeripheralItems.First(p => p.TestNameKey == TestNames.Camera);
            camItem.Status = TestStatus.Failed;
            camItem.Details = "No frame";
            vm.BuildPlainSummaryAndVerdict();

            camItem.Status.Should().Be(TestStatus.Warning);

            var combined = vm.BuildCombinedReport(session);
            combined.CrossCheckFindings.Should().NotBeNullOrEmpty();
            combined.CrossCheckFindings!.Should().Contain(f => f.RuleId == "CT-04");
            combined.TestResults.Should().Contain(r =>
                r.TestName == camItem.Title && r.Status == TestStatus.Warning);
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Theory]
    [InlineData(80.0, "Passed")]
    [InlineData(60.0, "Warning")]
    [InlineData(59.0, "Failed")]
    public async Task QuickTestWizard_RunStep3BatteryAsync_Uses60PercentVerdictBand(double healthPercent, string expectedStatus)
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            var hwMock = new Mock<IHardwareService>();
            var batMock = new Mock<IBatteryTestService>();
            var tempMock = new Mock<ITemperatureService>();
            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            batMock.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatteryDetailInfo("OEM", "Li-Ion", 50000, (int)(500 * healthPercent), 30000, 60, 120, healthPercent, 11.4, 0, "Discharging", null));
            batMock.Setup(b => b.IsOnAcPower()).Returns(false);

            using var vm = new QuickTestWizardViewModel(hwMock.Object, batMock.Object, tempMock.Object, localization: locMock.Object);
            await vm.RunStep3BatteryAsync(CancellationToken.None);

            vm.BatteryStatus.Should().Be(expectedStatus);
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public async Task QuickTestWizard_RunStep2StorageAsync_MarksZeroHealthSmartSsdAsFailed()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            var hwMock = new Mock<IHardwareService>();
            var batMock = new Mock<IBatteryTestService>();
            var tempMock = new Mock<ITemperatureService>();
            var stoMock = new Mock<IStorageTestService>();
            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            stoMock.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<StorageDriveInfo> { new("C:", "Worn SSD", "NVMe", 256L * 1024 * 1024 * 1024, 100L * 1024 * 1024 * 1024, "NTFS") });
            stoMock.Setup(s => s.GetHealthInfoAsync("C:", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new StorageHealthInfo("C:", 0, 42, 1500, "Critical", SmartVerificationConfidence.High));

            using var vm = new QuickTestWizardViewModel(hwMock.Object, batMock.Object, tempMock.Object, storageService: stoMock.Object, localization: locMock.Object);

            var runStep2 = typeof(QuickTestWizardViewModel).GetMethod(
                "RunStep2StorageAsync",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            await (Task)runStep2.Invoke(vm, new object[] { CancellationToken.None })!;

            vm.StorageStatus.Should().Be("Failed");
            store.GetResult(TestNames.Storage)!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public async Task QuickTestWizard_RunStep10SummaryAsync_AppliesCrossCheckEvaluationAndPreservesSmartRetestReusedSteps()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            var hwMock = new Mock<IHardwareService>();
            var batMock = new Mock<IBatteryTestService>();
            var tempMock = new Mock<ITemperatureService>();
            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            // Seed a reused Manual Passed entry for Keyboard + Camera privacy block context
            store.UpdateResult(TestNames.Keyboard, TestStatus.Passed, "All keys manual OK", TestSource.Manual);
            store.UpdateContext(ctx => ctx.CameraPrivacyBlocked = true);

            using var vm = new QuickTestWizardViewModel(hwMock.Object, batMock.Object, tempMock.Object, localization: locMock.Object);
            vm.HardwareStatus = "Passed";
            vm.StorageStatus = "Passed";
            vm.BatteryStatus = "Passed";
            vm.DisplayStatus = "Passed";
            vm.KeyboardStatus = "Passed";
            vm.TouchpadStatus = "Passed";
            vm.SpeakerStatus = "Passed";
            vm.MicrophoneStatus = "Passed";
            vm.CameraStatus = "Failed"; // Explained by CameraPrivacyBlocked -> should downgrade to Warning

            var reusedField = typeof(QuickTestWizardViewModel).GetField(
                "_smartRetestReusedSteps",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var reusedSet = (HashSet<string>)reusedField.GetValue(vm)!;
            reusedSet.Add(TestNames.Keyboard);

            var runStep10 = typeof(QuickTestWizardViewModel).GetMethod(
                "RunStep10SummaryAsync",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            await (Task)runStep10.Invoke(vm, new object[] { CancellationToken.None })!;

            vm.CameraStatus.Should().Be("Warning");
            vm.Steps[8].Status.Should().Be("Warning");
            store.GetResult(TestNames.Camera)!.Status.Should().Be(TestStatus.Warning);

            // Reused manual step must preserve its TestSource.Manual
            var kbStored = store.GetResult(TestNames.Keyboard)!;
            kbStored.Status.Should().Be(TestStatus.Passed);
            kbStored.Source.Should().Be(TestSource.Manual);
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public async Task QuickTestWizard_RunStep3BatteryAsync_DetectsZeroDesignAbnormalAndZeroChargePending()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            var hwMock = new Mock<IHardwareService>();
            var tempMock = new Mock<ITemperatureService>();
            var locMock = new Mock<ILocalizationService>();
            locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

            // Case 1: DesignCapacityMWh == 0, VoltageV == 4.2 (IsAbnormal == true) -> HasBattery == true, Failed
            var abnormalBat = new Mock<IBatteryTestService>();
            abnormalBat.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatteryDetailInfo("HP", "Li-Ion", 0, 0, 0, 0, 10, 0, 4.2, 0, "Discharging", null));
            abnormalBat.Setup(b => b.IsOnAcPower()).Returns(true);

            using (var vmAbnormal = new QuickTestWizardViewModel(hwMock.Object, abnormalBat.Object, tempMock.Object, localization: locMock.Object))
            {
                await vmAbnormal.RunStep3BatteryAsync(CancellationToken.None);

                vmAbnormal.HasBattery.Should().BeTrue();
                vmAbnormal.BatteryStatus.Should().Be("Failed");
                store.GetResult(TestNames.Battery)!.Status.Should().Be(TestStatus.Failed);
            }

            // Case 2: DesignCapacityMWh == 0, FullChargeCapacityMWh == 44095, VoltageV == 6.563, IsZeroChargePending == true -> HasBattery == true, Warning
            using var zcScope = ZeroChargeConfirmation.UseScoped(new ZeroChargeConfirmation(() => 0));
            var pendingBat = new Mock<IBatteryTestService>();
            pendingBat.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatteryDetailInfo("HP", "Li-Ion", 0, 44095, 0, 0, 13, 0, 6.563, 0, "Charging", null));
            pendingBat.Setup(b => b.IsOnAcPower()).Returns(true);

            using (var vmPending = new QuickTestWizardViewModel(hwMock.Object, pendingBat.Object, tempMock.Object, localization: locMock.Object))
            {
                await vmPending.RunStep3BatteryAsync(CancellationToken.None);

                vmPending.HasBattery.Should().BeTrue();
                vmPending.BatteryStatus.Should().Be("Warning");
                store.GetResult(TestNames.Battery)!.Status.Should().Be(TestStatus.Warning);
            }
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public async Task ReportViewModel_EndToEndExport_PreservesAdjustedStatusesCrossCheckNotesCountsAndPrivacy()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-e2e-report-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            store.UpdateContext(ctx =>
            {
                ctx.Battery = new BatteryInfo(44600, 44600, 0, 13, 0, "Charging") { IsOnAcPower = true, VoltageV = 6.6 };
                ctx.IsOnAcPower = true;
                ctx.CameraPrivacyBlocked = true;
            });

            store.UpdateResult(TestNames.Hardware, TestStatus.Passed, "OK", TestSource.Manual);
            store.UpdateResult(TestNames.Storage, TestStatus.Passed, "98% Healthy", TestSource.Manual);
            store.UpdateResult(TestNames.Battery, TestStatus.Failed, "0% 6.6V", TestSource.Manual);
            store.UpdateResult(TestNames.Charger, TestStatus.Failed, "0W draw", TestSource.Manual);
            store.UpdateResult(TestNames.Camera, TestStatus.Failed, "Frame blocked", TestSource.Manual);
            store.UpdateResult(TestNames.Keyboard, TestStatus.Passed, "All keys OK", TestSource.Manual);
            store.UpdateResult(TestNames.Display, TestStatus.Passed, "No dead pixels", TestSource.Manual);
            store.UpdateResult(TestNames.Speaker, TestStatus.Passed, "L/R OK", TestSource.Manual);
            store.UpdateResult(TestNames.WiFi, TestStatus.Passed, "Connected", TestSource.Manual);
            store.UpdateResult(TestNames.RAM, TestStatus.Passed, "16GB OK", TestSource.Manual);
            store.UpdateResult(TestNames.USB, TestStatus.Passed, "All ports OK", TestSource.Manual);

            var loc = new LocalizationService();
            loc.SetLanguage("en");

            var hwMock = new Mock<IHardwareService>();
            hwMock.Setup(h => h.GetSystemInfoAsync())
                .ReturnsAsync(new SystemInfo("Dell", "Latitude 7420", "SN-SECRET9988", "1.2.3", "Windows 11 Pro"));

            TestSession? savedSession = null;
            var historyMock = new Mock<ITestHistoryService>();
            historyMock.Setup(h => h.SaveSession(It.IsAny<TestSession>()))
                .Callback<TestSession>(s => savedSession = s);

            var reportService = new ReportService(loc, hwMock.Object);
            using var vm = new ReportViewModel(reportService, hwMock.Object, localization: loc, historyService: historyMock.Object);

            await vm.GenerateReportCommand.ExecuteAsync(null);
            vm.SaveToHistoryCommand.Execute(null);

            var report = vm.CurrentReport!;
            report.Should().NotBeNull();

            // Charger (CT-01) and Camera (CT-04) must be downgraded from Failed to Warning; only Battery remains Failed.
            vm.PassedTests.Should().Be(8);
            vm.WarningTests.Should().Be(2);
            vm.FailedTests.Should().Be(1);
            report.PassedTests.Should().Be(vm.PassedTests);
            report.WarningTests.Should().Be(vm.WarningTests);
            report.FailedTests.Should().Be(vm.FailedTests);

            var chargerRow = vm.TestResults.Single(r => r.TestKey == TestNames.Charger);
            var cameraRow = vm.TestResults.Single(r => r.TestKey == TestNames.Camera);
            chargerRow.Status.Should().Be(TestStatus.Warning);
            cameraRow.Status.Should().Be(TestStatus.Warning);
            chargerRow.CrossCheckNote.Should().NotBeNullOrWhiteSpace();
            cameraRow.CrossCheckNote.Should().NotBeNullOrWhiteSpace();
            vm.AttentionHighlights.Should().Contain(h => h.Contains(chargerRow.CrossCheckNote!, StringComparison.Ordinal));

            // History session must preserve downgraded Warning statuses and cross-check notes.
            savedSession.Should().NotBeNull();
            savedSession!.PassedTests.Should().Be(8);
            savedSession.WarningTests.Should().Be(2);
            savedSession.FailedTests.Should().Be(1);
            savedSession.Results.Single(r => r.TestName == TestNames.Charger).Details
                .Should().Contain(chargerRow.CrossCheckNote!);
            savedSession.Results.Single(r => r.TestName == TestNames.Camera).Details
                .Should().Contain(cameraRow.CrossCheckNote!);

            // Export real HTML, Buyer HTML, JSON, and PDF files and inspect outputs.
            var htmlPath = await reportService.ExportToHtmlAsync(report, Path.Combine(tempDir, "full.html"), maskSensitiveData: true);
            var jsonPath = await reportService.ExportToJsonAsync(report, Path.Combine(tempDir, "full.json"), maskSensitiveData: true);
            var pdfPath = await reportService.ExportToPdfAsync(report, Path.Combine(tempDir, "full.pdf"), maskSensitiveData: true);
            var buyerHtml = reportService.GenerateBuyerSummaryHtml(report);

            var html = System.Net.WebUtility.HtmlDecode(await File.ReadAllTextAsync(htmlPath));
            var jsonText = await File.ReadAllTextAsync(jsonPath);
            var buyerDecoded = System.Net.WebUtility.HtmlDecode(buyerHtml);
            var pdfBytes = await File.ReadAllBytesAsync(pdfPath);

            // Privacy masking across all formats.
            html.Should().NotContain("SN-SECRET9988");
            jsonText.Should().NotContain("SN-SECRET9988");
            buyerDecoded.Should().NotContain("SN-SECRET9988");

            // Cross-check findings and notes present in Full HTML, Buyer HTML, and JSON.
            html.Should().Contain("CT-01").And.Contain("CT-04");
            html.Should().Contain(chargerRow.CrossCheckNote!);
            html.Should().Contain(cameraRow.CrossCheckNote!);
            buyerDecoded.Should().Contain("Cross-Check Notes").And.Contain("CT-01").And.Contain("CT-04");
            buyerDecoded.Should().Contain(chargerRow.CrossCheckNote!);

            using var jsonDoc = System.Text.Json.JsonDocument.Parse(jsonText);
            jsonDoc.RootElement.GetProperty("passedTests").GetInt32().Should().Be(8);
            jsonDoc.RootElement.GetProperty("warningTests").GetInt32().Should().Be(2);
            jsonDoc.RootElement.GetProperty("failedTests").GetInt32().Should().Be(1);
            var jsonFindings = jsonDoc.RootElement.GetProperty("crossCheckFindings").EnumerateArray().ToList();
            jsonFindings.Should().Contain(f => f.GetProperty("ruleId").GetString() == "CT-01");
            jsonFindings.Should().Contain(f => f.GetProperty("ruleId").GetString() == "CT-04");
            var jsonResults = jsonDoc.RootElement.GetProperty("testResults").EnumerateArray().ToList();
            jsonResults.Single(r => r.GetProperty("testName").GetString() == chargerRow.TestName)
                .GetProperty("status").GetString().Should().Be("Warning");
            jsonResults.Single(r => r.GetProperty("testName").GetString() == chargerRow.TestName)
                .GetProperty("message").GetString().Should().Contain(chargerRow.CrossCheckNote!);

            // PDF generated cleanly.
            pdfBytes.Length.Should().BeGreaterThan(500);
            System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5).Should().Be("%PDF-");
        }
        finally
        {
            store.ClearAll();
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task FinalReport_DealBreakerFailureWithLowCompletion_IsConsistentlyRedAcrossScreenHtmlPdfAndBuyer()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        var tempDir = Path.Combine(Path.GetTempPath(), "ltp-dealbreaker-low-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            // Only 3 of 17 tests executed (< 50% completion), with Storage (deal-breaker) Failed.
            store.UpdateResult(TestNames.Hardware, TestStatus.Passed, "OK", TestSource.Manual);
            store.UpdateResult(TestNames.Battery, TestStatus.Passed, "92%", TestSource.Manual);
            store.UpdateResult(TestNames.Storage, TestStatus.Failed, "SMART critical failure", TestSource.Manual);

            var loc = new LocalizationService();
            loc.SetLanguage("en");
            var hwMock = new Mock<IHardwareService>();
            hwMock.Setup(h => h.GetSystemInfoAsync())
                .ReturnsAsync(new SystemInfo("Lenovo", "ThinkPad T14", "SN-112233", "1.0", "Windows 11"));

            var reportService = new ReportService(loc, hwMock.Object);
            using var vm = new ReportViewModel(reportService, hwMock.Object, localization: loc);

            await vm.GenerateReportCommand.ExecuteAsync(null);
            var report = vm.CurrentReport!;

            // Screen verdict
            vm.TrafficLightLevel.Should().Be("Red");
            vm.OverallStatusColor.Should().Be("Error");

            // Buyer verdict helper
            var (buyerText, buyerColor) = ReportService.BuyerVerdict(report, isEnglish: true);
            buyerColor.Should().Be(VerdictBands.ColorBad);
            buyerText.Should().Contain("Not recommended");

            // Full HTML export
            var htmlPath = await reportService.ExportToHtmlAsync(report, Path.Combine(tempDir, "dealbreaker.html"));
            var html = System.Net.WebUtility.HtmlDecode(await File.ReadAllTextAsync(htmlPath));
            html.Should().Contain(loc.Get("report.statusFailed"));
            html.Should().NotContain(loc.Get("report.statusInsufficientData"));

            // Buyer HTML export
            var buyerHtml = System.Net.WebUtility.HtmlDecode(reportService.GenerateBuyerSummaryHtml(report));
            buyerHtml.Should().Contain("Not recommended");
            buyerHtml.Should().NotContain("Insufficient test data");

            // PDF export succeeds
            var pdfPath = await reportService.ExportToPdfAsync(report, Path.Combine(tempDir, "dealbreaker.pdf"));
            var pdfBytes = await File.ReadAllBytesAsync(pdfPath);
            pdfBytes.Length.Should().BeGreaterThan(500);
            System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5).Should().Be("%PDF-");
        }
        finally
        {
            store.ClearAll();
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ReportViewModel_ClearResults_ClearsCrossCheckFindingsAndResetsTrafficLight()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            store.UpdateContext(ctx =>
            {
                ctx.Battery = new BatteryInfo(44600, 44600, 0, 13, 0, "Charging") { IsOnAcPower = true, VoltageV = 6.6 };
                ctx.IsOnAcPower = true;
            });
            store.UpdateResult(TestNames.Battery, TestStatus.Failed, "0% 6.6V", TestSource.Manual);
            store.UpdateResult(TestNames.Charger, TestStatus.Failed, "0W", TestSource.Manual);

            var loc = new LocalizationService();
            loc.SetLanguage("en");
            using var vm = new ReportViewModel(null, null, localization: loc);

            vm.HasCrossCheckFindings.Should().BeTrue();
            vm.CrossCheckFindings.Should().NotBeEmpty();

            vm.ClearResultsCommand.Execute(null);

            vm.HasCrossCheckFindings.Should().BeFalse();
            vm.CrossCheckFindings.Should().BeEmpty();
            vm.CrossCheckSummaryText.Should().BeEmpty();
            vm.TrafficLightLevel.Should().Be("Yellow");
            vm.TrafficLightTitle.Should().Be(loc.Get("Report.NoData"));
            vm.TrafficLightDescription.Should().Be(loc.Get("Report.EmptyDesc"));
        }
        finally
        {
            store.ClearAll();
        }
    }

    [Fact]
    public void GuidedCheckViewModel_BuildCombinedReport_AppendsCrossCheckNoteToDowngradedRows()
    {
        var store = TestResultsStore.Instance;
        store.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguage("en");
            using var vm = new GuidedCheckViewModel(new StubCheckoutService(), localization: loc);

            var session = new ShopCheckoutSession(
                SessionId: "s-guided-notes",
                StartedAt: DateTime.UtcNow,
                CompletedAt: DateTime.UtcNow,
                Mode: ShopCheckoutMode.Buy,
                Note: null,
                Drivers: new DriverHealthReport(100, 1, 80, "Fair",
                    new[] { new DriverDeviceIssue("Integrated Camera", "USB\\CAM", "Camera", "Realtek", "usbvideo", "Error", 28, "No driver") },
                    DateTime.Now, null),
                Startup: null,
                AntiFake: null,
                Battery: new BatteryInfo(50000, 45000, 90, 50, 80, "Charging") { IsOnAcPower = true },
                Hardware: null,
                OverallScore: 88,
                VerdictBand: "Good",
                VerdictBrushKey: "Info",
                RiskBullets: Array.Empty<string>(),
                ModuleErrors: Array.Empty<string>(),
                Storage: new StorageHealthInfo("C:", 98, 40, 200, "Good", SmartVerificationConfidence.High));

            vm.ApplySession(session);
            var camItem = vm.PeripheralItems.First(p => p.TestNameKey == TestNames.Camera);
            camItem.Status = TestStatus.Failed;
            camItem.Details = "No frame";
            vm.BuildPlainSummaryAndVerdict();

            camItem.Status.Should().Be(TestStatus.Warning);
            camItem.CrossCheckNote.Should().NotBeNullOrWhiteSpace();

            var combined = vm.BuildCombinedReport(session);
            var camResult = combined.TestResults.Single(r => r.TestName == camItem.Title);
            camResult.Status.Should().Be(TestStatus.Warning);
            camResult.Message.Should().Contain("No frame").And.Contain(camItem.CrossCheckNote!);
        }
        finally
        {
            store.ClearAll();
        }
    }
}
