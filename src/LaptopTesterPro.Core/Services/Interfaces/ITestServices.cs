using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

// ==================== TOUCHPAD ====================
public interface ITouchpadTestService
{
    Task<TouchpadInfo> GetTouchpadInfoAsync();
    bool IsMultiTouchSupported { get; }
    int MaxTouchPoints { get; }
}

// ==================== SPEAKER ====================
public interface ISpeakerTestService : IDisposable
{
    Task<SpeakerInfo> GetSpeakerInfoAsync(CancellationToken cancellationToken = default);
    Task PlayTestToneAsync(AudioChannel channel, int durationMs = 1000, CancellationToken ct = default);
    Task PlayFrequencySweepAsync(int startHz, int endHz, int durationMs, CancellationToken ct = default);
    Task PlayBassTestAsync(int durationMs = 3000, CancellationToken ct = default);
    Task PlayTrebleTestAsync(int durationMs = 3000, CancellationToken ct = default);
    Task PlayPinkNoiseAsync(int durationMs = 3000, CancellationToken ct = default);
    Task PlayStereoTestAsync(int durationMs = 5000, CancellationToken ct = default);
    Task PlayDemoMusicAsync(int durationMs = 30000, CancellationToken ct = default);
    void Stop();
    event EventHandler<double>? LeftLevelChanged;
    event EventHandler<double>? RightLevelChanged;
}

public enum AudioChannel { Left, Right, Both }

public record SpeakerInfo(string DeviceName, int SampleRate, int Channels, bool IsDefault);

// ==================== MICROPHONE ====================
public enum MicrophoneMuteState
{
    Unmuted = 0,
    EndpointMuted = 1,
    VolumeZero = 2,
    PrivacyBlocked = 3,
    DeviceDisabled = 4,
    SuspectedHardwareMute = 5,
    Unavailable = 6
}

public record MicrophoneStatusSnapshot(
    MicrophoneMuteState MuteState,
    bool IsEndpointMuted,
    float VolumeScalar,
    bool IsPrivacyBlocked,
    bool HasHardwareMuteSupport,
    bool IsHardwareMuteReadable,
    string? DeviceName = null,
    string? DiagnosticNote = null);

public interface IMicrophoneTestService : IDisposable
{
    Task<MicrophoneInfo> GetMicrophoneInfoAsync(CancellationToken cancellationToken = default);
    Task<MicrophoneStatusSnapshot> GetMicrophoneStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new MicrophoneStatusSnapshot(MicrophoneMuteState.Unmuted, false, -1f, false, false, false));
    bool TryUnmuteEndpoint() => false;
    bool LastRecordingWasDigitalSilence => false;
    Task StartRecordingAsync(CancellationToken ct = default);
    void StopRecording();
    Task PlayRecordingAsync(CancellationToken ct = default);
    byte[]? GetRecordedData();
    event EventHandler<double>? InputLevelChanged;
    event EventHandler<MicrophoneStatusSnapshot>? StatusChanged { add { } remove { } }
}

public record MicrophoneInfo(
    string DeviceName,
    int SampleRate,
    int Channels,
    bool IsDefault,
    MicrophoneStatusSnapshot? Status = null);

// ==================== WIFI ====================
public interface IWiFiTestService
{
    Task<WiFiAdapterInfo> GetAdapterInfoAsync();
    Task<List<WiFiNetworkInfo>> ScanNetworksAsync();
    Task<WiFiConnectionInfo?> GetCurrentConnectionAsync();
    Task<SpeedTestResult> RunSpeedTestAsync(CancellationToken ct = default);
}

public record WiFiAdapterInfo(string Name, string MacAddress, bool IsEnabled);
public record WiFiNetworkInfo(string Ssid, int SignalStrength, string Security, bool IsConnected);
public record WiFiConnectionInfo(
    string Ssid, int SignalStrength, string IpAddress, string Gateway, int LinkSpeed,
    string Band = "Unknown", int Channel = 0, string? BandWarning = null);
public record SpeedTestResult(double DownloadMbps, double UploadMbps, int PingMs, double JitterMs = 0);

