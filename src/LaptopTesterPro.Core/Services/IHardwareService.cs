using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public interface IHardwareService
{
    Task<SystemInfo> GetSystemInfoAsync();
    Task<CpuInfo> GetCpuInfoAsync();
    Task<RamInfo> GetRamInfoAsync();
    Task<List<GpuInfo>> GetGpuInfoAsync();
    Task<List<StorageInfo>> GetStorageInfoAsync();
    Task<BatteryInfo?> GetBatteryInfoAsync();
    Task<HardwareReport> GetFullReportAsync();
}

public interface IAntiFakeService
{
    Task<AntiFakeReport> ScanForSpoofingAsync(HardwareReport report);
    Task<List<string>> DetectSpoofingSoftwareAsync();
    bool ValidateCpuInfo(CpuInfo cpu);
    bool ValidateRamInfo(RamInfo ram);
}

public interface IKeyboardTestService
{
    event EventHandler<KeyTestResult>? KeyTested;
    event EventHandler<int>? OnKeyDown;
    event EventHandler<int>? OnKeyUp;
    void StartMonitoring();
    void StopMonitoring();
    Task<KeyboardTestReport> StartTestAsync(CancellationToken cancellationToken = default);
    void RecordKeyPress(int virtualKeyCode, int messageTimestamp = 0);
    void RecordKeyRelease(int virtualKeyCode);
    KeyboardTestReport GetCurrentReport();
}

public readonly record struct CameraRawFrame(byte[] BgraPixels, int Width, int Height, int Stride);

public interface ICameraService
{
    Task<List<CameraInfo>> GetCamerasAsync(CancellationToken cancellationToken = default);
    Task<CameraTestResult> TestCameraAsync(string deviceId, CancellationToken cancellationToken = default);
    Task<bool> DetectObstructionAsync(string deviceId, CancellationToken cancellationToken = default);
    Task<bool> AnalyzeFrameForObstructionAsync(byte[] frameData, CancellationToken cancellationToken = default);
    Task<bool> StartPreviewAsync(int cameraIndex, CancellationToken ct = default);
    Task StopPreviewAsync(CancellationToken cancellationToken = default);
    Task<byte[]?> CaptureFrameAsync(CancellationToken cancellationToken = default);
    (int Width, int Height) GetResolution();
    event EventHandler<byte[]>? FrameCaptured;
    event EventHandler<CameraRawFrame>? RawFrameCaptured;
}

public interface ITemperatureService
{
    Task<Dictionary<string, float>> GetTemperaturesAsync(CancellationToken cancellationToken = default);
    Task StartMonitoringAsync(Action<Dictionary<string, float>> onUpdate, CancellationToken cancellationToken);
    
    /// <summary>Fan RPM speeds from LibreHardwareMonitor (motherboard sub-hardware).</summary>
    Task<Dictionary<string, float>> GetFanSpeedsAsync(CancellationToken cancellationToken = default);
    
    /// <summary>CPU core clock speeds in MHz for thermal throttling detection.</summary>
    Task<Dictionary<string, float>> GetCpuClockSpeedsAsync(CancellationToken cancellationToken = default);

    /// <summary>GPU load percent (0-100) from LibreHardwareMonitor; 0 when unavailable.</summary>
    Task<double> GetGpuLoadPercentAsync(CancellationToken cancellationToken = default);
}
