using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Tests.Helpers;

/// <summary>
/// Test data builder for creating test objects
/// </summary>
public static class TestDataBuilder
{
    public static HardwareReport CreateSampleHardwareInfo()
    {
        var system = new SystemInfo(
            Manufacturer: "Dell",
            Model: "XPS 15 9520",
            SerialNumber: "ABC123456",
            BiosVersion: "1.5.0",
            OsVersion: "Windows 11 Pro"
        );

        var cpu = new CpuInfo(
            Name: "Intel Core i7-12700H",
            Manufacturer: "Intel",
            Cores: 14,
            Threads: 20,
            MaxClockSpeed: 4.7,
            Architecture: "x64"
        );

        var ram = new RamInfo(
            TotalCapacity: 17179869184, // 16 GB in bytes
            Speed: 3200,
            Manufacturer: "Samsung",
            SlotCount: 2
        );

        var gpu = new GpuInfo(
            Name: "NVIDIA GeForce RTX 3060",
            Manufacturer: "NVIDIA",
            VideoMemory: 6442450944, // 6 GB
            DriverVersion: "531.41"
        );

        return new HardwareReport(
            System: system,
            Cpu: cpu,
            Ram: ram,
            Gpus: new List<GpuInfo> { gpu },
            Storages: new List<StorageInfo>(),
            Battery: null,
            ScanTime: DateTime.Now
        );
    }

    public static AntiFakeReport CreateSafeAntiFakeResult()
    {
        return new AntiFakeReport(
            IsSuspicious: false,
            OverallRisk: SpoofingRisk.None,
            Indicators: new List<SpoofingIndicator>(),
            DetectedSpoofingSoftware: new List<string>(),
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.Now
        );
    }

    public static AntiFakeReport CreateSuspiciousAntiFakeResult()
    {
        var indicators = new List<SpoofingIndicator>
        {
            new("CPU", "Name mismatch", "Intel Core i7", "Intel Core i5", SpoofingRisk.High),
            new("RAM", "Size discrepancy", "16 GB", "8 GB", SpoofingRisk.Medium)
        };

        return new AntiFakeReport(
            IsSuspicious: true,
            OverallRisk: SpoofingRisk.High,
            Indicators: indicators,
            DetectedSpoofingSoftware: new List<string> { "CPU-Z Fake", "RAM Booster" },
            SourceComparisons: new List<SourceComparison>(),
            ScanTime: DateTime.Now
        );
    }

    public static KeyboardTestReport CreatePassedKeyboardTest()
    {
        return new KeyboardTestReport(
            Results: new List<KeyTestResult>(),
            TotalKeys: 104,
            TestedKeys: 104,
            WorkingKeys: 104,
            FailedKeys: 0,
            StartTime: DateTime.Now.AddMinutes(-5),
            EndTime: DateTime.Now
        );
    }

    public static KeyboardTestReport CreateFailedKeyboardTest()
    {
        var failedKeys = new List<KeyTestResult>
        {
            new(65, "A", KeyStatus.NotResponding, DateTime.Now),
            new(83, "S", KeyStatus.Stuck, DateTime.Now),
            new(13, "Enter", KeyStatus.NotResponding, DateTime.Now)
        };

        return new KeyboardTestReport(
            Results: failedKeys,
            TotalKeys: 104,
            TestedKeys: 104,
            WorkingKeys: 101,
            FailedKeys: 3,
            StartTime: DateTime.Now.AddMinutes(-5),
            EndTime: DateTime.Now
        );
    }

    public static WebcamTestResult CreatePassedCameraTest()
    {
        var camera = new CameraInfo(
            DeviceName: "Integrated Webcam",
            DeviceId: "USB\\VID_0123&PID_4567",
            IsAvailable: true
        );

        return new WebcamTestResult(
            Camera: camera,
            Status: CameraStatus.Working,
            HasObstruction: false,
            Brightness: 0.75,
            ErrorMessage: null,
            TestedAt: DateTime.Now
        );
    }

    public static WebcamTestResult CreateFailedCameraTest()
    {
        var camera = new CameraInfo(
            DeviceName: "Integrated Webcam",
            DeviceId: "USB\\VID_0123&PID_4567",
            IsAvailable: true
        );

        return new WebcamTestResult(
            Camera: camera,
            Status: CameraStatus.Blocked,
            HasObstruction: true,
            Brightness: 0.1,
            ErrorMessage: "Camera is blocked or obstructed",
            TestedAt: DateTime.Now
        );
    }
}
