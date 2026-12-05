using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Unit tests for BenchmarkReferenceService — CompareBenchmark, DetermineOverallTier,
/// DetermineUseCases, DetermineWarnings, and reference lookups.
/// Uses encoding-safe assertions (ASCII sub-strings only).
/// </summary>
public class BenchmarkReferenceServiceTests
{
    private readonly BenchmarkReferenceService _sut;

    public BenchmarkReferenceServiceTests()
    {
        _sut = new BenchmarkReferenceService(new HardwareReferenceDatabase(new LocalizationService()));
    }

    #region GetCpuReference / GetGpuReference

    [Fact]
    public void GetCpuReference_KnownCpu_ShouldReturnInfo()
    {
        var result = _sut.GetCpuReference("Core i9-14900HX");

        result.Should().NotBeNull();
        result!.Tier.Should().Contain("Flagship");
        result.SingleCoreScore.Should().BeGreaterThan(0);
        result.MultiCoreScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public void GetCpuReference_UnknownCpu_ShouldReturnNull()
    {
        var result = _sut.GetCpuReference("Future CPU 2030");
        result.Should().BeNull();
    }

    [Fact]
    public void GetGpuReference_KnownGpu_ShouldReturnInfo()
    {
        var result = _sut.GetGpuReference("RTX 4070");

        result.Should().NotBeNull();
        result!.VramGB.Should().BeGreaterThan(0);
        result.ExpectedScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public void GetGpuReference_IntegratedGpu_ShouldReturnInfo()
    {
        var result = _sut.GetGpuReference("Intel UHD Graphics");

        result.Should().NotBeNull();
        result!.VramGB.Should().Be(0);
    }

    [Fact]
    public void GetGpuReference_UnknownGpu_ShouldReturnNull()
    {
        var result = _sut.GetGpuReference("Future GPU 2030");
        result.Should().BeNull();
    }

    #endregion

    #region CompareBenchmark — Performance Percent

    [Fact]
    public void CompareBenchmark_KnownCpuAndGpu_ShouldReturnComparison()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "RTX 4070",
            SingleCoreScore: 2400, MultiCoreScore: 14000,
            GpuScore: 14000, MemoryReadMBps: 45000, MemoryWriteMBps: 40000
        ));