// ==================== BLUETOOTH ====================
public interface IBluetoothTestService
{
    Task<BluetoothAdapterInfo> GetAdapterInfoAsync();
    Task<List<BluetoothDeviceInfo>> GetPairedDevicesAsync();
    Task<List<BluetoothDeviceInfo>> ScanNearbyDevicesAsync(int timeoutSeconds = 10, CancellationToken ct = default);
    Task<bool> IsBluetoothEnabledAsync();
}

public record BluetoothAdapterInfo(
    string Name, string Version, string MacAddress, bool IsEnabled,
    bool SupportsLeAudio = false, string? LeAudioNote = null);
public record BluetoothDeviceInfo(string Name, string Address, string DeviceType, bool IsPaired, bool IsConnected, int SignalStrength);

// ==================== USB ====================
public interface IUSBTestService
{
    Task<List<USBControllerInfo>> GetControllersAsync();
    Task<List<USBDeviceInfo>> GetConnectedDevicesAsync();
    event EventHandler<USBDeviceInfo>? DeviceConnected;
    event EventHandler<USBDeviceInfo>? DeviceDisconnected;
}

public record USBControllerInfo(string Name, string Type, int PortCount);
public record USBDeviceInfo(string Name, string DeviceId, string PortName, string Speed, string Manufacturer);

// ==================== STORAGE ====================
public interface IStorageTestService
{
    Task<List<StorageDriveInfo>> GetDrivesAsync(CancellationToken cancellationToken = default);
    Task<StorageSpeedResult> RunSpeedTestAsync(string driveLetter, CancellationToken ct = default);
    Task<StorageHealthInfo> GetHealthInfoAsync(string driveLetter, CancellationToken cancellationToken = default);
}

public record StorageDriveInfo(
    string Letter, string Model, string Type, long TotalBytes, long FreeBytes, string FileSystem,
    string? CapacityWarning = null);
public record StorageSpeedResult(string DriveLetter, double ReadMBps, double WriteMBps, double RandomReadIOPS, double RandomWriteIOPS);
public record StorageHealthInfo(
    string DriveLetter,
    int HealthPercent,
    int Temperature,
    long PowerOnHours,
    string Status,
    SmartVerificationConfidence Confidence = SmartVerificationConfidence.High,
    string? VerificationSummary = null,
    string? ConflictWarning = null);

// ==================== BATTERY ====================
public interface IBatteryTestService
{
    Task<BatteryDetailInfo> GetBatteryInfoAsync(CancellationToken cancellationToken = default);
    Task StartDrainTestAsync(Action<BatteryDrainReading> onReading, CancellationToken ct = default);
    Task StartStressTestAsync(BatteryStressTestConfig config, Action<BatteryStressTestProgress> onProgress, CancellationToken ct = default);

    // Check if laptop is on AC power
    bool IsOnAcPower();

    // Detect installed apps for workload simulation
    InstalledAppsInfo DetectInstalledApps();

    // Workload simulation methods (inspired by Duy Luan's laptop_battery_test)
    Task RunBrowserWorkloadAsync(CancellationToken ct = default);
    Task RunOfficeWorkloadAsync(CancellationToken ct = default);
    Task RunYouTubeWorkloadAsync(int durationMinutes, CancellationToken ct = default);

    // Auto configure for test
    Task<AutoConfigureResult> AutoConfigureForTestAsync(CancellationToken cancellationToken = default);

    // Enhanced battery analysis (inspired by BatteryInfoView, powercfg /batteryreport)
    Task<BatteryReportData?> ParseBatteryReportAsync(CancellationToken cancellationToken = default);
    (double wearLevel, int estimatedCyclesRemaining, string estimatedLifespan) CalculateBatteryLifespan(
        int designCapacityMWh, int fullChargeCapacityMWh, int cycleCount, string chemistry);
}

// Battery report data from powercfg /batteryreport
public record BatteryReportData(
    string ComputerName,
    string SystemProductName,
    string BiosVersion,
    string OsVersion,
    DateTime ReportTime,
    // Battery info
    string BatteryName,
    string Manufacturer,
    string Chemistry,
    int DesignCapacityMWh,
    int FullChargeCapacityMWh,
    int CycleCount,
    // Capacity history
    List<BatteryCapacityHistory> CapacityHistory,
    // Recent usage
    List<BatteryUsageEntry> RecentUsage
);

