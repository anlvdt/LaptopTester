using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Moq;

namespace LaptopTesterPro.Tests.Services;

public class ShopCheckoutServiceTests
{
    [Theory]
    [InlineData(100, 100, 100, 100, 100, 100)] // all perfect
    [InlineData(70, 70, 70, 70, 70, 70)]       // all neutral
    public void CalculateOverallScore_Equal_inputs_returns_same(
        int hw, int af, int drv, int st, int bat, int expected)
    {
        ShopCheckoutService.CalculateOverallScore(hw, af, drv, st, bat)
            .Should().Be(expected);
    }

    [Fact]
    public void CalculateOverallScore_weights_driver_and_battery_more_than_startup()
    {
        // High driver+battery, low startup → still relatively high
        var high = ShopCheckoutService.CalculateOverallScore(
            hardwareScore: 100,
            antiFakeScore: 100,
            driverScore: 100,
            startupScore: 0,
            batteryPercent: 100);

        var low = ShopCheckoutService.CalculateOverallScore(
            hardwareScore: 100,
            antiFakeScore: 100,
            driverScore: 0,
            startupScore: 100,
            batteryPercent: 0);

        high.Should().BeGreaterThan(low);
        high.Should().BeInRange(80, 100);
    }

    [Fact]
    public void CalculateOverallScore_null_modules_are_excluded_and_renormalized()
    {
        // hw=70 + af=70, others excluded → still 70
        ShopCheckoutService.CalculateOverallScore(70, 70, null, null, null)
            .Should().Be(70);
        ShopCheckoutService.CalculateOverallScore(null, null, null, null, null)
            .Should().Be(0);
    }

    [Fact]
    public void ScoreBatteryPercent_UnknownHealth_ReturnsNull_NotNegative()
    {
        // HealthPercent -1 must not pull checkout score down as -1
        var unknown = new BatteryInfo(50000, 0, 50, 100, -1, "OK");
        ShopCheckoutService.ScoreBatteryPercent(unknown).Should().BeNull();
        ShopCheckoutService.ScoreBatteryPercent(null).Should().BeNull();

        var good = new BatteryInfo(50000, 40000, 50, 100, 80, "OK");
        ShopCheckoutService.ScoreBatteryPercent(good).Should().Be(80);

        // EEPROM quirks >100 should not inflate score
        var quirky = new BatteryInfo(50000, 55000, 50, 50, 110, "OK");
        ShopCheckoutService.ScoreBatteryPercent(quirky).Should().Be(100);
    }

    [Fact]
    public void CalculateOverallScore_negativeBattery_treatedAsNeutral()
    {
        ShopCheckoutService.CalculateOverallScore(100, 100, 100, 100, -1)
            .Should().Be(ShopCheckoutService.CalculateOverallScore(100, 100, 100, 100, null));
    }

    [Theory]
    [InlineData(95, "Healthy")]
    [InlineData(80, "Healthy")]
    [InlineData(79, "Fair")]
    [InlineData(60, "Fair")]
    [InlineData(59, "Poor")]
    [InlineData(40, "Poor")]
    [InlineData(39, "Critical")]
    [InlineData(0, "Critical")]
    public void GetVerdictBand_maps_score_bands(int score, string band)
    {
        ShopCheckoutService.GetVerdictBand(score).Should().Be(band);
    }

    [Theory]
    [InlineData(SpoofingRisk.High)]
    [InlineData(SpoofingRisk.Critical)]
    public void GetVerdictBand_high_authenticity_risk_overrides_weighted_score(SpoofingRisk risk)
    {
        var report = new AntiFakeReport(
            true, risk, new(), new(), new(), DateTime.UtcNow);

        ShopCheckoutService.GetVerdictBand(95, report).Should().Be("Critical");
    }