        result.Should().NotBeNull();
        result!.CpuReference.Should().NotBeNull();
        result.GpuReference.Should().NotBeNull();
        result.SingleCorePercent.Should().BeGreaterThan(0);
        result.MultiCorePercent.Should().BeGreaterThan(0);
        result.GpuPercent.Should().BeGreaterThan(0);
    }

    [Fact]
    public void CompareBenchmark_ScoreOver150Percent_ShouldCapTo100()
    {
        // Core i7-13700H has SingleCoreScore=2500, MultiCoreScore=14500
        // If we give 2500 * 2 = 5000, that's 200% → should cap to 100
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "Unknown",
            SingleCoreScore: 5000, MultiCoreScore: 30000,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.SingleCorePercent.Should().Be(100);
        result.MultiCorePercent.Should().Be(100);
    }

    [Fact]
    public void CompareBenchmark_ExactMatch_ShouldBe100Percent()
    {
        // i7-13700H: SingleCore=2500, Multi=14500
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "Unknown",
            SingleCoreScore: 2500, MultiCoreScore: 14500,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.SingleCorePercent.Should().Be(100);
        result.MultiCorePercent.Should().Be(100);
    }

    [Fact]
    public void CompareBenchmark_ZeroScores_ShouldBeZeroPercent()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "RTX 4070",
            SingleCoreScore: 0, MultiCoreScore: 0,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.SingleCorePercent.Should().Be(0);
        result.MultiCorePercent.Should().Be(0);
        result.GpuPercent.Should().Be(0);
    }

    [Fact]
    public void CompareBenchmark_UnknownCpuAndGpu_ShouldStillReturnComparison()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Unknown CPU", GpuName: "Unknown GPU",
            SingleCoreScore: 2000, MultiCoreScore: 10000,
            GpuScore: 5000, MemoryReadMBps: 40000, MemoryWriteMBps: 35000
        ));

        result.Should().NotBeNull();
        result!.CpuReference.Should().BeNull();
        result.GpuReference.Should().BeNull();
        result.SingleCorePercent.Should().Be(0);
    }

    #endregion

    #region DetermineOverallTier

    [Fact]
    public void CompareBenchmark_FlagshipCpu_ShouldBeFlagshipTier()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i9-14900HX", GpuName: "Unknown",
            SingleCoreScore: 2800, MultiCoreScore: 20000,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.OverallTier.Should().Contain("Flagship");
    }

    [Fact]
    public void CompareBenchmark_HighEndGpu_ShouldBeHighEndTier()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i5-12500H", GpuName: "RTX 4080",
            SingleCoreScore: 2100, MultiCoreScore: 11000,
            GpuScore: 22000, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.OverallTier.Should().Contain("High-End");
    }

    [Fact]
    public void CompareBenchmark_MidRangeCpuNoGpu_ShouldBeMidTier()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i5-12500H", GpuName: "Unknown",
            SingleCoreScore: 2100, MultiCoreScore: 11000,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.OverallTier.Should().Contain("Mid-Range");
    }

    [Fact]
    public void CompareBenchmark_UltrabookCpu_ShouldBeUltrabookTier()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-1255U", GpuName: "Unknown",
            SingleCoreScore: 2000, MultiCoreScore: 8000,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.OverallTier.Should().Contain("Ultrabook");
    }

    [Fact]
    public void CompareBenchmark_EntryCpu_ShouldBeEntryTier()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i3-1115G4", GpuName: "Unknown",
            SingleCoreScore: 1500, MultiCoreScore: 3000,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result.Should().NotBeNull();
        result!.OverallTier.Should().Contain("Entry");
    }

    [Fact]
    public void CompareBenchmark_OverallTiers_ShouldBeDistinct()
    {
        string Tier(string cpu, string gpu) => _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: cpu, GpuName: gpu,
            SingleCoreScore: 2000, MultiCoreScore: 10000,
            GpuScore: 10000, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ))!.OverallTier;

        var flagship = Tier("Core i9-14900HX", "Unknown");
        var highEnd = Tier("Core i5-12500H", "RTX 4080");
        var mid = Tier("Core i5-12500H", "Unknown");
        var ultrabook = Tier("Core i7-1255U", "Unknown");

        flagship.Should().NotBe(highEnd);
        highEnd.Should().NotBe(mid);
        mid.Should().NotBe(ultrabook);
    }

    #endregion

    #region DetermineUseCases

    [Fact]
    public void CompareBenchmark_FlagshipCpu_ShouldIncludeWorkstationUseCases()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i9-14900HX", GpuName: "Unknown",
            SingleCoreScore: 2800, MultiCoreScore: 20000,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.SuitableUseCases.Should().NotBeEmpty();
        result.SuitableUseCases.Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void CompareBenchmark_WithDiscreteGpu_ShouldIncludeGaming()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "RTX 4070",
            SingleCoreScore: 2400, MultiCoreScore: 14000,
            GpuScore: 14000, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.SuitableUseCases.Should().Contain(u => u.Contains("Gaming"));
    }

    [Fact]
    public void CompareBenchmark_IntegratedGpu_ShouldIncludeLightGaming()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "Intel UHD Graphics",
            SingleCoreScore: 2400, MultiCoreScore: 14000,
            GpuScore: 1200, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.SuitableUseCases.Should().Contain(u => u.Contains("Gaming") || u.Contains("eSports"));
    }

    [Fact]
    public void CompareBenchmark_UseCases_ShouldHaveAtMost4()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i9-14900HX", GpuName: "RTX 4090",
            SingleCoreScore: 2800, MultiCoreScore: 20000,
            GpuScore: 27000, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.SuitableUseCases.Should().HaveCountLessThanOrEqualTo(4);
    }

    #endregion

    #region DetermineWarnings

    [Fact]
    public void CompareBenchmark_LowSingleCorePercent_ShouldWarn()
    {
        // i7-13700H SingleCore=2500. Give 1000 → 40% → should warn
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "Unknown",
            SingleCoreScore: 1000, MultiCoreScore: 14500,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.Warnings.Should().Contain(w => w.Contains("single-core"));
    }

    [Fact]
    public void CompareBenchmark_LowMultiCorePercent_ShouldWarn()
    {
        // i7-13700H MultiCore=14500. Give 5000 → 34.5% → should warn
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "Unknown",
            SingleCoreScore: 2500, MultiCoreScore: 5000,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.Warnings.Should().Contain(w => w.Contains("multi-core"));
    }

    [Fact]
    public void CompareBenchmark_LowGpuPercent_ShouldWarn()
    {
        // RTX 4070 ExpectedScore=15000. Give 5000 → 33% → should warn
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Unknown", GpuName: "RTX 4070",
            SingleCoreScore: 0, MultiCoreScore: 0,
            GpuScore: 5000, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.Warnings.Should().Contain(w => w.Contains("GPU"));
    }

    [Fact]
    public void CompareBenchmark_IntegratedGpu_ShouldWarnAboutLimitations()
    {
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-13700H", GpuName: "Intel UHD Graphics",
            SingleCoreScore: 2400, MultiCoreScore: 14000,
            GpuScore: 1200, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.Warnings.Should().Contain(w => w.Contains("GPU"));
    }

    [Fact]
    public void CompareBenchmark_OldCpu_ShouldWarnAboutAge()
    {
        // i7-1165G7 is from 2020 (< 2022)
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i7-1165G7", GpuName: "Unknown",
            SingleCoreScore: 1800, MultiCoreScore: 5500,
            GpuScore: 0, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.Warnings.Should().Contain(w => w.Contains("CPU"));
    }

    [Fact]
    public void CompareBenchmark_GoodPerformance_ShouldNotWarnAboutPerformance()
    {
        // 100% performance — no performance warnings expected
        var result = _sut.CompareBenchmark(new BenchmarkTestResult(
            CpuName: "Core i9-14900HX", GpuName: "RTX 4070",
            SingleCoreScore: 2900, MultiCoreScore: 22000,
            GpuScore: 15000, MemoryReadMBps: 0, MemoryWriteMBps: 0
        ));

        result!.Warnings.Should().NotContain(w => w.Contains("single-core"));
        result.Warnings.Should().NotContain(w => w.Contains("multi-core"));
        result.Warnings.Should().NotContain(w => w.Contains("GPU"));
    }

    #endregion
}
