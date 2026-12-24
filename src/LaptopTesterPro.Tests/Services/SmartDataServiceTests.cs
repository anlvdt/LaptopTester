using System.Buffers.Binary;
using FluentAssertions;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

public class SmartDataServiceTests
{
    [Fact]
    public void GetSmartData_WithInvalidDrive_DoesNotThrow()
    {
        var act = () => SmartDataService.GetSmartData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ");

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(
        @"SCSI\DISK&VEN_SAMSUNG&PROD_SSD_870\4&1234&0&000000_0",
        @"SCSI\DISK&VEN_SAMSUNG&PROD_SSD_870\4&1234&0&000000",
        true)]
    [InlineData(
        @"SCSI\Disk&Ven_Samsung&Prod_SSD_870\4&AAAA&0&000000_0",
        @"SCSI\DISK&VEN_WD&PROD_BLUE\4&BBBB&0&000000",
        false)]
    [InlineData(null, @"SCSI\DISK\4&1", false)]
    [InlineData(@"SCSI\DISK\4&1_0", null, false)]
    public void SmartInstanceMatchesDisk_uses_pnp_not_ordinal(string? instance, string? pnp, bool expected)
    {
        SmartDataService.SmartInstanceMatchesDisk(instance, pnp).Should().Be(expected);
    }

    [Fact]
    public void ApplyLhmStorageSensor_IgnoresTemperatureThresholdsAndUpdatesAvailableSpare()
    {
        var data = new SmartData { Model = "WD Black SN850X", IsNVMe = true };

        // Must ignore non-spare threshold sensors (e.g. Warning Temperature Threshold = 85C)
        SmartDataService.ApplyLhmStorageSensor(data, LibreHardwareMonitor.Hardware.SensorType.Temperature, "Temperature Warning Threshold", 85f);
        data.AvailableSpareThreshold.Should().Be(10);
        data.Temperature.Should().Be(0);

        // Must update AvailableSpare even though default is 100
        SmartDataService.ApplyLhmStorageSensor(data, LibreHardwareMonitor.Hardware.SensorType.Level, "Available Spare", 82f);
        data.AvailableSpare.Should().Be(82);

        // Must accept genuine Available Spare Threshold
        SmartDataService.ApplyLhmStorageSensor(data, LibreHardwareMonitor.Hardware.SensorType.Level, "Available Spare Threshold", 12f);
        data.AvailableSpareThreshold.Should().Be(12);

        SmartDataService.CalculateHealthScore(data);
        data.HasCriticalAttribute.Should().BeFalse();
        data.HealthPercent.Should().BeGreaterThan(50);
    }

    [Fact]
    public void CalculateHealthScore_WhenNvmeAvailableSpareIsZero_MarksCritical()
    {
        var data = new SmartData
        {
            Model = "Worn NVMe",
            IsNVMe = true,
            HasSmartData = true,
            AvailableSpare = 0,
            AvailableSpareThreshold = 10
        };

        SmartDataService.CalculateHealthScore(data);

        data.HasCriticalAttribute.Should().BeTrue();
        data.HealthPercent.Should().BeLessThanOrEqualTo(10);
    }

    [Fact]
    public void ParseAtaVendorSpecificAttributes_Parses30thAttributeSlotAtOffset350()
    {
        var buffer = new byte[362];
        const int lastSlotOffset = 2 + 29 * 12; // 350
        buffer[lastSlotOffset] = 194;           // Temperature
        buffer[lastSlotOffset + 3] = 65;        // Current
        buffer[lastSlotOffset + 4] = 55;        // Worst
        buffer[lastSlotOffset + 5] = 35;        // 35°C

        var data = new SmartData { Model = "SATA SSD" };
        SmartDataService.ParseAtaVendorSpecificAttributes(buffer, data);

        data.SmartAttributes.Should().ContainKey(194);
        data.Temperature.Should().Be(35);
    }

    [Fact]
    public void CalculateHealthScore_NvmePercentageUsed_ClampsLinearly()
    {
        var data = new SmartData
        {
            Model = "NVMe Drive",
            IsNVMe = true,
            HasSmartData = true,
            PercentageUsed = 25
        };

        SmartDataService.CalculateHealthScore(data);
        data.HealthPercent.Should().BeLessThanOrEqualTo(75);
        data.HealthPercent.Should().Be(75);
    }

