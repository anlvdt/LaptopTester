using LaptopTesterPro.Tests.Helpers;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Regression tests for physical hardware & sensor fixes verified on HP EliteBook 820 G3
/// (i7-6600U 2C/4T, 24 GB DDR4-2133, Intel HD Graphics 520, SanDisk SATA SSD,
/// Primary battery 0% on AC @ 6.735V Chemistry=1852787020 'Lion', Intel AC 8260 Wi-Fi + BT 4.2,
/// Intel XTU Component Device Status=Degraded/ErrorCode=0, HP HD Camera).
/// </summary>
[Collection("TestResultsStore")]
public class PhysicalHardwareFixesTests
{
    #region 1. Hardware Advisor & GPU Reference Lookup

    [Fact]
    public void ExpertAdvisor_LegacyDualCoreI7With24GbRam_HasNoContradictingBulletsOrLowRamWarning()
    {
        var loc = new LocalizationService();
        var advisor = new ExpertAdvisorService(loc);

        var cpu = advisor.AnalyzeCpu("Intel(R) Core(TM) i7-6600U CPU @ 2.60GHz", cores: 2, threads: 4, clockSpeedMhz: 2600, benchmarkScore: 2000);
        var ram = advisor.AnalyzeRam(24L * 1024 * 1024 * 1024, speedMhz: 2133, slotCount: 2, cpuName: "Intel Core i7-6600U");
        var gpu = advisor.AnalyzeGpu("Intel(R) HD Graphics 520", vramBytes: 1024L * 1024 * 1024, driverVersion: "31.0");

        cpu.Generation.Should().Be(6);
        cpu.Tier.Should().BeOneOf(CpuTier.LowEnd, CpuTier.Budget);
        cpu.ShouldUpgrade.Should().BeTrue();
        ram.Tier.Should().Be(RamTier.Standard);

        var overall = advisor.AnalyzeOverall(cpu, ram, storage: null, gpu, battery: null, display: null);

        // Must NOT contradict "outdated CPU" with "modern high-performance CPU"
        overall.Strengths.Should().NotContain(loc.Get("advisor.overall.strength.cpu"));
        overall.Strengths.Should().NotContain(loc.Get("advisor.overall.strength.cpu.mid"));
        overall.Weaknesses.Should().Contain(loc.Get("advisor.overall.weakness.cpu"));

        // Must NOT claim 24 GB RAM is "low RAM"
        overall.Weaknesses.Should().NotContain(loc.Get("advisor.overall.weakness.ram"));

        // Verdict must resolve cleanly (no raw localization key leaked)
        overall.Verdict.Should().NotStartWith("advisor.");
    }

    [Fact]
    public void HardwareReferenceDatabase_IntelHd520_DoesNotMismatchCoreUltra()
    {
        var db = new HardwareReferenceDatabase(new LocalizationService());

        var hd520 = db.GetGpuReference("Intel(R) HD Graphics 520");
        hd520.Should().NotBeNull();
        hd520!.Name.Should().Contain("520");
        hd520.Name.Should().NotContain("Core Ultra");
        hd520.ReleaseYear.Should().Be(2015);
        hd520.ExpectedScore.Should().BeLessThan(1500);

        // Unknown legacy HD model also must NOT fall back to 2024 Core Ultra Intel Graphics
        var legacyUnknown = db.GetGpuReference("Intel(R) HD Graphics 505");
        legacyUnknown.Should().NotBeNull();
        legacyUnknown!.Name.Should().NotContain("Core Ultra");
        legacyUnknown.ExpectedScore.Should().BeLessThan(1500);

        // i7-6600U should also be found in CPU reference database
        var i76600u = db.GetCpuReference("Intel(R) Core(TM) i7-6600U CPU @ 2.60GHz");
        i76600u.Should().NotBeNull();
        i76600u!.ReleaseYear.Should().Be(2015);
    }

