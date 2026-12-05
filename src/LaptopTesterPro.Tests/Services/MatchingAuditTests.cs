using Xunit;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Deep audit: tests that REAL-WORLD WMI/DXGI strings match the CORRECT database entry.
/// Covers: overlapping keys, normalization, desktop vs mobile, F/KF/KS variants.
/// </summary>
public class MatchingAuditTests
{
    private readonly HardwareReferenceDatabase _db = new(new LocalizationService());

    #region === CPU: Real WMI strings → correct key ===

    [Theory]
    // Intel WMI format: "Intel(R) Core(TM) i7-12700H CPU @ 2.30GHz"
    [InlineData("Intel(R) Core(TM) i9-14900HX CPU @ 5.80GHz", "Intel Core i9-14900HX")]
    [InlineData("Intel(R) Core(TM) i7-14700HX CPU @ 4.00GHz", "Intel Core i7-14700HX")]
    [InlineData("Intel(R) Core(TM) i7-14700H Processor", "Intel Core i7-14700H")]
    [InlineData("Intel(R) Core(TM) i5-14500H CPU @ 3.00GHz", "Intel Core i5-14500H")]
    [InlineData("Intel(R) Core(TM) i7-13700H CPU @ 2.40GHz", "Intel Core i7-13700H")]
    [InlineData("Intel(R) Core(TM) i7-12700H CPU @ 2.30GHz", "Intel Core i7-12700H")]
    [InlineData("Intel(R) Core(TM) i5-12500H CPU @ 2.50GHz", "Intel Core i5-12500H")]
    [InlineData("Intel(R) Core(TM) i5-12450H CPU @ 2.00GHz", "Intel Core i5-12450H")]
    [InlineData("Intel(R) Core(TM) i7-11800H @ 2.30GHz", "Intel Core i7-11800H")]
    [InlineData("Intel(R) Core(TM) i7-10750H CPU @ 2.60GHz", "Intel Core i7-10750H")]
    [InlineData("Intel(R) Core(TM) i5-8250U CPU @ 1.60GHz", "Intel Core i5-8250U")]
    [InlineData("Intel(R) Core(TM) i7-8750H CPU @ 2.20GHz", "Intel Core i7-8750H")]
    [InlineData("Intel(R) Core(TM) i7-7700HQ CPU @ 2.80GHz", "Intel Core i7-7700HQ")]
    [InlineData("Intel(R) Core(TM) i5-6200U CPU @ 2.30GHz", "Intel Core i5-6200U")]
    // N-series: "Intel(R) N100"
    [InlineData("Intel(R) N100", "Intel N100")]
    [InlineData("Intel(R) N97", "Intel N97")]
    [InlineData("Intel(R) N95", "Intel N95")]
    // Celeron/Pentium
    [InlineData("Intel(R) Celeron(R) N5100 @ 1.10GHz", "Intel Celeron N5100")]
    [InlineData("Intel(R) Celeron(R) N4120 CPU @ 1.10GHz", "Intel Celeron N4120")]
    [InlineData("Intel(R) Pentium(R) Silver N6000 @ 1.10GHz", "Intel Pentium Silver N6000")]
    // AMD: "AMD Ryzen 7 5800H with Radeon Graphics"
    [InlineData("AMD Ryzen 9 7945HX", "AMD Ryzen 9 7945HX")]
    [InlineData("AMD Ryzen 7 7840HS with Radeon 780M Graphics", "AMD Ryzen 7 7840HS")]
    [InlineData("AMD Ryzen 7 5800H with Radeon Graphics", "AMD Ryzen 7 5800H")]
    [InlineData("AMD Ryzen 5 5600U with Radeon Graphics", "AMD Ryzen 5 5600U")]
    [InlineData("AMD Ryzen 5 5500U with Radeon Graphics", "AMD Ryzen 5 5500U")]
    [InlineData("AMD Ryzen 7 4800H with Radeon Graphics", "AMD Ryzen 7 4800H")]
    [InlineData("AMD Ryzen 5 4500U with Radeon Graphics", "AMD Ryzen 5 4500U")]
    [InlineData("AMD Ryzen 5 3500U with Radeon Vega Mobile Gfx", "AMD Ryzen 5 3500U")]
    // Core Ultra: "Intel(R) Core(TM) Ultra 7 155H"
    [InlineData("Intel(R) Core(TM) Ultra 7 155H", "Intel Core Ultra 7 155H")]
    [InlineData("Intel(R) Core(TM) Ultra 5 125H", "Intel Core Ultra 5 125H")]
    [InlineData("Intel(R) Core(TM) Ultra 9 285H", "Intel Core Ultra 9 285H")]
    [InlineData("Intel(R) Core(TM) Ultra 7 258V", "Intel Core Ultra 7 258V")]
    // Apple (edge case, typically macOS-only)
    [InlineData("Apple M4 Pro", "Apple M4 Pro")]
    [InlineData("Apple M3", "Apple M3")]
    // Snapdragon
    [InlineData("Snapdragon(R) X Elite - X1E78100", "Qualcomm Snapdragon X Elite")]
    public void Cpu_RealWmiString_MatchesCorrectModel(string wmiInput, string expectedName)
    {
        var result = _db.GetCpuReference(wmiInput);
        Assert.NotNull(result);
        Assert.Equal(expectedName, result.Name);
    }

