using LaptopTesterPro.Core.Models;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Read-only Windows Privacy ConsentStore / AppPrivacy Group Policy probe for
/// Microphone and Camera. Reuses the same pure denial classifier for both.
/// </summary>
public static class WindowsPrivacyProbe
{
    internal static bool IsPrivacyValueDenied(
        string? hkcuRoot,
        string? hkcuNonPackaged,
        string? hklmRoot,
        string? hklmNonPackaged,
        int? policyValue)
    {
        if (policyValue == 2)
            return true;

        return IsDeny(hkcuRoot) || IsDeny(hkcuNonPackaged) || IsDeny(hklmRoot) || IsDeny(hklmNonPackaged);

        static bool IsDeny(string? value) =>
            !string.IsNullOrWhiteSpace(value) &&
            string.Equals(value.Trim(), "Deny", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCameraPrivacyBlocked() =>
        IsCapabilityDenied("webcam", "LetAppsAccessCamera");

    public static bool IsMicrophonePrivacyBlocked() =>
        IsCapabilityDenied("microphone", "LetAppsAccessMicrophone");

    private static bool IsCapabilityDenied(string capabilityName, string policyValueName)
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            var consentRoot = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\{capabilityName}";
            var consentNonPackaged = consentRoot + @"\NonPackaged";
            const string policyPath = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";

            string? hkcuRoot = ReadRegistryString(Registry.CurrentUser, consentRoot, "Value");
            string? hkcuNonPackaged = ReadRegistryString(Registry.CurrentUser, consentNonPackaged, "Value");
            string? hklmRoot = ReadRegistryString(Registry.LocalMachine, consentRoot, "Value");
            string? hklmNonPackaged = ReadRegistryString(Registry.LocalMachine, consentNonPackaged, "Value");
            int? policyValue = ReadRegistryInt(Registry.LocalMachine, policyPath, policyValueName);

            return IsPrivacyValueDenied(hkcuRoot, hkcuNonPackaged, hklmRoot, hklmNonPackaged, policyValue);
        }
        catch
        {
            return false;
        }
    }