    [Fact]
    public void BenchmarkReferenceService_IntelHd520_ReturnsAccurateLegacyReference()
    {
        var refService = new BenchmarkReferenceService(new HardwareReferenceDatabase(new LocalizationService()));
        var gpuRef = refService.GetGpuReference("Intel(R) HD Graphics 520");

        gpuRef.Should().NotBeNull();
        gpuRef!.Name.Should().Be("Intel HD Graphics 520");
        gpuRef.ReleaseYear.Should().Be(2015);
        gpuRef.ExpectedScore.Should().BeLessThan(1500);
    }

    #endregion

    #region 2. Connectivity (Wi-Fi & Bluetooth)

    [Fact]
    public void WiFi_ParseNetshNetworksOutput_IgnoresHiddenSsidAndPreservesRealSsidSignal()
    {
        var sampleNetsh =
            "Interface name : Wi-Fi \r\n" +
            "There are 3 networks currently visible. \r\n\r\n" +
            "SSID 4 : \r\n" +
            "    Network type            : Infrastructure\r\n" +
            "    Authentication          : WPA2-Personal\r\n" +
            "    Encryption              : CCMP \r\n" +
            "    BSSID 1                 : 92:17:d8:11:e2:a3\r\n" +
            "         Signal             : 84%  \r\n\r\n" +
            "SSID 23 : Internet50\r\n" +
            "    Network type            : Infrastructure\r\n" +
            "    Authentication          : WPA2-Personal\r\n" +
            "    Encryption              : CCMP \r\n" +
            "    BSSID 1                 : 4c:12:e8:35:ba:51\r\n" +
            "         Signal             : 72%  \r\n";

        var networks = WiFiTestService.ParseNetshNetworksOutput(sampleNetsh, connectedSsid: "Internet50");

        networks.Should().NotContain(n => n.Ssid.Contains("Infrastructure", StringComparison.OrdinalIgnoreCase));
        networks.Should().NotContain(n => n.Ssid.Contains("Network type", StringComparison.OrdinalIgnoreCase));
        networks.Should().ContainSingle(n => n.Ssid == "Internet50" && n.SignalStrength == 72 && n.IsConnected);

        // Win11 24H2 without BSSID signal lines falls back to connected interface signal strength
        var noBssidSample =
            "Interface name : Wi-Fi \r\n" +
            "SSID 1 : Internet50\r\n" +
            "    Network type            : Infrastructure\r\n" +
            "    Authentication          : WPA2-Personal\r\n";
        var fallbackNets = WiFiTestService.ParseNetshNetworksOutput(noBssidSample, connectedSsid: "Internet50", connectedSignalStrength: 84);
        fallbackNets.Should().ContainSingle(n => n.Ssid == "Internet50" && n.SignalStrength == 84 && n.IsConnected);
    }

    [Theory]
    [InlineData("Microsoft Wi-Fi Direct Virtual Adapter", "Local Area Connection* 1", true)]
    [InlineData("Microsoft Wi-Fi Direct Virtual Adapter #2", "Local Area Connection* 2", true)]
    [InlineData("Intel(R) Dual Band Wireless-AC 8260", "Wi-Fi", false)]
    public void WiFi_IsVirtualWifiAdapter_FiltersVirtualDirectAdapters(string description, string name, bool expectedVirtual)
    {
        WiFiTestService.IsVirtualWifiAdapter(description, name).Should().Be(expectedVirtual);
    }

