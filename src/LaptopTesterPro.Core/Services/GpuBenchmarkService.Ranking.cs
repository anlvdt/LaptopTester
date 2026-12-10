using System.Text.RegularExpressions;

namespace LaptopTesterPro.Core.Services;

// Pure adapter-ranking logic, compiled on every OS so the tests build on macOS/Linux too (P3-17).
// The ComputeSharp benchmark itself lives in GpuBenchmarkService.cs (Windows) / .Unix.cs (stub).
public partial class GpuBenchmarkService
{
    internal static int RankAdapter(string? name, nuint dedicatedMemorySize, bool isHardwareAccelerated)
    {
        var n = name ?? "";
        if (!isHardwareAccelerated ||
            n.Contains("WARP", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Microsoft Basic Render", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Software", StringComparison.OrdinalIgnoreCase))
            return -1000;

        if (n.Contains("VMware", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("QEMU", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Parallels", StringComparison.OrdinalIgnoreCase))
            return 10;

        if (n.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(n, @"\b(?:GeForce|RTX|GTX|Quadro|Tesla|MX\d{3}|T\d{3,4})\b", RegexOptions.IgnoreCase))
            return 1000;

        if (Regex.IsMatch(n, @"\bArc\s+(?:[AB]\d{3}M?|Pro\b)", RegexOptions.IgnoreCase))
            return 1000;

        if (Regex.IsMatch(n, @"\b(?:Radeon\s+(?:RX|Pro|HD\s*\d{4}M?)|FirePro|RX\s*\d{4}[MSX]?)\b", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(n, @"\bRadeon\b.*\b\d{4}[MS]\b", RegexOptions.IgnoreCase))
            return 1000;

        // Integrated GPU with large dedicated memory shouldn't beat real discrete, but ranks above 0-VRAM basic
        if (dedicatedMemorySize >= 2UL * 1024 * 1024 * 1024 &&
            !n.Contains("UHD", StringComparison.OrdinalIgnoreCase) &&
            !n.Contains("Iris", StringComparison.OrdinalIgnoreCase) &&
            !n.Contains("HD Graphics", StringComparison.OrdinalIgnoreCase) &&
            !n.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase))
            return 500;

        return 100;
    }
}