    [Fact]
    public void BuildNvmeHealthLogQueryBuffer_HasAtLeast560BytesForStorNvme()
    {
        var buf = SmartDataService.BuildNvmeHealthLogQueryBuffer(49);
        buf.Length.Should().BeGreaterThanOrEqualTo(560);
    }

    [Fact]
    public void ParseAtaVendorSpecificAttributes_MasksId188PackedRawAndClampsSataWear()
    {
        var buffer = new byte[362];
        // Slot 0: ID 188 Command Timeout with packed upper 32-bit vendor counters and low16 = 2
        int s0 = 2;
        buffer[s0] = 188;
        buffer[s0 + 3] = 100;
        buffer[s0 + 4] = 100;
        buffer[s0 + 5] = 0x02;
        buffer[s0 + 6] = 0x00;
        buffer[s0 + 9] = 0x01; // upper packed bytes

        // Slot 1: ID 231 SSD Life Left = 68%
        int s1 = 2 + 12;
        buffer[s1] = 231;
        buffer[s1 + 3] = 68;
        buffer[s1 + 4] = 100;

        var data = new SmartData { Model = "Kingston SATA SSD", IsNVMe = false };
        SmartDataService.ParseAtaVendorSpecificAttributes(buffer, data);
        SmartDataService.CalculateHealthScore(data);

        data.SmartAttributes[188].RawValue.Should().Be(2);
        data.PercentageUsed.Should().Be(32);
        data.HealthPercent.Should().BeLessThanOrEqualTo(68);
    }

    [Theory]
    [InlineData(177)]
    [InlineData(202)]
    [InlineData(231)]
    [InlineData(233)]
    public void CalculateHealthScore_ClampsSataSsdWearAttributes_ZeroToHundred(byte attrId)
    {
        var worn = new SmartData { Model = "SATA SSD", IsNVMe = false, HasSmartData = true };
        worn.SmartAttributes[attrId] = new SmartAttribute { Id = attrId, Current = 55, Worst = 100 };
        SmartDataService.CalculateHealthScore(worn);
        worn.HealthPercent.Should().Be(55);

        var overMax = new SmartData { Model = "SATA SSD", IsNVMe = false, HasSmartData = true };
        overMax.SmartAttributes[attrId] = new SmartAttribute { Id = attrId, Current = 200, Worst = 200 };
        SmartDataService.CalculateHealthScore(overMax);
        overMax.HealthPercent.Should().Be(100);
    }

    [Fact]
    public void CalculateHealthScore_AppliesAfrClampForIds187And188()
    {
        var uncorr = new SmartData { Model = "HDD", HasSmartData = true };
        uncorr.SmartAttributes[187] = new SmartAttribute { Id = 187, Current = 95, Worst = 95, RawValue = 50 };
        SmartDataService.CalculateHealthScore(uncorr);
        uncorr.HealthPercent.Should().BeLessThanOrEqualTo(20);

        var timeouts = new SmartData { Model = "HDD", HasSmartData = true };
        timeouts.SmartAttributes[188] = new SmartAttribute { Id = 188, Current = 100, Worst = 100, RawValue = 250 };
        SmartDataService.CalculateHealthScore(timeouts);
        timeouts.HealthPercent.Should().BeLessThanOrEqualTo(75);
    }

    [Fact]
    public void TryExtractDriveLetter_HandlesShortAsciiCodesAndRejectsDigits()
    {
        SmartDataService.TryExtractDriveLetter((short)67).Should().Be('C');
        SmartDataService.TryExtractDriveLetter((ushort)68).Should().Be('D');
        SmartDataService.TryExtractDriveLetter('e').Should().Be('E');
        SmartDataService.TryExtractDriveLetter("f:").Should().Be('F');
        SmartDataService.TryExtractDriveLetter("67").Should().BeNull();
        SmartDataService.TryExtractDriveLetter((short)0).Should().BeNull();
        SmartDataService.TryExtractDriveLetter(null).Should().BeNull();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(17, 0)]
    [InlineData(18, 0)]
    [InlineData(3, 75)]
    [InlineData(4, 75)]
    [InlineData(5, 30)]
    [InlineData(6, 30)]
    [InlineData(7, 30)]
    [InlineData(16, 30)]
    public void MapOperationalStatusToHealthHint_DoesNotCapUnknownOrPowerModeAt50(int opCode, int expectedHint)
    {
        SmartDataService.MapOperationalStatusToHealthHint(opCode).Should().Be(expectedHint);
    }