// Battery usage entry from report
public record BatteryUsageEntry(
    DateTime StartTime,
    string State,           // Active, Suspended, Connected Standby
    string Source,          // AC, Battery
    int CapacityRemaining,  // mWh
    int CapacityPercent
);

// Auto configure result for battery test
public record AutoConfigureResult(
    bool BrightnessSet,
    bool VolumeSet,
    bool WiFiConnected,
    bool BluetoothEnabled,
    int CurrentBatteryPercent,
    string PowerPlan,
    bool IsOnBattery
);

public record BatteryDetailInfo(
    string Manufacturer, string Chemistry, int DesignCapacityMWh, int FullChargeCapacityMWh,
    int CurrentChargeMWh, int ChargePercent, int CycleCount, double HealthPercent,
    double VoltageV, double CurrentRateW, string Status, TimeSpan? EstimatedRuntime,
    // Enhanced battery info
    double WearLevel = 0,                    // Mức độ hao mòn (0-100%)
    int EstimatedCyclesRemaining = 0,        // Số chu kỳ còn lại ước tính
    string EstimatedLifespan = "",           // Tuổi thọ còn lại ước tính
    DateTime? ManufactureDate = null,        // Ngày sản xuất (nếu có)
    int OriginalDesignCapacityMWh = 0,       // Dung lượng thiết kế gốc từ battery report
    List<BatteryCapacityHistory>? CapacityHistory = null,  // Lịch sử dung lượng từ battery report
                                                           // Recelled/aftermarket battery detection
    string? BatteryOriginWarning = null      // Cảnh báo pin đã thay cell / aftermarket / lỗi EEPROM
)
{
    public bool IsOnAcOrCharging => LaptopTesterPro.Core.Services.BatteryTestService.IsStatusOnAcPower(Status);
    public bool IsAbnormal => LaptopTesterPro.Core.Services.BatteryTestService.IsAbnormalBatteryState(ChargePercent, IsOnAcOrCharging, VoltageV);
    /// <summary>0% on AC seen but not yet confirmed as stuck; ChargePercent -1 (unknown) never counts.</summary>
    public bool IsZeroChargePending => LaptopTesterPro.Core.Services.BatteryTestService.IsZeroChargePending(ChargePercent, IsOnAcOrCharging, VoltageV);
}

// Battery capacity history entry from powercfg /batteryreport
public record BatteryCapacityHistory(
    DateTime Date,
    int FullChargeCapacityMWh,
    int DesignCapacityMWh,
    double HealthPercent
);

public record BatteryDrainReading(DateTime Time, int ChargePercent, double WattageW);

// Battery Stress Test Configuration
// Inspired by: https://github.com/duyluandethuong/laptop_battery_test (by Duy Luân)
public record BatteryStressTestConfig(
    bool EnableCpuLoad,        // Mô phỏng tải CPU
    bool EnableMemoryLoad,     // Mô phỏng tải RAM
    bool EnableBrowserTest,    // Mô phỏng duyệt web (từ laptop_battery_test)
    bool EnableOfficeTest,     // Mô phỏng mở file Office (từ laptop_battery_test)
    bool EnableYouTubeTest,    // Mô phỏng xem YouTube (từ laptop_battery_test)
    int CpuLoadPercent,        // % tải CPU (0-100)
    int IntervalSeconds        // Khoảng thời gian ghi log
);

public record BatteryStressTestProgress(
    DateTime StartTime,
    DateTime CurrentTime,
    TimeSpan ElapsedTime,
    int StartChargePercent,
    int CurrentChargePercent,
    int DrainedPercent,
    double CurrentWattage,
    double AverageWattage,
    TimeSpan EstimatedTotalRuntime,  // Ước tính thời lượng pin từ 100% -> 0%
    TimeSpan EstimatedRemainingTime, // Ước tính thời gian còn lại
    string CurrentTask,              // Task đang chạy
    List<BatteryStressLogEntry> Log,
    bool RuntimeIsRoughEstimate = false // true khi capacity không đo được và phải assume 50Wh/17.5W
);