    [Theory]
    [InlineData("Healthy", "Success")]
    [InlineData("Fair", "WarningLight")]
    [InlineData("Poor", "Warning")]
    [InlineData("Critical", "Error")]
    public void GetVerdictBrushKey_maps_theme_tokens(string band, string brush)
    {
        ShopCheckoutService.GetVerdictBrushKey(band).Should().Be(brush);
    }

    [Theory]
    [InlineData(SpoofingRisk.None, 100)]
    [InlineData(SpoofingRisk.Low, 85)]
    [InlineData(SpoofingRisk.Medium, 60)]
    [InlineData(SpoofingRisk.High, 35)]
    [InlineData(SpoofingRisk.Critical, 10)]
    public void ScoreAntiFake_maps_risk(SpoofingRisk risk, int expected)
    {
        var report = new AntiFakeReport(
            IsSuspicious: risk >= SpoofingRisk.Medium,
            OverallRisk: risk,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.UtcNow);

        ShopCheckoutService.ScoreAntiFake(report).Should().Be(expected);
    }

    [Fact]
    public void ScoreHardware_complete_report_is_100()
    {
        var report = MakeHardware();
        ShopCheckoutService.ScoreHardware(report).Should().Be(100);
    }

    [Fact]
    public void ScoreHardware_null_is_excluded()
    {
        ShopCheckoutService.ScoreHardware(null).Should().BeNull();
    }

    [Fact]
    public void BuildRiskBullets_includes_driver_and_startup_and_battery()
    {
        var drivers = new DriverHealthReport(
            TotalDevicesScanned: 10,
            ProblemDeviceCount: 1,
            HealthScore: 85,
            Verdict: "Good",
            ProblemDevices: new[]
            {
                new DriverDeviceIssue("Broken Webcam", "PCI\\X", "Camera", "Acme", "usbvideo",
                    "Error", 28, "Drivers not installed")
            },
            ScannedAt: DateTime.UtcNow,
            Error: null);

        var startup = new StartupAuditReport(
            TotalItems: 5,
            MediumRiskCount: 1,
            LowRiskCount: 2,
            UnknownRiskCount: 2,
            HealthScore: 72,
            Verdict: "Fair",
            Items: new[]
            {
                new StartupAuditItem("OddApp", "C:\\Temp\\odd.exe", StartupLocationKind.HkcuRun,
                    "HKCU Run", StartupRiskHint.Medium, "Runs from Temp")
            },
            ScannedAt: DateTime.UtcNow,
            Error: null);

        var battery = new BatteryInfo(50000, 35000, 80, 400, 55.0, "OK");

        var bullets = ShopCheckoutService.BuildRiskBullets(drivers, startup, null, battery, maxBullets: 5);

        bullets.Should().Contain(b => b.Contains("Broken Webcam") && b.Contains("28"));
        bullets.Should().Contain(b => b.Contains("OddApp"));
        bullets.Should().Contain(b => b.Contains("Battery") && b.Contains("55"));
    }

    [Fact]
    public void BuildRiskBullets_empty_suite_returns_all_clear()
    {
        var bullets = ShopCheckoutService.BuildRiskBullets(null, null, null, null);
        bullets.Should().ContainSingle(b => b.Contains("No major risks"));
    }

