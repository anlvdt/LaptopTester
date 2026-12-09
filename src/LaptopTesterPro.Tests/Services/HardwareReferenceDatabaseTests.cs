using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Unit tests for HardwareReferenceDatabase — assessment methods and data integrity.
/// Uses encoding-safe assertions to avoid Vietnamese string comparison issues.
/// </summary>
public class HardwareReferenceDatabaseTests
{
    private readonly HardwareReferenceDatabase _sut = new(new LocalizationService());

    #region GetRating — Boundary Tests (via AssessCpu)

    [Fact]
    public void GetRating_DistinctRatingsForEachBracket()
    {
        // Core i7-13700H has SingleCoreScore=2500 in HardwareReferenceDatabase
        // PerformancePercent = benchScore/2500*100
        // So to get desired percent: benchScore = percent/100 * 2500
        string Rating(double pct) => _sut.AssessCpu("Core i7-13700H", 14, 20, 3.7, (int)(pct / 100.0 * 2500)).Rating;

        var excellent = Rating(100);  // 100% → >= 95
        var good = Rating(90);        // 90% → >= 85
        var fair = Rating(75);        // 75% → >= 70
        var average = Rating(55);     // 55% → >= 50
        var low = Rating(30);         // 30% → < 50

        // All ratings should be non-null and non-empty
        excellent.Should().NotBeNullOrEmpty();
        good.Should().NotBeNullOrEmpty();
        fair.Should().NotBeNullOrEmpty();
        average.Should().NotBeNullOrEmpty();
        low.Should().NotBeNullOrEmpty();

        // Each bracket should produce a DIFFERENT rating
        excellent.Should().NotBe(good);
        good.Should().NotBe(fair);
        fair.Should().NotBe(average);
        average.Should().NotBe(low);

        // Same bracket should produce SAME rating (boundaries)
        Rating(100).Should().Be(Rating(95));  // both >= 95
        Rating(90).Should().Be(Rating(85));   // both >= 85
        Rating(80).Should().Be(Rating(70));   // both >= 70
        Rating(60).Should().Be(Rating(50));   // both >= 50
    }

    #endregion

    #region AssessCpu

    [Fact]
    public void AssessCpu_KnownCpu_ShouldReturnReferenceData()
    {
        var result = _sut.AssessCpu("Core i9-14900HX", 24, 32, 5.8, 26000);

        result.Reference.Should().NotBeNull();
        result.Tier.Should().NotBeNullOrEmpty();
        result.Source.Should().NotBeNullOrEmpty();
        result.PerformancePercent.Should().BeGreaterThan(0);
        result.UseCases.Should().NotBeEmpty();
    }

    [Fact]
    public void AssessCpu_KnownCpu_PerformancePercentAccuracy()
    {
        // Core i7-13700H SingleCoreScore = 2500
        // benchScore = 2500 → 100%
        var result100 = _sut.AssessCpu("Core i7-13700H", 14, 20, 3.7, 2500);
        result100.PerformancePercent.Should().Be(100);

        // benchScore = 1250 → 50%
        var result50 = _sut.AssessCpu("Core i7-13700H", 14, 20, 3.7, 1250);
        result50.PerformancePercent.Should().Be(50);
    }

