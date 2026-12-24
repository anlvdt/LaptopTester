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
}
