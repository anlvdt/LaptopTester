namespace LaptopTesterPro.Core.Models;

public enum CameraStatus
{
    NotDetected,
    Working,
    Blocked,
    Error
}

public record CameraInfo(
    string DeviceName,
    string DeviceId,
    bool IsAvailable
)
{
    public override string ToString() => DeviceName;
}

public record WebcamTestResult(
    CameraInfo Camera,
    CameraStatus Status,
    bool HasObstruction,
    double Brightness,
    string? ErrorMessage,
    DateTime TestedAt
);