    [Fact]
    public void Bluetooth_DetectsRealBt42VersionAndFiltersWindowsPnpEnumerators()
    {
        BluetoothTestService.MapLmpVersion(8).Should().Be("4.2");
        BluetoothTestService.MapLmpVersion(11).Should().Be("5.2");
        BluetoothTestService.MapLmpVersion(12).Should().Be("5.3");

        const string intel8260DeviceId = @"USB\VID_8087&PID_0A2B\5&28C6B25A&0&7";
        BluetoothTestService.DetectVersionFromHardwareId(intel8260DeviceId).Should().Be("4.2");
        BluetoothTestService.DetectBluetoothVersion("Intel(R) Wireless Bluetooth(R)", intel8260DeviceId)
            .Should().Be("4.2");

        // All 4 Windows PnP enumerators/host controllers must be filtered out from paired devices
        BluetoothTestService.IsSystemBluetoothComponent("Bluetooth Device (RFCOMM Protocol TDI)", @"BTH\MS_RFCOMM\6&22FF726&0&0").Should().BeTrue();
        BluetoothTestService.IsSystemBluetoothComponent("Microsoft Bluetooth Enumerator", @"BTH\MS_BTHBRB\6&22FF726&0&1").Should().BeTrue();
        BluetoothTestService.IsSystemBluetoothComponent("Intel(R) Wireless Bluetooth(R)", intel8260DeviceId).Should().BeTrue();
        BluetoothTestService.IsSystemBluetoothComponent("Microsoft Bluetooth LE Enumerator", @"BTH\MS_BTHLE\6&22FF726&0&3").Should().BeTrue();
        BluetoothTestService.IsSystemBluetoothComponent("Bluetooth Device (Personal Area Network)", @"BTH\MS_BTHPAN\6&22FF726&0&2").Should().BeTrue();

        // A real paired remote device must NOT be filtered out
        BluetoothTestService.IsSystemBluetoothComponent("Sony WH-1000XM5", @"BTHENUM\DEV_112233445566\7&12345&0&0").Should().BeFalse();

        // Intel AC 8260 + Intel Wireless Bluetooth is a combo integrated card
        BluetoothTestService.IsIntegratedComboCard(
            "Intel(R) Dual Band Wireless-AC 8260",
            "Intel(R) Wireless Bluetooth(R)").Should().BeTrue();
    }

    #endregion

    #region 3. DriverHealthService

    [Fact]
    public async Task DriverHealth_ConfigManagerErrorCodeZero_NeverFlaggedEvenIfStatusIsDegraded()
    {
        var wmi = new Mock<IWmiService>();
        wmi.Setup(w => w.QueryAsync(It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new()
                {
                    ["Name"] = "Intel(R) XTU Component Device",
                    ["DeviceID"] = @"SWD\DRIVERENUM\XTU",
                    ["Status"] = "Degraded",
                    ["ConfigManagerErrorCode"] = 0u,
                    ["PNPClass"] = "SoftwareComponent",
                    ["Manufacturer"] = "Intel",
                    ["Service"] = ""
                },
                new()
                {
                    ["Name"] = "PCI Memory Controller",
                    ["DeviceID"] = @"PCI\VEN_8086&DEV_9D21",
                    ["Status"] = "Error",
                    ["ConfigManagerErrorCode"] = 28u,
                    ["PNPClass"] = "",
                    ["Manufacturer"] = "",
                    ["Service"] = ""
                }
            });

        var sut = new DriverHealthService(wmi.Object);
        var report = await sut.AnalyzeAsync();

        report.ProblemDeviceCount.Should().Be(1);
        report.ProblemDevices.Should().ContainSingle(d => d.Name == "PCI Memory Controller");
        report.ProblemDevices.Should().NotContain(d => d.ConfigManagerErrorCode == 0);
    }

    #endregion

    #region 4. BatteryService

    [Theory]
    [InlineData(1852787020u, "Li-Ion")] // 0x6E6F694C little-endian ASCII "Lion"
    [InlineData("1852787020", "Li-Ion")]
    [InlineData("Lion", "Li-Ion")]
    [InlineData("LIPO", "Li-Po")]
    [InlineData("NiMH", "NiMH")]
    public void Battery_ParseBatteryChemistry_DecodesAsciiInt32AndNormalizes(object raw, string expected)
    {
        BatteryTestService.ParseBatteryChemistry(raw).Should().Be(expected);
    }