    #endregion

    #region === CPU: F/KF/KS variant disambiguation ===

    [Theory]
    // These pairs must return DIFFERENT entries (not the shorter key)
    [InlineData("Intel Core i5-9400F", "Intel Core i5-9400F")]
    [InlineData("Intel Core i5-9400", "Intel Core i5-9400")]
    [InlineData("Intel Core i5-10400F", "Intel Core i5-10400F")]
    [InlineData("Intel Core i5-10400", "Intel Core i5-10400")]
    [InlineData("Intel Core i5-11400F", "Intel Core i5-11400F")]
    [InlineData("Intel Core i5-11400", "Intel Core i5-11400")]
    [InlineData("Intel Core i5-12400F", "Intel Core i5-12400F")]
    [InlineData("Intel Core i5-12400", "Intel Core i5-12400")]
    [InlineData("Intel Core i5-13400F", "Intel Core i5-13400F")]
    [InlineData("Intel Core i5-13400", "Intel Core i5-13400")]
    [InlineData("Intel Core i5-14400F", "Intel Core i5-14400F")]
    [InlineData("Intel Core i5-14400", "Intel Core i5-14400")]
    [InlineData("Intel Core i9-12900KS", "Intel Core i9-12900KS")]
    [InlineData("Intel Core i9-12900K", "Intel Core i9-12900K")]
    [InlineData("Intel Core i9-13900KF", "Intel Core i9-13900KF")]
    [InlineData("Intel Core i9-13900K", "Intel Core i9-13900K")]
    [InlineData("Intel Core i7-13700KF", "Intel Core i7-13700KF")]
    [InlineData("Intel Core i7-13700K", "Intel Core i7-13700K")]
    public void Cpu_VariantDisambiguation_MatchesExactEntry(string input, string expectedName)
    {
        var result = _db.GetCpuReference(input);
        Assert.NotNull(result);
        Assert.Equal(expectedName, result.Name);
    }

    #endregion

    #region === CPU: Desktop vs Mobile disambiguation ===

    [Theory]
    // Desktop keys should NOT accidentally match when user has mobile CPU
    [InlineData("Intel Core i7-12700H CPU @ 2.30GHz", "Mobile")]   // mobile
    [InlineData("Intel Core i7-12700K", "Desktop")]                 // desktop
    [InlineData("Intel Core i5-13500H", "Mobile")]                  // mobile
    [InlineData("Intel Core i5-13500", "Desktop")]                  // desktop
    [InlineData("Intel Core i9-13900HX", "Mobile")]                 // mobile
    [InlineData("Intel Core i9-13900K", "Desktop")]                 // desktop
    [InlineData("Intel Core i7-14700HX CPU @ 2.10GHz", "Mobile")]   // mobile
    [InlineData("Intel Core i7-14700K", "Desktop")]                 // desktop
    public void Cpu_DesktopVsMobile_CorrectTier(string input, string expectedCategory)
    {
        var result = _db.GetCpuReference(input);
        Assert.NotNull(result);
        Assert.Contains(expectedCategory, result.Tier);
    }

    #endregion

    #region === CPU: Core Ultra H vs HX disambiguation ===

    [Theory]
    [InlineData("Intel(R) Core(TM) Ultra 9 285HX", "Intel Core Ultra 9 285HX", 55)] // HX = 55W
    [InlineData("Intel(R) Core(TM) Ultra 9 285H", "Intel Core Ultra 9 285H", 45)]   // H  = 45W
    [InlineData("Intel(R) Core(TM) Ultra 7 265HX", "Intel Core Ultra 7 265HX", 55)]
    [InlineData("Intel(R) Core(TM) Ultra 7 265H", "Intel Core Ultra 7 265H", 45)]
    public void Cpu_CoreUltra_HvsHX_CorrectTDP(string input, string expectedName, int expectedTdp)
    {
        var result = _db.GetCpuReference(input);
        Assert.NotNull(result);
        Assert.Equal(expectedName, result.Name);
        Assert.Equal(expectedTdp, result.TdpW);
    }