    [Fact]
    public void TryParseNvmeHealthLogPage_RejectsAllZeroBuffer()
    {
        var allZeros = new byte[512];
        var data = new SmartData { IsNVMe = true };

        var ok = SmartDataService.TryParseNvmeHealthLogPage(allZeros, data);

        ok.Should().BeFalse();
        data.HasSmartData.Should().BeFalse();
        data.HasAvailableSpare.Should().BeFalse();
        data.AvailableSpare.Should().Be(100);
    }

    [Fact]
    public void TryParseNvmeHealthLogPage_SeparatesThermalWarningBitFromFatalBits()
    {
        var thermalOnly = new byte[512];
        thermalOnly[0] = 0x02; // Temperature warning bit only
        thermalOnly[1] = 0x55; thermalOnly[2] = 0x01; // 341K = 68C
        thermalOnly[3] = 95;
        thermalOnly[4] = 10;

        var dataThermal = new SmartData { IsNVMe = true };
        SmartDataService.TryParseNvmeHealthLogPage(thermalOnly, dataThermal).Should().BeTrue();
        dataThermal.HasCriticalAttribute.Should().BeFalse();

        var fatalSpare = new byte[512];
        fatalSpare[0] = 0x01; // Spare below threshold (fatal)
        fatalSpare[1] = 0x3A; fatalSpare[2] = 0x01;
        fatalSpare[3] = 5;
        fatalSpare[4] = 10;

        var dataFatal = new SmartData { IsNVMe = true };
        SmartDataService.TryParseNvmeHealthLogPage(fatalSpare, dataFatal).Should().BeTrue();
        dataFatal.HasCriticalAttribute.Should().BeTrue();
    }

    [Fact]
    public void FindSmartWmiInstance_NeverAttachesUnmatchedLoneInstanceWhenPnpSpecified()
    {
        var list = new List<Dictionary<string, object?>>
        {
            new() { ["InstanceName"] = @"SCSI\DISK&VEN_WD&PROD_BLUE\4&BBBB&0&000000_0" }
        };

        var matched = SmartDataService.FindSmartWmiInstance(
            list, @"SCSI\DISK&VEN_SAMSUNG&PROD_NVME\4&AAAA&0&000000");

        matched.Should().BeNull();
    }

    [Fact]
    public void CalculateHealthScore_HandlesHddId231_NonSamsungId177_AndSsdId184Safely()
    {
        // HDD where ID 231 is Temperature (38C), NOT SSD life left
        var hdd = new SmartData { Model = "ST1000LM035", IsHdd = true, HasSmartData = true, Temperature = 38 };
        hdd.SmartAttributes[231] = new SmartAttribute { Id = 231, Current = 38, Worst = 38, RawValue = 38 };
        SmartDataService.CalculateHealthScore(hdd);
        hdd.HealthPercent.Should().Be(100);

        // Non-Samsung SATA SSD where ID 177 is Wear Range Delta (counting up from 1)
        var nonSamsungSsd = new SmartData { Model = "Crucial MX500 SSD", IsNVMe = false, HasSmartData = true };
        nonSamsungSsd.SmartAttributes[177] = new SmartAttribute { Id = 177, Current = 1, Worst = 1, RawValue = 1 };
        SmartDataService.CalculateHealthScore(nonSamsungSsd);
        nonSamsungSsd.HealthPercent.Should().Be(100);

        // SATA SSD where ID 184 is factory Initial Bad Block Count (Threshold=0, Current=100, Raw=15)
        var ssdFactoryBlocks = new SmartData { Model = "WD Blue SATA SSD", IsNVMe = false, HasSmartData = true };
        ssdFactoryBlocks.SmartAttributes[184] = new SmartAttribute { Id = 184, Current = 100, Worst = 100, Threshold = 0, RawValue = 15 };
        SmartDataService.CalculateHealthScore(ssdFactoryBlocks);
        ssdFactoryBlocks.HealthPercent.Should().Be(100);

        // HDD ID 184 raw > 0 remains Critical (<= 20)
        var hddE2e = new SmartData { Model = "ST1000LM035", IsHdd = true, HasSmartData = true };
        hddE2e.SmartAttributes[184] = new SmartAttribute { Id = 184, Current = 99, Worst = 99, Threshold = 0, RawValue = 1 };
        SmartDataService.CalculateHealthScore(hddE2e);
        hddE2e.HealthPercent.Should().BeLessThanOrEqualTo(20);
    }