    [Fact]
    public async Task Battery_AbnormalZeroOnAcOrLowVoltage_TriggersWarningInsteadOfGreenExcellent()
    {
        // Battery observed stuck at 0% on AC for the full confirmation window (P1-02).
        using var zeroChargeScope = ZeroChargeTestScope.Confirmed();
        BatteryTestService.IsAbnormalBatteryState(chargePercent: 0, isOnAcPower: true, voltageV: 6.735).Should().BeTrue();
        BatteryTestService.IsAbnormalBatteryState(chargePercent: 50, isOnAcPower: false, voltageV: 5.5).Should().BeTrue();
        BatteryTestService.IsAbnormalBatteryState(chargePercent: 50, isOnAcPower: false, voltageV: 7.4).Should().BeFalse();
        BatteryTestService.IsAbnormalBatteryState(chargePercent: 80, isOnAcPower: false, voltageV: 11.4).Should().BeFalse();

        var loc = new LocalizationService();
        var battMock = new Mock<IBatteryTestService>();
        battMock.Setup(b => b.DetectInstalledApps())
            .Returns(new InstalledAppsInfo(new List<string>(), new List<string>(), false, false));
        battMock.Setup(b => b.GetBatteryInfoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BatteryDetailInfo(
                Manufacturer: "Hewlett-Packard",
                Chemistry: "Li-Ion",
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
                BatteryOriginWarning: string.Format(loc.Get("battery.abnormalLowVoltage"), 6.735)));

        using var vm = new BatteryTestViewModel(battMock.Object, new ExpertAdvisorService(loc), loc);
        await vm.RunBatteryTestCommand.ExecuteAsync(null);

        vm.BatteryType.Should().Be("Li-Ion");
        vm.HealthStatusKey.Should().Be("Poor");
        vm.HasBatteryOriginWarning.Should().BeTrue();
        vm.StatusMessage.Should().NotContain(loc.Get("advisor.battery.excellent"));
    }

    #endregion

    #region 5. StorageService / SmartData

    [Fact]
    public void Storage_ZeroTemperature_ExposesNullAndDisplaysNA()
    {
        var smart = new SmartData { Temperature = 0, PowerOnHours = 34205, FirmwareRevision = "X231306" };
        smart.TemperatureC.Should().BeNull();
        smart.HasValidTemperature.Should().BeFalse();

        smart.Temperature = 37;
        smart.TemperatureC.Should().Be(37);
        smart.HasValidTemperature.Should().BeTrue();

        using var vm = new StorageTestViewModel();
        vm.Temperature = 0;
        vm.HasValidTemperature.Should().BeFalse();
        vm.TemperatureDisplay.Should().Be("N/A");

        vm.Temperature = 41;
        vm.HasValidTemperature.Should().BeTrue();
        vm.TemperatureDisplay.Should().Be("41°C");

        var driveDisplay = new StorageDriveDisplay("C:", "SanDisk SD6SN1M-256G-1006", "SATA SSD", 256_000_000_000, 100_000_000_000, "NTFS");
        driveDisplay.ToString().Should().Be("C: (SanDisk SD6SN1M-256G-1006)");
    }

    #endregion

    #region 6. Core UIA ToString() Overrides

    [Fact]
    public void CoreTypes_OverrideToString_DoNotLeakClrTypeNames()
    {
        new CameraInfo("HP HD Camera", "usb#0", true).ToString().Should().Be("HP HD Camera");
        LlmProviderCatalog.All[0].ToString().Should().Be(LlmProviderCatalog.All[0].DisplayName);
        new UnifiedUpgradeRecommendation { Component = "RAM", Suggestion = "Add 8GB", FormatCost = "500K" }
            .ToString().Should().Be("RAM: Add 8GB (500K)");
        new GameCompatibilityResult { GameName = "Valorant", PlayabilityText = "Good", EstimatedFps = "60 FPS" }
            .ToString().Should().Be("Valorant — Good (60 FPS)");
        new ScoreDeduction { TestName = "Battery", PointsDeducted = 15, Reason = "Low voltage" }
            .ToString().Should().Contain("Battery");
        new TestSession { MachineModel = "HP EliteBook 820 G3", TotalTests = 10, PassedTests = 9 }
            .ToString().Should().Contain("HP EliteBook 820 G3");
        new WorkflowDefinition(WorkflowType.FullTest, "Full Test", "Desc", "", new List<WorkflowStep>(), TimeSpan.FromMinutes(10))
            .ToString().Should().Be("Full Test");
    }