    #endregion

    #region === GPU: Real DXGI/WMI strings → correct match ===

    [Theory]
    // NVIDIA DXGI format: "NVIDIA GeForce RTX 4070"
    [InlineData("NVIDIA GeForce RTX 5090", "NVIDIA GeForce RTX 5090")]
    [InlineData("NVIDIA GeForce RTX 5080", "NVIDIA GeForce RTX 5080")]
    [InlineData("NVIDIA GeForce RTX 5070 Ti", "NVIDIA GeForce RTX 5070 Ti")]
    [InlineData("NVIDIA GeForce RTX 5070", "NVIDIA GeForce RTX 5070")]
    [InlineData("NVIDIA GeForce RTX 4090", "NVIDIA GeForce RTX 4090")]
    [InlineData("NVIDIA GeForce RTX 4070 Ti Super", "NVIDIA GeForce RTX 4070 Ti Super")]
    [InlineData("NVIDIA GeForce RTX 4070", "NVIDIA GeForce RTX 4070")]
    [InlineData("NVIDIA GeForce RTX 4060", "NVIDIA GeForce RTX 4060")]
    [InlineData("NVIDIA GeForce RTX 4050 Mobile", "NVIDIA GeForce RTX 4050 Mobile")]
    [InlineData("NVIDIA GeForce RTX 3060", "NVIDIA GeForce RTX 3060")]
    [InlineData("NVIDIA GeForce GTX 1660 Ti", "NVIDIA GeForce GTX 1660 Ti")]
    [InlineData("NVIDIA GeForce GTX 1650", "NVIDIA GeForce GTX 1650")]
    [InlineData("NVIDIA GeForce MX550", "NVIDIA GeForce MX550")]
    [InlineData("NVIDIA GeForce MX350", "NVIDIA GeForce MX350")]
    // AMD DXGI: "AMD Radeon RX 7600 XT"
    [InlineData("AMD Radeon RX 9070 XT", "AMD Radeon RX 9070 XT")]
    [InlineData("AMD Radeon RX 7900 XTX", "AMD Radeon RX 7900 XTX")]
    [InlineData("AMD Radeon RX 7600", "AMD Radeon RX 7600")]
    [InlineData("AMD Radeon RX 6600 XT", "AMD Radeon RX 6600 XT")]
    [InlineData("AMD Radeon RX 5700 XT", "AMD Radeon RX 5700 XT")]
    // Intel WMI: "Intel(R) Arc(TM) A770"
    [InlineData("Intel(R) Arc(TM) A770", "Intel Arc A770")]
    [InlineData("Intel Arc A770", "Intel Arc A770")]
    // Apple GPU
    [InlineData("Apple M4 Pro GPU", "Apple M4 Pro GPU")]
    public void Gpu_RealDeviceString_MatchesCorrectModel(string input, string expectedName)
    {
        var result = _db.GetGpuReference(input);
        Assert.NotNull(result);
        Assert.Equal(expectedName, result.Name);
    }

    #endregion

    #region === GPU: Integrated graphics fallback ===

    [Theory]
    // Intel UHD - WMI format
    [InlineData("Intel(R) UHD Graphics 770", "Intel UHD Graphics 770")]
    [InlineData("Intel(R) UHD Graphics 730", "Intel UHD Graphics 730")]
    [InlineData("Intel(R) UHD Graphics", "Intel UHD Graphics")]
    [InlineData("Intel(R) UHD Graphics 620", "Intel UHD Graphics 620")]
    [InlineData("Intel(R) HD Graphics 630", "Intel HD Graphics 630")]
    [InlineData("Intel(R) HD Graphics 530", "Intel HD Graphics 530")]
    [InlineData("Intel(R) Iris(R) Xe Graphics", "Intel Iris Xe Graphics")]
    // AMD Radeon integrated
    [InlineData("AMD Radeon(TM) 890M Graphics", "AMD Radeon 890M")]
    [InlineData("AMD Radeon(TM) 780M", "AMD Radeon 780M")]
    [InlineData("AMD Radeon(TM) 680M", "AMD Radeon 680M")]
    [InlineData("AMD Radeon(TM) 660M", "AMD Radeon 660M")]
    [InlineData("AMD Radeon(TM) Vega 8 Graphics", "AMD Radeon Vega 8")]
    [InlineData("AMD Radeon(TM) Graphics", "AMD Radeon Graphics")]
    public void Gpu_IntegratedGraphics_FallbackCorrect(string input, string expectedName)
    {
        var result = _db.GetGpuReference(input);
        Assert.NotNull(result);
        Assert.Equal(expectedName, result.Name);
    }

