using LaptopTesterPro.Core.Models;
using System.Text.RegularExpressions;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Optional structured hardware/telemetry context gathered across modules during a session.
/// Lives in Services (not Models) so the Models layer stays strictly pure.
/// </summary>
public class CrossTestContext
{
    public HardwareReport? Hardware { get; set; }
    public AntiFakeReport? AntiFake { get; set; }
    public DriverHealthReport? Drivers { get; set; }
    public StartupAuditReport? Startup { get; set; }
    public BatteryInfo? Battery { get; set; }
    public BatteryDetailInfo? BatteryDetail { get; set; }
    public StorageHealthInfo? Storage { get; set; }
    public SmartData? SmartData { get; set; }
    public MicrophoneStatusSnapshot? MicrophoneStatus { get; set; }
    public bool? CameraPrivacyBlocked { get; set; }
    public bool? SpeakerEndpointMuted { get; set; }
    public float? SpeakerVolumeScalar { get; set; }
    public double? PeakCpuTempC { get; set; }
    public bool? IsOnAcPower { get; set; }
    public double? StorageSeqReadMBps { get; set; }
    public double? StorageSeqWriteMBps { get; set; }

    public CrossTestContext Clone() => new()
    {
        Hardware = Hardware,
        AntiFake = AntiFake,
        Drivers = Drivers,
        Startup = Startup,
        Battery = Battery,
        BatteryDetail = BatteryDetail,
        Storage = Storage,
        SmartData = SmartData,
        MicrophoneStatus = MicrophoneStatus,
        CameraPrivacyBlocked = CameraPrivacyBlocked,
        SpeakerEndpointMuted = SpeakerEndpointMuted,
        SpeakerVolumeScalar = SpeakerVolumeScalar,
        PeakCpuTempC = PeakCpuTempC,
        IsOnAcPower = IsOnAcPower,
        StorageSeqReadMBps = StorageSeqReadMBps,
        StorageSeqWriteMBps = StorageSeqWriteMBps
    };
}

/// <summary>
/// Tier-1 cross-test consistency engine evaluating 12 rules (CT-01..CT-12) across all 21 tests.
/// Whenever an upstream root cause (Driver Code 28/43, Privacy Deny, Dead Battery causing 0W Charger,
/// Thermal/Power/Background throttle) or conflicting multi-source telemetry explains a failure,
/// uncorroborated <see cref="TestStatus.Failed"/> is downgraded to <see cref="TestStatus.Warning"/>
/// ("Needs Verification") with a localized root-cause explanation.
/// </summary>
public static class CrossTestVerificationEngine
{
    public const int TotalRulesCount = 12;

    // Canonical test keys (matching UI TestNames.*)
    public const string KeyHardware = "testName.hardware";
    public const string KeyAntiFake = "testName.antiFake";
    public const string KeyKeyboard = "testName.keyboard";
    public const string KeyTouchpad = "testName.touchpad";
    public const string KeyDisplay = "testName.display";
    public const string KeySpeaker = "testName.speaker";
    public const string KeyMicrophone = "testName.microphone";
    public const string KeyCamera = "testName.camera";
    public const string KeyUsb = "testName.usb";
    public const string KeyWiFi = "testName.wifi";
    public const string KeyBluetooth = "testName.bluetooth";
    public const string KeyStorage = "testName.storage";
    public const string KeyRam = "testName.ram";
    public const string KeyCpuBenchmark = "testName.cpuBenchmark";
    public const string KeyGpuBenchmark = "testName.gpuBenchmark";
    public const string KeyTemperature = "testName.temperature";
    public const string KeyBattery = "testName.battery";
    public const string KeyDriverHealth = "testName.driverHealth";
    public const string KeyStartupAudit = "testName.startupAudit";
    public const string KeyLicense = "testName.license";
    public const string KeyPhysical = "testName.physical";
    public const string KeyCharger = "testName.charger";
    public const string KeyBios = "testName.bios";
    public const string KeyGameCompat = "testName.gameCompat";

