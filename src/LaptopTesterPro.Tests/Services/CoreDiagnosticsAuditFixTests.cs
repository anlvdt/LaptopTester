using System.Buffers.Binary;
using System.Reflection;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CoreDiagnosticsAuditFixTests
{
    #region SMART Thresholds, Helper, and Service

    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(184)]
    [InlineData(187)]
    [InlineData(188)]
    [InlineData(196)]
    [InlineData(197)]
    [InlineData(198)]
    [InlineData(199)]
    public void SmartThresholds_ZeroRawValue_ReturnsZeroAfr(int attributeId)
    {
        SmartThresholds.GetAnnualFailureRate(attributeId, 0).Should().Be(0.0);
    }

    [Fact]
    public void SmartThresholds_Id184_NonZeroIsCritical()
    {
        var afr = SmartThresholds.GetAnnualFailureRate(184, 1);
        afr.Should().BeGreaterThanOrEqualTo(0.5);
        SmartThresholds.GetRiskLevel(afr).Should().Be("Critical");
    }

    [Fact]
    public void SmartDataService_ZeroAttributes_MarksUnavailableNot100Good()
    {
        var data = new SmartData { Model = "Unknown Disk" };

        SmartDataService.CalculateHealthScore(data);

        data.HealthPercent.Should().Be(0);
        data.HealthStatus.Should().Be("Unavailable");
        data.FailureRiskLevel.Should().Be("Unknown");
    }

    [Fact]
    public void SmartDataService_WmiUnhealthy_NeverOverwrittenToGoodByOperationalStatus2()
    {
        var data = new SmartData
        {
            Model = "Samsung 980 PRO",
            IsNVMe = true,
            WmiHealthStatus = "Unhealthy",
            WmiHealthPercentHint = 30,
            HasSmartData = true
        };

        SmartDataService.CalculateHealthScore(data);

        data.HealthStatus.Should().Be("Unhealthy");
        data.HealthPercent.Should().BeLessThanOrEqualTo(30);
    }

    [Theory]
    [InlineData("Samsung SSD 980 PRO 1TB", "SCSI", true)]
    [InlineData("KBG6AZNV512G KIOXIA", "SCSI", true)]
    [InlineData("NVIDIA Virtual Disk", "SCSI", false)]
    [InlineData("CANVAS External Drive", "USB", false)]
    [InlineData("ENVOY Pro Storage", "USB", false)]
    [InlineData("Samsung SSD 870 EVO 500GB", "SATA", false)]
    public void SmartDataService_IsNvmeDrive_TightMatching(string model, string iface, bool expected)
    {
        SmartDataService.IsNvmeDrive(model, iface).Should().Be(expected);
    }

    [Fact]
    public void SmartDataService_ClampRawToInt32_PreventsSignedOverflow()
    {
        long raw48Bit = 0x0001_8000_0001L;
        var clamped = SmartDataService.ClampRawToInt32(raw48Bit);

        clamped.Should().Be(int.MaxValue);
        clamped.Should().BeGreaterThan(0);
    }

    [Fact]
    public void SmartDataService_TryParseNvmeHealthLogPage_ParsesFields()
    {
        var logPage = new byte[512];
        logPage[0] = 0; // CriticalWarning
        BinaryPrimitives.WriteUInt16LittleEndian(logPage.AsSpan(1, 2), 315); // 42°C (315K - 273)
        logPage[3] = 98;  // AvailableSpare
        logPage[4] = 10;  // AvailableSpareThreshold
        logPage[5] = 4;   // PercentageUsed
        BinaryPrimitives.WriteUInt64LittleEndian(logPage.AsSpan(32, 8), 100);  // DataUnitsRead
        BinaryPrimitives.WriteUInt64LittleEndian(logPage.AsSpan(48, 8), 200);  // DataUnitsWritten
        BinaryPrimitives.WriteUInt64LittleEndian(logPage.AsSpan(112, 8), 45);  // PowerCycles
        BinaryPrimitives.WriteUInt64LittleEndian(logPage.AsSpan(128, 8), 320); // PowerOnHours
        BinaryPrimitives.WriteUInt64LittleEndian(logPage.AsSpan(144, 8), 2);   // UnsafeShutdowns
        BinaryPrimitives.WriteUInt64LittleEndian(logPage.AsSpan(160, 8), 0);   // MediaErrors

        var data = new SmartData { IsNVMe = true };
        var ok = SmartDataService.TryParseNvmeHealthLogPage(logPage, data);

        ok.Should().BeTrue();
        data.HasSmartData.Should().BeTrue();
        data.Temperature.Should().Be(42);
        data.AvailableSpare.Should().Be(98);
        data.AvailableSpareThreshold.Should().Be(10);
        data.PercentageUsed.Should().Be(4);
        data.PowerCycleCount.Should().Be(45);
        data.PowerOnHours.Should().Be(320);
        data.UnsafeShutdowns.Should().Be(2);
        data.TotalBytesWritten.Should().Be(200L * 512_000L);
    }

    #endregion

    #region StressTestService & CpuThrottleCheckService

    [Fact]
    public async Task StressTestService_ZeroDuration_DoesNotDivideByZero()
    {
        using var svc = new StressTestService();
        var result = await svc.RunCpuStressTestAsync(0);

        result.Should().NotBeNull();
        result.DurationSeconds.Should().Be(0);
        result.Stable.Should().BeTrue();
    }

    [Fact]
    public async Task StressTestService_CancelDuringDelay_CleansUpAndThrowsOce()
    {
        using var svc = new StressTestService();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));

        var act = () => svc.RunCpuStressTestAsync(10, ct: cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void StressTestService_CalculateCpuScore_DoesNotDivideByCoreCount()
    {
        var singleThroughput = StressTestService.CalculateCpuScore(1000, 1.0);
        var quadThroughput = StressTestService.CalculateCpuScore(4000, 1.0);

        quadThroughput.Should().Be(singleThroughput * 4);
    }

    [Theory]
    [InlineData("Current AC Power Setting Index: 0x00000064\nCurrent DC Power Setting Index: 0x00000032", false, 100)]
    [InlineData("Current AC Power Setting Index: 0x00000064\nCurrent DC Power Setting Index: 0x00000032", true, 50)]
    [InlineData("Chỉ số nguồn AC hiện tại: 0x00000064\nChỉ số nguồn DC hiện tại: 0x00000046", true, 70)]
    public void CpuThrottleCheckService_ParsePowerPlanProcessorMaxPercent_LanguageAgnostic(
        string output, bool isOnBattery, int expected)
    {
        CpuThrottleCheckService.ParsePowerPlanProcessorMaxPercent(output, isOnBattery).Should().Be(expected);
    }

    #endregion

    #region AntiFakeService, HardwareService, HardwareTruthSource

    [Theory]
    [InlineData("Intel(R) Core(TM) i7-1065G7 CPU @ 1.30GHz", 4, 8, 1300, false)]
    [InlineData("12th Gen Intel(R) Core(TM) i7-1250U", 10, 12, 1100, false)]
    [InlineData("Intel(R) Core(TM) i7-1250U", 10, 12, 300, true)]
    [InlineData("AMD FX-9800P RADEON R7, 12 COMPUTE CORES 4C+8G", 2, 4, 2700, false)]
    [InlineData("AMD Ryzen 7 5800H", 2, 4, 3200, true)]
    public void AntiFakeService_CrossValidateCpuSpecs_HandlesLowBaseClockAndRadeonR7(
        string name, int cores, int threads, double clockMhz, bool expectsSpoof)
    {
        var svc = new AntiFakeService();
        var method = typeof(AntiFakeService).GetMethod(
            "CrossValidateCpuSpecs", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var cpu = new CpuInfo(name, "Vendor", cores, threads, clockMhz, "x64");
        var indicator = method.Invoke(svc, new object[] { cpu }) as SpoofingIndicator;

        if (expectsSpoof)
            indicator.Should().NotBeNull();
        else
            indicator.Should().BeNull();
    }

    [Theory]
    [InlineData("Oracle Corporation", "VirtualBox", "VirtualBox")]
    [InlineData("Microsoft Corporation", "Virtual Machine", "Hyper-V")]
    [InlineData("Parallels Software International Inc.", "Parallels Virtual Platform", "Parallels")]
    [InlineData("QEMU", "Standard PC (Q35 + ICH9, 2009)", "QEMU/KVM")]
    [InlineData("VMware, Inc.", "VMware Virtual Platform", "VMware")]
    public async Task AntiFakeService_DetectVirtualMachine_SpecificHypervisorsBeforeGenericVirtual(
        string manufacturer, string model, string expectedVmType)
    {
        var wmi = new Mock<IWmiService>();
        wmi.Setup(w => w.QueryAsync(It.IsAny<string>()))
            .ReturnsAsync(new List<Dictionary<string, object?>>());
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_ComputerSystem"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["Manufacturer"] = manufacturer, ["Model"] = model }
            });

        var svc = new AntiFakeService(wmi.Object);
        var (isVm, vmType) = await svc.DetectVirtualMachineAsync();

        isVm.Should().BeTrue();
        vmType.Should().Be(expectedVmType);
    }

    [Theory]
    [InlineData(16L * 1024 * 1024 * 1024, true)]
    [InlineData(3L * 1024 * 1024 * 1024, true)]
    [InlineData(16900000000L, true)] // ~15.74 GB (byte truncation below 16 GB)
    [InlineData(7L * 1024 * 1024 * 1024, false)]
    [InlineData(13L * 1024 * 1024 * 1024, false)]
    public void AntiFakeService_ValidateRamInfo_RejectsBogusOddTotals(long bytes, bool expected)
    {
        var svc = new AntiFakeService();
        svc.ValidateRamInfo(new RamInfo(bytes, 3200, "Mfg", 2, "DDR4")).Should().Be(expected);
    }

    [Fact]
    public void AntiFakeService_CompareModelNames_MatchesStrippedSurfaceName()
    {
        var svc = new AntiFakeService();
        var method = typeof(AntiFakeService).GetMethod(
            "CompareModelNames", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var matched = (bool)method.Invoke(svc, new object[] { "Surface  5", "Surface Laptop 5" })!;
        matched.Should().BeTrue();
    }

    [Theory]
    [InlineData("Samsung SSD 870 EVO 500GB", "SCSI", "Fixed hard disk media", "SATA SSD")]
    [InlineData("SAMSUNG MZ7LN256HMJP-000L7", "SCSI", "Fixed hard disk media", "SATA SSD")]
    [InlineData("WDC WDS500G2B0A-00SM50", "SCSI", "Fixed hard disk media", "SATA SSD")]
    [InlineData("CT500MX500SSD1", "SCSI", "Fixed hard disk media", "SATA SSD")]
    [InlineData("LITEON CV8-8E128-11 SATA 128GB", "SCSI", "Fixed hard disk media", "SATA SSD")]
    [InlineData("Samsung SSD 980 PRO 1TB", "SCSI", "Fixed hard disk media", "NVMe")]
    public void HardwareService_DetectStorageInterface_DoesNotMislabelSataSsdsAsNvme(
        string model, string rawIface, string mediaType, string expected)
    {
        HardwareService.DetectStorageInterface(model, rawIface, mediaType).Should().Be(expected);
    }

    [Fact]
    public async Task HardwareService_GetFullReportAsync_AwaitsSystemInfoBeforeRamInfo()
    {
        var wmi = new Mock<IWmiService>();
        wmi.Setup(w => w.QueryAsync(It.IsAny<string>())).ReturnsAsync(new List<Dictionary<string, object?>>());
        wmi.Setup(w => w.QueryAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(new List<Dictionary<string, object?>>());

        // Delay Win32_ComputerSystem slightly so any parallel race with GetRamInfoAsync would miss _isVirtualMachine
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_ComputerSystem"))))
            .Returns(async () =>
            {
                await Task.Delay(50);
                return new List<Dictionary<string, object?>>
                {
                    new() { ["Manufacturer"] = "VMware, Inc.", ["Model"] = "VMware Virtual Platform", ["SystemFamily"] = "" }
                };
            });
        wmi.Setup(w => w.QueryAsync(It.Is<string>(q => q.Contains("Win32_PhysicalMemory") && !q.Contains("Array"))))
            .ReturnsAsync(new List<Dictionary<string, object?>>
            {
                new() { ["Capacity"] = 8L * 1024 * 1024 * 1024, ["Speed"] = 4800, ["SMBIOSMemoryType"] = 34 }
            });

        var svc = new HardwareService(wmi.Object);
        var report = await svc.GetFullReportAsync();

        report.Ram.Manufacturer.Should().Be("Virtual (VMware)");
        report.Ram.SlotCount.Should().Be(0);
    }

    [Fact]
    public void HardwareTruthSource_CleanCpuidBrand_StripsTrailingNullBytes()
    {
        HardwareTruthSource.CleanCpuidBrand("Intel(R) Core(TM) i7-1260P\0\0\0   \0")
            .Should().Be("Intel(R) Core(TM) i7-1260P");
    }

    #endregion

    #region Storage, Startup, ShopCheckout, Stability, Mic, License, Battery, Charger, WiFi, Benchmark

    [Fact]
    public void StorageTestService_ParseStorageDeviceDescriptor_BoundsChecksMalformedOffsets()
    {
        var buf = new byte[64];
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(12, 4), 9999);  // out-of-bounds vendor offset
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(16, 4), -5);    // negative product offset
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(28, 4), 17);    // BusTypeNvme

        var (model, bus) = StorageTestService.ParseStorageDeviceDescriptor(buf, buf.Length);
        model.Should().BeEmpty();
        bus.Should().Be("NVMe");
    }

    [Theory]
    [InlineData("invoice.pdf.exe", true)]
    [InlineData("photo.jpg.exe", true)]
    [InlineData("archive.zip.exe", true)]
    [InlineData("Microsoft.Edge.WebView2.exe", false)]
    [InlineData("Updater.v2.1.exe", false)]
    public void StartupAuditService_HasDeceptiveDoubleExtension_OnlyFlagsDecoys(string fileName, bool expected)
    {
        StartupAuditService.HasDeceptiveDoubleExtension(fileName).Should().Be(expected);
    }

    [Fact]
    public async Task ShopCheckoutService_ExcludesErroredModulesInsteadOfInjectingZero()
    {
        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(new HardwareReport(
            new SystemInfo("Dell", "XPS 15", "SN1", "1.0", "Win11"),
            new CpuInfo("Intel i7", "Intel", 8, 16, 3000, "x64"),
            new RamInfo(16L * 1024 * 1024 * 1024, 3200, "Samsung", 2, "DDR4"),
            new List<GpuInfo> { new("RTX 4050", "NVIDIA", 6L * 1024 * 1024 * 1024, "31.0") },
            new List<StorageInfo>(),
            new BatteryInfo(80000, 80000, 90, 50, 100.0, "OK"),
            DateTime.UtcNow));

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.UtcNow));

        var drv = new Mock<IDriverHealthService>();
        drv.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(DriverHealthReport.Empty(error: "WMI timeout"));

        var st = new Mock<IStartupAuditService>();
        st.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(StartupAuditReport.Empty(error: "Access denied"));

        var sut = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object);
        var session = await sut.RunAsync(new ShopCheckoutRequest());

        // Hardware=100, AntiFake=100, Battery=100, Drivers & Startup excluded => 100 (not pulled down by 0)
        session.OverallScore.Should().Be(100);
        session.ModuleErrors.Should().HaveCount(2);
    }

    [Fact]
    public void MicrophoneTestService_CalculateLevel_ZeroBytes_ReturnsZeroNotNaN()
    {
        var level = MicrophoneTestService.CalculateLevel(Array.Empty<byte>(), 0);
        double.IsNaN(level).Should().BeFalse();
        level.Should().Be(0);
    }

    [Fact]
    public void LicenseCheckService_SelectBestLicensingRow_PrefersLicensedRow()
    {
        var rows = new[]
        {
            new LicenseCheckService.LicensingProductRow("Win Old", "VOLUME_KMS", 0, "AAAAA", 0),
            new LicenseCheckService.LicensingProductRow("Win Pro", "RETAIL", 1, "BBBBB", 0)
        };

        var best = LicenseCheckService.SelectBestLicensingRow(rows);
        best.Should().NotBeNull();
        best!.PartialProductKey.Should().Be("BBBBB");
        best.LicenseStatus.Should().Be(1);
    }

    [Fact]
    public void BatteryTestService_CalculateBatteryLifespan_ZeroDesignCapacity_DoesNotFabricate500Cycles()
    {
        var loc = new Mock<ILocalizationService>();
        loc.Setup(l => l.Get(It.IsAny<string>())).Returns<string>(k => k);
        using var svc = new BatteryTestService(loc.Object);

        var (wear, cycles, lifespan) = svc.CalculateBatteryLifespan(0, 0, 0, "Lithium-ion");
        wear.Should().Be(0);
        cycles.Should().Be(0);
        lifespan.Should().Be("battery.unknown");
    }

    [Fact]
    public void SystemSettingsManager_ParseDcTimeoutMinutes_ParsesNonEnglishOutput()
    {
        var mgr = new SystemSettingsManager();
        var viOutput = """
            GUID sơ đồ nguồn: 381b4222-f694-41f0-9685-ff5bb260df2e
              Chỉ số thiết đặt nguồn AC hiện tại: 0x00000384
              Chỉ số thiết đặt nguồn DC hiện tại: 0x00000258
            """;

        mgr.ParseDcTimeoutMinutes(viOutput, fallback: 30).Should().Be(10); // 0x258 = 600s = 10 min
    }

    [Fact]
    public void ChargerTestService_AssessAdapter_AccountsForTaperingAndPreservesError()
    {
        var svc = new ChargerTestService();
        var lowReadings = new List<double> { 12, 11, 10, 9, 8 };

        var tapering = svc.AssessAdapter(lowReadings, batteryPercent: 88);
        tapering.AssessmentColor.Should().Be("Warning");

        var notFull = svc.AssessAdapter(lowReadings, batteryPercent: 35);
        notFull.AssessmentColor.Should().Be("Error");

        // Unstable readings must NOT downgrade an existing Error to Warning
        var unstableLow = Enumerable.Repeat(15.0, 10).Concat(Enumerable.Repeat(3.0, 10)).ToList();
        var unstableResult = svc.AssessAdapter(unstableLow, batteryPercent: 30);
        unstableResult.IsUnstable.Should().BeTrue();
        unstableResult.AssessmentColor.Should().Be("Error");
    }

    [Fact]
    public void WiFiTestService_ParsesMultiBssidBlocksAnd6GhzBand()
    {
        var netshNetworks = """
            SSID 1 : OfficeMesh
                Network type            : Infrastructure
                Authentication          : WPA2-Personal
                Encryption              : CCMP
                BSSID 1                 : aa:bb:cc:dd:ee:01
                     Signal             : 55%
                BSSID 2                 : aa:bb:cc:dd:ee:02
                     Signal             : 92%

            SSID 2 : NeighborNet
                Network type            : Infrastructure
                Authentication          : WPA3-Personal
                Encryption              : GCMP
                BSSID 1                 : 11:22:33:44:55:01
                     Signal             : 41%
            """;

        var list = WiFiTestService.ParseNetshNetworksOutput(netshNetworks, "OfficeMesh");
        list.Should().HaveCount(2);
        list[0].Ssid.Should().Be("OfficeMesh");
        list[0].SignalStrength.Should().Be(92);
        list[0].Security.Should().Be("WPA2-Personal");
        list[0].IsConnected.Should().BeTrue();
        list[1].Ssid.Should().Be("NeighborNet");
        list[1].SignalStrength.Should().Be(41);
        list[1].Security.Should().Be("WPA3-Personal");

        var netsh6Ghz = """
                Name                   : Wi-Fi
                State                  : connected
                SSID                   : FastWiFi6E
                Radio type             : 802.11ax
                Band                   : 6 GHz
                Channel                : 5
                Receive rate (Mbps)    : 2402
                Signal                 : 95%
            """;

        var conn = WiFiTestService.ParseNetshInterfaceOutput(netsh6Ghz);
        conn.Should().NotBeNull();
        conn!.Band.Should().Be("6 GHz");
        conn.BandWarning.Should().BeNull();
    }

    [Fact]
    public void BenchmarkReferenceService_DoesNotEmitFalseThrottleWarningOnUnitMismatch()
    {
        var svc = new BenchmarkReferenceService(new HardwareReferenceDatabase(new LocalizationService()));
        // Ratios < 15% represent unit/scale mismatch (e.g. SIMD fallback score=80 vs 15000)
        var cmp = svc.CompareBenchmark(new BenchmarkTestResult(
            "Core i7-13700H", "RTX 4070", 120, 400, 80, 0, 0));

        cmp.Should().NotBeNull();
        cmp!.Warnings.Should().NotContain(w => w.Contains("single-core") || w.Contains("multi-core") || w.Contains("GPU"));
    }

    #endregion
}