    #endregion

    #region === GPU: RTX Ti vs non-Ti disambiguation ===

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070 Ti Super", "RTX 4070 Ti Super")]
    [InlineData("NVIDIA GeForce RTX 4070 Ti", "RTX 4070 Ti")]
    [InlineData("NVIDIA GeForce RTX 4070 Super", "RTX 4070 Super")]
    [InlineData("NVIDIA GeForce RTX 4070", "RTX 4070")]
    [InlineData("NVIDIA GeForce RTX 4060 Ti", "RTX 4060 Ti")]
    [InlineData("NVIDIA GeForce RTX 4060", "RTX 4060")]
    public void Gpu_TiVsNonTi_CorrectDisambiguation(string input, string expectedContains)
    {
        var result = _db.GetGpuReference(input);
        Assert.NotNull(result);
        Assert.Contains(expectedContains, result.Name);
    }

    #endregion

    #region === NormalizeName edge cases ===

    [Theory]
    // Unicode ® instead of (R) — some WMI systems send this
    [InlineData("Intel® Core™ i7-12700H CPU @ 2.30GHz")]
    // Extra whitespace
    [InlineData("Intel  Core  i7-12700H")]
    // Mixed case
    [InlineData("INTEL CORE I7-12700H")]
    [InlineData("intel core i7-12700h")]
    public void NormalizeName_EdgeCases_StillMatch(string input)
    {
        var result = _db.GetCpuReference(input);
        // Should match i7-12700h regardless of formatting
        Assert.NotNull(result);
        Assert.Contains("12700H", result.Name);
    }

    #endregion

    #region === RAM: Matching works correctly ===

    [Theory]
    [InlineData(5600, "DDR5")]
    [InlineData(3200, "DDR4")]
    [InlineData(7500, "LPDDR5X")]
    [InlineData(1600, "DDR3")]
    public void Ram_StandardLookup_MatchesCorrectly(int speed, string type)
    {
        var result = _db.GetRamReference(speed, type);
        Assert.NotNull(result);
    }

    #endregion

    #region === Cross-match safety: key A should NOT match key B ===

    [Fact]
    public void Cpu_NoUnintendedCrossMatch_i5_11400_vs_i5_11400h()
    {
        // "i5-11400" is a desktop CPU, should NOT match "i5-11400h" (laptop H-series)
        var desktop = _db.GetCpuReference("Intel Core i5-11400");
        var mobile = _db.GetCpuReference("Intel Core i5-11400H");
        Assert.NotNull(desktop);
        Assert.NotNull(mobile);
        Assert.NotEqual(desktop.Name, mobile.Name);
        Assert.Contains("Desktop", desktop.Tier);
        Assert.Contains("Mobile", mobile.Tier);
    }

    [Fact]
    public void Cpu_NoUnintendedCrossMatch_i7_13700_vs_i7_13700h()
    {
        var desktop = _db.GetCpuReference("Intel Core i7-13700");
        var mobile = _db.GetCpuReference("Intel Core i7-13700H");
        Assert.NotNull(desktop);
        Assert.NotNull(mobile);
        Assert.NotEqual(desktop.Name, mobile.Name);
    }

    [Fact]
    public void Cpu_NoUnintendedCrossMatch_i5_12600_vs_i5_12600k()
    {
        var nonK = _db.GetCpuReference("Intel Core i5-12600");
        var k = _db.GetCpuReference("Intel Core i5-12600K");
        Assert.NotNull(nonK);
        Assert.NotNull(k);
        Assert.NotEqual(nonK.Name, k.Name);
        Assert.NotEqual(nonK.TdpW, k.TdpW); // K has 125W, non-K has 65W
    }

    [Fact]
    public void Gpu_NoUnintendedCrossMatch_GTX1650_vs_GTX1650Super()
    {
        var normal = _db.GetGpuReference("NVIDIA GeForce GTX 1650");
        var super_ = _db.GetGpuReference("NVIDIA GeForce GTX 1650 Super");
        Assert.NotNull(normal);
        Assert.NotNull(super_);
        Assert.NotEqual(normal.Name, super_.Name);
    }

