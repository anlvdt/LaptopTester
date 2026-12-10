using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Tests.Helpers;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;

namespace LaptopTesterPro.Tests;

[Collection("TestResultsStore")]
public class SmarterTrackingV41Tests
{
    private static readonly string UiRoot = Path.Combine(AuditHelper.GetSourceRoot(), "LaptopTesterPro.UI");

    private static string ReadView(string fileName) =>
        File.ReadAllText(Path.Combine(UiRoot, "Views", fileName));

    [Fact]
    public void TestResultsStore_ExposesNewConstants_UtcTimestamps_AndResultsChanged()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            TestNames.DriverHealth.Should().Be("testName.driverHealth");
            TestNames.StartupAudit.Should().Be("testName.startupAudit");
            TestNames.License.Should().Be("testName.license");
            TestNames.Physical.Should().Be("testName.physical");
            TestNames.Charger.Should().Be("testName.charger");

            int changedCount = 0;
            void Handler(object? _, EventArgs __) => changedCount++;
            TestResultsStore.Instance.ResultsChanged += Handler;

            try
            {
                TestResultsStore.Instance.UpdateResult(TestNames.DriverHealth, TestStatus.Passed, "All OK");
                changedCount.Should().Be(1);

                var entry = TestResultsStore.Instance.GetResult(TestNames.DriverHealth);
                entry.Should().NotBeNull();
                entry!.Source.Should().Be(TestSource.Manual);
                entry.LastUpdatedUtc.Kind.Should().Be(DateTimeKind.Utc);
                entry.TimestampUtc.Should().Be(entry.LastUpdatedUtc);

                TestResultsStore.Instance.ClearAll();
                changedCount.Should().Be(2);
            }
            finally
            {
                TestResultsStore.Instance.ResultsChanged -= Handler;
            }
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task FiveNewDiagnosticViewModels_UpdateTestResultsStoreWithManualSource()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");