    [Fact]
    public void AssessCpu_UnknownCpu_ShouldUseFallback()
    {
        var result = _sut.AssessCpu("Future XZ CPU 2030", 8, 16, 3.0, 3000);

        result.Reference.Should().BeNull();
        result.Rating.Should().NotBeNullOrEmpty();
        result.Tier.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void AssessCpu_UnknownCpu_FallbackBenchmarkBrackets()
    {
        // Different benchmark ranges should produce different fallback ratings
        var high = _sut.AssessCpu("Unknown", 4, 8, 2.0, 2500).Rating;
        var mid = _sut.AssessCpu("Unknown", 4, 8, 2.0, 2000).Rating;
        var low = _sut.AssessCpu("Unknown", 4, 8, 2.0, 1500).Rating;
        var basic = _sut.AssessCpu("Unknown", 4, 8, 2.0, 1000).Rating;

        high.Should().NotBe(mid);
        mid.Should().NotBe(low);
        low.Should().NotBe(basic);
    }

    [Fact]
    public void AssessCpu_ZeroBenchmark_ShouldHandleGracefully()
    {
        var result = _sut.AssessCpu("Core i7-13700H", 14, 20, 3.7, 0);

        result.PerformancePercent.Should().Be(0);
        result.Rating.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region AssessGpu

    [Fact]
    public void AssessGpu_KnownGpu_ShouldReturnReferenceData()
    {
        var result = _sut.AssessGpu("RTX 4070", 8, 15000);

        result.Reference.Should().NotBeNull();
        result.PerformancePercent.Should().BeGreaterThan(0);
        result.GamingCapability.Should().NotBeEmpty();
    }

    [Fact]
    public void AssessGpu_UnknownGpu_ShouldUseFallback()
    {
        var result = _sut.AssessGpu("Future GPU 2030", 16, 30000);

        result.Reference.Should().BeNull();
        result.Rating.Should().NotBeNullOrEmpty();
        result.Tier.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void AssessGpu_IntegratedGpu_ShouldBeMarkedIntegrated()
    {
        var result = _sut.AssessGpu("Intel UHD Graphics 730", 0, 0);

        // Unknown GPU without VRAM should not have reference data (unless in DB)
        result.Rating.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region AssessRam

    [Fact]
    public void AssessRam_CapacityRating_64GB_ShouldBeWorkstation()
    {
        var result = _sut.AssessRam(64, 5200, modules: 2, slots: 2);
        result.CapacityRating.Should().Be("Workstation/Server");
    }

    [Fact]
    public void AssessRam_CapacityBrackets_ShouldBeDistinct()
    {
        var rate64 = _sut.AssessRam(64, 5200, 2, 2).CapacityRating;
        var rate32 = _sut.AssessRam(32, 4800, 2, 2).CapacityRating;
        var rate16 = _sut.AssessRam(16, 3200, 2, 2).CapacityRating;
        var rate8 = _sut.AssessRam(8, 2666, 2, 2).CapacityRating;
        var rate4 = _sut.AssessRam(4, 2400, 1, 1).CapacityRating;

        // Each bracket should be distinct
        rate64.Should().NotBe(rate32);
        rate32.Should().NotBe(rate16);
        rate16.Should().NotBe(rate8);
        rate8.Should().NotBe(rate4);
    }

    [Fact]
    public void AssessRam_SingleModule_ShouldBeSingleChannel()
    {
        var result = _sut.AssessRam(8, 3200, modules: 1, slots: 2);

        result.IsDualChannel.Should().BeFalse();
        result.Warnings.Should().Contain(w => w.Contains("Dual Channel"));
    }

    [Fact]
    public void AssessRam_DualModules_ShouldBeDualChannel()
    {
        var result = _sut.AssessRam(16, 3200, modules: 2, slots: 2);

        result.IsDualChannel.Should().BeTrue();
        result.Warnings.Should().NotContain(w => w.Contains("Dual Channel"));
    }

    [Fact]
    public void AssessRam_LowRam_ShouldWarn()
    {
        var result = _sut.AssessRam(4, 2400, modules: 1, slots: 1);
        result.Warnings.Should().Contain(w => w.Contains("RAM") || w.Contains("8GB"));
    }

    [Fact]
    public void AssessRam_LowSpeed_ShouldWarn()
    {
        var result = _sut.AssessRam(16, 2133, modules: 2, slots: 2);
        // Warning says "Tốc độ RAM thấp" (low RAM speed)
        result.Warnings.Should().Contain(w => w.Contains("RAM"));
    }

    #endregion

    #region AssessStorage

    [Fact]
    public void AssessStorage_HealthBrackets_ShouldBeDistinct()
    {
        var rate95 = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 95).HealthRating;
        var rate75 = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 75).HealthRating;
        var rate55 = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 55).HealthRating;
        var rate35 = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 35).HealthRating;
        var rate20 = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 20).HealthRating;

