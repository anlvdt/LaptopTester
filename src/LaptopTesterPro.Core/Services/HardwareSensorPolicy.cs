namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Security policy for hardware sensors that require a kernel driver.
/// WinRing0 is intentionally disabled because Microsoft Defender classifies it
/// as a vulnerable driver. Services must use user-mode WMI/performance fallbacks
/// and report unavailable values instead of extracting or loading the driver.
/// </summary>
public static class HardwareSensorPolicy
{
    public static bool LegacyKernelSensorsEnabled => false;
}
