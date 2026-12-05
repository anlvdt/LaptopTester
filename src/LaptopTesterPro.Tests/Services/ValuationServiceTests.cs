using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Comprehensive tests for ValuationService — laptop value estimation without AI.
/// </summary>
public class ValuationServiceTests
{
    private readonly ValuationService _service;

    public ValuationServiceTests()
    {
        _service = new ValuationService();
    }

    #region === EstimateValue Tests ===

    [Fact]
    public void EstimateValue_FlagshipLaptop_ShouldReturnHighValue()
    {
        var result = _service.EstimateValue(
            "Intel Core Ultra 9 285H", "NVIDIA GeForce RTX 4090", 64, 2048, 100);

        result.Should().NotBeNull();
        result.AvgPrice.Should().BeGreaterThan(50_000_000);
        result.Details.Should().Contain("CPU");
        result.Details.Should().Contain("GPU");
    }

    [Fact]
    public void EstimateValue_MidRangeLaptop_ShouldReturnMidValue()
    {
        var result = _service.EstimateValue(
            "Intel Core i5-13500H", "NVIDIA GeForce RTX 3060 Mobile", 16, 512, 95);

        result.Should().NotBeNull();
        result.AvgPrice.Should().BeInRange(10_000_000, 25_000_000);
    }

    [Fact]
    public void EstimateValue_BudgetLaptop_ShouldReturnLowValue()
    {
        var result = _service.EstimateValue(
            "Intel N100", "Integrated", 8, 256, 90);

        result.Should().NotBeNull();
        result.AvgPrice.Should().BeLessThan(10_000_000);
    }

    [Fact]
    public void EstimateValue_LegacyLaptop_ShouldReturnVeryLowValue()
    {
        var result = _service.EstimateValue(
            "Intel Core i5-8265U", "Intel UHD Graphics", 8, 256, 70);

        result.Should().NotBeNull();
        result.AvgPrice.Should().BeLessThan(8_000_000);
    }

    [Fact]
    public void EstimateValue_ShouldApplyBatteryPenalty()
    {
        var healthyResult = _service.EstimateValue("Intel Core i5-12500H", "Integrated", 8, 256, 100);
        var degradedResult = _service.EstimateValue("Intel Core i5-12500H", "Integrated", 8, 256, 50);

        degradedResult.AvgPrice.Should().BeLessThan(healthyResult.AvgPrice);
        degradedResult.Details.Should().Contain("valuation.detailBatteryWear");
    }

    [Fact]
    public void EstimateValue_BatteryAt80_ShouldNotPenalize()
    {
        var result = _service.EstimateValue("Intel Core i5-12500H", "Integrated", 8, 256, 80);

        result.Details.Should().NotContain("valuation.detailBatteryWear");
    }

    [Fact]
    public void EstimateValue_MinPrice_ShouldBeLessThanMaxPrice()
    {
        var result = _service.EstimateValue(
            "AMD Ryzen 7 7840HS", "NVIDIA GeForce RTX 4060 Mobile", 16, 512, 95);

        result.MinPrice.Should().BeLessThan(result.MaxPrice);
        result.AvgPrice.Should().BeInRange(result.MinPrice, result.MaxPrice);
    }

    #endregion

    #region === GetCpuValue Coverage Tests ===

    [Theory]
    [InlineData("Intel Core Ultra 9 285H", 20_000_000)]   // Ultra Series 2
    [InlineData("Intel Core Ultra 7 155H", 10_000_000)]    // Ultra Series 1
    [InlineData("Intel Core i9-14900HX", 10_000_000)]      // 14th Gen
    [InlineData("Intel Core i7-13700H", 8_000_000)]        // 13th Gen
    [InlineData("Intel Core i5-12500H", 4_000_000)]        // 12th Gen
    [InlineData("Intel Core i7-11800H", 4_000_000)]        // 11th Gen
    [InlineData("Intel Core i7-10750H", 3_000_000)]        // 10th Gen
    [InlineData("AMD Ryzen 9 9950X", 20_000_000)]          // Ryzen 9000
    [InlineData("AMD Ryzen 7 8845HS", 10_000_000)]         // Ryzen 8000
    [InlineData("AMD Ryzen 7 7840HS", 8_000_000)]          // Ryzen 7000 Zen 4
    [InlineData("AMD Ryzen 5 5600H", 3_000_000)]           // Ryzen 5000
    [InlineData("Apple M4 Max", 40_000_000)]                // Apple M4 Max
    [InlineData("Apple M3", 15_000_000)]                    // Apple M3
    public void EstimateValue_CpuPricing_ShouldBeReasonable(string cpuName, decimal minExpectedValue)
    {
        var result = _service.EstimateValue(cpuName, "Integrated", 16, 512, 100);

        result.AvgPrice.Should().BeGreaterOrEqualTo(minExpectedValue);
    }

