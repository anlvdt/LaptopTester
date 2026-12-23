using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Microsoft.Win32;
using Xunit;
using Xunit.Abstractions;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Live diagnostics exercised on real Windows runners (CI windows-latest or physical laptop).
/// Prints full per-source SMART breakdown and verifies live Windows Registry mic privacy probing.
/// </summary>
public class LiveWindowsDiagnosticsTests
{
    private readonly ITestOutputHelper _output;

    public LiveWindowsDiagnosticsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void LiveWindows_SmartDataService_ProbesAllDrivesAndCrossVerifiesCleanly()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var allDrives = SmartDataService.GetAllDrivesSmartData();
        _output.WriteLine($"[LIVE SMART] GetAllDrivesSmartData() count={allDrives.Count}");
        allDrives.Should().NotBeEmpty("Windows machine should expose at least one physical disk");

        foreach (var d in allDrives)
        {
            LogSmartData($"DiskIndex={d.DiskIndex}", d);
            AssertSmartInvariants(d);
        }

        foreach (var letter in new[] { "C:", "D:" })
        {
            if (!Directory.Exists(letter + "\\"))
                continue;
            var d = SmartDataService.GetSmartData(letter);
            _output.WriteLine($"[LIVE SMART] GetSmartData({letter}) null={d == null}");
            if (d != null)
            {
                LogSmartData(letter, d);
                AssertSmartInvariants(d);
            }
        }
    }

    [Fact]
    public async Task LiveWindows_MicrophonePrivacyDenyRegistry_DetectedByProbeAndRestoredCleanly()
    {
        if (!OperatingSystem.IsWindows())
            return;

        const string consentRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
        object? originalValue = null;
        bool hadOriginalKey = false;
        bool hadOriginalValue = false;

        using (var existingKey = Registry.CurrentUser.OpenSubKey(consentRoot, writable: false))
        {
            if (existingKey != null)
            {
                hadOriginalKey = true;
                originalValue = existingKey.GetValue("Value");
                hadOriginalValue = originalValue != null;
            }
        }

        using var service = new MicrophoneTestService();
        try
        {
            var baseline = await service.GetMicrophoneStatusAsync();
            _output.WriteLine($"[LIVE MIC] Baseline: MuteState={baseline.MuteState} IsPrivacyBlocked={baseline.IsPrivacyBlocked} IsEndpointMuted={baseline.IsEndpointMuted} Vol={baseline.VolumeScalar:F2} Note={baseline.DiagnosticNote}");

            using (var key = Registry.CurrentUser.CreateSubKey(consentRoot, writable: true))
            {
                key.SetValue("Value", "Deny", RegistryValueKind.String);
            }

            var denied = await service.GetMicrophoneStatusAsync();
            _output.WriteLine($"[LIVE MIC] With HKCU=Deny: MuteState={denied.MuteState} IsPrivacyBlocked={denied.IsPrivacyBlocked} IsHwReadable={denied.IsHardwareMuteReadable} Note={denied.DiagnosticNote}");
            denied.IsPrivacyBlocked.Should().BeTrue("live HKCU ConsentStore\\microphone=Deny must be detected");
            if (denied.MuteState != MicrophoneMuteState.Unavailable && denied.MuteState != MicrophoneMuteState.DeviceDisabled)
            {
                denied.MuteState.Should().Be(MicrophoneMuteState.PrivacyBlocked);
            }
        }
        finally
        {
            try
            {
                if (hadOriginalKey)
                {
                    using var key = Registry.CurrentUser.CreateSubKey(consentRoot, writable: true);
                    if (hadOriginalValue && originalValue != null)
                        key.SetValue("Value", originalValue, RegistryValueKind.String);
                    else
                        key.DeleteValue("Value", throwOnMissingValue: false);
                }
                else
                {
                    Registry.CurrentUser.DeleteSubKeyTree(consentRoot, throwOnMissingSubKey: false);
                }
            }
            catch (Exception ex)
            {
                _output.WriteLine($"[LIVE MIC] Restore warning: {ex.Message}");
            }
        }

        var restored = await service.GetMicrophoneStatusAsync();
        _output.WriteLine($"[LIVE MIC] Restored: MuteState={restored.MuteState} IsPrivacyBlocked={restored.IsPrivacyBlocked} Note={restored.DiagnosticNote}");
    }

    private void LogSmartData(string label, SmartData d)
    {
        _output.WriteLine($"  --- {label}: Model='{d.Model}' Interface='{d.InterfaceType}' IsNVMe={d.IsNVMe} IsHdd={d.IsHdd} Size={d.SizeFormatted} ---");
        _output.WriteLine($"      Reconciled: Health={d.HealthPercent}% Status='{d.HealthStatus}' Risk='{d.FailureRiskLevel}' Confidence={d.VerificationConfidence} ({d.AgreeingSourceCount}/{d.TotalSourceCount})");
        _output.WriteLine($"      Metrics: Temp={d.Temperature}C POH={d.PowerOnHours} Cycles={d.PowerCycleCount} PctUsed={d.PercentageUsed}% AvailSpare={d.AvailableSpare}% (HasSpare={d.HasAvailableSpare}) MediaErr={d.MediaErrors} WmiStatus='{d.WmiHealthStatus}'");
        _output.WriteLine($"      Summary: {d.VerificationSummary}");
        if (!string.IsNullOrEmpty(d.ConflictWarning))
            _output.WriteLine($"      CONFLICT: {d.ConflictWarning}");
        if (!string.IsNullOrEmpty(d.SmartResetWarning))
            _output.WriteLine($"      RESET_WARN: {d.SmartResetWarning}");

        foreach (var sr in d.SourceReadings)
        {
            _output.WriteLine($"      [SRC p={sr.Priority}] {sr.SourceName}: Detailed={sr.HasDetailedTelemetry} Health={(sr.HealthPercent?.ToString() ?? "---")}% Status='{sr.HealthStatus}' Temp={sr.TemperatureC?.ToString() ?? "---"} POH={sr.PowerOnHours?.ToString() ?? "---"} PctUsed={sr.PercentageUsed?.ToString() ?? "---"} AvailSpare={sr.AvailableSpare?.ToString() ?? "---"} Anomaly='{sr.AnomalyNote}'");
        }
    }

    private static void AssertSmartInvariants(SmartData d)
    {
        if (d.VerificationConfidence == SmartVerificationConfidence.Unavailable)
            d.HealthPercent.Should().Be(0);

        if (d.Temperature > 0)
            d.Temperature.Should().BeInRange(1, 120);

        // An uncorroborated single source must NEVER report Bad (50%) when Windows Storage WMI says Healthy
        if (string.Equals(d.WmiHealthStatus, "Healthy", StringComparison.OrdinalIgnoreCase) && d.AgreeingSourceCount < 2)
        {
            d.HealthStatus.Should().NotBe("Bad", "single Bad reading vs WMI Healthy must escalate to Needs Verification");
        }
    }
}