    [Fact]
    public void ApplyReliabilityCounterObject_RejectsWear255AndAllZeroCounters()
    {
        var data = new SmartData { Model = "NVMe Drive", IsNVMe = true };
        var allZero = new Dictionary<string, object?>
        {
            ["Temperature"] = 0,
            ["Wear"] = 0,
            ["PowerOnHours"] = 0,
            ["StartStopCycleCount"] = 0
        };
        SmartDataService.ApplyReliabilityCounterObject(allZero, data).Should().BeFalse();
        data.HasSmartData.Should().BeFalse();

        var sentinelWear = new Dictionary<string, object?> { ["Wear"] = 255 };
        SmartDataService.ApplyReliabilityCounterObject(sentinelWear, data).Should().BeFalse();
        data.PercentageUsed.Should().Be(0);
    }

    [Fact]
    public void CrossVerifyAndReconcile_TwoAgreeingSourcesRejectBogusWmiWear100()
    {
        var data = new SmartData { Model = "Samsung 980 PRO", IsNVMe = true, WmiHealthStatus = "Healthy" };
        var readings = new List<SmartSourceReading>
        {
            new("NVMe IOCTL", 100, true, 98, "Good", PercentageUsed: 2, AvailableSpare: 100, AvailableSpareThreshold: 10, TemperatureC: 40, PowerOnHours: 120),
            new("LibreHardwareMonitor", 85, true, 98, "Good", PercentageUsed: 2, AvailableSpare: 100, TemperatureC: 40, PowerOnHours: 120),
            new("Windows Storage WMI", 60, true, 0, "Critical", PercentageUsed: 100, AnomalyNote: "WMI Wear=100% conflicts with PhysicalDisk=Healthy")
        };

        SmartDataService.CrossVerifyAndReconcile(data, readings);

        data.HealthPercent.Should().Be(98);
        data.HealthStatus.Should().Be("Good");
        data.VerificationConfidence.Should().Be(SmartVerificationConfidence.High);
        data.AgreeingSourceCount.Should().Be(2);
        data.ConflictWarning.Should().BeNull();
    }

