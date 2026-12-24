using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class PerTestCrossVerifierTests
{
    [Fact]
    public void VerifyBattery_WmiVsPowerCfgDivergence_FlagsConflictAndDowngrades()
    {
        var detail = new BatteryDetailInfo(
            "HP", "Li-Ion", 50000, 45000, 40000, 80, 100, 90, 11.4, 0, "Discharging", null);
        var report = new BatteryReportData(
            "PC", "HP", "1.0", "Win11", DateTime.Now,
            "BAT", "HP", "Li-Ion", 50000, 25000, 100,
            new List<BatteryCapacityHistory>(), new List<BatteryUsageEntry>());

        var res = PerTestCrossVerifier.VerifyBattery(detail, report);

        res.Confidence.Should().Be(VerificationConfidence.Conflict);
        res.DowngradedToNeedsVerification.Should().BeTrue();
    }

    [Fact]
    public void VerifyTemperature_LhmVsAcpiHotConflict_FlagsConflict()
    {
        var lhm = new Dictionary<string, float> { ["CPU Package"] = 96f };
        var acpi = new List<double> { 52.0 };

        var res = PerTestCrossVerifier.VerifyTemperature(lhm, acpi);

        res.Confidence.Should().Be(VerificationConfidence.Conflict);
        res.DowngradedToNeedsVerification.Should().BeTrue();
    }

    [Fact]
    public void VerifyTemperature_LhmAndAcpiAgree_ReturnsHighConfidence()
    {
        var lhm = new Dictionary<string, float> { ["CPU Package"] = 68f };
        var acpi = new List<double> { 64.0 };

        var res = PerTestCrossVerifier.VerifyTemperature(lhm, acpi);

        res.Confidence.Should().Be(VerificationConfidence.High);
        res.DowngradedToNeedsVerification.Should().BeFalse();
    }

    [Fact]
    public void VerifyCamera_PrivacyDenied_DowngradesToNeedsVerification()
    {
        var res = PerTestCrossVerifier.VerifyCamera(cameraDetected: true, privacyBlocked: true);

        res.DowngradedToNeedsVerification.Should().BeTrue();
        res.Summary.Should().Contain("privacy");
    }

    [Fact]
    public void VerifySpeaker_EndpointMuted_DowngradesToNeedsVerification()
    {
        var res = PerTestCrossVerifier.VerifySpeaker(deviceDetected: true, endpointMuted: true, volumeScalar: 0.8f);

        res.DowngradedToNeedsVerification.Should().BeTrue();
        res.Summary.Should().Contain("muted");
    }

    [Fact]
    public void FormatVerificationSummary_LocalizesCleanlyToVietnameseAndEnglish()
    {
        var smart = new SmartData
        {
            HealthPercent = 100,
            WmiHealthStatus = "Healthy",
            AgreeingSourceCount = 2,
            TotalSourceCount = 2,
            VerificationConfidence = SmartVerificationConfidence.Medium,
            SourceReadings = new List<SmartSourceReading>
            {
                new("ATA WMI SMART", 80, true, 100, "Good", TemperatureC: 39, PowerOnHours: 34296),
                new("Windows Storage WMI", 60, false, null, "Healthy")
            }
        };

        var vi = new LocalizationService();
        vi.SetLanguage("vi");
        var en = new LocalizationService();
        en.SetLanguage("en");

        var viSummary = SmartDataService.FormatVerificationSummary(smart, vi.Get);
        var enSummary = SmartDataService.FormatVerificationSummary(smart, en.Get);

        viSummary.Should().Contain("đồng thuận");
        enSummary.Should().Contain("sources agree");
    }

    [Theory]
    [InlineData(0, "Charging", 11.4)]
    [InlineData(0, "Discharging", 4.5)]
    public void VerifyBattery_HealthyWmiVsKernel32ZeroPercentOnAcOrAbnormal_FlagsConflict(
        int chargePercent, string status, double voltageV)
    {
        var detail = new BatteryDetailInfo(
            "HP", "Li-Ion", 50000, 44000, 0, chargePercent, 50, 88.0,
            voltageV, 0, status, null);

        var res = PerTestCrossVerifier.VerifyBattery(detail);

        res.Confidence.Should().Be(VerificationConfidence.Conflict);
        res.DowngradedToNeedsVerification.Should().BeTrue();
        res.ConflictWarning.Should().Contain("0%");
    }
}