    [Theory]
    [InlineData("Qualcomm Snapdragon X Elite")]
    [InlineData("Qualcomm Snapdragon X Plus")]
    [InlineData("AMD Ryzen AI 9 HX 370")]
    [InlineData("Intel N100")]
    [InlineData("Intel Core i7-9750H")]
    [InlineData("Intel Core i7-8750H")]
    [InlineData("Intel Celeron N5100")]
    public void EstimateValue_NewCpuEntries_ShouldNotReturnFallback(string cpuName)
    {
        var resultNew = _service.EstimateValue(cpuName, "Integrated", 16, 512, 100);
        var resultFallback = _service.EstimateValue("Totally Unknown CPU", "Integrated", 16, 512, 100);

        // New entries should have specific pricing, not just the 1M VND fallback
        resultNew.AvgPrice.Should().NotBe(resultFallback.AvgPrice,
            because: $"'{cpuName}' should have a specific price, not the generic fallback");
    }

    #endregion

    #region === GetGpuValue Coverage Tests ===

    [Theory]
    [InlineData("NVIDIA GeForce RTX 5090", 30_000_000)]
    [InlineData("NVIDIA GeForce RTX 5070", 12_000_000)]
    [InlineData("NVIDIA GeForce RTX 4090", 20_000_000)]
    [InlineData("NVIDIA GeForce RTX 4060", 5_000_000)]
    [InlineData("NVIDIA GeForce RTX 3060", 3_000_000)]
    [InlineData("NVIDIA GeForce GTX 1650", 1_000_000)]
    public void EstimateValue_GpuPricing_ShouldBeReasonable(string gpuName, decimal minExpectedValue)
    {
        var result = _service.EstimateValue("Intel Core i5-12500H", gpuName, 16, 512, 100);

        result.AvgPrice.Should().BeGreaterOrEqualTo(minExpectedValue);
    }

    [Theory]
    [InlineData("AMD Radeon RX 7900 XTX")]
    [InlineData("AMD Radeon RX 7600")]
    [InlineData("AMD Radeon RX 6700 XT")]
    [InlineData("AMD Radeon RX 9070 XT")]
    [InlineData("Intel Arc A770")]
    [InlineData("Intel Arc A380")]
    [InlineData("NVIDIA GeForce RTX 5080")]
    [InlineData("NVIDIA GeForce GTX 1080")]
    public void EstimateValue_NewGpuEntries_ShouldNotReturnZero(string gpuName)
    {
        var result = _service.EstimateValue("Intel Core i5-12500H", gpuName, 16, 512, 100);
        var resultIntegrated = _service.EstimateValue("Intel Core i5-12500H", "Integrated", 16, 512, 100);

        // GPU should contribute non-zero value
        result.AvgPrice.Should().BeGreaterThan(resultIntegrated.AvgPrice);
    }

    #endregion

    #region === GetUpgradeRecommendations Tests ===

    [Fact]
    public void GetUpgradeRecommendations_LowRam_ShouldSuggestRamUpgrade()
    {
        var recs = _service.GetUpgradeRecommendations(4, 512, 1, true);

        recs.Should().Contain(r => r.Component == "RAM" && r.Priority == "High");
    }

    [Fact]
    public void GetUpgradeRecommendations_MidRam_WithFreeSlots_ShouldSuggestDualChannel()
    {
        var recs = _service.GetUpgradeRecommendations(8, 512, 1, true);

        recs.Should().Contain(r => r.Component == "RAM" && r.Priority == "Medium");
    }

    [Fact]
    public void GetUpgradeRecommendations_HighRam_ShouldNotSuggestRam()
    {
        var recs = _service.GetUpgradeRecommendations(32, 512, 0, true);

        recs.Should().NotContain(r => r.Component == "RAM");
    }

    [Fact]
    public void GetUpgradeRecommendations_LowStorage_ShouldSuggestSsdUpgrade()
    {
        var recs = _service.GetUpgradeRecommendations(16, 128, 0, true);

        recs.Should().Contain(r => r.Component == "SSD" && r.Priority == "High");
    }

    [Fact]
    public void GetUpgradeRecommendations_MidStorage_CanAdd_ShouldSuggestAdd()
    {
        var recs = _service.GetUpgradeRecommendations(16, 256, 0, true);

        recs.Should().Contain(r => r.Component == "SSD" && r.Priority == "Low");
    }

    [Fact]
    public void GetUpgradeRecommendations_HighStorage_ShouldNotSuggest()
    {
        var recs = _service.GetUpgradeRecommendations(32, 1024, 0, true);

        recs.Should().NotContain(r => r.Component == "SSD");
    }

    [Fact]
    public void GetUpgradeRecommendations_BothLow_ShouldSuggestBoth()
    {
        var recs = _service.GetUpgradeRecommendations(4, 128, 1, true);

        recs.Should().Contain(r => r.Component == "RAM");
        recs.Should().Contain(r => r.Component == "SSD");
    }

    [Fact]
    public void GetUpgradeRecommendations_BothHigh_ShouldReturnEmpty()
    {
        var recs = _service.GetUpgradeRecommendations(32, 1024, 0, false);

        recs.Should().BeEmpty();
    }

    #endregion
}