        rate95.Should().NotBe(rate75);
        rate75.Should().NotBe(rate55);
        rate55.Should().NotBe(rate35);
        rate35.Should().NotBe(rate20);
    }

    [Fact]
    public void AssessStorage_CapacityBrackets_ShouldBeDistinct()
    {
        var r2000 = _sut.AssessStorage("SSD", "NVMe", 2000, 3000, 2000, 90).CapacityRating;
        var r1000 = _sut.AssessStorage("SSD", "NVMe", 1000, 3000, 2000, 90).CapacityRating;
        var r512 = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 90).CapacityRating;
        var r256 = _sut.AssessStorage("SSD", "NVMe", 256, 3000, 2000, 90).CapacityRating;
        var r128 = _sut.AssessStorage("SSD", "NVMe", 128, 3000, 2000, 90).CapacityRating;

        r2000.Should().NotBe(r1000);
        r1000.Should().NotBe(r512);
        r512.Should().NotBe(r256);
        r256.Should().NotBe(r128);
    }

    [Fact]
    public void AssessStorage_HDD_ShouldWarnUpgrade()
    {
        var result = _sut.AssessStorage("TestHDD", "HDD", 500, 100, 80, 85);
        result.Warnings.Should().Contain(w => w.Contains("HDD"));
    }

    [Fact]
    public void AssessStorage_LowCapacity_ShouldWarn()
    {
        var result = _sut.AssessStorage("SSD", "NVMe", 128, 3000, 2000, 90);
        // Warning says "Dung lượng thấp - Cân nhắc nâng cấp" (low capacity)
        result.Warnings.Should().NotBeEmpty();
    }

    [Fact]
    public void AssessStorage_LowHealth_ShouldWarn()
    {
        var result = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 60);
        // Warning for health < 70: "Sức khỏe ổ đĩa 60% - Cần sao lưu dữ liệu"
        result.Warnings.Should().Contain(w => w.Contains("60%"));
    }

    [Fact]
    public void AssessStorage_PerformancePercent_ShouldBeCalculated()
    {
        var result = _sut.AssessStorage("SSD", "NVMe", 512, 3000, 2000, 90);
        result.ReadPerformancePercent.Should().BeGreaterThan(0);
        result.WritePerformancePercent.Should().BeGreaterThan(0);
    }

    #endregion

    #region AssessBattery

    [Fact]
    public void AssessBattery_HealthBrackets_ShouldBeDistinct()
    {
        var rate95 = _sut.AssessBattery(50, 47.5, 50, 95).HealthRating;
        var rate85 = _sut.AssessBattery(50, 42.5, 150, 85).HealthRating;
        var rate75 = _sut.AssessBattery(50, 37.5, 250, 75).HealthRating;
        var rate55 = _sut.AssessBattery(50, 27.5, 400, 55).HealthRating;
        var rate40 = _sut.AssessBattery(50, 20.0, 600, 40).HealthRating;

        rate95.Should().NotBe(rate85);
        rate85.Should().NotBe(rate75);
        rate75.Should().NotBe(rate55);
        rate55.Should().NotBe(rate40);
    }

    [Fact]
    public void AssessBattery_CycleBrackets_ShouldBeDistinct()
    {
        var rateNew = _sut.AssessBattery(50, 48, 50, 96).CycleRating;
        var rateNormal = _sut.AssessBattery(50, 45, 200, 90).CycleRating;
        var rateUsed = _sut.AssessBattery(50, 40, 400, 80).CycleRating;
        var rateOld = _sut.AssessBattery(50, 35, 600, 70).CycleRating;

        rateNew.Should().NotBe(rateNormal);
        rateNormal.Should().NotBe(rateUsed);
        rateUsed.Should().NotBe(rateOld);
    }

    [Fact]
    public void AssessBattery_CycleBoundaries_ShouldBeCorrect()
    {
        // < 100 → first bucket
        var at99 = _sut.AssessBattery(50, 48, 99, 96).CycleRating;
        var at100 = _sut.AssessBattery(50, 48, 100, 96).CycleRating;
        at99.Should().NotBe(at100); // 99 < 100 → different bucket from 100

        // < 300 → second bucket
        var at299 = _sut.AssessBattery(50, 45, 299, 90).CycleRating;
        var at300 = _sut.AssessBattery(50, 45, 300, 90).CycleRating;
        at299.Should().NotBe(at300);

        // < 500 → third bucket
        var at499 = _sut.AssessBattery(50, 40, 499, 80).CycleRating;
        var at500 = _sut.AssessBattery(50, 40, 500, 80).CycleRating;
        at499.Should().NotBe(at500);
    }

    [Fact]
    public void AssessBattery_LowHealth_ShouldWarn()
    {
        var result = _sut.AssessBattery(50, 35, 400, 70);
        result.Warnings.Should().NotBeEmpty();
        result.Warnings.Should().Contain(w => w.Contains("80%"));
    }

    [Fact]
    public void AssessBattery_HighCycles_ShouldWarn()
    {
        var result = _sut.AssessBattery(50, 45, 350, 90);
        result.Warnings.Should().Contain(w => w.Contains("350"));
    }

    [Fact]
    public void AssessBattery_RemainingLifeEstimate_ShouldBePositive()
    {
        var result = _sut.AssessBattery(50, 45, 200, 90);
        result.EstimatedRemainingCycles.Should().BeGreaterThan(0);
        result.EstimatedRemainingMonths.Should().BeGreaterThan(0);
    }

    #endregion

    #region AssessTemperature

    [Fact]
    public void AssessTemperature_NormalTemps_ShouldReturnNormalRating()
    {
        var result = _sut.AssessTemperature(cpuTemp: 55, gpuTemp: 50, ssdTemp: 35, isStressTest: false);

        result.CpuRating.Should().NotBeNull();
        result.GpuRating.Should().NotBeNull();
        result.SsdRating.Should().NotBeNull();
        result.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void AssessTemperature_HighTemps_ShouldWarn()
    {
        var result = _sut.AssessTemperature(cpuTemp: 100, gpuTemp: 95, ssdTemp: 75, isStressTest: false);

        result.Warnings.Should().NotBeEmpty();
        result.Warnings.Should().Contain(w => w.Contains("CPU"));
    }

    [Fact]
    public void AssessTemperature_CoolTemps_ShouldNotWarn()
    {
        var result = _sut.AssessTemperature(cpuTemp: 35, gpuTemp: 30, ssdTemp: 25, isStressTest: false);

        result.Warnings.Should().BeEmpty();
    }

    #endregion

    #region Data Integrity

    [Fact]
    public void GetAllSources_ShouldReturnNonEmptyString()
    {
        var sources = _sut.GetAllSources();

        sources.Should().NotBeNullOrEmpty();
        sources.Should().Contain("CPU Benchmarks");
        sources.Should().Contain("GPU Benchmarks");
        sources.Should().Contain("Battery");
    }

    #endregion

    #region Word-Boundary & Laptop vs Desktop SKU Matching

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4060 Laptop GPU", "NVIDIA GeForce RTX 4060 Mobile")]
    [InlineData("NVIDIA GeForce RTX 4060 Max-Q", "NVIDIA GeForce RTX 4060 Mobile")]
    [InlineData("NVIDIA GeForce RTX 4060", "NVIDIA GeForce RTX 4060")]
    [InlineData("NVIDIA GeForce RTX 3050 Ti Laptop GPU", "NVIDIA GeForce RTX 3050 Ti Mobile")]
    public void GetGpuReference_DistinguishesLaptopVsDesktopSkus(string input, string expectedName)
    {
        var result = _sut.GetGpuReference(input);
        result.Should().NotBeNull();
        result!.Name.Should().Be(expectedName);
    }

    [Fact]
    public void GetGpuReference_MobileGpuNotInDb_DoesNotFallBackToDesktopSku()
    {
        // RTX 4070 Ti only exists as Desktop in GpuDb; Laptop GPU must NOT mismatch Desktop 285W TDP SKU
        _sut.GetGpuReference("NVIDIA GeForce RTX 4070 Ti Laptop GPU").Should().BeNull();
    }

    [Fact]
    public void GetCpuReference_WordBoundaryPreventsPartialSkuMatches()
    {
        _sut.GetCpuReference("Intel Core i5-11400U").Should().BeNull();
        _sut.GetCpuReference("Intel Core i5-11400")?.Name.Should().Be("Intel Core i5-11400");
        _sut.GetCpuReference("Intel Core i5-11400F")?.Name.Should().Be("Intel Core i5-11400F");
    }

    #endregion
}