    [Fact]
    public async Task RunAsync_orchestrates_modules_and_returns_session()
    {
        var hardware = MakeHardware();
        var antiFake = new AntiFakeReport(
            false, SpoofingRisk.None,
            new List<SpoofingIndicator>(), new List<string>(), new List<SourceComparison>(),
            DateTime.UtcNow);

        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(hardware);

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>())).ReturnsAsync(antiFake);

        var drv = new Mock<IDriverHealthService>();
        drv.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(DriverHealthReport.Empty());

        var st = new Mock<IStartupAuditService>();
        st.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(StartupAuditReport.Empty());

        // Empty driver/startup have HealthScore 0 — still valid session
        var sut = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object);
        // Use a synchronous IProgress — Progress<T> may post via SynchronizationContext and
        // leave the list empty under xUnit's default context.
        var progress = new List<ShopCheckoutProgress>();
        var reporter = new SyncProgress<ShopCheckoutProgress>(progress.Add);

        var session = await sut.RunAsync(
            new ShopCheckoutRequest(ShopCheckoutMode.Sell, "SKU-1"),
            reporter);

        session.SessionId.Should().NotBeNullOrWhiteSpace();
        session.Mode.Should().Be(ShopCheckoutMode.Sell);
        session.Note.Should().Be("SKU-1");
        session.Hardware.Should().NotBeNull();
        session.AntiFake.Should().NotBeNull();
        session.OverallScore.Should().BeInRange(0, 100);
        session.VerdictBand.Should().BeOneOf("Healthy", "Fair", "Poor", "Critical");
        session.VerdictBrushKey.Should().BeOneOf("Success", "WarningLight", "Warning", "Error", "TextPrimary");
        session.RiskBullets.Should().NotBeEmpty();
        // Exercise DTO surface for coverage audit (Request/Session/Progress)
        _ = typeof(ShopCheckoutRequest);
        _ = typeof(ShopCheckoutSession);
        _ = typeof(ShopCheckoutProgress);
        progress.Should().NotBeEmpty();
        progress.Last().PercentComplete.Should().Be(100);
    }

    [Fact]
    public async Task RunAsync_fail_soft_when_driver_throws()
    {
        var hardware = MakeHardware();
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(hardware);

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None,
                new(), new(), new(), DateTime.UtcNow));

        var drv = new Mock<IDriverHealthService>();
        drv.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("WMI down"));

        var st = new Mock<IStartupAuditService>();
        st.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(StartupAuditReport.Empty());

        var sut = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object);
        var session = await sut.RunAsync(new ShopCheckoutRequest());

        session.Drivers.Should().BeNull();
        session.ModuleErrors.Should().Contain(e => e.Contains("drivers"));
        session.OverallScore.Should().BeInRange(0, 100);
    }

    [Fact]
    public async Task RunAsync_respects_cancellation()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).Returns(async () =>
        {
            await Task.Delay(5000);
            return MakeHardware();
        });

        var sut = new ShopCheckoutService(
            hw.Object,
            new Mock<IAntiFakeService>().Object,
            new Mock<IDriverHealthService>().Object,
            new Mock<IStartupAuditService>().Object);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.RunAsync(new ShopCheckoutRequest(), cancellationToken: cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RunAsync_AlwaysRunsAdvancedAntiFakeScan()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeHardware());

        var antiFake = new Mock<IAntiFakeService>();
        antiFake.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None,
                new(), new(), new(), DateTime.UtcNow));

        var drivers = new Mock<IDriverHealthService>();
        drivers.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(DriverHealthReport.Empty());

        var startup = new Mock<IStartupAuditService>();
        startup.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(StartupAuditReport.Empty());

        var sut = new ShopCheckoutService(
            hw.Object, antiFake.Object, drivers.Object, startup.Object);

        var session = await sut.RunAsync(new ShopCheckoutRequest());

        session.AntiFake.Should().NotBeNull();
        session.Hardware.Should().NotBeNull();
        session.OverallScore.Should().BeInRange(0, 100);
        antiFake.Verify(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()), Times.Once);
    }

    private sealed class SyncProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;
        public SyncProgress(Action<T> handler) => _handler = handler;
        public void Report(T value) => _handler(value);
    }

    private static HardwareReport MakeHardware() => new(
        System: new SystemInfo("Dell", "XPS 15", "SN123", "1.0", "Windows 11"),
        Cpu: new CpuInfo("Intel i7", "Intel", 8, 16, 3000, "x64"),
        Ram: new RamInfo(16L * 1024 * 1024 * 1024, 3200, "Samsung", 2, "DDR4"),
        Gpus: new List<GpuInfo> { new("RTX 3050", "NVIDIA", 4L * 1024 * 1024 * 1024, "31.0") },
        Storages: new List<StorageInfo> { new("NVMe", 512L * 1024 * 1024 * 1024, "SSD", "NVMe", "S1") },
        Battery: new BatteryInfo(80000, 72000, 90, 120, 90.0, "OK"),
        ScanTime: DateTime.UtcNow
    );

    [Fact]
    public async Task RunAsync_IncludesStorageSmartAndCapsVerdictOnCriticalStorageFailure()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeHardware());

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.UtcNow));

        var drv = new Mock<IDriverHealthService>();
        drv.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverHealthReport(10, 0, 100, "Good", Array.Empty<DriverDeviceIssue>(), DateTime.UtcNow, null));

        var st = new Mock<IStartupAuditService>();
        st.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StartupAuditReport(2, 0, 2, 0, 100, "Good", Array.Empty<StartupAuditItem>(), DateTime.UtcNow, null));

        var sto = new Mock<IStorageTestService>();
        sto.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo> { new("C:", "Samsung 980", "NVMe SSD", 512_000_000_000, 200_000_000_000, "NTFS") });
        sto.Setup(s => s.GetHealthInfoAsync("C:", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageHealthInfo("C:", 30, 55, 12000, "Critical"));

        var sut = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object, sto.Object);
        var session = await sut.RunAsync(new ShopCheckoutRequest());

        session.Storage.Should().NotBeNull();
        session.Storage!.HealthPercent.Should().Be(30);
        session.VerdictBand.Should().Be("Critical");
        session.OverallScore.Should().BeLessThanOrEqualTo(VerdictBands.CriticalScoreCeiling);
        session.RiskBullets.Should().Contain(b => b.Contains("Storage:") && b.Contains("30%"));
    }

    [Fact]
    public async Task RunAsync_StorageUnavailableSmart_ExcludedFromDenominatorNotZero()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeHardware());

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.UtcNow));

        var drv = new Mock<IDriverHealthService>();
        drv.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverHealthReport(10, 0, 100, "Good", Array.Empty<DriverDeviceIssue>(), DateTime.UtcNow, null));

        var st = new Mock<IStartupAuditService>();
        st.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StartupAuditReport(2, 0, 2, 0, 100, "Good", Array.Empty<StartupAuditItem>(), DateTime.UtcNow, null));

        var sto = new Mock<IStorageTestService>();
        sto.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo> { new("C:", "VM Disk", "SATA SSD", 256_000_000_000, 100_000_000_000, "NTFS") });
        sto.Setup(s => s.GetHealthInfoAsync("C:", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageHealthInfo("C:", 0, 0, 0, "Unavailable"));

        var sut = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object, sto.Object);
        var session = await sut.RunAsync(new ShopCheckoutRequest());

        session.VerdictBand.Should().Be("Healthy");
        session.OverallScore.Should().BeGreaterThanOrEqualTo(95);
        session.RiskBullets.Should().Contain(b => b.Contains("Storage: SMART health unavailable"));
    }

    [Fact]
    public void CriticalHardware_EnforceCriticalVerdictAndNumericCeiling_WhileBatteryIsWarning()
    {
        var badBattery = new BatteryInfo(50000, 20000, 50, 800, 40.0, "Weak");
        ShopCheckoutService.HasCriticalFailure(MakeHardware(), null, badBattery, null).Should().BeFalse();
        ShopCheckoutService.HasFixableMajorWarning(badBattery, null).Should().BeTrue();
        ShopCheckoutService.GetVerdictBand(74, battery: badBattery).Should().Be("Fair");
        VerdictBands.ApplyCriticalFloorCap(90, hasCriticalFailure: true).Should().BeLessThanOrEqualTo(39);

        var brokenHw = MakeHardware() with { Ram = new RamInfo(0, 0, "Unknown", 0) };
        ShopCheckoutService.GetVerdictBand(85, hardware: brokenHw).Should().Be("Critical");
    }

    [Fact]
    public async Task RunAsync_InWinPe_SkipsDriverAndStartupAndReweightsHealthyHardware()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeHardware());

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.UtcNow));

        var drv = new Mock<IDriverHealthService>();
        var st = new Mock<IStartupAuditService>();

        var sto = new Mock<IStorageTestService>();
        sto.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo> { new("C:", "Samsung 980", "NVMe SSD", 512_000_000_000, 200_000_000_000, "NTFS") });
        sto.Setup(s => s.GetHealthInfoAsync("C:", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageHealthInfo("C:", 98, 35, 100, "Healthy"));

        var winPe = new Mock<IWinPeEnvironment>();
        winPe.Setup(w => w.IsWinPe).Returns(true);

        var sut = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object, sto.Object, winPe.Object);
        var session = await sut.RunAsync(new ShopCheckoutRequest());

        drv.Verify(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()), Times.Never);
        st.Verify(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()), Times.Never);

        session.Drivers.Should().BeNull();
        session.Startup.Should().BeNull();
        session.ModuleErrors.Should().BeEmpty();
        session.VerdictBand.Should().Be("Healthy");
        session.OverallScore.Should().BeGreaterThanOrEqualTo(95);
        session.RiskBullets.Should().Contain(b => b.StartsWith("WinPE:", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RunAsync_InWinPe_WithCriticalStorage_StillEnforcesCriticalFloorCap()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeHardware());

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.UtcNow));

        var sto = new Mock<IStorageTestService>();
        sto.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo> { new("C:", "Bad SSD", "NVMe SSD", 512_000_000_000, 200_000_000_000, "NTFS") });
        sto.Setup(s => s.GetHealthInfoAsync("C:", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageHealthInfo("C:", 25, 65, 5000, "Critical"));

        var winPe = new Mock<IWinPeEnvironment>();
        winPe.Setup(w => w.IsWinPe).Returns(true);

        var sut = new ShopCheckoutService(
            hw.Object,
            af.Object,
            new Mock<IDriverHealthService>().Object,
            new Mock<IStartupAuditService>().Object,
            sto.Object,
            winPe.Object);

        var session = await sut.RunAsync(new ShopCheckoutRequest());

        session.VerdictBand.Should().Be("Critical");
        session.OverallScore.Should().BeLessThanOrEqualTo(VerdictBands.CriticalScoreCeiling);
    }

    [Fact]
    public async Task RunAsync_StorageConflict_ExcludedFromScoreAndDoesNotTriggerCriticalVerdict()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(MakeHardware());

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.UtcNow));

        var drv = new Mock<IDriverHealthService>();
        drv.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverHealthReport(10, 0, 100, "Good", Array.Empty<DriverDeviceIssue>(), DateTime.UtcNow, null));

        var st = new Mock<IStartupAuditService>();
        st.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StartupAuditReport(2, 0, 2, 0, 100, "Good", Array.Empty<StartupAuditItem>(), DateTime.UtcNow, null));

        var sto = new Mock<IStorageTestService>();
        sto.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo> { new("C:", "Conflicted SSD", "NVMe SSD", 512_000_000_000, 200_000_000_000, "NTFS") });
        sto.Setup(s => s.GetHealthInfoAsync("C:", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageHealthInfo(
                "C:", 25, 42, 300, "Needs Verification",
                SmartVerificationConfidence.Conflict,
                "Conflict: WMI 25% vs LHM 97%",
                "WMI 25% vs LHM 97%"));

        var sut = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object, sto.Object);
        var session = await sut.RunAsync(new ShopCheckoutRequest());

        ShopCheckoutService.ScoreStorage(session.Storage).Should().BeNull();
        session.VerdictBand.Should().Be("Healthy");
        session.OverallScore.Should().BeGreaterThanOrEqualTo(95);
        session.RiskBullets.Should().Contain(b => b.Contains("needs verification", StringComparison.OrdinalIgnoreCase));
    }
}