    #endregion

    #region 7. GameCompatibility, Benchmark & Temperature

    [Fact]
    public async Task GameCompatibility_CalibratesI76600UScoreAndUsesActualStorage()
    {
        var gameSvc = new GameCompatibilityService(new LocalizationService());
        var score = gameSvc.EstimateCpuScore("Intel(R) Core(TM) i7-6600U CPU @ 2.60GHz");
        score.Should().BeInRange(3000, 4500);

        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetCpuInfoAsync())
            .ReturnsAsync(new CpuInfo("Intel Core i7-6600U CPU @ 2.60GHz", "Intel", 2, 4, 2600, "x64"));
        hwMock.Setup(h => h.GetGpuInfoAsync())
            .ReturnsAsync(new List<GpuInfo> { new("Intel(R) HD Graphics 520", "Intel", 1024L * 1024 * 1024, "31.0") });
        hwMock.Setup(h => h.GetRamInfoAsync())
            .ReturnsAsync(new RamInfo(24L * 1024 * 1024 * 1024, 2133, "Samsung", 2, "DDR4"));
        hwMock.Setup(h => h.GetStorageInfoAsync())
            .ReturnsAsync(new List<StorageInfo>
            {
                new("SanDisk SD6SN1M-256G-1006", 256_052_966_400L, "Fixed hard disk media", "SATA SSD", "134707400734")
            });

        using var vm = new GameCompatibilityViewModel(gameSvc, hwMock.Object, new LocalizationService());
        await Task.Delay(150);