    private static string? ReadRegistryString(RegistryKey root, string subKey, string valueName)
    {
        try
        {
            using var key = root.OpenSubKey(subKey);
            return key?.GetValue(valueName)?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static int? ReadRegistryInt(RegistryKey root, string subKey, string valueName)
    {
        try
        {
            using var key = root.OpenSubKey(subKey);
            var raw = key?.GetValue(valueName);
            return raw is int i ? i : (raw != null && int.TryParse(raw.ToString(), out var parsed) ? parsed : null);
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Read-only CoreAudio endpoint probe for default speaker/render mute and volume state.
/// </summary>
public static class WindowsAudioEndpointProbe
{
    public static (bool? IsMuted, float? VolumeScalar, string? DeviceName) TryGetDefaultRenderMuteAndVolume()
    {
        if (!OperatingSystem.IsWindows())
            return (null, null, null);

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (device == null)
                return (null, null, null);

            bool muted = device.AudioEndpointVolume.Mute;
            float vol = device.AudioEndpointVolume.MasterVolumeLevelScalar;
            string? name = null;
            try { name = device.FriendlyName; } catch { }
            return (muted, vol, name);
        }
        catch
        {
            return (null, null, null);
        }
    }
}

/// <summary>
/// Tier-2 per-test multi-source cross-verification helper covering Storage SMART,
/// Battery, Temperature, Microphone, Camera, Speaker, Display, and generic devices.
/// Never declares a hard failure from a single conflicting source.
/// </summary>
public static class PerTestCrossVerifier
{
    public const string StorageKey = "testName.storage";
    public const string BatteryKey = "testName.battery";
    public const string TemperatureKey = "testName.temperature";
    public const string MicrophoneKey = "testName.microphone";
    public const string CameraKey = "testName.camera";
    public const string SpeakerKey = "testName.speaker";
    public const string DisplayKey = "testName.display";

    public static CrossVerificationResult FromSmartData(SmartData data)
    {
        var sources = data.SourceReadings.Select(sr => new VerificationSourceReading(
            SourceName: sr.SourceName,
            Status: sr.HealthStatus ?? "Unknown",
            ValueSummary: sr.HealthPercent.HasValue ? $"{sr.HealthPercent.Value}%" : (sr.HealthStatus ?? "—"),
            Priority: sr.Priority,
            IsDetailed: sr.HasDetailedTelemetry,
            AnomalyNote: string.IsNullOrWhiteSpace(sr.AnomalyNote) ? null : sr.AnomalyNote)).ToList();

        var confidence = data.VerificationConfidence switch
        {
            SmartVerificationConfidence.High => VerificationConfidence.High,
            SmartVerificationConfidence.Medium => VerificationConfidence.Medium,
            SmartVerificationConfidence.Low => VerificationConfidence.Low,
            SmartVerificationConfidence.Conflict => VerificationConfidence.Conflict,
            _ => VerificationConfidence.Unavailable
        };

        bool downgrade = confidence is VerificationConfidence.Conflict or VerificationConfidence.Unavailable;
        return new CrossVerificationResult(
            TestKey: StorageKey,
            Confidence: confidence,
            AgreeingSourceCount: data.AgreeingSourceCount,
            TotalSourceCount: data.TotalSourceCount > 0 ? data.TotalSourceCount : sources.Count,
            Summary: data.VerificationSummary ?? "",
            ConflictWarning: data.ConflictWarning,
            DowngradedToNeedsVerification: downgrade,
            Sources: sources);
    }

    public static CrossVerificationResult VerifyBattery(
        BatteryDetailInfo detail,
        BatteryReportData? reportData = null,
        bool? ntPowerCharging = null)
    {
        var sources = new List<VerificationSourceReading>();

        // 1) Kernel32 GetSystemPowerStatus
        var k32Status = detail.ChargePercent < 0
            ? "Unavailable"
            : detail.IsAbnormal
                ? "Abnormal"
                : detail.IsOnAcOrCharging ? "AC" : "Battery";
        var k32Summary = detail.ChargePercent >= 0 ? $"{detail.ChargePercent}%" : "N/A";
        sources.Add(new VerificationSourceReading("Kernel32 PowerStatus", k32Status, k32Summary, 80, detail.ChargePercent >= 0));

        // 2) WMI BatteryStaticData / BatteryFullChargedCapacity
        bool hasWmiCap = detail.DesignCapacityMWh > 0 && detail.FullChargeCapacityMWh > 0;
        double? wmiHealth = hasWmiCap
            ? (double)detail.FullChargeCapacityMWh / detail.DesignCapacityMWh * 100.0
            : (detail.HealthPercent >= 0 ? detail.HealthPercent : null);
        bool wmiInvalid = wmiHealth.HasValue && (wmiHealth.Value < 0 || wmiHealth.Value > 120);
        if (hasWmiCap || detail.HealthPercent >= 0)
        {
            sources.Add(new VerificationSourceReading(
                "WMI Battery",
                wmiInvalid ? "Anomaly" : (wmiHealth is < 60 ? "Weak" : "Healthy"),
                wmiHealth.HasValue ? $"{wmiHealth.Value:F0}%" : "—",
                90,
                hasWmiCap,
                wmiInvalid ? "WMI health percentage out of physical bounds (0-120%)" : null));
        }

        // 3) powercfg /batteryreport (optional independent OS history)
        double? reportHealth = null;
        if (reportData is { DesignCapacityMWh: > 0, FullChargeCapacityMWh: > 0 })
        {
            reportHealth = (double)reportData.FullChargeCapacityMWh / reportData.DesignCapacityMWh * 100.0;
            bool repInvalid = reportHealth < 0 || reportHealth > 120;
            sources.Add(new VerificationSourceReading(
                "powercfg /batteryreport",
                repInvalid ? "Anomaly" : (reportHealth < 60 ? "Weak" : "Healthy"),
                $"{reportHealth.Value:F0}%",
                85,
                true,
                repInvalid ? "batteryreport capacity ratio out of bounds (0-120%)" : null));
        }

        // 4) NtPowerInformation active charging flag (optional)
        if (ntPowerCharging.HasValue)
        {
            sources.Add(new VerificationSourceReading(
                "NtPowerInformation",
                ntPowerCharging.Value ? "Charging" : "NotCharging",
                ntPowerCharging.Value ? "Charging" : "Idle/Discharging",
                70,
                false));
        }

        // Check for material WMI vs powercfg divergence (> 25% capacity ratio) or WMI healthy vs Kernel32 0%-stuck
        bool hasCapacityConflict = hasWmiCap && reportHealth.HasValue && wmiHealth.HasValue &&
                                   Math.Abs(wmiHealth.Value - reportHealth.Value) > 25.0;
        bool hasBoundsConflict = wmiInvalid || (reportHealth is < 0 or > 120);
        bool kernel32ZeroOnAc = detail.ChargePercent == 0 &&
                                (detail.IsAbnormal || detail.IsOnAcOrCharging || detail.IsZeroChargePending);
        bool hasZeroVsFullConflict = kernel32ZeroOnAc && wmiHealth is >= 80.0;

        if (hasCapacityConflict || hasBoundsConflict || hasZeroVsFullConflict)
        {
            var reason = hasBoundsConflict
                ? "Battery telemetry reported physically impossible health (>120% or <0%)."
                : hasZeroVsFullConflict
                    ? $"WMI reports {wmiHealth:F0}% capacity health while Kernel32 reports 0% stuck on AC."
                    : $"WMI ({wmiHealth:F0}%) diverges from powercfg /batteryreport ({reportHealth:F0}%) by >25%.";
            return new CrossVerificationResult(
                BatteryKey,
                VerificationConfidence.Conflict,
                1,
                sources.Count,
                reason,
                reason,
                DowngradedToNeedsVerification: true,
                Sources: sources);
        }

        if (detail.ChargePercent < 0 && !hasWmiCap && !reportHealth.HasValue)
        {
            return new CrossVerificationResult(
                BatteryKey,
                VerificationConfidence.Unavailable,
                0,
                sources.Count,
                "No readable battery telemetry sources.",
                null,
                DowngradedToNeedsVerification: true,
                Sources: sources);
        }

        int agreeing = sources.Count(s => s.Status is not "Unavailable" and not "Anomaly");
        var confidence = reportHealth.HasValue && hasWmiCap
            ? VerificationConfidence.High
            : agreeing >= 2 ? VerificationConfidence.Medium : VerificationConfidence.Low;
        var summary = reportHealth.HasValue && hasWmiCap
            ? $"{agreeing}/{sources.Count} sources agree (WMI {wmiHealth:F0}% ≈ powercfg {reportHealth:F0}%)"
            : $"{agreeing}/{sources.Count} sources readable";

        return new CrossVerificationResult(
            BatteryKey,
            confidence,
            agreeing,
            sources.Count,
            summary,
            null,
            DowngradedToNeedsVerification: false,
            Sources: sources);
    }

    public static CrossVerificationResult VerifyTemperature(
        IReadOnlyDictionary<string, float> lhmTemps,
        IReadOnlyList<double> acpiZoneTempsC)
    {
        var sources = new List<VerificationSourceReading>();

        var validLhmCpu = lhmTemps
            .Where(kv => kv.Key.Contains("CPU", StringComparison.OrdinalIgnoreCase) && kv.Value is >= 1f and <= 125f)
            .Select(kv => (double)kv.Value)
            .ToList();
        var validAcpi = acpiZoneTempsC.Where(t => t is >= 1.0 and <= 125.0).ToList();

        double? lhmMax = validLhmCpu.Count > 0 ? validLhmCpu.Max() : null;
        double? acpiMax = validAcpi.Count > 0 ? validAcpi.Max() : null;

        if (lhmMax.HasValue)
        {
            sources.Add(new VerificationSourceReading(
                "LibreHardwareMonitor",
                lhmMax >= 90 ? "Hot" : "Normal",
                $"{lhmMax.Value:F0}°C",
                90,
                true));
        }

        if (acpiMax.HasValue)
        {
            sources.Add(new VerificationSourceReading(
                "ACPI ThermalZone",
                acpiMax >= 90 ? "Hot" : "Normal",
                $"{acpiMax.Value:F0}°C",
                70,
                true));
        }

        if (sources.Count == 0)
        {
            return new CrossVerificationResult(
                TemperatureKey,
                VerificationConfidence.Unavailable,
                0,
                0,
                "No valid CPU thermal sensors readable (1-125°C).",
                null,
                DowngradedToNeedsVerification: true,
                Sources: sources);
        }

        if (lhmMax.HasValue && acpiMax.HasValue)
        {
            double diff = Math.Abs(lhmMax.Value - acpiMax.Value);
            bool singleHot = (lhmMax >= 90) != (acpiMax >= 90);
            if (diff > 30.0 && singleHot)
            {
                var conflictMsg = $"LHM ({lhmMax:F0}°C) diverges from ACPI ({acpiMax:F0}°C) by {diff:F0}°C.";
                return new CrossVerificationResult(
                    TemperatureKey,
                    VerificationConfidence.Conflict,
                    1,
                    sources.Count,
                    conflictMsg,
                    conflictMsg,
                    DowngradedToNeedsVerification: true,
                    Sources: sources);
            }

            return new CrossVerificationResult(
                TemperatureKey,
                VerificationConfidence.High,
                2,
                sources.Count,
                $"2/2 sources agree (LHM {lhmMax:F0}°C, ACPI {acpiMax:F0}°C)",
                null,
                DowngradedToNeedsVerification: false,
                Sources: sources);
        }

        var only = sources[0];
        var singleSummary = !lhmMax.HasValue && acpiMax.HasValue
            ? "Single ACPI thermal sensor reported (no independent sensor cross-check)"
            : $"1 source ({only.SourceName}: {only.ValueSummary})";
        return new CrossVerificationResult(
            TemperatureKey,
            VerificationConfidence.Low,
            1,
            1,
            singleSummary,
            null,
            DowngradedToNeedsVerification: false,
            Sources: sources);
    }

    public static CrossVerificationResult VerifyMicrophone(
        MicrophoneStatusSnapshot status,
        MissingDriverDevice? missingDriver = null,
        bool? digitalSilence = null)
    {
        var sources = new List<VerificationSourceReading>
        {
            new("CoreAudio Endpoint",
                status.MuteState.ToString(),
                status.VolumeScalar >= 0 ? $"Vol {status.VolumeScalar:P0}, Mute={status.IsEndpointMuted}" : status.MuteState.ToString(),
                90,
                true),
            new("Windows Privacy",
                status.IsPrivacyBlocked ? "Denied" : "Allowed",
                status.IsPrivacyBlocked ? "Deny" : "Allow",
                95,
                true),
            new("PnP Audio Driver",
                missingDriver != null ? $"Error #{missingDriver.ErrorCode}" : "OK",
                missingDriver != null ? missingDriver.DeviceName : "No audio driver error",
                85,
                missingDriver != null)
        };

        if (digitalSilence.HasValue)
        {
            sources.Add(new VerificationSourceReading(
                "PCM Signal Probe",
                digitalSilence.Value ? "DigitalSilence" : "Active",
                digitalSilence.Value ? "All-zero samples" : "Non-zero samples",
                100,
                true));
        }

        bool softBlocked = status.IsPrivacyBlocked
                           || status.MuteState is MicrophoneMuteState.EndpointMuted
                               or MicrophoneMuteState.VolumeZero
                               or MicrophoneMuteState.PrivacyBlocked
                               or MicrophoneMuteState.DeviceDisabled
                               or MicrophoneMuteState.SuspectedHardwareMute
                           || missingDriver != null
                           || digitalSilence == true;

        var confidence = softBlocked
            ? VerificationConfidence.Medium
            : VerificationConfidence.High;

        var summary = status.IsPrivacyBlocked
            ? "Blocked by Windows microphone privacy policy"
            : missingDriver != null
                ? $"Audio driver issue (Code {missingDriver.ErrorCode})"
                : digitalSilence == true
                    ? "Digital silence detected — check hardware/EC mic mute switch"
                    : status.MuteState is MicrophoneMuteState.EndpointMuted or MicrophoneMuteState.VolumeZero
                        ? $"OS mute/volume state: {status.MuteState}"
                        : $"{sources.Count}/{sources.Count} sources healthy";

        return new CrossVerificationResult(
            MicrophoneKey,
            confidence,
            sources.Count,
            sources.Count,
            summary,
            null,
            DowngradedToNeedsVerification: softBlocked,
            Sources: sources);
    }

    public static CrossVerificationResult VerifyCamera(
        bool cameraDetected,
        bool privacyBlocked,
        MissingDriverDevice? missingDriver = null,
        bool frameCaptured = false)
    {
        var sources = new List<VerificationSourceReading>
        {
            new("MediaFoundation/VFW",
                cameraDetected ? (frameCaptured ? "Streaming" : "Detected") : "NotFound",
                cameraDetected ? (frameCaptured ? "Frame OK" : "Device present") : "No capture device",
                90,
                true),
            new("Windows Privacy",
                privacyBlocked ? "Denied" : "Allowed",
                privacyBlocked ? "Deny" : "Allow",
                95,
                true),
            new("PnP Camera Driver",
                missingDriver != null ? $"Error #{missingDriver.ErrorCode}" : "OK",
                missingDriver != null ? missingDriver.DeviceName : "No camera driver error",
                85,
                missingDriver != null)
        };

        bool softBlocked = privacyBlocked || missingDriver != null;
        if (softBlocked)
        {
            var reason = privacyBlocked
                ? "Blocked by Windows camera privacy settings"
                : $"Camera driver error (Code {missingDriver!.ErrorCode})";
            return new CrossVerificationResult(
                CameraKey,
                VerificationConfidence.Medium,
                sources.Count,
                sources.Count,
                reason,
                null,
                DowngradedToNeedsVerification: true,
                Sources: sources);
        }

        var confidence = cameraDetected && frameCaptured
            ? VerificationConfidence.High
            : cameraDetected ? VerificationConfidence.Medium : VerificationConfidence.Low;
        return new CrossVerificationResult(
            CameraKey,
            confidence,
            sources.Count(s => s.Status is "Streaming" or "Detected" or "Allowed" or "OK"),
            sources.Count,
            cameraDetected && frameCaptured
                ? "3/3 sources verified (device + privacy + driver)"
                : cameraDetected ? "Camera detected, awaiting frame verification" : "No camera detected",
            null,
            DowngradedToNeedsVerification: false,
            Sources: sources);
    }

    public static CrossVerificationResult VerifySpeaker(
        bool deviceDetected,
        bool? endpointMuted,
        float? volumeScalar,
        MissingDriverDevice? missingDriver = null)
    {
        var sources = new List<VerificationSourceReading>
        {
            new("Audio Output Endpoint",
                deviceDetected ? "Detected" : "NotFound",
                deviceDetected ? "Present" : "Missing",
                90,
                true),
            new("CoreAudio Volume/Mute",
                endpointMuted == true ? "Muted" : (volumeScalar is <= 0.01f ? "VolumeZero" : (endpointMuted.HasValue ? "Unmuted" : "Unavailable")),
                volumeScalar.HasValue ? $"Vol {volumeScalar.Value:P0}" : "—",
                95,
                endpointMuted.HasValue || volumeScalar.HasValue),
            new("PnP Audio Driver",
                missingDriver != null ? $"Error #{missingDriver.ErrorCode}" : "OK",
                missingDriver != null ? missingDriver.DeviceName : "No audio driver error",
                85,
                missingDriver != null)
        };

        bool softBlocked = endpointMuted == true || (volumeScalar is >= 0f and <= 0.01f) || missingDriver != null;
        var summary = endpointMuted == true
            ? "Speaker endpoint is muted in Windows"
            : volumeScalar is >= 0f and <= 0.01f
                ? "Speaker volume is at 0%"
                : missingDriver != null
                    ? $"Audio driver error (Code {missingDriver.ErrorCode})"
                    : deviceDetected ? "Speaker endpoint, volume, and driver healthy" : "No speaker device detected";

        return new CrossVerificationResult(
            SpeakerKey,
            softBlocked ? VerificationConfidence.Medium : (deviceDetected ? VerificationConfidence.High : VerificationConfidence.Low),
            sources.Count(s => s.Status is not "Unavailable"),
            sources.Count,
            summary,
            null,
            DowngradedToNeedsVerification: softBlocked,
            Sources: sources);
    }

    public static CrossVerificationResult VerifyDisplay(
        bool hasEdid,
        string? resolution,
        bool isBasicAdapterOrDriverError,
        bool edidMatchesAntiFake = true)
    {
        var sources = new List<VerificationSourceReading>
        {
            new("EDID Parser", hasEdid ? "OK" : "Unavailable", hasEdid ? "EDID read" : "No EDID", 85, hasEdid),
            new("Active Display Mode", !string.IsNullOrWhiteSpace(resolution) ? "OK" : "Unavailable", resolution ?? "—", 80, !string.IsNullOrWhiteSpace(resolution)),
            new("GPU Driver", isBasicAdapterOrDriverError ? "Warning" : "OK", isBasicAdapterOrDriverError ? "Basic/Error" : "Installed", 90, true)
        };

        bool conflict = !edidMatchesAntiFake || isBasicAdapterOrDriverError;
        var confidence = conflict
            ? VerificationConfidence.Conflict
            : hasEdid && !string.IsNullOrWhiteSpace(resolution)
                ? VerificationConfidence.High
                : VerificationConfidence.Medium;

        return new CrossVerificationResult(
            DisplayKey,
            confidence,
            sources.Count(s => s.Status == "OK"),
            sources.Count,
            isBasicAdapterOrDriverError
                ? "Display running on basic/faulty GPU driver"
                : !edidMatchesAntiFake
                    ? "EDID differs from reported display identity"
                    : "EDID, display mode, and GPU driver agree",
            conflict ? "Verify GPU driver and monitor EDID" : null,
            DowngradedToNeedsVerification: conflict,
            Sources: sources);
    }

    public static CrossVerificationResult VerifyGenericDevice(
        string testKey,
        string primarySourceName,
        bool primaryPassed,
        bool pnpHasDriverError,
        string? driverErrorSummary = null)
    {
        var sources = new List<VerificationSourceReading>
        {
            new(primarySourceName, primaryPassed ? "OK" : "Failed", primaryPassed ? "Passed" : "Issue", 90, true),
            new("PnP Driver Check", pnpHasDriverError ? "Error" : "OK", driverErrorSummary ?? (pnpHasDriverError ? "Driver error" : "OK"), 85, true)
        };

        bool softDowngrade = !primaryPassed && pnpHasDriverError;
        return new CrossVerificationResult(
            testKey,
            softDowngrade ? VerificationConfidence.Medium : (primaryPassed && !pnpHasDriverError ? VerificationConfidence.High : VerificationConfidence.Low),
            primaryPassed && !pnpHasDriverError ? 2 : 1,
            2,
            softDowngrade
                ? (driverErrorSummary ?? "Device issue may be caused by missing/broken driver")
                : primaryPassed ? "Primary check and PnP driver agree" : "Primary check reported issue (no PnP driver error)",
            null,
            DowngradedToNeedsVerification: softDowngrade,
            Sources: sources);
    }
}
