namespace LaptopTesterPro.Core.Models;

public enum TestStatus
{
    NotStarted,
    Running,
    Passed,
    Failed,
    Warning,
    Skipped
}

public record TestResult(
    string TestName,
    TestStatus Status,
    string? Message,
    Dictionary<string, object>? Details,
    DateTime? StartTime,
    DateTime? EndTime
);

public record DisplayTestResult(
    int Resolution,
    bool HasDeadPixels,
    int DeadPixelCount,
    double Brightness,
    string ColorProfile
);

public record AudioTestResult(
    bool SpeakerWorking,
    bool MicrophoneWorking,
    double SpeakerVolume,
    double MicrophoneLevel
);

public record CameraTestResult(
    string DeviceName,
    bool IsWorking,
    bool HasObstruction,
    int ResolutionWidth,
    int ResolutionHeight
);

public record NetworkTestResult(
    bool WifiConnected,
    string? WifiName,
    int WifiSignalStrength,
    bool BluetoothAvailable,
    int BluetoothDevicesFound
);

public record StorageTestResult(
    string DriveName,
    long TotalSize,
    long FreeSpace,
    double ReadSpeed,
    double WriteSpeed,
    string HealthStatus
);

public record BenchmarkResult(
    string Component,
    double Score,
    string Rating,
    Dictionary<string, double> Details
);

public record FullTestReport(
    DateTime GeneratedAt,
    SystemInfo System,
    List<TestResult> TestResults,
    int TotalTests,
    int PassedTests,
    int FailedTests,
    int WarningTests,
    IReadOnlyList<CrossTestFinding>? CrossCheckFindings = null
);
