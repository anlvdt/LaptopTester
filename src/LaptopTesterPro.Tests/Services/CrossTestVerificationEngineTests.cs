using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class CrossTestVerificationEngineTests
{
    [Fact]
    public void CT01_DeadBattery_DowngradesChargerFailedToWarning()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyBattery, TestStatus.Failed, "0% 6.6V"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyCharger, TestStatus.Failed, "0W")
        };
        var ctx = new CrossTestContext
        {
            Battery = new BatteryInfo(44600, 44600, 0, 13, 0, "Charging") { IsOnAcPower = true, VoltageV = 6.6 },
            IsOnAcPower = true
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.RulesEvaluated.Should().Be(12);
        report.AdjustedStatuses.Should().ContainKey(CrossTestVerificationEngine.KeyCharger);
        report.AdjustedStatuses[CrossTestVerificationEngine.KeyCharger].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f => f.RuleId == "CT-01" && f.Severity == CrossTestFindingSeverity.RootCauseExplained);
    }

    [Fact]
    public void CT02_SmartGoodWithCriticallySlowSsd_FlagsConflictAndDowngrades()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyStorage, TestStatus.Failed, "Slow SSD")
        };
        var ctx = new CrossTestContext
        {
            SmartData = new SmartData { HealthPercent = 99, IsNVMe = true, VerificationConfidence = SmartVerificationConfidence.High },
            StorageSeqReadMBps = 180
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyStorage].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f => f.RuleId == "CT-02" && f.Severity == CrossTestFindingSeverity.Conflict);
    }

    [Fact]
    public void CT03_MicPrivacyBlocked_DowngradesMicrophoneFailedToWarning()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyMicrophone, TestStatus.Failed, "No audio")
        };
        var ctx = new CrossTestContext
        {
            MicrophoneStatus = new MicrophoneStatusSnapshot(
                MicrophoneMuteState.PrivacyBlocked, false, 1f, true, false, true)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyMicrophone].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f => f.RuleId == "CT-03" && f.RootCauseCategory == "PrivacyPolicy");
    }

    [Fact]
    public void CT04_CameraPrivacyBlocked_DowngradesCameraFailedToWarning()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyCamera, TestStatus.Failed, "Blocked")
        };
        var ctx = new CrossTestContext { CameraPrivacyBlocked = true };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyCamera].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f => f.RuleId == "CT-04" && f.Severity == CrossTestFindingSeverity.RootCauseExplained);
    }

    [Fact]
    public void CT05_GpuDriverError_DowngradesDisplayFailedToWarning()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyDisplay, TestStatus.Failed, "Basic display")
        };
        var ctx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(100, 1, 80, "Good",
                new[] { new DriverDeviceIssue("Intel HD Graphics", "PCI\\1", "Display", "Intel", "igfx", "Error", 43, "Stopped") },
                DateTime.Now, null)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyDisplay].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f => f.RuleId == "CT-05" && f.Severity == CrossTestFindingSeverity.RootCauseExplained);
    }

    [Fact]
    public void CT06_NetAndBtDriverErrors_DowngradeWiFiAndBluetooth()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyWiFi, TestStatus.Failed, "No adapter"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyBluetooth, TestStatus.Failed, "No BT")
        };
        var ctx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(100, 2, 70, "Fair",
                new[]
                {
                    new DriverDeviceIssue("Intel Wireless-AC", "PCI\\2", "Net", "Intel", "netwtw", "Error", 28, "No driver"),
                    new DriverDeviceIssue("Intel Bluetooth", "USB\\3", "Bluetooth", "Intel", "ibtusb", "Error", 28, "No driver")
                },
                DateTime.Now, null)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyWiFi].Should().Be(TestStatus.Warning);
        report.AdjustedStatuses[CrossTestVerificationEngine.KeyBluetooth].Should().Be(TestStatus.Warning);
        report.Findings.Count(f => f.RuleId == "CT-06").Should().Be(2);
    }

    [Fact]
    public void CT07_UsbPassedWithMissingPciDriver_EmitsAdvisory()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyUsb, TestStatus.Passed, "OK")
        };
        var ctx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(141, 2, 72, "Fair",
                new[]
                {
                    new DriverDeviceIssue("PCI Data Acquisition Controller", "PCI\\A", "System", "", "", "Error", 28, "No driver"),
                    new DriverDeviceIssue("PCI Memory Controller", "PCI\\B", "System", "", "", "Error", 28, "No driver")
                },
                DateTime.Now, null)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.Findings.Should().Contain(f => f.RuleId == "CT-07" && f.RootCauseCategory == "DriverAdvisory");
    }

    [Fact]
    public void CT08_HidDriverError_DowngradesKeyboardAndTouchpad()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyKeyboard, TestStatus.Failed, "Unresponsive"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyTouchpad, TestStatus.Failed, "Unresponsive")
        };
        var ctx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(100, 1, 80, "Good",
                new[] { new DriverDeviceIssue("I2C HID Device", "ACPI\\1", "HIDClass", "", "", "Error", 10, "Cannot start") },
                DateTime.Now, null)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyKeyboard].Should().Be(TestStatus.Warning);
        report.AdjustedStatuses[CrossTestVerificationEngine.KeyTouchpad].Should().Be(TestStatus.Warning);
    }

    [Fact]
    public void CT09_HotTemperature_DowngradesBenchmarkFailedToWarning()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyCpuBenchmark, TestStatus.Failed, "Low score"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyTemperature, TestStatus.Warning, "95C")
        };
        var ctx = new CrossTestContext { PeakCpuTempC = 95 };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyCpuBenchmark].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f => f.RuleId == "CT-09" && f.RootCauseCategory == "ThermalThrottle");
    }

    [Fact]
    public void CT10_AntiFakeFailedWithHardwarePassed_EmitsCorroboratedWarning()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyAntiFake, TestStatus.Failed, "Spoof detected"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyHardware, TestStatus.Passed, "Specs OK")
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots);

        report.Findings.Should().Contain(f => f.RuleId == "CT-10" && f.Severity == CrossTestFindingSeverity.CorroboratedFailure);
    }

    [Fact]
    public void CT11_RamHardwareAntiFakePassed_VerifiesConsistency()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyRam, TestStatus.Passed, "24 GB"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyHardware, TestStatus.Passed, "OK"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyAntiFake, TestStatus.Passed, "Genuine")
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots);

        report.Findings.Should().Contain(f => f.RuleId == "CT-11" && f.Severity == CrossTestFindingSeverity.Verified);
    }

    [Fact]
    public void CT12_AnyTestWithConflictingSourceVerification_DowngradesFailedToWarning()
    {
        var conflict = new CrossVerificationResult(
            "testName.custom",
            VerificationConfidence.Conflict,
            1, 2,
            "Source A vs Source B",
            "Conflict",
            DowngradedToNeedsVerification: true,
            Array.Empty<VerificationSourceReading>());

        var snapshots = new[]
        {
            new CrossTestSnapshot("testName.custom", TestStatus.Failed, "Failed raw", conflict)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots);

        report.AdjustedStatuses["testName.custom"].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f => f.RuleId == "CT-12" && f.Severity == CrossTestFindingSeverity.Conflict);
    }

    [Fact]
    public void NormalizeKey_HandlesShortAliasesAndCanonicalKeys()
    {
        CrossTestVerificationEngine.NormalizeKey("Battery").Should().Be(CrossTestVerificationEngine.KeyBattery);
        CrossTestVerificationEngine.NormalizeKey("Anti-Fake").Should().Be(CrossTestVerificationEngine.KeyAntiFake);
        CrossTestVerificationEngine.NormalizeKey("testName.storage").Should().Be(CrossTestVerificationEngine.KeyStorage);
    }

    [Fact]
    public void CT02_StoragePassedWithoutAntiFake_DoesNotIncludeAntiFakeInVerifiedFinding()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyStorage, TestStatus.Passed, "SMART 98%")
        };
        var ctx = new CrossTestContext
        {
            SmartData = new SmartData { HealthPercent = 98, VerificationConfidence = SmartVerificationConfidence.High }
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        var verified = report.Findings.Should().ContainSingle(f =>
            f.RuleId == "CT-02" && f.Severity == CrossTestFindingSeverity.Verified).Subject;
        verified.InvolvedTestKeys.Should().Contain(CrossTestVerificationEngine.KeyStorage);
        verified.InvolvedTestKeys.Should().NotContain(CrossTestVerificationEngine.KeyAntiFake);
    }

    [Fact]
    public void CT02_StoragePassedWithAntiFakeFailed_EmitsConflictNotVerified()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyStorage, TestStatus.Passed, "SMART 98%"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyAntiFake, TestStatus.Failed, "Spoofed disk")
        };
        var ctx = new CrossTestContext
        {
            SmartData = new SmartData { HealthPercent = 98, VerificationConfidence = SmartVerificationConfidence.High }
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.Findings.Should().NotContain(f => f.RuleId == "CT-02" && f.Severity == CrossTestFindingSeverity.Verified);
        report.Findings.Should().Contain(f =>
            f.RuleId == "CT-02" &&
            f.Severity == CrossTestFindingSeverity.Conflict &&
            f.RootCauseCategory == "IdentityConflict");
    }

    [Fact]
    public void CT02_SmartUnavailableAndCriticallySlow_StillEvaluatesSpeedMismatch()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyStorage, TestStatus.Failed, "Slow NVMe, no SMART")
        };
        var ctx = new CrossTestContext
        {
            SmartData = new SmartData { HealthPercent = 0, IsNVMe = true, VerificationConfidence = SmartVerificationConfidence.Unavailable },
            StorageSeqReadMBps = 180
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyStorage].Should().Be(TestStatus.Warning);
        var ct02Findings = report.Findings.Where(f => f.RuleId == "CT-02").ToList();
        ct02Findings.Should().Contain(f => f.RootCauseCategory == "SourceConflict");
        ct02Findings.Should().Contain(f => f.RootCauseCategory == "PerformanceAnomaly");
    }

    [Theory]
    [InlineData("ASUSTeK SST Controller")]
    [InlineData("System SST Device")]
    [InlineData("Host SST Bridge")]
    public void CT03_NonIntelSstDeviceNamesWithSstSubstring_DoNotDowngradeMicrophone(string deviceName)
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyMicrophone, TestStatus.Failed, "Dead mic")
        };
        var ctx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(50, 1, 80, "Good",
                new[] { new DriverDeviceIssue(deviceName, "PCI\\1", "System", "Vendor", "svc", "Error", 28, "No driver") },
                DateTime.Now, null)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses.Should().NotContainKey(CrossTestVerificationEngine.KeyMicrophone);
        report.Findings.Should().NotContain(f => f.RuleId == "CT-03");
    }

    [Theory]
    [InlineData(MicrophoneMuteState.EndpointMuted)]
    [InlineData(MicrophoneMuteState.VolumeZero)]
    [InlineData(MicrophoneMuteState.DeviceDisabled)]
    public void CT03_SoftMutedMicWarningWithPassedSpeaker_IsNotMisclassifiedAsHardwareMuteSwitch(MicrophoneMuteState muteState)
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyMicrophone, TestStatus.Warning, "Muted"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeySpeaker, TestStatus.Passed, "OK")
        };
        var ctx = new CrossTestContext
        {
            MicrophoneStatus = new MicrophoneStatusSnapshot(
                muteState, muteState == MicrophoneMuteState.EndpointMuted,
                muteState == MicrophoneMuteState.VolumeZero ? 0f : 0.8f,
                false, false, true)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.Findings.Should().Contain(f => f.RuleId == "CT-03" && f.RootCauseCategory == "OsMute");
        report.Findings.Should().NotContain(f => f.RuleId == "CT-03" && f.RootCauseCategory == "HardwareMuteSwitch");
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4060", "MEDIA")]
    [InlineData("AMD Radeon Graphics", "Unknown")]
    [InlineData("Intel(R) Arc(TM) A370M Graphics", "Unknown")]
    [InlineData("Microsoft Basic Display Adapter", "Unknown")]
    public void CT05_DisplayPassedWithGpuDriverError_EmitsDriverAdvisory(string gpuName, string pnpClass)
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyDisplay, TestStatus.Passed, "OK")
        };
        var ctx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(100, 1, 80, "Fair",
                new[] { new DriverDeviceIssue(gpuName, "PCI\\GPU", pnpClass, "Vendor", "gpu", "Error", 43, "Stopped") },
                DateTime.Now, null)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses.Should().NotContainKey(CrossTestVerificationEngine.KeyDisplay);
        report.Findings.Should().Contain(f =>
            f.RuleId == "CT-05" &&
            f.RootCauseCategory == "DriverAdvisory" &&
            f.RecommendedStatus == null);
    }

    [Fact]
    public void CT06_EthernetCode28Error_DoesNotDowngradeWiFiFailed()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyWiFi, TestStatus.Failed, "No Wi-Fi")
        };
        var ctx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(100, 1, 80, "Fair",
                new[] { new DriverDeviceIssue("Realtek PCIe GbE Family Controller Ethernet", "PCI\\ETH", "Net", "Realtek", "rt640x64", "Error", 28, "No driver") },
                DateTime.Now, null)
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses.Should().NotContainKey(CrossTestVerificationEngine.KeyWiFi);
        report.Findings.Should().NotContain(f => f.RuleId == "CT-06" && f.AffectedTestKey == CrossTestVerificationEngine.KeyWiFi);
    }

    [Fact]
    public void CT07_NonUsbPciCode28_DoesNotDowngradeUsbFailed_WhileActualUsbCode28Does()
    {
        var pciCtx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(140, 1, 80, "Fair",
                new[] { new DriverDeviceIssue("PCI Data Acquisition Controller", "PCI\\A", "System", "", "", "Error", 28, "No driver") },
                DateTime.Now, null)
        };
        var usbFailedSnap = new[] { new CrossTestSnapshot(CrossTestVerificationEngine.KeyUsb, TestStatus.Failed, "Port dead") };

        var pciReport = CrossTestVerificationEngine.Evaluate(usbFailedSnap, pciCtx);
        pciReport.AdjustedStatuses.Should().NotContainKey(CrossTestVerificationEngine.KeyUsb);

        var usbCtx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(140, 1, 80, "Fair",
                new[] { new DriverDeviceIssue("Intel(R) USB 3.0 eXtensible Host Controller (xHCI)", "PCI\\USB", "USB", "Intel", "USBXHCI", "Error", 28, "No driver") },
                DateTime.Now, null)
        };
        var usbReport = CrossTestVerificationEngine.Evaluate(usbFailedSnap, usbCtx);
        usbReport.AdjustedStatuses[CrossTestVerificationEngine.KeyUsb].Should().Be(TestStatus.Warning);
        usbReport.Findings.Should().Contain(f => f.RuleId == "CT-07" && f.RootCauseCategory == "Driver");
    }

    [Fact]
    public void CT08_MouseOnlyAndKeyboardOnlyDriverErrors_AreScopedToTheirOwnDevice()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyKeyboard, TestStatus.Failed, "Keys dead"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyTouchpad, TestStatus.Failed, "Pad dead")
        };

        var mouseOnlyCtx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(100, 1, 80, "Fair",
                new[] { new DriverDeviceIssue("Synaptics SMBus Touchpad", "ACPI\\SYN", "Mouse", "Synaptics", "SynTP", "Error", 28, "No driver") },
                DateTime.Now, null)
        };
        var mouseReport = CrossTestVerificationEngine.Evaluate(snapshots, mouseOnlyCtx);
        mouseReport.AdjustedStatuses.Should().ContainKey(CrossTestVerificationEngine.KeyTouchpad);
        mouseReport.AdjustedStatuses.Should().NotContainKey(CrossTestVerificationEngine.KeyKeyboard);

        var kbOnlyCtx = new CrossTestContext
        {
            Drivers = new DriverHealthReport(100, 1, 80, "Fair",
                new[] { new DriverDeviceIssue("Standard PS/2 Keyboard", "ACPI\\PNP0303", "Keyboard", "Microsoft", "i8042prt", "Error", 28, "No driver") },
                DateTime.Now, null)
        };
        var kbReport = CrossTestVerificationEngine.Evaluate(snapshots, kbOnlyCtx);
        kbReport.AdjustedStatuses.Should().ContainKey(CrossTestVerificationEngine.KeyKeyboard);
        kbReport.AdjustedStatuses.Should().NotContainKey(CrossTestVerificationEngine.KeyTouchpad);
    }

    [Theory]
    [InlineData(TestStatus.Warning, TestStatus.Passed)]
    [InlineData(TestStatus.Passed, TestStatus.Warning)]
    [InlineData(TestStatus.Failed, TestStatus.Passed)]
    [InlineData(TestStatus.Passed, TestStatus.Failed)]
    public void CT09_CpuOrGpuBenchmarkWarningOrFailed_PreventsVerifiedFinding(TestStatus cpuStatus, TestStatus gpuStatus)
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyCpuBenchmark, cpuStatus, "CPU"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyGpuBenchmark, gpuStatus, "GPU"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyTemperature, TestStatus.Passed, "70C")
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots);

        report.Findings.Should().NotContain(f => f.RuleId == "CT-09" && f.Severity == CrossTestFindingSeverity.Verified);
    }

    [Fact]
    public void CT09_BothCpuAndGpuBenchmarksFailUnderThermalThrottle_EmitsFindingsForBoth()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyCpuBenchmark, TestStatus.Failed, "Low CPU"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyGpuBenchmark, TestStatus.Failed, "Low GPU"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyTemperature, TestStatus.Warning, "94C")
        };
        var ctx = new CrossTestContext { PeakCpuTempC = 94 };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyCpuBenchmark].Should().Be(TestStatus.Warning);
        report.AdjustedStatuses[CrossTestVerificationEngine.KeyGpuBenchmark].Should().Be(TestStatus.Warning);
        report.Findings.Should().Contain(f =>
            f.RuleId == "CT-09" &&
            f.AffectedTestKey == CrossTestVerificationEngine.KeyCpuBenchmark &&
            f.RootCauseCategory == "ThermalThrottle");
        report.Findings.Should().Contain(f =>
            f.RuleId == "CT-09" &&
            f.AffectedTestKey == CrossTestVerificationEngine.KeyGpuBenchmark &&
            f.RootCauseCategory == "ThermalThrottle");
    }

    [Fact]
    public void CT02_IdentityConflict_UsesSpoofMismatchLocalizationKeys()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyStorage, TestStatus.Passed, "SMART 98%"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyAntiFake, TestStatus.Failed, "Spoofed")
        };
        var ctx = new CrossTestContext
        {
            SmartData = new SmartData { HealthPercent = 98, VerificationConfidence = SmartVerificationConfidence.High }
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        var conflict = report.Findings.Should().ContainSingle(f =>
            f.RuleId == "CT-02" && f.RootCauseCategory == "IdentityConflict").Subject;
        conflict.TitleKey.Should().Be("crossCheck.ct10.spoofMismatch.title");
        conflict.ExplanationKey.Should().Be("crossCheck.ct10.spoofMismatch.explanation");
        conflict.FormatArgs.Should().BeEmpty();
    }

    [Fact]
    public void CT12_FormatFindingText_LocalizesTestNameAndBatteryConflictSummaryInVietnamese()
    {
        var finding = new CrossTestFinding(
            RuleId: "CT-12",
            Severity: CrossTestFindingSeverity.Conflict,
            InvolvedTestKeys: new[] { CrossTestVerificationEngine.KeyBattery },
            AffectedTestKey: CrossTestVerificationEngine.KeyBattery,
            RecommendedStatus: TestStatus.Warning,
            TitleKey: "crossCheck.ct12.title",
            ExplanationKey: "crossCheck.ct12.explanation",
            FormatArgs: new[]
            {
                CrossTestVerificationEngine.KeyBattery,
                "WMI reports 99% capacity health while Kernel32 reports 0% stuck on AC."
            },
            RootCauseCategory: "SourceConflict");

        var loc = new LocalizationService();
        loc.SetLanguage("vi");
        var (_, viExp) = CrossTestVerificationEngine.FormatFindingText(finding, loc.Get);
        viExp.Should().StartWith("Pin đã hạ về Cảnh báo");
        viExp.Should().Contain("WMI báo sức khỏe dung lượng 99%");
        viExp.Should().NotContain("WMI reports");

        loc.SetLanguage("en");
        var (_, enExp) = CrossTestVerificationEngine.FormatFindingText(finding, loc.Get);
        enExp.Should().StartWith("Battery downgraded to Warning");
        enExp.Should().Contain("WMI reports 99% capacity health");
    }

    [Fact]
    public void CT01_PendingZeroChargeBattery_UsesPendingWordingInsteadOfDeadBattery()
    {
        var snapshots = new[]
        {
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyBattery, TestStatus.Warning, "0% pending"),
            new CrossTestSnapshot(CrossTestVerificationEngine.KeyCharger, TestStatus.Failed, "0W")
        };
        var ctx = new CrossTestContext
        {
            Battery = new BatteryInfo(44600, 44100, 0, 13, 98.9, "Charging")
            {
                IsOnAcPower = true,
                IsAbnormal = false,
                IsZeroChargePending = true
            },
            IsOnAcPower = true
        };

        var report = CrossTestVerificationEngine.Evaluate(snapshots, ctx);

        report.AdjustedStatuses[CrossTestVerificationEngine.KeyCharger].Should().Be(TestStatus.Warning);
        var finding = report.Findings.Should().ContainSingle(f => f.RuleId == "CT-01").Subject;
        finding.TitleKey.Should().Be("crossCheck.ct01.batteryPendingCharger.title");
        finding.ExplanationKey.Should().Be("crossCheck.ct01.batteryPendingCharger.explanation");
    }
}
