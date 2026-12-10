using LaptopTesterPro.Tests.Helpers;
using System.Xml.Linq;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests;

[Collection("TestResultsStore")]
public class GuidedExperienceV50Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VERSION")) &&
                Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root.");
    }

    private static LocalizationService CreateEnLoc()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        return loc;
    }

    private static ShopCheckoutSession CreateHealthySession(ShopCheckoutMode mode = ShopCheckoutMode.Buy) =>
        new(
            SessionId: "guided-ok-01",
            StartedAt: DateTime.UtcNow.AddSeconds(-5),
            CompletedAt: DateTime.UtcNow,
            Mode: mode,
            Note: "UnitTest",
            Drivers: new DriverHealthReport(20, 0, 100, "Healthy", Array.Empty<DriverDeviceIssue>(), DateTime.UtcNow, null),
            Startup: new StartupAuditReport(4, 0, 2, 2, 100, "Healthy", Array.Empty<StartupAuditItem>(), DateTime.UtcNow, null),
            AntiFake: new AntiFakeReport(
                false,
                SpoofingRisk.None,
                new List<SpoofingIndicator>(),
                new List<string>(),
                new List<SourceComparison>(),
                DateTime.UtcNow),
            Battery: new BatteryInfo(52000, 49000, 82, 30, 94.0, "OK"),
            Hardware: new HardwareReport(
                new SystemInfo("Dell", "XPS 13", "SN001", "1.0", "Win11"),
                new CpuInfo("Core i7-1360P", "Intel", 12, 16, 5000, "x64"),
                new RamInfo(16L * 1024 * 1024 * 1024, 5200, "Samsung", 2, "LPDDR5"),
                new List<GpuInfo> { new("Intel Iris Xe", "Intel", 1024L * 1024 * 1024, "31.0") },
                new List<StorageInfo>(),
                null,
                DateTime.Now),
            OverallScore: 95,
            VerdictBand: "Healthy",
            VerdictBrushKey: "Success",
            RiskBullets: new[] { "No major risks flagged in suite modules." },
            ModuleErrors: Array.Empty<string>(),
            Storage: new StorageHealthInfo("C:", 98, 35, 100, "Healthy"));

    [Fact]
    public void AppSettings_ResolveIsSimpleMode_DefaultsToSimpleOnWindowsAndProOnWinPe()
    {
        AppSettings.ResolveIsSimpleMode("", isWinPe: false).Should().BeTrue();
        AppSettings.ResolveIsSimpleMode("", isWinPe: true).Should().BeFalse();
        AppSettings.ResolveIsSimpleMode("Simple", isWinPe: true).Should().BeTrue();
        AppSettings.ResolveIsSimpleMode("Pro", isWinPe: false).Should().BeFalse();
    }

    [Fact]
    public void MainViewModel_UiModeToggle_AndGuidedReturnBarLifecycle_WorkEndToEnd()
    {
        var settings = new AppSettings();
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.SetupGet(s => s.Settings).Returns(settings);

        var winPeMock = new Mock<IWinPeEnvironment>();
        winPeMock.SetupGet(w => w.IsWinPe).Returns(false);

        var loc = CreateEnLoc();
        var sc = new ServiceCollection();
        sc.AddSingleton<ISettingsService>(settingsMock.Object);
        sc.AddSingleton<IWinPeEnvironment>(winPeMock.Object);
        sc.AddSingleton<ILocalizationService>(loc);
        sc.AddTransient<ShopCheckoutService>(_ => null!);
        sc.AddTransient<GuidedCheckViewModel>(_ => new GuidedCheckViewModel(
            new Mock<IShopCheckoutService>().Object,
            localization: loc));
        sc.AddTransient<DisplayTestViewModel>();
        sc.AddSingleton<DashboardViewModel>(_ => new DashboardViewModel(loc, null, null, null, winPeMock.Object));
        var sp = sc.BuildServiceProvider();

        using var mainVm = new MainViewModel(sp);
        mainVm.IsSimpleMode.Should().BeTrue("Windows desktop defaults to Simple Mode");
        mainVm.IsProMode.Should().BeFalse();

        mainVm.ToggleUiModeCommand.Execute(null);
        mainVm.IsSimpleMode.Should().BeFalse();
        mainVm.IsProMode.Should().BeTrue();
        settings.UiMode.Should().Be("Pro");
        settingsMock.Verify(s => s.Save(), Times.AtLeastOnce);

        mainVm.OpenGuidedCheck(GuidedCheckPreset.BuyUsed);
        mainVm.CurrentPage.Should().Be(NavigationPages.GuidedCheck);
        var guidedVm = mainVm.CurrentView.Should().BeOfType<GuidedCheckViewModel>().Subject;
        guidedVm.SelectedPreset.Should().Be(GuidedCheckPreset.BuyUsed);

        mainVm.OpenPeripheralTestFromGuidedCheck(guidedVm, NavigationPages.Display);
        mainVm.IsReturningToGuidedCheck.Should().BeTrue();
        mainVm.CurrentPage.Should().Be(NavigationPages.Display);

        mainVm.ReturnToGuidedCheckCommand.Execute(null);
        mainVm.IsReturningToGuidedCheck.Should().BeFalse();
        mainVm.CurrentPage.Should().Be(NavigationPages.GuidedCheck);
        mainVm.CurrentView.Should().BeSameAs(guidedVm);
    }

    [Fact]
    public async Task GuidedCheckViewModel_PresetsPeripheralsAndTrafficLightVerdict_WorkConsistently()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = CreateEnLoc();
            var healthy = CreateHealthySession();
            var checkoutMock = new Mock<IShopCheckoutService>();
            checkoutMock.Setup(s => s.RunAsync(It.IsAny<ShopCheckoutRequest>(), It.IsAny<IProgress<ShopCheckoutProgress>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(healthy);

            using var vm = new GuidedCheckViewModel(checkoutMock.Object, localization: loc);
            vm.CurrentStep.Should().Be(1);
            vm.PeripheralItems.Should().HaveCount(6);

            // BuyUsed -> Step 3 Peripherals
            await vm.StartAutoScanCommand.ExecuteAsync(null);
            vm.CurrentStep.Should().Be(3);

            // Mark Display Passed, Speaker Failed
            var display = vm.PeripheralItems.Single(p => p.TestNameKey == TestNames.Display);
            var speaker = vm.PeripheralItems.Single(p => p.TestNameKey == TestNames.Speaker);
            vm.MarkPeripheralPassCommand.Execute(display);
            vm.MarkPeripheralFailCommand.Execute(speaker);

            display.Status.Should().Be(TestStatus.Passed);
            speaker.Status.Should().Be(TestStatus.Failed);
            TestResultsStore.Instance.GetResult(TestNames.Speaker)!.Status.Should().Be(TestStatus.Failed);

            // Advance to Verdict -> Failed peripheral forces Red Traffic-Light Verdict with plain advice
            vm.GoToVerdictCommand.Execute(null);
            vm.CurrentStep.Should().Be(4);
            vm.VerdictLevel.Should().Be("Red");
            vm.IsRedVerdict.Should().BeTrue();
            vm.PlainAdviceItems.Should().Contain(a => a.Contains(speaker.Title, StringComparison.OrdinalIgnoreCase));

            // HealthCheck preset -> skips Step 3 directly to Step 4 Green when healthy
            TestResultsStore.Instance.ClearAll();
            vm.StartNewCheckCommand.Execute(null);
            vm.SelectHealthCheckPresetCommand.Execute(null);
            await vm.StartAutoScanCommand.ExecuteAsync(null);
            vm.CurrentStep.Should().Be(4);
            vm.VerdictLevel.Should().Be("Green");
            vm.IsGreenVerdict.Should().BeTrue();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void GuidedCheckViewModel_AbnormalBattery_TriggersCalibratedYellowVerdictAndPlainAdvice()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = CreateEnLoc();
            var healthy = CreateHealthySession();
            var abnormalBatt = new BatteryInfo(44574, 44141, 0, 13, 99.0, "OK")
            {
                VoltageV = 6.735,
                IsOnAcPower = true,
                IsAbnormal = true
            };
            var badBattSession = healthy with
            {
                Battery = abnormalBatt,
                OverallScore = 74,
                VerdictBand = "Fair",
                VerdictBrushKey = "WarningLight",
                RiskBullets = new[] { "Battery: faulty cell — won't charge (0%, 6.7V; replaceable)" }
            };

            using var vm = new GuidedCheckViewModel(new Mock<IShopCheckoutService>().Object, localization: loc);
            vm.ApplySession(badBattSession);
            vm.SkipPeripheralsCommand.Execute(null);

            vm.CurrentStep.Should().Be(4);
            vm.VerdictLevel.Should().Be("Yellow");
            vm.IsYellowVerdict.Should().BeTrue();
            vm.DetailBattery.Should().NotContain("99%");
            vm.PlainAdviceItems.Should().Contain(a => a.Contains("0%", StringComparison.OrdinalIgnoreCase));
            TestResultsStore.Instance.GetResult(TestNames.Battery)!.Status.Should().Be(TestStatus.Failed);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void ReportViewModel_TrafficLightAndRetest_WorkAndPreserveEmptyInvariant()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = CreateEnLoc();
            var reportVm = new ReportViewModel(null, null, null, null, loc);

            // Empty invariant preserved
            reportVm.TotalTests.Should().Be(17);
            reportVm.HasResults.Should().BeFalse();

            // Adding failed battery (replaceable part) flips Traffic-Light to Yellow, not Red (P1-01)
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Failed, "0% (6.7V — abnormal)");
            reportVm.HasResults.Should().BeTrue();
            reportVm.IsTrafficYellow.Should().BeTrue();
            reportVm.IsTrafficRed.Should().BeFalse();
            reportVm.OverallStatusColor.Should().Be("Warning");
            reportVm.AttentionHighlights.Should().HaveCount(1);

            var batRow = reportVm.HardwareResults.Single(r => r.TestKey == TestNames.Battery);
            batRow.CanRetest.Should().BeTrue();
            batRow.TargetPage.Should().Be(NavigationPages.Battery);

            // Adding failed deal-breaker (Storage) flips Traffic-Light to Red
            TestResultsStore.Instance.UpdateResult(TestNames.Storage, TestStatus.Failed, "SMART failure");
            reportVm.IsTrafficRed.Should().BeTrue();
            reportVm.OverallStatusColor.Should().Be("Error");

            // P2-10: SystemInfo.DisplayName & shopCheckout.detail.hardware never repeat vendor ("HP HP ...")
            var hpSystem = new SystemInfo("HP", "HP EliteBook 820 G3", "SN", "N75", "Windows 11");
            hpSystem.DisplayName.Should().Be("HP EliteBook 820 G3");
            var hwDetail = string.Format(loc.Get("shopCheckout.detail.hardware"), hpSystem.DisplayName, "i7", 16.0, "HD 520");
            hwDetail.Should().StartWith("HW: HP EliteBook 820 G3 ·");
            hwDetail.Should().NotContain("HP HP");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void V500_GuidedCheckAndMainWindowXaml_LoadCleanlyAndContainAllAutomationIds()
    {
        var repo = FindRepoRoot();
        var guidedDoc = XDocument.Load(Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "GuidedCheckView.xaml"));
        var guidedIds = guidedDoc.Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(a => a.Value)
            .ToHashSet(StringComparer.Ordinal);

        guidedIds.Should().Contain(new[]
        {
            "GuidedCheckView",
            "GuidedCheckPresetBuyUsed",
            "GuidedCheckPresetHealth",
            "GuidedCheckPresetFull",
            "GuidedCheckStartButton",
            "GuidedCheckSkipPeripheralsButton",
            "GuidedCheckGoVerdictButton",
            "GuidedCheckVerdictBanner",
            "GuidedCheckExportPdfButton",
            "GuidedCheckOpenReportButton"
        });

        var mainDoc = XDocument.Load(Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml"));
        var mainIds = mainDoc.Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(a => a.Value)
            .ToHashSet(StringComparer.Ordinal);

        mainIds.Should().Contain(new[]
        {
            "ShellSidebar",
            "GuidedCheckReturnBar",
            "GuidedCheckReturnButton",
            "GuidedPeripheralSkipButton",
            "GuidedPeripheralFailButton",
            "GuidedPeripheralPassButton"
        });
        mainIds.Should().NotContain("ShellUiModeToggle");
    }

    [Fact]
    public void GuidedPeripheralItem_UntestedStatus_UsesLocalizedNotTested_NotRawKey()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("vi");
            using var vm = new GuidedCheckViewModel(new Mock<IShopCheckoutService>().Object, localization: loc);

            foreach (var item in vm.PeripheralItems)
            {
                item.StatusText.Should().NotBeNullOrWhiteSpace();
                item.StatusText.Should().NotBe("hub.status.pending");
                item.StatusText.Should().NotContain(".");
                item.ToString().Should().NotContain("LaptopTesterPro.UI.ViewModels");
            }

            // Verify every mapped TestStatus resolves without raw key leaks
            var sample = vm.PeripheralItems[0];
            foreach (var status in new[] { TestStatus.Passed, TestStatus.Failed, TestStatus.Warning, TestStatus.Skipped, TestStatus.NotStarted })
            {
                sample.Status = status;
                sample.NotifyStatusText(loc.Get);
                sample.StatusText.Should().NotBeNullOrWhiteSpace();
                sample.StatusText.Should().NotContain(".");
            }
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void GuidedPeripheralItem_ActionNames_AreUniqueAcrossAllSixPeripherals()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = CreateEnLoc();
            using var vm = new GuidedCheckViewModel(new Mock<IShopCheckoutService>().Object, localization: loc);

            vm.PeripheralItems.Should().HaveCount(6);

            vm.PeripheralItems.Select(p => p.OpenActionName).Should().OnlyHaveUniqueItems()
                .And.AllSatisfy(name => name.Should().NotBeNullOrWhiteSpace());
            vm.PeripheralItems.Select(p => p.PassActionName).Should().OnlyHaveUniqueItems()
                .And.AllSatisfy(name => name.Should().NotBeNullOrWhiteSpace());
            vm.PeripheralItems.Select(p => p.FailActionName).Should().OnlyHaveUniqueItems()
                .And.AllSatisfy(name => name.Should().NotBeNullOrWhiteSpace());

            foreach (var item in vm.PeripheralItems)
            {
                item.OpenActionName.Should().Contain(item.Title);
                item.PassActionName.Should().Contain(item.Title);
                item.FailActionName.Should().Contain(item.Title);
            }
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void GuidedCheck_PublishAutoResultsToStore_UsesLocalizedDetails_InVietnamese()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("vi");
            var session = CreateHealthySession() with
            {
                Drivers = new DriverHealthReport(152, 2, 72, "Warning", Array.Empty<DriverDeviceIssue>(), DateTime.UtcNow, null),
                Startup = new StartupAuditReport(8, 1, 2, 3, 85, "Good", Array.Empty<StartupAuditItem>(), DateTime.UtcNow, null)
            };

            using var vm = new GuidedCheckViewModel(new Mock<IShopCheckoutService>().Object, localization: loc);
            vm.ApplySession(session);

            var drv = TestResultsStore.Instance.GetResult(TestNames.DriverHealth);
            drv.Should().NotBeNull();
            drv!.Details.Should().NotContain("problems ");
            drv.Details.Should().Contain("thiết bị lỗi").And.Contain("điểm");

            var startup = TestResultsStore.Instance.GetResult(TestNames.StartupAudit);
            startup.Should().NotBeNull();
            startup!.Details.Should().NotContain("medium risk");
            startup.Details.Should().Contain("rủi ro trung bình");

            var af = TestResultsStore.Instance.GetResult(TestNames.AntiFake);
            af.Should().NotBeNull();
            af!.Details.Should().Contain("rủi ro");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void ReportViewModel_PartialPassWithoutWarnings_ShowsPartialTitleInsteadOfMinorWarnings()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("vi");
            var reportVm = new ReportViewModel(null, null, null, null, loc);

            TestResultsStore.Instance.UpdateResult(TestNames.Hardware, TestStatus.Passed, "CPU i7 · 24 GB");
            reportVm.HasResults.Should().BeTrue();
            reportVm.IsTrafficYellow.Should().BeTrue();
            reportVm.TrafficLightTitle.Should().Be(loc.Get("report.verdictPartial"));
            reportVm.TrafficLightTitle.Should().NotBe(loc.Get("report.verdictYellow"));
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task BatteryTestViewModel_AbnormalBattery_NotChargingAndHidesDuplicateOriginBanner()
    {
        // Battery observed stuck at 0% on AC for the full confirmation window (P1-02).
        using var zeroChargeScope = ZeroChargeTestScope.Confirmed();
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("vi");
            var batMock = new Mock<IBatteryTestService>();
            batMock.Setup(b => b.DetectInstalledApps())
                .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
            batMock.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
                new BatteryDetailInfo(
                    Chemistry: "Li-Ion",
                    Manufacturer: "Hewlett-Packard",
                    DesignCapacityMWh: 44574,
                    FullChargeCapacityMWh: 44141,
                    CurrentChargeMWh: 0,
                    ChargePercent: 0,
                    CycleCount: 13,
                    HealthPercent: 99.0,
                    VoltageV: 6.735,
                    CurrentRateW: 0,
                    Status: loc.Get("battery.charging"),
                    EstimatedRuntime: null,
                    BatteryOriginWarning: string.Format(loc.Get("battery.abnormalLowVoltage"), 6.735)));

            using var vm = new BatteryTestViewModel(batMock.Object, new ExpertAdvisorService(loc), loc);
            await vm.RunBatteryTestCommand.ExecuteAsync(null);

            vm.IsAbnormalBattery.Should().BeTrue();
            vm.IsCharging.Should().BeFalse();
            vm.ChargingStatus.Should().Be(loc.Get("battery.notCharging"));
            vm.HasBatteryOriginWarning.Should().BeTrue();
            vm.ShowSecondaryOriginWarning.Should().BeFalse();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void PhysicalInspectionViewModel_AllItems_HaveUniqueActionNames()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("vi");
        var vm = new PhysicalInspectionViewModel(loc, null, () => true);

        vm.InspectionItems.Should().HaveCountGreaterThanOrEqualTo(19);
        vm.InspectionItems.Select(i => i.PassActionName).Should().OnlyHaveUniqueItems();
        vm.InspectionItems.Select(i => i.WarnActionName).Should().OnlyHaveUniqueItems();
        vm.InspectionItems.Select(i => i.FailActionName).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void MainWindowXaml_LeftSidebar_RoutesCheckupAndUnifiedTools()
    {
        var repo = FindRepoRoot();
        var mainDoc = XDocument.Load(Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml"));
        var homeBtn = mainDoc.Descendants()
            .First(e => e.Attributes().Any(a => a.Name.LocalName == "AutomationProperties.AutomationId" && a.Value == "MainNavHome"));
        var toolsBtn = mainDoc.Descendants()
            .First(e => e.Attributes().Any(a => a.Name.LocalName == "AutomationProperties.AutomationId" && a.Value == "MainNavHardware"));

        ((string?)homeBtn.Attribute("CommandParameter")).Should().Be("Dashboard");
        ((string?)toolsBtn.Attribute("CommandParameter")).Should().Be("HardwareHub");
    }
}
