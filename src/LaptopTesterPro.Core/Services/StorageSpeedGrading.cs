namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Interface-aware sequential speed grading ("Fast"/"Good"/"Slow"/"None"), shared by the
/// Storage gauge and the Expert Advisor so both grade the same drive the same way (P2-06).
/// </summary>
public static class StorageSpeedGrading
{
    public static string EvaluateSpeedVerdictLevel(
        double speedMbPerSec,
        bool isRead,
        string? interfaceType,
        bool isNvme,
        bool isHdd,
        string? driveType = null)
    {
        if (speedMbPerSec <= 0)
            return "None";

        var iface = $"{interfaceType} {driveType}";
        bool treatAsNvme = isNvme ||
                           iface.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ||
                           iface.Contains("PCIe", StringComparison.OrdinalIgnoreCase);
        bool treatAsHdd = !treatAsNvme &&
                          (isHdd ||
                           iface.Contains("HDD", StringComparison.OrdinalIgnoreCase) ||
                           iface.Contains("USB", StringComparison.OrdinalIgnoreCase));

        if (treatAsNvme)
        {
            return isRead
                ? (speedMbPerSec >= 1500 ? "Fast" : speedMbPerSec >= 600 ? "Good" : "Slow")
                : (speedMbPerSec >= 1000 ? "Fast" : speedMbPerSec >= 400 ? "Good" : "Slow");
        }

        if (treatAsHdd)
        {
            return isRead
                ? (speedMbPerSec >= 120 ? "Fast" : speedMbPerSec >= 70 ? "Good" : "Slow")
                : (speedMbPerSec >= 100 ? "Fast" : speedMbPerSec >= 50 ? "Good" : "Slow");
        }

        // SATA / non-NVMe SSD (typical real-world seq read 280-550 MB/s, write 220-520 MB/s)
        return isRead
            ? (speedMbPerSec >= 450 ? "Fast" : speedMbPerSec >= 280 ? "Good" : "Slow")
            : (speedMbPerSec >= 380 ? "Fast" : speedMbPerSec >= 220 ? "Good" : "Slow");
    }
}