    #endregion

    #region === Coverage: spot-check all database categories are reachable ===

    [Theory]
    // One entry per major category
    [InlineData("Intel Core Ultra 9 285K")]     // Desktop Ultra 200
    [InlineData("Intel Core Ultra 9 288V")]     // Mobile Ultra 200V
    [InlineData("Intel Core Ultra 9 285H")]     // Mobile Ultra 200H
    [InlineData("Intel Core Ultra 9 285HX")]    // Mobile Ultra 200HX
    [InlineData("Intel Core i9-14900K")]        // 14th gen desktop
    [InlineData("Intel Core i9-14900HX")]       // 14th gen mobile
    [InlineData("Intel Core i9-13900K")]        // 13th gen desktop
    [InlineData("Intel Core i9-13900HX")]       // 13th gen mobile
    [InlineData("Intel Core i9-12900K")]        // 12th gen desktop
    [InlineData("Intel Core i9-12900H")]        // 12th gen mobile
    [InlineData("Intel Core i9-11900K")]        // 11th gen desktop
    [InlineData("Intel Core i7-11800H")]        // 11th gen mobile
    [InlineData("Intel Core i9-10900K")]        // 10th gen desktop
    [InlineData("Intel Core i7-10750H")]        // 10th gen mobile
    [InlineData("Intel Core i9-9900K")]         // 9th gen desktop
    [InlineData("Intel Core i7-9750H")]         // 9th gen mobile
    [InlineData("Intel Core i7-8700K")]         // 8th gen desktop
    [InlineData("Intel Core i7-8750H")]         // 8th gen mobile
    [InlineData("Intel Core i7-7700HQ")]        // 7th gen mobile
    [InlineData("Intel Core i7-6700HQ")]        // 6th gen mobile
    [InlineData("Intel N100")]                  // N-series
    [InlineData("Intel Celeron N5100")]         // Celeron
    [InlineData("AMD Ryzen 9 9950X")]           // Zen 5
    [InlineData("AMD Ryzen 9 7950X")]           // Zen 4
    [InlineData("AMD Ryzen 9 5950X")]           // Zen 3
    [InlineData("AMD Ryzen 9 3950X")]           // Zen 2
    [InlineData("AMD Ryzen 9 7945HX")]          // Zen 4 mobile
    [InlineData("AMD Ryzen 7 4800H")]           // Zen 2 mobile
    [InlineData("AMD Ryzen 5 3500U")]           // Zen+ mobile
    [InlineData("AMD Athlon Silver 7120U")]     // Athlon
    [InlineData("Apple M4 Max")]                // Apple
    [InlineData("Snapdragon X Elite")]          // Snapdragon
    public void Cpu_AllCategories_AreReachable(string input)
    {
        var result = _db.GetCpuReference(input);
        Assert.NotNull(result);
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 5090")]         // RTX 50 desktop
    [InlineData("NVIDIA GeForce RTX 5090 Mobile")]  // RTX 50 mobile
    [InlineData("NVIDIA GeForce RTX 4090")]         // RTX 40 desktop
    [InlineData("NVIDIA GeForce RTX 4090 Mobile")]  // RTX 40 mobile
    [InlineData("NVIDIA GeForce RTX 3090")]         // RTX 30 desktop
    [InlineData("NVIDIA GeForce RTX 3080 Mobile")]  // RTX 30 mobile
    [InlineData("NVIDIA GeForce RTX 2080 Ti")]      // RTX 20
    [InlineData("NVIDIA GeForce GTX 1080 Ti")]      // GTX 10
    [InlineData("NVIDIA GeForce GTX 1660 Ti")]      // GTX 16
    [InlineData("NVIDIA GeForce MX550")]            // MX
    [InlineData("NVIDIA T600 Mobile")]              // Workstation
    [InlineData("AMD Radeon RX 9070 XT")]           // RX 9000
    [InlineData("AMD Radeon RX 7900 XTX")]          // RX 7000
    [InlineData("AMD Radeon RX 6900 XT")]           // RX 6000
    [InlineData("AMD Radeon RX 5700 XT")]           // RX 5000
    [InlineData("Intel Arc A770")]                  // Arc discrete
    [InlineData("Intel Arc 140V Graphics")]         // Arc integrated
    public void Gpu_AllCategories_AreReachable(string input)
    {
        var result = _db.GetGpuReference(input);
        Assert.NotNull(result);
    }

    #endregion
}