public record BatteryStressLogEntry(
    DateTime Time,
    int ChargePercent,
    double Wattage,
    string Task
);

// Installed apps info for workload simulation
public record InstalledAppsInfo(
    List<string> Browsers,      // Chrome, Edge, Firefox
    List<string> OfficeApps,    // Word, Excel, PowerPoint
    bool HasBrowser,
    bool HasOffice
);

// Pre-test checklist items
public static class BatteryTestChecklist
{
    public static readonly ChecklistItemDef[] Items = new[]
    {
        new ChecklistItemDef("checklist.powerPlan", true, "PowerPlan"),
        new ChecklistItemDef("checklist.brightness", true, "Brightness"),
        new ChecklistItemDef("checklist.autoOff", true, "AutoOff"),
        new ChecklistItemDef("checklist.wifi", true, "WiFi"),           // Auto-detect
        new ChecklistItemDef("checklist.bluetooth", true, "Bluetooth"), // Auto-detect
        new ChecklistItemDef("checklist.batterySaver", true, "BatterySaver"),
        new ChecklistItemDef("checklist.autoDim", true, "AutoDim"),
        new ChecklistItemDef("checklist.volume", true, "Volume"),
        new ChecklistItemDef("checklist.charge100", false, "Charge100")
    };
}

public record ChecklistItemDef(string TextKey, bool CanAutomate, string Key);

// ==================== BENCHMARK ====================
public interface IBenchmarkService
{
    Task<CpuBenchmarkResult> RunCpuBenchmarkAsync(IProgress<int>? progress = null, CancellationToken ct = default);
    Task<GpuBenchmarkResult> RunGpuBenchmarkAsync(IProgress<int>? progress = null, CancellationToken ct = default);
    Task<MemoryBenchmarkResult> RunMemoryBenchmarkAsync(IProgress<int>? progress = null, CancellationToken ct = default);
}

public record CpuBenchmarkResult(int SingleCoreScore, int MultiCoreScore, double MaxTempC, double AvgClockMHz, string Rating);
public record GpuBenchmarkResult(
    int Score,
    double MaxTempC,
    string Rating,
    /// <summary>Source note: DX12 compute (real GPU) vs SIMD fallback vs WARP software.</summary>
    string Disclaimer = "",
    string GpuName = "",
    double MatrixGflops = 0,
    double BandwidthGBps = 0,
    bool IsWarpDevice = false);
public record MemoryBenchmarkResult(double ReadMBps, double WriteMBps, double CopyMBps, double LatencyNs, string Rating);

// ==================== REPORT ====================
public interface IReportService
{
    Task<FullTestReport> GenerateReportAsync(Dictionary<string, object> testResults);
    Task<string> ExportToPdfAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToPdfBWAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToPdfWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToPdfBWWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToHtmlAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToHtmlBWAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToHtmlWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToHtmlBWWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportToJsonAsync(FullTestReport report, string outputPath, bool maskSensitiveData = false);
    string GenerateHtmlContent(FullTestReport report, bool maskSensitiveData = false);
    string GenerateHtmlContentBW(FullTestReport report, bool maskSensitiveData = false);
    string GenerateHtmlContentWithNotes(FullTestReport report, string? notes, bool maskSensitiveData = false);
    string GenerateHtmlContentBWWithNotes(FullTestReport report, string? notes, bool maskSensitiveData = false);

    /// <summary>Buyer-facing one-page summary (verdict + key specs + pass/fail); serial always masked.</summary>
    string GenerateBuyerSummaryHtml(FullTestReport report);

    // Quick Report methods
    Task<string> GenerateQuickReportPdfAsync(QuickTestSession session, string outputPath, bool watermark = false, bool maskSensitiveData = false);
    Task<string> GenerateQuickReportHtmlAsync(QuickTestSession session, string outputPath, bool watermark = false, bool maskSensitiveData = false);