    [Fact]
    public void CrossVerifyAndReconcile_UnresolvedSplitConflict_ReturnsNeedsVerificationNotCritical()
    {
        var data = new SmartData { Model = "Generic SSD", IsNVMe = false };
        var readings = new List<SmartSourceReading>
        {
            new("LibreHardwareMonitor", 85, true, 97, "Good", PercentageUsed: 3),
            new("ATA WMI SMART", 80, true, 12, "Critical", PercentageUsed: 88)
        };

        SmartDataService.CrossVerifyAndReconcile(data, readings);

        data.VerificationConfidence.Should().Be(SmartVerificationConfidence.Conflict);
        data.HealthStatus.Should().Be("Needs Verification");
        data.FailureRiskLevel.Should().Be("Unknown");
        data.ConflictWarning.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void CrossVerifyAndReconcile_CorroboratedCritical_ReturnsCritical()
    {
        var data = new SmartData { Model = "Failing NVMe", IsNVMe = true, WmiHealthStatus = "Unhealthy" };
        var readings = new List<SmartSourceReading>
        {
            new("NVMe IOCTL", 100, true, 10, "Critical", AvailableSpare: 5, AvailableSpareThreshold: 10, HasCriticalFlag: true),
            new("LibreHardwareMonitor", 85, true, 15, "Critical", AvailableSpare: 5, HasCriticalFlag: true)
        };

        SmartDataService.CrossVerifyAndReconcile(data, readings);

        data.HealthPercent.Should().BeLessThanOrEqualTo(15);
        data.HealthStatus.Should().Be("Unhealthy");
        data.VerificationConfidence.Should().Be(SmartVerificationConfidence.High);
    }

    [Fact]
    public void CrossVerifyAndReconcile_ZeroUsableSources_ReturnsUnavailable()
    {
        var data = new SmartData { Model = "Unknown Disk" };

        SmartDataService.CrossVerifyAndReconcile(data, Array.Empty<SmartSourceReading>());

        data.HealthPercent.Should().Be(0);
        data.HealthStatus.Should().Be("Unavailable");
        data.VerificationConfidence.Should().Be(SmartVerificationConfidence.Unavailable);
    }

    [Fact]
    public void TryParseNvmeHealthLogPage_IgnoresStubbedZeroAvailableSpareWhenOnlyTempIsSet()
    {
        // Mimics Hyper-V / virtual NVMe log page returning 50C (323K) with all other bytes zero
        var stubPage = new byte[512];
        BinaryPrimitives.WriteUInt16LittleEndian(stubPage.AsSpan(1, 2), 323); // 50°C

        var data = new SmartData { Model = "Virtual_Disk NVME Premium", IsNVMe = true, WmiHealthStatus = "Healthy" };
        SmartDataService.TryParseNvmeHealthLogPage(stubPage, data).Should().BeTrue();
        data.Temperature.Should().Be(50);
        data.HasAvailableSpare.Should().BeFalse();
        data.AvailableSpare.Should().Be(100);

        // On real NVMe hardware with full telemetry, spare is supported; on temp-only virtual stubs,
        // HasAvailableSpare stays false and HealthPercent stays unpenalized (100 if scored directly).
        SmartDataService.CalculateHealthScore(data);
        data.HealthPercent.Should().Be(100);
        data.HealthStatus.Should().Be("Good");
    }

    [Fact]
    public void CrossVerifyAndReconcile_SingleBad50PercentVsWmiHealthy_ReturnsNeedsVerification()
    {
        var data = new SmartData { Model = "OEM NVMe", IsNVMe = true, WmiHealthStatus = "Healthy" };
        var readings = new List<SmartSourceReading>
        {
            new("Windows Storage WMI", 60, false, null, "Healthy"),
            new("NVMe IOCTL", 100, true, 50, "Bad")
        };

        SmartDataService.CrossVerifyAndReconcile(data, readings);

        data.VerificationConfidence.Should().Be(SmartVerificationConfidence.Conflict);
        data.HealthStatus.Should().Be("Needs Verification");
        data.ConflictWarning.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void ApplyPhysicalDiskBusType_BusType11Sata_ClearsIsNvmeEvenWhenModelHadNvmeToken()
    {
        var data = new SmartData { Model = "OEM NVMe-Bridged SATA SSD", IsNVMe = true, InterfaceType = "SCSI" };

        SmartDataService.ApplyPhysicalDiskBusType(11, data);

        data.IsNVMe.Should().BeFalse();
        data.InterfaceType.Should().Be("SATA");
    }

    [Fact]
    public void CrossVerifyAndReconcile_HighPohWithWmiWear100AndHealthySmart_ReconcilesCleanlyWithoutFalseConflict()
    {
        var data = new SmartData { Model = "Samsung 870 EVO", IsNVMe = false, WmiHealthStatus = "Healthy" };
        var readings = new List<SmartSourceReading>
        {
            new("ATA WMI SMART", 80, true, 98, "Good", PercentageUsed: 2, PowerOnHours: 8000, TemperatureC: 37),
            new("Windows Storage WMI", 60, true, 0, "Critical", PercentageUsed: 100, PowerOnHours: 8000,
                AnomalyNote: "WMI Wear=100% conflicts with PhysicalDisk=Healthy (possible inverted/sentinel value)")
        };

        SmartDataService.CrossVerifyAndReconcile(data, readings);

        data.HealthPercent.Should().Be(98);
        data.PowerOnHours.Should().Be(8000);
        data.VerificationConfidence.Should().NotBe(SmartVerificationConfidence.Conflict);
        data.ConflictWarning.Should().BeNull();
    }

    [Fact]
    public void FormatVerificationSummary_CitesAgreeingClusterRatherThanDissentingMidPriorityOutlier()
    {
        var data = new SmartData { Model = "NVMe Drive", IsNVMe = true, WmiHealthStatus = "Healthy" };
        var readings = new List<SmartSourceReading>
        {
            new("NVMe IOCTL", 100, true, 98, "Good", PercentageUsed: 2),
            new("LibreHardwareMonitor", 85, true, 40, "Critical", PercentageUsed: 60),
            new("ATA WMI SMART", 80, true, 97, "Good", PercentageUsed: 3)
        };

        SmartDataService.CrossVerifyAndReconcile(data, readings);
        var en = new LocalizationService();
        en.SetLanguage("en");
        var summary = SmartDataService.FormatVerificationSummary(data, en.Get);

        summary.Should().Contain("NVMe IOCTL");
        summary.Should().Contain("ATA WMI SMART");
        summary.Should().NotContain("LibreHardwareMonitor");
    }

    [Fact]
    public void FailureRiskLevel_WhenHasSmartDataAndZeroHealth_ReturnsHigh()
    {
        var data = new SmartData
        {
            HasSmartData = true,
            HealthPercent = 0,
            HealthStatus = "Critical",
            VerificationConfidence = SmartVerificationConfidence.High
        };

        data.FailureRiskLevel.Should().Be("High");
    }
}