            // 1. DriverHealthViewModel
            var driverSvc = new Mock<IDriverHealthService>();
            driverSvc.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DriverHealthReport(40, 1, 80, "Fair", Array.Empty<DriverDeviceIssue>(), DateTime.Now, null));
            using (var driverVm = new DriverHealthViewModel(driverSvc.Object, loc))
            {
                await driverVm.AnalyzeCommand.ExecuteAsync(null);
            }
            var driverEntry = TestResultsStore.Instance.GetResult(TestNames.DriverHealth);
            driverEntry.Should().NotBeNull();
            driverEntry!.Status.Should().Be(TestStatus.Warning);
            driverEntry.Source.Should().Be(TestSource.Manual);
            driverEntry.Details.Should().NotBeNullOrWhiteSpace();

            // 2. StartupAuditViewModel
            var startupSvc = new Mock<IStartupAuditService>();
            startupSvc.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new StartupAuditReport(8, 0, 8, 0, 95, "Healthy", Array.Empty<StartupAuditItem>(), DateTime.Now, null));
            using (var startupVm = new StartupAuditViewModel(startupSvc.Object, loc))
            {
                await startupVm.AnalyzeCommand.ExecuteAsync(null);
            }
            var startupEntry = TestResultsStore.Instance.GetResult(TestNames.StartupAudit);
            startupEntry.Should().NotBeNull();
            startupEntry!.Status.Should().Be(TestStatus.Passed);
            startupEntry.Source.Should().Be(TestSource.Manual);

            // 3. LicenseCheckViewModel
            var licenseSvc = new Mock<ILicenseCheckService>();
            licenseSvc.Setup(s => s.CheckWindowsLicenseAsync())
                .ReturnsAsync(new LicenseInfo
                {
                    Status = "Licensed",
                    LicenseType = "Retail",
                    Edition = "Windows 11 Pro",
                    IsActivated = true,
                    IsPermanent = true
                });
            var licenseVm = new LicenseCheckViewModel(licenseSvc.Object, loc);
            await licenseVm.CheckLicenseCommand.ExecuteAsync(null);
            var licenseEntry = TestResultsStore.Instance.GetResult(TestNames.License);
            licenseEntry.Should().NotBeNull();
            licenseEntry!.Status.Should().Be(TestStatus.Passed);
            licenseEntry.Source.Should().Be(TestSource.Manual);
            licenseEntry.Details.Should().Contain("Windows 11 Pro");

            // 4. PhysicalInspectionViewModel (un-inspected init does NOT pollute store)
            var physicalVm = new PhysicalInspectionViewModel(loc);
            TestResultsStore.Instance.HasResult(TestNames.Physical).Should().BeFalse();
            physicalVm.MarkAllPassedCommand.Execute(null);
            TestResultsStore.Instance.GetResult(TestNames.Physical)!.Status.Should().Be(TestStatus.Passed);
            physicalVm.MarkAsFailedCommand.Execute(physicalVm.CaseItems[0]);
            var physicalEntry = TestResultsStore.Instance.GetResult(TestNames.Physical);
            physicalEntry.Should().NotBeNull();
            physicalEntry!.Status.Should().Be(TestStatus.Failed);
            physicalEntry.Source.Should().Be(TestSource.Manual);

            // 5. ChargerTestViewModel
            var chargerSvc = new Mock<IChargerTestService>();
            chargerSvc.Setup(s => s.GetBatteryCapacityWh()).Returns(50);
            chargerSvc.Setup(s => s.GetPowerStatus()).Returns(new ChargerPowerStatus(true, true, 65, 65.0, 20.0));
            chargerSvc.Setup(s => s.AssessAdapter(It.IsAny<List<double>>(), It.IsAny<int?>(), It.IsAny<double>()))
                .Returns(new ChargerAssessment("charger.chargeFast", "Success", 65, 65, false));
            using (var chargerVm = new ChargerTestViewModel(chargerSvc.Object, loc))
            {
                chargerVm.StopTestCommand.Execute(null);
            }
            var chargerEntry = TestResultsStore.Instance.GetResult(TestNames.Charger);
            chargerEntry.Should().NotBeNull();
            chargerEntry!.Status.Should().Be(TestStatus.Passed);
            chargerEntry.Source.Should().Be(TestSource.Manual);
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void Hubs_SubscribeToResultsChanged_UpdateBadgesAndCounts_AndTrimDuplicateTiles()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");

            using var hwHub = new HardwareHubViewModel(loc);
            using var devHub = new DeviceHubViewModel(loc);

            hwHub.TestedCount.Should().Be(0);
            hwHub.TotalCount.Should().Be(11);
            hwHub.CompletionSummary.Should().Contain("0/11");
            hwHub.DriverHealthStatus.Status.Should().Be(TestStatus.NotStarted);

            devHub.TestedCount.Should().Be(0);
            devHub.TotalCount.Should().Be(10);
            devHub.CompletionSummary.Should().Contain("0/10");
            devHub.LicenseStatus.Status.Should().Be(TestStatus.NotStarted);

            TestResultsStore.Instance.UpdateResult(TestNames.DriverHealth, TestStatus.Warning, "1 issue");
            TestResultsStore.Instance.UpdateResult(TestNames.Charger, TestStatus.Passed, "65W");
            TestResultsStore.Instance.UpdateResult(TestNames.License, TestStatus.Passed, "Retail");
            TestResultsStore.Instance.UpdateResult(TestNames.WiFi, TestStatus.Failed, "No adapter");

            hwHub.DriverHealthStatus.Status.Should().Be(TestStatus.Warning);
            hwHub.ChargerStatus.Status.Should().Be(TestStatus.Passed);
            hwHub.TestedCount.Should().Be(2);
            hwHub.CompletionSummary.Should().Contain("2/11");

            devHub.LicenseStatus.Status.Should().Be(TestStatus.Passed);
            devHub.ConnectivityStatus.Status.Should().Be(TestStatus.Failed);
            devHub.TestedCount.Should().Be(2);
            devHub.CompletionSummary.Should().Contain("2/10");

            var hwXaml = ReadView("HardwareHubView.xaml");
            hwXaml.Should().Contain("HardwareHubAntiFakeTile");
            hwXaml.Should().Contain("HardwareHubBiosTile");
            hwXaml.Should().NotContain("MainWindow.CommandPaletteHint");

            var devXaml = ReadView("DeviceHubView.xaml");
            devXaml.Should().NotContain("DeviceHubAntiFakeTile");
            devXaml.Should().NotContain("DeviceHubBiosTile");
            devXaml.Should().NotContain("MainWindow.CommandPaletteHint");
            devXaml.Should().Contain("DeviceHubLicenseTile");
            devXaml.Should().Contain("DeviceHubPhysicalTile");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void ReportViewModel_Preserves17EmptyInvariant_IncludesNewModulesDynamically_AndSavesToHistory()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");
            var historyMock = new Mock<ITestHistoryService>();

            using var vm = new ReportViewModel(
                reportService: null,
                hardwareService: null,
                localization: loc,
                historyService: historyMock.Object);

            // Empty invariant
            vm.TotalTests.Should().Be(17);
            vm.HasResults.Should().BeFalse();
            vm.HardwareResults.Should().HaveCount(8);
            vm.DeviceResults.Should().HaveCount(9);

            // Guard: SaveToHistory on empty report does not save
            vm.SaveToHistoryCommand.Execute(null);
            historyMock.Verify(h => h.SaveSession(It.IsAny<TestSession>()), Times.Never);

            // Add all 5 new modules dynamically
            TestResultsStore.Instance.UpdateResult(TestNames.DriverHealth, TestStatus.Passed, "0 issues");
            TestResultsStore.Instance.UpdateResult(TestNames.StartupAudit, TestStatus.Warning, "2 medium risk");
            TestResultsStore.Instance.UpdateResult(TestNames.Charger, TestStatus.Passed, "65W PD");
            TestResultsStore.Instance.UpdateResult(TestNames.License, TestStatus.Passed, "Retail");
            TestResultsStore.Instance.UpdateResult(TestNames.Physical, TestStatus.Passed, "19/19");

            vm.HasResults.Should().BeTrue();
            vm.TotalTests.Should().Be(22);
            vm.PassedTests.Should().Be(4);
            vm.WarningTests.Should().Be(1);
            vm.HardwareResults.Should().HaveCount(11);
            vm.DeviceResults.Should().HaveCount(11);

            vm.SaveToHistoryCommand.Execute(null);
            historyMock.Verify(h => h.SaveSession(It.Is<TestSession>(s =>
                s.TotalTests == 5 &&
                s.PassedTests == 4 &&
                s.WarningTests == 1 &&
                s.Results.Any(r => r.TestName == TestNames.DriverHealth) &&
                s.Results.Any(r => r.TestName == TestNames.Charger))), Times.Once);
            vm.StatusMessage.Should().NotBeNullOrWhiteSpace().And.NotBe("report.savedToHistory");

            var reportXaml = ReadView("ReportView.xaml");
            reportXaml.Should().Contain("ReportSaveToHistoryButton");
            reportXaml.Should().Contain("{DynamicResource Report.SaveToHistory}");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void HistoryViewModel_CompareLatest_SelectsTwoMostRecentSessions()
    {
        var previous = CompareData.Sessions;
        try
        {
            var oldest = new TestSession { Id = "s-old", Date = new DateTime(2026, 1, 1), MachineName = "PC-Old" };
            var mid = new TestSession { Id = "s-mid", Date = new DateTime(2026, 2, 1), MachineName = "PC-Mid" };
            var newest = new TestSession { Id = "s-new", Date = new DateTime(2026, 3, 1), MachineName = "PC-New" };

            var historyMock = new Mock<ITestHistoryService>();
            historyMock.Setup(h => h.GetAllSessions()).Returns(new List<TestSession> { newest, mid, oldest });
            historyMock.Setup(h => h.GetSessionsForComparison(2)).Returns(new List<TestSession> { newest, mid });

            var loc = new LocalizationService();
            using var vm = new HistoryViewModel(historyMock.Object, loc);

            vm.CanCompareLatest.Should().BeTrue();
            vm.CompareLatestCommand.Execute(null);

            CompareData.Sessions.Should().HaveCount(2);
            CompareData.Sessions.Select(s => s.Id).Should().ContainInOrder("s-mid", "s-new");
            vm.SelectedForCompare.Select(s => s.Id).Should().ContainInOrder("s-mid", "s-new");

            var historyXaml = ReadView("HistoryView.xaml");
            historyXaml.Should().Contain("HistoryCompareLatestButton");
            historyXaml.Should().Contain("{DynamicResource History.CompareLatest}");
        }
        finally
        {
            CompareData.Sessions = previous;
        }
    }

    [Fact]
    public void CompareViewModel_ClassifiesDiffs_AndLocalizesNewTestNamesWithoutRawKeys()
    {
        var previous = CompareData.Sessions;
        try
        {
            var enLoc = new LocalizationService();
            enLoc.SetLanguageWithoutNotify("en");

            var viLoc = new LocalizationService();
            viLoc.SetLanguageWithoutNotify("vi");

            foreach (var key in TestNames.ExtendedTestNames)
            {
                CompareViewModel.ResolveTestDisplayName(key, enLoc).Should().NotBe(key).And.NotStartWith("testName.");
                CompareViewModel.ResolveTestDisplayName(key, viLoc).Should().NotBe(key).And.NotStartWith("testName.");
                CompareViewModel.ResolveTestDisplayName(key, null).Should().NotBe(key).And.NotStartWith("testName.");
            }

            CompareData.Sessions = new List<TestSession>
            {
                new()
                {
                    Id = "s1",
                    Date = new DateTime(2026, 3, 1),
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = TestNames.DriverHealth, Status = "Failed", Details = "Code 43" },
                        new() { TestName = TestNames.StartupAudit, Status = "Passed", Details = "5 items" },
                        new() { TestName = TestNames.License, Status = "Passed", Details = "Retail" },
                        new() { TestName = TestNames.Physical, Status = "Passed", Details = "19/19" }
                    }
                },
                new()
                {
                    Id = "s2",
                    Date = new DateTime(2026, 3, 2),
                    Results = new List<TestResultItem>
                    {
                        new() { TestName = TestNames.DriverHealth, Status = "Passed", Details = "0 issues" },
                        new() { TestName = TestNames.StartupAudit, Status = "Warning", Details = "1 risk" },
                        new() { TestName = TestNames.License, Status = "Passed", Details = "Retail" },
                        new() { TestName = TestNames.Physical, Status = "Passed", Details = "19/19" },
                        new() { TestName = TestNames.Charger, Status = "Passed", Details = "65W" }
                    }
                }
            };

            var vm = new CompareViewModel(enLoc);
            vm.HasSessions.Should().BeTrue();
            vm.ImprovedCount.Should().Be(1);
            vm.RegressedCount.Should().Be(1);
            vm.ChangedCount.Should().Be(1);
            vm.UnchangedCount.Should().Be(2);

            vm.CompareRows.Single(r => r.TestName == CompareViewModel.ResolveTestDisplayName(TestNames.DriverHealth, enLoc))
                .DiffKind.Should().Be(CompareDiffKind.Improved);
            vm.CompareRows.Single(r => r.TestName == CompareViewModel.ResolveTestDisplayName(TestNames.StartupAudit, enLoc))
                .DiffKind.Should().Be(CompareDiffKind.Regressed);
            vm.CompareRows.Single(r => r.TestName == CompareViewModel.ResolveTestDisplayName(TestNames.Charger, enLoc))
                .DiffKind.Should().Be(CompareDiffKind.Changed);
            vm.CompareRows.Single(r => r.TestName == CompareViewModel.ResolveTestDisplayName(TestNames.License, enLoc))
                .DiffKind.Should().Be(CompareDiffKind.Unchanged);
        }
        finally
        {
            CompareData.Sessions = previous;
        }
    }

    [Fact]
    public async Task BiosAndGameCompatViewModels_UpdateTestResultsStore_AndHardwareHubBadges()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");

            using var hwHub = new HardwareHubViewModel(loc);
            hwHub.TotalCount.Should().Be(11);
            hwHub.BiosStatus.Status.Should().Be(TestStatus.NotStarted);
            hwHub.GameCompatStatus.Status.Should().Be(TestStatus.NotStarted);

            var biosVm = new BIOSCheckViewModel(loc);
            biosVm.SetBiosOk();

            var biosEntry = TestResultsStore.Instance.GetResult(TestNames.Bios);
            biosEntry.Should().NotBeNull();
            biosEntry!.Status.Should().Be(TestStatus.Passed);
            biosEntry.Source.Should().Be(TestSource.Manual);
            hwHub.BiosStatus.Status.Should().Be(TestStatus.Passed);
            hwHub.TestedCount.Should().Be(1);

            biosVm.SetBiosFail();
            TestResultsStore.Instance.GetResult(TestNames.Bios)!.Status.Should().Be(TestStatus.Failed);
            hwHub.BiosStatus.Status.Should().Be(TestStatus.Failed);

            var hwMock = new Mock<IHardwareService>();
            hwMock.Setup(h => h.GetCpuInfoAsync()).ReturnsAsync(new CpuInfo("Intel Core i7-6600U", "GenuineIntel", 2, 4, 2600, "x64"));
            hwMock.Setup(h => h.GetGpuInfoAsync()).ReturnsAsync(new List<GpuInfo> { new("Intel(R) HD Graphics 520", "Intel", 1024L * 1024 * 1024, "31.0") });
            hwMock.Setup(h => h.GetRamInfoAsync()).ReturnsAsync(new RamInfo(24L * 1024 * 1024 * 1024, 2133, "Corsair", 2));
            hwMock.Setup(h => h.GetStorageInfoAsync()).ReturnsAsync(new List<StorageInfo>
            {
                new("SanDisk SD6SN1M-256G-1006", 256_052_966_400L, "Fixed hard disk media", "IDE", "S1"),
                new("KINGSTON SA400M8120G SCSI Disk Device", 120_031_511_040L, "External hard disk media", "SCSI", "S2") { BusType = 7 },
                new("Kingmax USB2.0 FlashDisk USB Device", 32_498_081_280L, "Removable Media", "USB", "S3") { BusType = 7 }
            });

            var gameMock = new Mock<IGameCompatibilityService>();
            gameMock.Setup(g => g.EstimateCpuScore(It.IsAny<string>())).Returns(3500);
            gameMock.Setup(g => g.EstimateGpuScore(It.IsAny<string>())).Returns(400);
            gameMock.Setup(g => g.EvaluateAllGames(3500, 400, 24, 256))
                .Returns(new List<GameCompatibilityResult>
                {
                    new()
                    {
                        GameId = "web",
                        GameName = "Web Game",
                        Category = "Web Game",
                        Playability = GamePlayability.Playable,
                        PlayabilityText = "Playable",
                        EstimatedFps = "30-45 FPS",
                        MeetsCpu = true,
                        MeetsGpu = true,
                        MeetsRam = true,
                        MeetsStorage = true
                    }
                });

            using var gameVm = new GameCompatibilityViewModel(gameMock.Object, hwMock.Object, loc);
            await gameVm.EvaluateGamesCommand.ExecuteAsync(null);

            gameVm.StorageGB.Should().Be(256);
            gameVm.PlayableCount.Should().Be(1);

            var gameEntry = TestResultsStore.Instance.GetResult(TestNames.GameCompat);
            gameEntry.Should().NotBeNull();
            gameEntry!.Status.Should().Be(TestStatus.Passed);
            gameEntry.Details.Should().Contain("CPU: 3,500");
            hwHub.GameCompatStatus.Status.Should().Be(TestStatus.Passed);
            hwHub.TestedCount.Should().Be(2);
            hwHub.CompletionSummary.Should().Contain("2/11");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task TemperatureViewModel_RefreshOnce_EmitsTemperatureResultToStore()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");

            var tempMock = new Mock<ITemperatureService>();
            tempMock.Setup(t => t.GetTemperaturesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Dictionary<string, float> { ["CPU: Temperature (WMI)"] = 45f });
            tempMock.Setup(t => t.GetFanSpeedsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Dictionary<string, float>());

            using var vm = new TemperatureViewModel(tempMock.Object, loc);
            await vm.RefreshOnceCommand.ExecuteAsync(null);

            var entry = TestResultsStore.Instance.GetResult(TestNames.Temperature);
            entry.Should().NotBeNull();
            entry!.Status.Should().Be(TestStatus.Passed);
            entry.Details.Should().Contain("45°C");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task ChargerTestViewModel_ZeroWattDeadOrFullBattery_DiagnosesClearlyAndTicksDuration()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");

            var deadSvc = new Mock<IChargerTestService>();
            deadSvc.Setup(s => s.GetBatteryCapacityWh()).Returns(44.1);
            deadSvc.Setup(s => s.GetPowerStatus()).Returns(new ChargerPowerStatus(
                HasBattery: true,
                IsCharging: true,
                BatteryPercent: 0,
                WattageW: 0,
                VoltageV: 6.7,
                IsActivelyCharging: false));

            using (var vm = new ChargerTestViewModel(deadSvc.Object, loc))
            {
                await vm.StartTestCommand.ExecuteAsync(null);
                vm.CurrentWattageText.Should().Be("0.0 W");
                vm.ChargingStatusColor.Should().Be("Warning");
                vm.ChargingStatusText.Should().Be(loc.Get("charger.acBatteryNotCharging"));
                vm.StatusText.Should().Contain("0%").And.Contain("6.7 V");
                vm.TestDurationText.Should().NotBe("--:--");

                vm.StopTestCommand.Execute(null);
                vm.AdapterAssessmentColor.Should().Be("Warning");
                vm.AdapterAssessmentText.Should().Be(loc.Get("charger.assessBatteryNotCharging"));
            }

            var storeEntry = TestResultsStore.Instance.GetResult(TestNames.Charger);
            storeEntry.Should().NotBeNull();
            storeEntry!.Status.Should().Be(TestStatus.Warning);

            var fullSvc = new Mock<IChargerTestService>();
            fullSvc.Setup(s => s.GetBatteryCapacityWh()).Returns(50.0);
            fullSvc.Setup(s => s.GetPowerStatus()).Returns(new ChargerPowerStatus(
                HasBattery: true,
                IsCharging: true,
                BatteryPercent: 95,
                WattageW: 0,
                VoltageV: 12.6,
                IsActivelyCharging: false));

            using (var fullVm = new ChargerTestViewModel(fullSvc.Object, loc))
            {
                await fullVm.StartTestCommand.ExecuteAsync(null);
                fullVm.CurrentWattageText.Should().Be("0.0 W");
                fullVm.ChargingStatusText.Should().Be(loc.Get("charger.acBatteryFull"));
                fullVm.StatusText.Should().Be(loc.Get("charger.batteryFullHint"));
                fullVm.StopTestCommand.Execute(null);
                fullVm.AdapterAssessmentText.Should().Be(loc.Get("charger.assessBatteryFull"));
            }
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public async Task AbnormalBattery_ZeroPercentOnAcWith99Capacity_IsConsistentAcrossAllModules()
    {
        // Battery observed stuck at 0% on AC for the full confirmation window (P1-02).
        using var zeroChargeScope = ZeroChargeTestScope.Confirmed();
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");

            var deadDetail = new BatteryDetailInfo(
                Manufacturer: "Hewlett-Packard",
                Chemistry: "Lithium-ion",
                DesignCapacityMWh: 44574,
                FullChargeCapacityMWh: 44141,
                CurrentChargeMWh: 0,
                ChargePercent: 0,
                CycleCount: 0,
                HealthPercent: 99.0,
                VoltageV: 6.735,
                CurrentRateW: 0,
                Status: loc.Get("battery.charging"),
                EstimatedRuntime: null,
                BatteryOriginWarning: string.Format(loc.Get("battery.abnormalStuckZero")));

            // 1. BatteryTestViewModel
            var battSvc = new Mock<IBatteryTestService>();
            battSvc.Setup(b => b.DetectInstalledApps())
                .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
            battSvc.Setup(b => b.IsOnAcPower()).Returns(true);
            battSvc.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(deadDetail);

            using (var battVm = new BatteryTestViewModel(battSvc.Object, new ExpertAdvisorService(loc), loc))
            {
                await battVm.RunBatteryTestCommand.ExecuteAsync(null);
                battVm.HealthPercent.Should().Be(0);
                battVm.HealthStatusKey.Should().Be("Poor");
                battVm.HealthStatus.Should().Be(loc.Get("battery.abnormalStatus"));
                battVm.BatteryAssessment.Should().NotBeNull();
                battVm.BatteryAssessment!.Tier.Should().Be(BatteryTier.Critical);
                battVm.BatteryAssessment.ShouldReplace.Should().BeTrue();
                TestResultsStore.Instance.GetResult(TestNames.Battery)!.Status.Should().Be(TestStatus.Failed);
            }

            // 2. QuickTestWizardViewModel Step 3
            TestResultsStore.Instance.ClearAll();
            using (var qtVm = new QuickTestWizardViewModel(
                new Mock<IHardwareService>().Object,
                battSvc.Object,
                new Mock<ITemperatureService>().Object,
                localization: loc))
            {
                await qtVm.RunStep3BatteryAsync(CancellationToken.None);
                qtVm.BatteryHealth.Should().Be(0);
                qtVm.BatteryStatus.Should().Be("Failed");
                qtVm.BatteryResult.Should().NotContain("99%").And.Contain(loc.Get("battery.abnormalStatus"));
                TestResultsStore.Instance.GetResult(TestNames.Battery)!.Status.Should().Be(TestStatus.Failed);
            }

            // 3. ShopCheckoutService + ShopCheckoutViewModel
            TestResultsStore.Instance.ClearAll();
            var abnormalInfo = new BatteryInfo(44574, 44141, 0, 0, 99.0, "OK")
            {
                VoltageV = 6.735,
                IsOnAcPower = true,
                IsAbnormal = true
            };

            ShopCheckoutService.ScoreBatteryPercent(abnormalInfo).Should().Be(0);
            ShopCheckoutService.HasCriticalFailure(null, null, abnormalInfo, null).Should().BeFalse();
            ShopCheckoutService.HasFixableMajorWarning(abnormalInfo, null).Should().BeTrue();
            ShopCheckoutService.GetVerdictBand(74, null, abnormalInfo, null, null).Should().Be("Fair");
            var bullets = ShopCheckoutService.BuildRiskBullets(null, null, null, abnormalInfo);
            bullets.Should().Contain(b => b.Contains("Battery:", StringComparison.OrdinalIgnoreCase) && b.Contains("won't charge", StringComparison.OrdinalIgnoreCase));

            var checkoutVm = new ShopCheckoutViewModel(
                new Mock<IShopCheckoutService>().Object,
                new Mock<IReportService>().Object,
                new Mock<ITestHistoryService>().Object,
                loc);
            var session = new ShopCheckoutSession(
                SessionId: "bat-abn-01",
                StartedAt: DateTime.UtcNow.AddSeconds(-5),
                CompletedAt: DateTime.UtcNow,
                Mode: ShopCheckoutMode.Buy,
                Note: "Test",
                Drivers: null,
                Startup: null,
                AntiFake: null,
                Battery: abnormalInfo,
                Hardware: null,
                OverallScore: 45,
                VerdictBand: "Critical",
                VerdictBrushKey: "Error",
                RiskBullets: bullets,
                ModuleErrors: Array.Empty<string>());

            checkoutVm.ApplySession(session);
            checkoutVm.DetailBattery.Should().NotContain("99%");
            TestResultsStore.Instance.GetResult(TestNames.Battery)!.Status.Should().Be(TestStatus.Failed);

            // 4. DashboardViewModel
            using var dashVm = new DashboardViewModel(loc);
            var summary = dashVm.FormatBatterySummaryFromReport(abnormalInfo);
            summary.Should().Contain(loc.Get("dashboard.batteryFault"));
            summary.Should().NotContain("1%").And.NotContain("99%");
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }
}