    // Stress Test Report methods
    Task<string> ExportStressTestHtmlAsync(StressTestResultDto result, string outputPath, bool watermark = false, bool maskSensitiveData = false);
    Task<string> ExportStressTestPdfAsync(StressTestResultDto result, string outputPath, bool watermark = false, bool maskSensitiveData = false);
}

// ==================== BUYER CHECKLIST ====================
public interface IBuyerChecklistService
{
    BuyerChecklist GenerateChecklist(
        FullTestReport report,
        AntiFakeReport? antiFake = null,
        StabilityReport? stability = null,
        List<DriveEncryptionInfo>? encryption = null);
}

// ==================== BATTERY PREDICTION ====================
public interface IBatteryLifePredictionService
{
    BatteryLifePrediction PredictLifespan(BatteryInfo batteryInfo);
}

// ==================== DISPLAY ====================
public interface IDisplayTestService
{
    Task<DisplayInfo> GetDisplayInfoAsync(CancellationToken cancellationToken = default);
    Task<List<DisplayInfo>> GetAllDisplaysAsync(CancellationToken cancellationToken = default);
}

public record DisplayInfo(
    string Name, int Width, int Height, int RefreshRate, int BitsPerPixel, bool IsPrimary,
    PanelInfo? Panel = null, string? PanelWarning = null);

public record DisplayCapability(
    int BitsPerColor,
    string ColorSpace,
    bool Hdr,
    float RedPrimaryX,
    float RedPrimaryY,
    float GreenPrimaryX,
    float GreenPrimaryY,
    float BluePrimaryX,
    float BluePrimaryY,
    float WhitePointX,
    float WhitePointY,
    float MinLuminance,
    float MaxLuminance,
    float MaxFullFrameLuminance);

public enum PanelMetadataSource
{
    None = 0,
    Edid = 1,
    EdidOverride = 2,
}

// Values after PanelType are optional so callers created before raw-EDID support remain source-compatible.
public record PanelInfo(
    string ManufacturerCode, string ManufacturerName, string ProductCode,
    string SerialNumber, int ManufactureYear, int ManufactureWeek,
    string PanelType = "Unknown",
    string ModelName = "",
    ushort NativeWidth = 0,
    ushort NativeHeight = 0,
    double DiagonalInches = 0,
    int PhysicalWidthMm = 0,
    int PhysicalHeightMm = 0,
    double PreferredRefreshRateHz = 0,
    DisplayCapability? Capability = null,
    PanelMetadataSource MetadataSource = PanelMetadataSource.None); // EDID identifies metadata only; it does not authenticate OEM provenance.

public enum DisplayQualityConfidence
{
    Low = 0,
    Medium = 1,
    High = 2,
}

public enum DisplayQualityVerdict
{
    InsufficientData = 0,
    Limited = 1,
    Basic = 2,
    Average = 3,
    Good = 4,
    Excellent = 5,
}

public record DisplayQualityResult(
    int Score,
    DisplayQualityConfidence Confidence,
    DisplayQualityVerdict Verdict,
    IReadOnlyList<string> EvidenceCodes);

public enum PanelProvenanceStatus
{
    UnverifiableEnvironment = 0,
    InsufficientData = 1,
    IdentityDetected = 2,
    MetadataModified = 3,
}

public record PanelProvenanceResult(
    PanelProvenanceStatus Status,
    DisplayQualityConfidence Confidence,
    IReadOnlyList<string> EvidenceCodes);

// ==================== DEAD PIXEL TEST ====================
public record DeadPixelTestInfo(string ColorName, string HexColor, string Instruction);

// ==================== AUDIO JACK ====================
public record AudioJackStatus(bool JackDetected, bool IsPlugged, string DeviceName, string? Warning = null);

// ==================== LID / HINGE SENSOR ====================
public record LidSensorInfo(bool HasLidSensor, bool HasAccelerometer, bool IsConvertible, string? Warning = null);

// ==================== TOUCHPAD INFO ====================
public record TouchpadInfo(string DeviceName, bool IsPresent, bool SupportsPrecision, int MaxTouchPoints);