        vm.StorageGB.Should().Be(256);
        vm.CpuScore.Should().Be(score);
    }

    [Fact]
    public async Task Benchmark_CalibratesSingleCoreTierAndProducesNonZeroOverallScore()
    {
        var benchMock = new Mock<IBenchmarkService>();
        benchMock.Setup(b => b.RunCpuBenchmarkAsync(It.IsAny<IProgress<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CpuBenchmarkResult(1816, 3600, 58.0, 2800.0, "Average"));

        var hwMock = new Mock<IHardwareService>();
        hwMock.Setup(h => h.GetCpuInfoAsync())
            .ReturnsAsync(new CpuInfo("Intel Core i7-6600U CPU @ 2.60GHz", "Intel", 2, 4, 2600, "x64"));
        hwMock.Setup(h => h.GetGpuInfoAsync())
            .ReturnsAsync(new List<GpuInfo> { new("Intel(R) HD Graphics 520", "Intel", 1024L * 1024 * 1024, "31.0") });
        hwMock.Setup(h => h.GetRamInfoAsync())
            .ReturnsAsync(new RamInfo(24L * 1024 * 1024 * 1024, 2133, "Samsung", 2, "DDR4"));

        var locMock = new Mock<ILocalizationService>();
        locMock.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);

        using var vm = new BenchmarkViewModel(benchMock.Object, hwMock.Object, null, locMock.Object);
        await Task.Delay(100);
        await vm.RunCpuBenchmarkCommand.ExecuteAsync(null);

        // 1,816 on 2015 i7-6600U must NOT be labeled HighEnd ("Cao cấp") or Flagship
        vm.SingleCoreRating.Should().NotBe("benchmark.tier.highend");
        vm.SingleCoreRating.Should().NotBe("benchmark.tier.flagship");

        // OverallScore must NOT be 0 after CPU benchmark runs
        vm.OverallScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TemperatureService_ReturnsFriendlyCpuBrandName()
    {
        TemperatureService.CleanCpuBrandName("Intel(R) Core(TM) i7-6600U CPU @ 2.60GHz")
            .Should().Be("Intel Core i7-6600U CPU @ 2.60GHz");

        if (OperatingSystem.IsWindows())
        {
            var name = TemperatureService.GetFriendlyCpuName();
            name.Should().NotBeNullOrWhiteSpace();
            name.Should().NotContain("Family 6 Model");
        }
    }

    #endregion

    #region 8. UIA Accessibility & Breadcrumb Fixes

    [Fact]
    public void AntiFakeRecords_OverrideToString_DoNotLeakRecordDumps()
    {
        var sc = new SourceComparison("CPU", "i7-6600U", "i7-6600U", true, TrustLevel.Hardware, "CPUID");
        sc.ToString().Should().NotContain("{");
        sc.ToString().Should().Contain("CPU");
        sc.ToString().Should().Contain("OK");

        var si = new SpoofingIndicator("RAM", "Mismatch", "16 GB", "8 GB", SpoofingRisk.High);
        si.ToString().Should().NotContain("{");
        si.ToString().Should().Be("RAM: Mismatch (High)");
    }

    [Fact]
    public void TestSession_AutomationLabel_IsUniquePerSessionOnSameMachine()
    {
        var sameTime = new DateTime(2026, 12, 8, 21, 15, 0);
        var s1 = new TestSession
        {
            Id = "aaaa1111",
            MachineName = "DESKTOP-2T9EOVE",
            SourceType = "ShopCheckout",
            Date = sameTime,
            PassedTests = 3,
            TotalTests = 5
        };
        var s2 = new TestSession
        {
            Id = "bbbb2222",
            MachineName = "DESKTOP-2T9EOVE",
            SourceType = "Quick Test",
            Date = sameTime,
            PassedTests = 3,
            TotalTests = 5
        };

        s1.AutomationLabel.Should().NotBe(s2.AutomationLabel);
        s1.AutomationLabel.Should().Contain("2026-12-08 21:15:00");
        s1.ToString().Should().Be(s1.AutomationLabel);
    }

    [Fact]
    public void MainViewModel_LicenseBreadcrumb_GroupsUnderDeviceHub()
    {
        var loc = new LocalizationService();
        var spMock = new Mock<IServiceProvider>();
        spMock.Setup(sp => sp.GetService(typeof(ILocalizationService))).Returns(loc);

        var vm = new MainViewModel(spMock.Object);
        vm.CurrentPage = "License";

        var toolsHubTitle = loc.Get("nav.tools");
        vm.BreadcrumbText.Should().StartWith(toolsHubTitle);
        vm.BreadcrumbText.Should().Contain("›");
    }

    [Fact]
    public void MainViewModel_CompareBreadcrumb_GroupsUnderHistory()
    {
        var loc = new LocalizationService();
        var spMock = new Mock<IServiceProvider>();
        spMock.Setup(sp => sp.GetService(typeof(ILocalizationService))).Returns(loc);

        var vm = new MainViewModel(spMock.Object);
        vm.CurrentPage = "Compare";

        var historyTitle = loc.Get("nav.history");
        vm.BreadcrumbText.Should().StartWith(historyTitle);
        vm.BreadcrumbText.Should().Contain("›");
    }

    [Theory]
    [InlineData("Windows 10 Pro", "26200", "fallback", "Windows 11 Pro")]
    [InlineData("Microsoft Windows 10 Enterprise", "22631", "fallback", "Windows 11 Enterprise")]
    [InlineData("Windows 10 Pro", "19045", "fallback", "Windows 10 Pro")]
    [InlineData(null, null, "Microsoft Windows NT 10.0.26200.0", "Microsoft Windows NT 10.0.26200.0")]
    public void HardwareService_FormatFriendlyOsName_FormatsWin11AndFallbacks(
        string? productName, string? build, string fallback, string expected)
    {
        HardwareService.FormatFriendlyOsName(productName, build, fallback).Should().Be(expected);
    }

    #endregion
}