    private static readonly Dictionary<string, string> KeyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hardware"] = KeyHardware,
        ["AntiFake"] = KeyAntiFake,
        ["Anti-Fake"] = KeyAntiFake,
        ["Keyboard"] = KeyKeyboard,
        ["Touchpad"] = KeyTouchpad,
        ["Display"] = KeyDisplay,
        ["Screen"] = KeyDisplay,
        ["Speaker"] = KeySpeaker,
        ["Speakers"] = KeySpeaker,
        ["Microphone"] = KeyMicrophone,
        ["Mic"] = KeyMicrophone,
        ["USB"] = KeyUsb,
        ["WiFi"] = KeyWiFi,
        ["Wi-Fi"] = KeyWiFi,
        ["Bluetooth"] = KeyBluetooth,
        ["Storage"] = KeyStorage,
        ["SSD"] = KeyStorage,
        ["RAM"] = KeyRam,
        ["Memory"] = KeyRam,
        ["CPUBenchmark"] = KeyCpuBenchmark,
        ["GPUBenchmark"] = KeyGpuBenchmark,
        ["Temperature"] = KeyTemperature,
        ["Thermal"] = KeyTemperature,
        ["Battery"] = KeyBattery,
        ["DriverHealth"] = KeyDriverHealth,
        ["Drivers"] = KeyDriverHealth,
        ["StartupAudit"] = KeyStartupAudit,
        ["Startup"] = KeyStartupAudit,
        ["License"] = KeyLicense,
        ["Physical"] = KeyPhysical,
        ["Charger"] = KeyCharger,
        ["BIOS"] = KeyBios,
        ["GameCompat"] = KeyGameCompat,
        ["Camera"] = KeyCamera,
        ["Webcam"] = KeyCamera
    };

    public static string NormalizeKey(string? rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey)) return "";
        var trimmed = rawKey.Trim();
        if (trimmed.StartsWith("testName.", StringComparison.OrdinalIgnoreCase))
            return trimmed;
        return KeyAliases.TryGetValue(trimmed, out var canonical) ? canonical : trimmed;
    }

    public static CrossTestVerificationReport Evaluate(
        IEnumerable<CrossTestSnapshot> snapshots,
        CrossTestContext? context = null)
    {
        context ??= new CrossTestContext();
        var map = new Dictionary<string, CrossTestSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in snapshots)
        {
            var key = NormalizeKey(s.TestKey);
            if (!string.IsNullOrEmpty(key))
                map[key] = s with { TestKey = key };
        }

        var findings = new List<CrossTestFinding>();
        var adjusted = new Dictionary<string, TestStatus>(StringComparer.OrdinalIgnoreCase);
        var rootNotes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void Downgrade(string targetKey, string noteKey)
        {
            if (!map.TryGetValue(targetKey, out var entry)) return;
            if (entry.Status == TestStatus.Failed)
                adjusted[targetKey] = TestStatus.Warning;
            if (!rootNotes.ContainsKey(targetKey))
                rootNotes[targetKey] = noteKey;
        }

        bool Has(string key, out CrossTestSnapshot snap) => map.TryGetValue(key, out snap!);
        bool IsExecuted(string key) => Has(key, out var s) && s.Status is TestStatus.Passed or TestStatus.Warning or TestStatus.Failed;
        bool IsPassed(string key) => Has(key, out var s) && s.Status == TestStatus.Passed;
        bool IsFailed(string key) => Has(key, out var s) && s.Status == TestStatus.Failed;
        bool IsWarningOrFailed(string key) => Has(key, out var s) && s.Status is TestStatus.Warning or TestStatus.Failed;

        var driverIssues = context.Drivers?.ProblemDevices ?? Array.Empty<DriverDeviceIssue>();
        List<DriverDeviceIssue> MatchingDrivers(Func<DriverDeviceIssue, bool> predicate) =>
            driverIssues.Where(predicate).ToList();

        // CT-01: Battery <-> Charger
        EvaluateBatteryCharger(context, findings, Downgrade, IsPassed, IsFailed, IsWarningOrFailed);

        // CT-02: Storage SMART <-> Storage Speed <-> Anti-Fake
        EvaluateStorageChain(context, map, findings, Downgrade, IsPassed, IsFailed, IsWarningOrFailed);

        // CT-03: Audio (Microphone & Speaker) <-> Driver Health & Privacy/Mute
        EvaluateAudioChain(context, MatchingDrivers, findings, Downgrade, IsPassed, IsFailed, IsWarningOrFailed);

        // CT-04: Camera <-> Driver Health & Camera Privacy
        EvaluateCameraChain(context, MatchingDrivers, findings, Downgrade, IsPassed, IsFailed);

        // CT-05: Display <-> GPU Driver Health <-> Anti-Fake
        EvaluateDisplayChain(context, MatchingDrivers, findings, Downgrade, IsPassed, IsFailed);

        // CT-06: Connectivity (Wi-Fi & Bluetooth) <-> Driver Health
        EvaluateConnectivityChain(MatchingDrivers, findings, Downgrade, IsPassed, IsFailed);

        // CT-07: USB <-> Driver Health & PCI/Chipset Drivers
        EvaluateUsbChain(MatchingDrivers, findings, Downgrade, IsPassed, IsFailed, IsWarningOrFailed);

        // CT-08: Input (Keyboard & Touchpad) <-> Driver Health & Physical Inspection
        EvaluateInputChain(MatchingDrivers, findings, Downgrade, IsPassed, IsFailed);

        // CT-09: CPU/GPU Benchmark <-> Temperature <-> Startup Audit & AC Power
        EvaluateBenchmarkThermalChain(context, findings, Downgrade, IsPassed, IsFailed, IsWarningOrFailed);

        // CT-10: Anti-Fake <-> Hardware <-> BIOS <-> License Identity Chain
        EvaluateIdentityChain(context, findings, Downgrade, IsPassed, IsFailed, IsExecuted);

        // CT-11: RAM <-> Hardware <-> Anti-Fake <-> Game Compatibility
        EvaluateRamAndGameChain(MatchingDrivers, findings, Downgrade, IsPassed, IsFailed, IsWarningOrFailed);

        // CT-12: Per-Test Multi-Source Conflict / Unavailable Safety Gate (ALL 21 tests)
        foreach (var (key, snap) in map)
        {
            var ver = snap.SourceVerification;
            if (ver == null) continue;
            if (ver.Confidence is VerificationConfidence.Conflict or VerificationConfidence.Unavailable ||
                ver.DowngradedToNeedsVerification)
            {
                if (snap.Status == TestStatus.Failed && !adjusted.ContainsKey(key))
                {
                    Downgrade(key, "crossCheck.ct12.explanation");
                    findings.Add(new CrossTestFinding(
                        RuleId: "CT-12",
                        Severity: CrossTestFindingSeverity.Conflict,
                        InvolvedTestKeys: new[] { key },
                        AffectedTestKey: key,
                        RecommendedStatus: TestStatus.Warning,
                        TitleKey: "crossCheck.ct12.title",
                        ExplanationKey: "crossCheck.ct12.explanation",
                        FormatArgs: new[] { key, ver.Summary },
                        RootCauseCategory: "SourceConflict"));
                }
            }
        }

        return new CrossTestVerificationReport(
            RulesEvaluated: TotalRulesCount,
            VerifiedPairsCount: findings.Count(f => f.Severity == CrossTestFindingSeverity.Verified),
            RootCauseCount: findings.Count(f => f.Severity == CrossTestFindingSeverity.RootCauseExplained),
            ConflictCount: findings.Count(f => f.Severity == CrossTestFindingSeverity.Conflict),
            CorroboratedFailureCount: findings.Count(f => f.Severity == CrossTestFindingSeverity.CorroboratedFailure),
            Findings: findings,
            AdjustedStatuses: adjusted,
            RootCauseNoteKeys: rootNotes);
    }

    private static void EvaluateBatteryCharger(
        CrossTestContext ctx,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed,
        Func<string, bool> isWarnOrFail)
    {
        bool batDeadOrZeroOnAc = ctx.Battery?.IsAbnormal == true
                                 || ctx.BatteryDetail?.IsAbnormal == true
                                 || (ctx.Battery?.CurrentCharge == 0 && (ctx.IsOnAcPower == true || ctx.Battery.IsOnAcPower));
        bool batPendingZeroOnly = (ctx.Battery?.IsZeroChargePending == true || ctx.BatteryDetail?.IsZeroChargePending == true)
                                  && ctx.Battery?.IsAbnormal != true
                                  && ctx.BatteryDetail?.IsAbnormal != true;
        bool chargerWarnOrFail = isWarnOrFail(KeyCharger);
        bool batFailed = isFailed(KeyBattery);

        if ((batDeadOrZeroOnAc || batPendingZeroOnly) && chargerWarnOrFail)
        {
            var titleKey = batPendingZeroOnly
                ? "crossCheck.ct01.batteryPendingCharger.title"
                : "crossCheck.ct01.batteryDeadCharger.title";
            var explanationKey = batPendingZeroOnly
                ? "crossCheck.ct01.batteryPendingCharger.explanation"
                : "crossCheck.ct01.batteryDeadCharger.explanation";
            if (isFailed(KeyCharger))
                downgrade(KeyCharger, explanationKey);
            findings.Add(new CrossTestFinding(
                "CT-01",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyBattery, KeyCharger },
                KeyCharger,
                TestStatus.Warning,
                titleKey,
                explanationKey,
                Array.Empty<string>(),
                "BatteryHardware"));
        }
        else if (batDeadOrZeroOnAc && ctx.BatteryDetail is { CurrentRateW: > 10.0 })
        {
            downgrade(KeyBattery, "crossCheck.ct01.conflict.explanation");
            findings.Add(new CrossTestFinding(
                "CT-01",
                CrossTestFindingSeverity.Conflict,
                new[] { KeyBattery, KeyCharger },
                KeyBattery,
                TestStatus.Warning,
                "crossCheck.ct01.conflict.title",
                "crossCheck.ct01.conflict.explanation",
                new[] { $"{ctx.BatteryDetail.CurrentRateW:F1} W" },
                "TelemetryConflict"));
        }
        else if (batFailed && isPassed(KeyCharger))
        {
            findings.Add(new CrossTestFinding(
                "CT-01",
                CrossTestFindingSeverity.Verified,
                new[] { KeyBattery, KeyCharger },
                null,
                null,
                "crossCheck.ct01.verified.title",
                "crossCheck.ct01.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
        else if (isPassed(KeyBattery) && isPassed(KeyCharger))
        {
            findings.Add(new CrossTestFinding(
                "CT-01",
                CrossTestFindingSeverity.Verified,
                new[] { KeyBattery, KeyCharger },
                null,
                null,
                "crossCheck.ct01.verified.title",
                "crossCheck.ct01.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    private static void EvaluateStorageChain(
        CrossTestContext ctx,
        Dictionary<string, CrossTestSnapshot> map,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed,
        Func<string, bool> isWarnOrFail)
    {
        if (!map.ContainsKey(KeyStorage)) return;

        var smart = ctx.SmartData;
        var storageInfo = ctx.Storage;
        bool smartUnavailable = (smart?.VerificationConfidence == SmartVerificationConfidence.Unavailable)
                                || (storageInfo != null && VerdictBands.IsStorageUnavailableStatus(storageInfo.Status, storageInfo.HealthPercent));
        bool smartConflict = (smart?.VerificationConfidence == SmartVerificationConfidence.Conflict)
                             || (storageInfo != null && VerdictBands.IsStorageConflictStatus(storageInfo.Status));

        int health = smart?.HealthPercent ?? storageInfo?.HealthPercent ?? 0;
        bool isNvme = smart?.IsNVMe == true
                      || (smart == null && ctx.Hardware?.Storages?.FirstOrDefault()?.InterfaceType?.Contains("NVMe", StringComparison.OrdinalIgnoreCase) == true);
        double readSpeed = ctx.StorageSeqReadMBps ?? 0;
        bool criticallySlow = readSpeed > 0 && ((isNvme && readSpeed < 500) || (!isNvme && readSpeed < 150));

        if (smartConflict || smartUnavailable)
        {
            downgrade(KeyStorage, "crossCheck.ct02.smartUncertain.explanation");
            findings.Add(new CrossTestFinding(
                "CT-02",
                CrossTestFindingSeverity.Conflict,
                new[] { KeyStorage },
                KeyStorage,
                TestStatus.Warning,
                "crossCheck.ct02.smartUncertain.title",
                "crossCheck.ct02.smartUncertain.explanation",
                new[] { storageInfo?.Status ?? smart?.HealthStatus ?? "Needs Verification" },
                "SourceConflict"));

            if (criticallySlow)
            {
                findings.Add(new CrossTestFinding(
                    "CT-02",
                    CrossTestFindingSeverity.Conflict,
                    new[] { KeyStorage },
                    KeyStorage,
                    TestStatus.Warning,
                    "crossCheck.ct02.speedMismatch.title",
                    "crossCheck.ct02.speedMismatch.explanation",
                    new[] { health > 0 ? $"{health}%" : "Unavailable", $"{readSpeed:F0} MB/s" },
                    "PerformanceAnomaly"));
            }
            return;
        }

        if (health >= 90 && criticallySlow)
        {
            downgrade(KeyStorage, "crossCheck.ct02.speedMismatch.explanation");
            findings.Add(new CrossTestFinding(
                "CT-02",
                CrossTestFindingSeverity.Conflict,
                new[] { KeyStorage },
                KeyStorage,
                TestStatus.Warning,
                "crossCheck.ct02.speedMismatch.title",
                "crossCheck.ct02.speedMismatch.explanation",
                new[] { $"{health}%", $"{readSpeed:F0} MB/s" },
                "PerformanceAnomaly"));
        }
        else if ((smart != null || storageInfo != null) && health < 50 && isWarnOrFail(KeyAntiFake))
        {
            findings.Add(new CrossTestFinding(
                "CT-02",
                CrossTestFindingSeverity.CorroboratedFailure,
                new[] { KeyStorage, KeyAntiFake },
                KeyStorage,
                TestStatus.Failed,
                "crossCheck.ct02.corroborated.title",
                "crossCheck.ct02.corroborated.explanation",
                new[] { $"{health}%" },
                "HardwareFailure"));
        }
        else if (isPassed(KeyStorage) && health >= 90 && (readSpeed == 0 || !criticallySlow))
        {
            if (isPassed(KeyAntiFake))
            {
                findings.Add(new CrossTestFinding(
                    "CT-02",
                    CrossTestFindingSeverity.Verified,
                    new[] { KeyStorage, KeyAntiFake },
                    null,
                    null,
                    "crossCheck.ct02.verified.title",
                    "crossCheck.ct02.verified.explanation",
                    Array.Empty<string>(),
                    "Consistent"));
            }
            else if (isWarnOrFail(KeyAntiFake))
            {
                findings.Add(new CrossTestFinding(
                    "CT-02",
                    CrossTestFindingSeverity.Conflict,
                    new[] { KeyStorage, KeyAntiFake },
                    null,
                    null,
                    "crossCheck.ct10.spoofMismatch.title",
                    "crossCheck.ct10.spoofMismatch.explanation",
                    Array.Empty<string>(),
                    "IdentityConflict"));
            }
            else
            {
                findings.Add(new CrossTestFinding(
                    "CT-02",
                    CrossTestFindingSeverity.Verified,
                    new[] { KeyStorage },
                    null,
                    null,
                    "crossCheck.ct02.verified.title",
                    "crossCheck.ct02.verified.explanation",
                    Array.Empty<string>(),
                    "Consistent"));
            }
        }
    }

    private static void EvaluateAudioChain(
        CrossTestContext ctx,
        Func<Func<DriverDeviceIssue, bool>, List<DriverDeviceIssue>> matchingDrivers,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed,
        Func<string, bool> isWarnOrFail)
    {
        var audioDrivers = matchingDrivers(d =>
            ContainsAny(d.PnpClass, "MEDIA", "AudioEndpoint", "Sound") ||
            ContainsAny(d.Name, "Audio", "Sound", "Conexant", "Realtek", "Microphone", "Speaker", "Intel(R) Smart Sound", "Intel Smart Sound", "Smart Sound Technology") ||
            (!string.IsNullOrEmpty(d.Name) &&
             Regex.IsMatch(d.Name, @"\bSST\b", RegexOptions.IgnoreCase) &&
             !ContainsAny(d.Name, "ASUSTeK", "System", "Host")));

        var micStatus = ctx.MicrophoneStatus;
        bool micOsSoftBlocked = micStatus != null &&
                                (micStatus.IsPrivacyBlocked ||
                                 micStatus.MuteState is MicrophoneMuteState.PrivacyBlocked
                                     or MicrophoneMuteState.EndpointMuted
                                     or MicrophoneMuteState.VolumeZero
                                     or MicrophoneMuteState.DeviceDisabled);
        bool micSoftBlocked = micOsSoftBlocked || micStatus?.MuteState == MicrophoneMuteState.SuspectedHardwareMute;

        if ((isFailed(KeyMicrophone) && (micSoftBlocked || audioDrivers.Count > 0)) ||
            (isWarnOrFail(KeyMicrophone) && (micOsSoftBlocked || audioDrivers.Count > 0)))
        {
            if (isFailed(KeyMicrophone))
                downgrade(KeyMicrophone, "crossCheck.ct03.micRootCause.explanation");
            var reason = micStatus?.IsPrivacyBlocked == true
                ? "Windows Privacy Deny"
                : audioDrivers.Count > 0
                    ? $"Driver Code {audioDrivers[0].ConfigManagerErrorCode}"
                    : micStatus!.MuteState.ToString();
            findings.Add(new CrossTestFinding(
                "CT-03",
                CrossTestFindingSeverity.RootCauseExplained,
                audioDrivers.Count > 0 ? new[] { KeyMicrophone, KeyDriverHealth } : new[] { KeyMicrophone },
                KeyMicrophone,
                TestStatus.Warning,
                "crossCheck.ct03.micRootCause.title",
                "crossCheck.ct03.micRootCause.explanation",
                new[] { reason },
                micStatus?.IsPrivacyBlocked == true ? "PrivacyPolicy" : (audioDrivers.Count > 0 ? "Driver" : "OsMute")));
        }
        else if (isWarnOrFail(KeyMicrophone) && isPassed(KeySpeaker) && audioDrivers.Count == 0 && !micOsSoftBlocked)
        {
            if (isFailed(KeyMicrophone))
                downgrade(KeyMicrophone, "crossCheck.ct03.hwMuteHint.explanation");
            findings.Add(new CrossTestFinding(
                "CT-03",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyMicrophone, KeySpeaker },
                KeyMicrophone,
                TestStatus.Warning,
                "crossCheck.ct03.hwMuteHint.title",
                "crossCheck.ct03.hwMuteHint.explanation",
                Array.Empty<string>(),
                "HardwareMuteSwitch"));
        }

        bool speakerSoftBlocked = ctx.SpeakerEndpointMuted == true || (ctx.SpeakerVolumeScalar is >= 0f and <= 0.01f);
        if (isFailed(KeySpeaker) && (speakerSoftBlocked || audioDrivers.Count > 0))
        {
            downgrade(KeySpeaker, "crossCheck.ct03.speakerRootCause.explanation");
            var reason = audioDrivers.Count > 0
                ? $"Driver Code {audioDrivers[0].ConfigManagerErrorCode}"
                : ctx.SpeakerEndpointMuted == true ? "Windows Mute" : "Volume 0%";
            findings.Add(new CrossTestFinding(
                "CT-03",
                CrossTestFindingSeverity.RootCauseExplained,
                audioDrivers.Count > 0 ? new[] { KeySpeaker, KeyDriverHealth } : new[] { KeySpeaker },
                KeySpeaker,
                TestStatus.Warning,
                "crossCheck.ct03.speakerRootCause.title",
                "crossCheck.ct03.speakerRootCause.explanation",
                new[] { reason },
                audioDrivers.Count > 0 ? "Driver" : "OsMute"));
        }
        else if (isPassed(KeyMicrophone) && isPassed(KeySpeaker) && audioDrivers.Count == 0)
        {
            findings.Add(new CrossTestFinding(
                "CT-03",
                CrossTestFindingSeverity.Verified,
                new[] { KeyMicrophone, KeySpeaker, KeyDriverHealth },
                null,
                null,
                "crossCheck.ct03.verified.title",
                "crossCheck.ct03.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    private static void EvaluateCameraChain(
        CrossTestContext ctx,
        Func<Func<DriverDeviceIssue, bool>, List<DriverDeviceIssue>> matchingDrivers,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed)
    {
        var camDrivers = matchingDrivers(d =>
            ContainsAny(d.PnpClass, "Camera", "Image") ||
            ContainsAny(d.Name, "Camera", "Webcam", "UVC", "Integrated Camera"));

        if (isFailed(KeyCamera) && (ctx.CameraPrivacyBlocked == true || camDrivers.Count > 0))
        {
            downgrade(KeyCamera, "crossCheck.ct04.rootCause.explanation");
            var reason = ctx.CameraPrivacyBlocked == true
                ? "Windows Privacy Deny"
                : $"Driver Code {camDrivers[0].ConfigManagerErrorCode}";
            findings.Add(new CrossTestFinding(
                "CT-04",
                CrossTestFindingSeverity.RootCauseExplained,
                camDrivers.Count > 0 ? new[] { KeyCamera, KeyDriverHealth } : new[] { KeyCamera },
                KeyCamera,
                TestStatus.Warning,
                "crossCheck.ct04.rootCause.title",
                "crossCheck.ct04.rootCause.explanation",
                new[] { reason },
                ctx.CameraPrivacyBlocked == true ? "PrivacyPolicy" : "Driver"));
        }
        else if (isPassed(KeyCamera) && camDrivers.Count == 0)
        {
            findings.Add(new CrossTestFinding(
                "CT-04",
                CrossTestFindingSeverity.Verified,
                new[] { KeyCamera, KeyDriverHealth },
                null,
                null,
                "crossCheck.ct04.verified.title",
                "crossCheck.ct04.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    private static void EvaluateDisplayChain(
        CrossTestContext ctx,
        Func<Func<DriverDeviceIssue, bool>, List<DriverDeviceIssue>> matchingDrivers,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed)
    {
        var gpuDrivers = matchingDrivers(d =>
            ContainsAny(d.PnpClass, "Display") ||
            ContainsAny(d.Name, "Display Adapter", "Microsoft Basic Display", "Graphics", "GeForce", "Radeon", "NVIDIA", "AMD", "Intel(R) HD", "Intel(R) UHD", "Iris") ||
            (!string.IsNullOrEmpty(d.Name) && Regex.IsMatch(d.Name, @"\bArc\b", RegexOptions.IgnoreCase)));

        if (isFailed(KeyDisplay) && gpuDrivers.Count > 0)
        {
            downgrade(KeyDisplay, "crossCheck.ct05.rootCause.explanation");
            findings.Add(new CrossTestFinding(
                "CT-05",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyDisplay, KeyDriverHealth },
                KeyDisplay,
                TestStatus.Warning,
                "crossCheck.ct05.rootCause.title",
                "crossCheck.ct05.rootCause.explanation",
                new[] { $"Code {gpuDrivers[0].ConfigManagerErrorCode}" },
                "Driver"));
        }
        else if (isPassed(KeyDisplay) && gpuDrivers.Count > 0)
        {
            findings.Add(new CrossTestFinding(
                "CT-05",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyDisplay, KeyDriverHealth },
                null,
                null,
                "crossCheck.ct05.rootCause.title",
                "crossCheck.ct05.rootCause.explanation",
                new[] { $"Code {gpuDrivers[0].ConfigManagerErrorCode}" },
                "DriverAdvisory"));
        }
        else if (isPassed(KeyDisplay) && isPassed(KeyAntiFake) && gpuDrivers.Count == 0)
        {
            findings.Add(new CrossTestFinding(
                "CT-05",
                CrossTestFindingSeverity.Verified,
                new[] { KeyDisplay, KeyAntiFake, KeyDriverHealth },
                null,
                null,
                "crossCheck.ct05.verified.title",
                "crossCheck.ct05.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    private static void EvaluateConnectivityChain(
        Func<Func<DriverDeviceIssue, bool>, List<DriverDeviceIssue>> matchingDrivers,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed)
    {
        var wifiDrivers = matchingDrivers(d =>
            !ContainsAny(d.Name, "Ethernet", "GbE", "Realtek PCIe", "WAN Miniport", "Hyper-V", "Virtual") &&
            !(Regex.IsMatch(d.Name ?? "", @"\bLAN\b", RegexOptions.IgnoreCase) &&
              !ContainsAny(d.Name, "Wireless", "WLAN", "Wi-Fi", "WiFi")) &&
            ContainsAny(d.Name, "Wi-Fi", "WiFi", "Wireless", "WLAN", "802.11", "AX2", "BE2", "AC-", "Centrino"));
        var btDrivers = matchingDrivers(d =>
            ContainsAny(d.PnpClass, "Bluetooth") ||
            ContainsAny(d.Name, "Bluetooth"));

        if (isFailed(KeyWiFi) && wifiDrivers.Count > 0)
        {
            downgrade(KeyWiFi, "crossCheck.ct06.rootCause.explanation");
            findings.Add(new CrossTestFinding(
                "CT-06",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyWiFi, KeyDriverHealth },
                KeyWiFi,
                TestStatus.Warning,
                "crossCheck.ct06.rootCause.title",
                "crossCheck.ct06.rootCause.explanation",
                new[] { "Wi-Fi", $"Code {wifiDrivers[0].ConfigManagerErrorCode}" },
                "Driver"));
        }

        if (isFailed(KeyBluetooth) && btDrivers.Count > 0)
        {
            downgrade(KeyBluetooth, "crossCheck.ct06.rootCause.explanation");
            findings.Add(new CrossTestFinding(
                "CT-06",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyBluetooth, KeyDriverHealth },
                KeyBluetooth,
                TestStatus.Warning,
                "crossCheck.ct06.rootCause.title",
                "crossCheck.ct06.rootCause.explanation",
                new[] { "Bluetooth", $"Code {btDrivers[0].ConfigManagerErrorCode}" },
                "Driver"));
        }

        if (isPassed(KeyWiFi) && isPassed(KeyBluetooth) && wifiDrivers.Count == 0 && btDrivers.Count == 0)
        {
            findings.Add(new CrossTestFinding(
                "CT-06",
                CrossTestFindingSeverity.Verified,
                new[] { KeyWiFi, KeyBluetooth, KeyDriverHealth },
                null,
                null,
                "crossCheck.ct06.verified.title",
                "crossCheck.ct06.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    private static void EvaluateUsbChain(
        Func<Func<DriverDeviceIssue, bool>, List<DriverDeviceIssue>> matchingDrivers,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed,
        Func<string, bool> isWarnOrFail)
    {
        var usbDrivers = matchingDrivers(d =>
            string.Equals(d.PnpClass, "USB", StringComparison.OrdinalIgnoreCase) ||
            ContainsAny(d.Name, "USB", "xHCI", "EHCI", "OHCI", "Thunderbolt", "USB4"));
        var usbOrPciDrivers = matchingDrivers(d =>
            string.Equals(d.PnpClass, "USB", StringComparison.OrdinalIgnoreCase) ||
            ContainsAny(d.PnpClass, "System") ||
            ContainsAny(d.Name, "USB", "xHCI", "EHCI", "OHCI", "Thunderbolt", "USB4", "Chipset", "PCI"));

        if (isWarnOrFail(KeyUsb) && usbDrivers.Count > 0)
        {
            if (isFailed(KeyUsb))
                downgrade(KeyUsb, "crossCheck.ct07.rootCause.explanation");
            findings.Add(new CrossTestFinding(
                "CT-07",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyUsb, KeyDriverHealth },
                KeyUsb,
                TestStatus.Warning,
                "crossCheck.ct07.rootCause.title",
                "crossCheck.ct07.rootCause.explanation",
                new[] { usbDrivers.Count.ToString(), $"Code {usbDrivers[0].ConfigManagerErrorCode}" },
                "Driver"));
        }
        else if (isPassed(KeyUsb) && usbOrPciDrivers.Count > 0)
        {
            findings.Add(new CrossTestFinding(
                "CT-07",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyUsb, KeyDriverHealth },
                null,
                null,
                "crossCheck.ct07.advisory.title",
                "crossCheck.ct07.advisory.explanation",
                new[] { usbOrPciDrivers.Count.ToString() },
                "DriverAdvisory"));
        }
    }

    private static void EvaluateInputChain(
        Func<Func<DriverDeviceIssue, bool>, List<DriverDeviceIssue>> matchingDrivers,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed)
    {
        static bool IsKeyboardDriver(DriverDeviceIssue d) =>
            string.Equals(d.PnpClass, "Keyboard", StringComparison.OrdinalIgnoreCase) ||
            ContainsAny(d.Name, "Keyboard", "i8042", "kbdhid", "kbdclass") ||
            ContainsAny(d.Service, "i8042prt", "kbdhid", "kbdclass");

        static bool IsTouchpadDriver(DriverDeviceIssue d) =>
            string.Equals(d.PnpClass, "Mouse", StringComparison.OrdinalIgnoreCase) ||
            ContainsAny(d.Name, "Mouse", "Touchpad", "TrackPoint", "Synaptics", "ELAN", "ALPS", "Precision", "PTP") ||
            ContainsAny(d.Service, "mouhid", "mouclass", "ETD", "SynTP");

        static bool IsGenericHidBusDriver(DriverDeviceIssue d) =>
            (ContainsAny(d.PnpClass, "HIDClass") || ContainsAny(d.Name, "I2C HID", "HID")) &&
            !IsKeyboardDriver(d) &&
            !IsTouchpadDriver(d);

        var keyboardDrivers = matchingDrivers(d => IsKeyboardDriver(d) || IsGenericHidBusDriver(d));
        var touchpadDrivers = matchingDrivers(d => IsTouchpadDriver(d) || IsGenericHidBusDriver(d));

        if (isFailed(KeyKeyboard) && keyboardDrivers.Count > 0)
        {
            downgrade(KeyKeyboard, "crossCheck.ct08.driverRootCause.explanation");
            findings.Add(new CrossTestFinding(
                "CT-08",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyKeyboard, KeyDriverHealth },
                KeyKeyboard,
                TestStatus.Warning,
                "crossCheck.ct08.driverRootCause.title",
                "crossCheck.ct08.driverRootCause.explanation",
                new[] { "Keyboard", $"Code {keyboardDrivers[0].ConfigManagerErrorCode}" },
                "Driver"));
        }

        if (isFailed(KeyTouchpad) && touchpadDrivers.Count > 0)
        {
            downgrade(KeyTouchpad, "crossCheck.ct08.driverRootCause.explanation");
            findings.Add(new CrossTestFinding(
                "CT-08",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyTouchpad, KeyDriverHealth },
                KeyTouchpad,
                TestStatus.Warning,
                "crossCheck.ct08.driverRootCause.title",
                "crossCheck.ct08.driverRootCause.explanation",
                new[] { "Touchpad", $"Code {touchpadDrivers[0].ConfigManagerErrorCode}" },
                "Driver"));
        }

        if (isPassed(KeyKeyboard) && isPassed(KeyTouchpad) && isFailed(KeyPhysical))
        {
            findings.Add(new CrossTestFinding(
                "CT-08",
                CrossTestFindingSeverity.Conflict,
                new[] { KeyKeyboard, KeyTouchpad, KeyPhysical },
                null,
                null,
                "crossCheck.ct08.physicalConflict.title",
                "crossCheck.ct08.physicalConflict.explanation",
                Array.Empty<string>(),
                "PhysicalInspection"));
        }
    }

    private static void EvaluateBenchmarkThermalChain(
        CrossTestContext ctx,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed,
        Func<string, bool> isWarnOrFail)
    {
        bool benchFailed = isFailed(KeyCpuBenchmark) || isFailed(KeyGpuBenchmark);
        bool thermalHot = (ctx.PeakCpuTempC is >= 90) || isWarnOrFail(KeyTemperature);
        bool highStartup = isWarnOrFail(KeyStartupAudit) || (ctx.Startup is { MediumRiskCount: >= 5 });
        bool onBattery = ctx.IsOnAcPower == false;

        if (benchFailed && (thermalHot || highStartup || onBattery))
        {
            var reason = thermalHot
                ? "thermal throttling (>=90°C)"
                : onBattery
                    ? "unplugged battery power limit"
                    : "heavy background startup load";

            if (isFailed(KeyCpuBenchmark))
            {
                downgrade(KeyCpuBenchmark, "crossCheck.ct09.throttle.explanation");
                findings.Add(new CrossTestFinding(
                    "CT-09",
                    CrossTestFindingSeverity.RootCauseExplained,
                    new[] { KeyCpuBenchmark, KeyTemperature },
                    KeyCpuBenchmark,
                    TestStatus.Warning,
                    "crossCheck.ct09.throttle.title",
                    "crossCheck.ct09.throttle.explanation",
                    new[] { reason },
                    thermalHot ? "ThermalThrottle" : (onBattery ? "PowerMode" : "StartupLoad")));
            }
            if (isFailed(KeyGpuBenchmark))
            {
                downgrade(KeyGpuBenchmark, "crossCheck.ct09.throttle.explanation");
                findings.Add(new CrossTestFinding(
                    "CT-09",
                    CrossTestFindingSeverity.RootCauseExplained,
                    new[] { KeyGpuBenchmark, KeyTemperature },
                    KeyGpuBenchmark,
                    TestStatus.Warning,
                    "crossCheck.ct09.throttle.title",
                    "crossCheck.ct09.throttle.explanation",
                    new[] { reason },
                    thermalHot ? "ThermalThrottle" : (onBattery ? "PowerMode" : "StartupLoad")));
            }
        }
        else if ((isPassed(KeyCpuBenchmark) || isPassed(KeyGpuBenchmark)) &&
                 !isWarnOrFail(KeyCpuBenchmark) &&
                 !isWarnOrFail(KeyGpuBenchmark) &&
                 isPassed(KeyTemperature))
        {
            findings.Add(new CrossTestFinding(
                "CT-09",
                CrossTestFindingSeverity.Verified,
                new[] { KeyCpuBenchmark, KeyTemperature },
                null,
                null,
                "crossCheck.ct09.verified.title",
                "crossCheck.ct09.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    private static void EvaluateIdentityChain(
        CrossTestContext ctx,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed,
        Func<string, bool> isExecuted)
    {
        if (isFailed(KeyAntiFake) && isPassed(KeyHardware))
        {
            findings.Add(new CrossTestFinding(
                "CT-10",
                CrossTestFindingSeverity.CorroboratedFailure,
                new[] { KeyAntiFake, KeyHardware },
                KeyHardware,
                TestStatus.Warning,
                "crossCheck.ct10.spoofMismatch.title",
                "crossCheck.ct10.spoofMismatch.explanation",
                Array.Empty<string>(),
                "IdentitySpoof"));
        }
        else if (isPassed(KeyAntiFake) && isPassed(KeyHardware) && (!isExecuted(KeyBios) || isPassed(KeyBios)))
        {
            findings.Add(new CrossTestFinding(
                "CT-10",
                CrossTestFindingSeverity.Verified,
                isExecuted(KeyBios)
                    ? new[] { KeyHardware, KeyAntiFake, KeyBios }
                    : new[] { KeyHardware, KeyAntiFake },
                null,
                null,
                "crossCheck.ct10.verified.title",
                "crossCheck.ct10.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    private static void EvaluateRamAndGameChain(
        Func<Func<DriverDeviceIssue, bool>, List<DriverDeviceIssue>> matchingDrivers,
        List<CrossTestFinding> findings,
        Action<string, string> downgrade,
        Func<string, bool> isPassed,
        Func<string, bool> isFailed,
        Func<string, bool> isWarnOrFail)
    {
        var gpuDrivers = matchingDrivers(d => ContainsAny(d.PnpClass, "Display"));

        if (isWarnOrFail(KeyGameCompat) && gpuDrivers.Count > 0)
        {
            if (isFailed(KeyGameCompat))
                downgrade(KeyGameCompat, "crossCheck.ct11.gpuDriver.explanation");
            findings.Add(new CrossTestFinding(
                "CT-11",
                CrossTestFindingSeverity.RootCauseExplained,
                new[] { KeyGameCompat, KeyDriverHealth },
                KeyGameCompat,
                TestStatus.Warning,
                "crossCheck.ct11.gpuDriver.title",
                "crossCheck.ct11.gpuDriver.explanation",
                new[] { $"Code {gpuDrivers[0].ConfigManagerErrorCode}" },
                "Driver"));
        }
        else if (isPassed(KeyRam) && isPassed(KeyHardware) && isPassed(KeyAntiFake))
        {
            findings.Add(new CrossTestFinding(
                "CT-11",
                CrossTestFindingSeverity.Verified,
                new[] { KeyRam, KeyHardware, KeyAntiFake },
                null,
                null,
                "crossCheck.ct11.verified.title",
                "crossCheck.ct11.verified.explanation",
                Array.Empty<string>(),
                "Consistent"));
        }
    }

    public static (string Title, string Explanation) FormatFindingText(
        CrossTestFinding finding,
        Func<string, string>? localize)
    {
        string L(string key)
        {
            if (localize == null) return key;
            var val = localize(key);
            return !string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal) ? val : key;
        }

        string LocalizeCt12Summary(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return raw;

            var mZero = Regex.Match(raw, @"^WMI reports (\d+(?:\.\d+)?)% capacity health while Kernel32 reports 0% stuck on AC\.$", RegexOptions.IgnoreCase);
            if (mZero.Success)
                return string.Format(L("crossCheck.ct12.batteryWmiKernelConflict"), mZero.Groups[1].Value);

            var mDiv = Regex.Match(raw, @"^WMI \((\d+(?:\.\d+)?)%\) diverges from powercfg /batteryreport \((\d+(?:\.\d+)?)%\) by >25%\.$", RegexOptions.IgnoreCase);
            if (mDiv.Success)
                return string.Format(L("crossCheck.ct12.batteryWmiPowercfgDiverge"), mDiv.Groups[1].Value, mDiv.Groups[2].Value);

            if (string.Equals(raw, "Battery telemetry reported physically impossible health (>120% or <0%).", StringComparison.OrdinalIgnoreCase))
                return L("crossCheck.ct12.batteryImpossibleHealth");

            if (string.Equals(raw, "No readable battery telemetry sources.", StringComparison.OrdinalIgnoreCase))
                return L("crossCheck.ct12.batteryNoTelemetry");

            return raw;
        }

        var title = L(finding.TitleKey);
        var template = L(finding.ExplanationKey);
        string explanation;
        try
        {
            if (finding.FormatArgs.Count > 0)
            {
                var resolvedArgs = new object[finding.FormatArgs.Count];
                for (int i = 0; i < finding.FormatArgs.Count; i++)
                {
                    var arg = finding.FormatArgs[i];
                    if (arg.StartsWith("testName.", StringComparison.OrdinalIgnoreCase))
                    {
                        var localizedArg = L(arg);
                        resolvedArgs[i] = string.Equals(localizedArg, arg, StringComparison.Ordinal)
                            ? ShortName(arg)
                            : localizedArg;
                    }
                    else if (string.Equals(finding.RuleId, "CT-12", StringComparison.OrdinalIgnoreCase))
                    {
                        resolvedArgs[i] = LocalizeCt12Summary(arg);
                    }
                    else
                    {
                        resolvedArgs[i] = arg;
                    }
                }
                explanation = string.Format(template, resolvedArgs);
            }
            else
            {
                explanation = template;
            }
        }
        catch (FormatException)
        {
            explanation = template;
        }
        return (title, explanation);
    }

    private static bool ContainsAny(string? haystack, params string[] needles)
    {
        if (string.IsNullOrWhiteSpace(haystack)) return false;
        foreach (var n in needles)
        {
            if (haystack.Contains(n, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string ShortName(string key) =>
        key.StartsWith("testName.", StringComparison.OrdinalIgnoreCase)
            ? key["testName.".Length..]
            : key;
}