// ==================== EXPERT ADVISOR ====================
public interface IExpertAdvisorService
{
    CpuAssessment AnalyzeCpu(string cpuName, int cores, int threads, double clockSpeedMhz, int benchmarkScore);
    RamAssessment AnalyzeRam(long totalBytes, int speedMhz, int slotCount, string cpuName = "");
    StorageAssessment AnalyzeStorage(string model, long capacityBytes, string type, double readSpeed, double writeSpeed, int healthPercent);
    GpuAssessment AnalyzeGpu(string gpuName, long vramBytes, string driverVersion);
    BatteryAssessment AnalyzeBattery(int designCapacityMWh, int fullChargeCapacityMWh, int cycleCount, string chemistry);
    TemperatureAssessment AnalyzeTemperature(double cpuTempC, double gpuTempC, bool isUnderLoad);
    OverallAssessment AnalyzeOverall(CpuAssessment? cpu, RamAssessment? ram, StorageAssessment? storage, GpuAssessment? gpu, BatteryAssessment? battery, DisplayAssessment? display);
}

// ==================== EXPERT ADVISOR ENUMS ====================
public enum CpuTier { LowEnd, Budget, MidRange, HighEnd, Flagship }
public enum RamTier { Insufficient, Basic, Standard, HighEnd, Professional }
public enum StorageType { HDD, SATA_SSD, NVMe }
public enum StorageTier { Legacy, Basic, Standard, HighEnd, Premium }
public enum GpuTier { Integrated, Budget, MidRange, HighEnd, Flagship }
public enum BatteryTier { Critical, Poor, Fair, Good, Excellent }
public enum DisplayTier { Low, Basic, Standard, Gaming, HighEnd, Premium }
public enum OverallTier { Poor, BelowAverage, Average, Good, Excellent }

// ==================== EXPERT ADVISOR RECORDS ====================
public record CpuAssessment(
    string CpuName, int Generation, CpuTier Tier, int PerformanceRating,
    List<string> UseCases, List<string> Warnings, string Recommendation, string EstimatedMarketValue,
    bool IsGoodForGaming, bool IsGoodForWork, bool IsGoodForCreative, bool ShouldUpgrade);

public record RamAssessment(
    double TotalGB, int SpeedMhz, int SlotCount, RamTier Tier,
    List<string> UseCases, List<string> Warnings, string Recommendation,
    bool IsUpgradeable, string SuggestedUpgrade,
    bool IsGoodForGaming, bool IsGoodForWork, bool IsGoodForCreative);

public record StorageAssessment(
    string Model, double CapacityGB, StorageType Type, double ReadSpeedMBps, double WriteSpeedMBps,
    int HealthPercent, StorageTier Tier, string TierDescription, List<string> UseCases, List<string> Warnings,
    string Recommendation, string EstimatedLifespan, bool ShouldReplace);

public record GpuAssessment(
    string GpuName, double VramGB, string DriverVersion, GpuTier Tier,
    List<string> UseCases, List<string> Warnings, string Recommendation,
    bool IsGoodForGaming, bool IsGoodForCreative, bool IsIntegrated);

public record BatteryAssessment(
    double DesignCapacityWh, double CurrentCapacityWh, double HealthPercent, int CycleCount, string Chemistry,
    BatteryTier Tier, List<string> UseCases, List<string> Warnings, string Recommendation,
    string EstimatedLifespan, bool ShouldReplace);

public record DisplayAssessment(
    string Resolution, int Width, int Height, int RefreshRate, string PanelType, DisplayTier Tier,
    List<string> UseCases, List<string> Warnings, string Recommendation,
    bool IsGoodForGaming, bool IsGoodForCreative, bool IsHighRefreshRate, bool Is4K);

public record TemperatureAssessment(
    double CpuTempC, double GpuTempC, bool IsUnderLoad,
    string CpuStatus, string GpuStatus, List<string> Warnings, string Recommendation,
    bool NeedsCoolingImprovement);

public record OverallAssessment(
    int OverallScore, OverallTier Tier, string Verdict,
    List<string> Strengths, List<string> Weaknesses, List<string> Recommendations, List<string> SuggestedUseCases,
    bool IsGoodForGaming, bool IsGoodForWork, bool IsGoodForCreative, bool IsWorthBuying);
