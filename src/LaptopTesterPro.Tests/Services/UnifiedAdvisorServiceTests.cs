using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Comprehensive tests for UnifiedAdvisorService — the non-AI advisory engine.
/// Tests use real HardwareReferenceDatabase + LocalizationService for integration coverage.
/// </summary>
public class UnifiedAdvisorServiceTests
{
    private readonly Mock<IHardwareReferenceDatabase> _mockRefDb;
    private readonly Mock<IValuationService> _mockValuationService;
    private readonly UnifiedAdvisorService _service;

    // Real service for integration tests
    private readonly UnifiedAdvisorService _realService;
    private readonly HardwareReferenceDatabase _realRefDb;

    public UnifiedAdvisorServiceTests()
    {
        _mockRefDb = new Mock<IHardwareReferenceDatabase>();
        _mockValuationService = new Mock<IValuationService>();
        
        _service = new UnifiedAdvisorService(
            _mockRefDb.Object,
            _mockValuationService.Object
        );

        // Real services for integration-style tests
        var localization = new LocalizationService();
        _realRefDb = new HardwareReferenceDatabase(localization);
        _realService = new UnifiedAdvisorService(
            _realRefDb,
            new ValuationService(localization),
            localization
        );
    }

    #region === AssessBottleneck Tests (Existing + Expanded) ===

    [Fact]
    public void AssessBottleneck_ShouldDetectBottleneck_WhenCpuIsWayStrongerThanGpu()
    {
        // Arrange
        var cpuName = "Intel Core i9-14900K";
        var gpuName = "NVIDIA GeForce GTX 1650";

        // RefCpuData(string Name, int SingleCoreScore, int MultiCoreScore, string Tier, int TdpW, int MaxTempC, int ReleaseYear, string Source)
        _mockRefDb.Setup(db => db.GetCpuReference(cpuName))
            .Returns(new RefCpuData(cpuName, 0, 0, "Flagship", 0, 0, 0, ""));
            
        // RefGpuData(string Name, int ExpectedScore, int VramGB, string Tier, int TdpW, int MaxTempC, int ReleaseYear, string Source)
        _mockRefDb.Setup(db => db.GetGpuReference(gpuName))
            .Returns(new RefGpuData(gpuName, 0, 4, "Entry", 0, 0, 0, ""));

        // Act
        var result = _service.AssessBottleneck(cpuName, gpuName);

        // Assert
        result.HasBottleneck.Should().BeTrue();
        result.Warning.Should().Contain("advisor.gpuBottleneck");
    }

    [Fact]
    public void AssessBottleneck_ShouldNotDetectBottleneck_WhenBalanced()
    {
        // Arrange
        var cpuName = "Intel Core i7-13700H";
        var gpuName = "NVIDIA GeForce RTX 4060";

        _mockRefDb.Setup(db => db.GetCpuReference(cpuName))
            .Returns(new RefCpuData(cpuName, 0, 0, "High", 0, 0, 0, ""));
            
        _mockRefDb.Setup(db => db.GetGpuReference(gpuName))
            .Returns(new RefGpuData(gpuName, 0, 8, "High", 0, 0, 0, ""));

        // Act
        var result = _service.AssessBottleneck(cpuName, gpuName);

        // Assert
        result.HasBottleneck.Should().BeFalse();
        result.Analysis.ToLower().Should().Contain("advisor.wellbalanced");
    }

    [Fact]
    public void AssessBottleneck_CpuBottleneck_WhenGpuMuchStronger()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("Budget CPU", 0, 0, "Entry", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("Flagship GPU", 0, 24, "Flagship", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("Budget CPU", "Flagship GPU");

        result.HasBottleneck.Should().BeTrue();
        result.Warning.Should().Contain("advisor.cpuBottleneck");
        result.BottleneckPercentage.Should().BeGreaterOrEqualTo(40);
    }

    [Fact]
    public void AssessBottleneck_IntegratedGpu_ShouldNotDetectBottleneck()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("CPU", 0, 0, "Flagship", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("iGPU", 0, 0, "Integrated Mid", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("CPU", "iGPU");

        result.HasBottleneck.Should().BeFalse();
        result.Analysis.Should().Contain("advisor.balanced");
    }

    [Fact]
    public void AssessBottleneck_WithLowRam_ShouldDetectRamBottleneck()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("CPU", 0, 0, "High", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("GPU", 0, 8, "High", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("CPU", "GPU", ramGB: 8);

        result.HasRamBottleneck.Should().BeTrue();
        result.HasBottleneck.Should().BeTrue();
    }

    [Fact]
    public void AssessBottleneck_WithHdd_ShouldDetectStorageBottleneck()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("CPU", 0, 0, "Mid-Range", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("GPU", 0, 4, "Entry", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("CPU", "GPU", storageType: "HDD");

        result.HasStorageBottleneck.Should().BeTrue();
        result.HasBottleneck.Should().BeTrue();
    }

    [Fact]
    public void AssessBottleneck_WithEmmc_ShouldDetectStorageBottleneck()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("CPU", 0, 0, "Mid-Range", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("GPU", 0, 4, "Entry", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("CPU", "GPU", storageType: "eMMC");

        result.HasStorageBottleneck.Should().BeTrue();
    }

    [Fact]
    public void AssessBottleneck_WithNvme_ShouldNotDetectStorageBottleneck()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("CPU", 0, 0, "High", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("GPU", 0, 8, "High", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("CPU", "GPU", storageType: "NVMe");

        result.HasStorageBottleneck.Should().BeFalse();
        result.StorageAnalysis.Should().Contain("advisor.storageNvmeOptimal");
    }

    [Fact]
    public void AssessBottleneck_WithNpu_ShouldDetect()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("CPU", 0, 0, "High", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("GPU", 0, 8, "High", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("CPU", "GPU", hasNpu: true);

        result.HasNpu.Should().BeTrue();
        result.NpuInfo.Should().Contain("advisor.npuAvailable");
    }

    [Fact]
    public void AssessBottleneck_CoreUltraCpu_ShouldAutoDetectNpu()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("Intel Core Ultra 7 155H", 0, 0, "High", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("GPU", 0, 0, "Integrated", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("Intel Core Ultra 7 155H", "GPU");

        result.HasNpu.Should().BeTrue();
        result.NpuInfo.Should().Contain("advisor.npuDetected");
    }

    [Fact]
    public void AssessBottleneck_UnknownComponents_ShouldHandleGracefully()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>())).Returns((RefCpuData?)null);
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>())).Returns((RefGpuData?)null);

        var result = _service.AssessBottleneck("Unknown CPU", "Unknown GPU");

        result.HasBottleneck.Should().BeFalse();
        result.Analysis.Should().Contain("advisor.noComparisonData");
    }

    [Fact]
    public void AssessBottleneck_FullAnalysis_ShouldCombineAllParts()
    {
        _mockRefDb.Setup(db => db.GetCpuReference(It.IsAny<string>()))
            .Returns(new RefCpuData("CPU", 0, 0, "High", 0, 0, 0, ""));
        _mockRefDb.Setup(db => db.GetGpuReference(It.IsAny<string>()))
            .Returns(new RefGpuData("GPU", 0, 8, "High", 0, 0, 0, ""));

        var result = _service.AssessBottleneck("CPU", "GPU", ramGB: 16, storageType: "NVMe", hasNpu: true);

        result.FullAnalysis.Should().NotBeNullOrEmpty();
        result.FullAnalysis.Should().Contain("\n"); // Multiple analysis lines
    }

    #endregion

    #region === GetSmartUpgrades Tests ===

    [Fact]
    public void GetSmartUpgrades_ShouldReturnRecommendations_FromValuationService()
    {
        // Arrange
        var recommendations = new List<UpgradeRecommendation>
        {
            new UpgradeRecommendation { Component = "RAM", Suggestion = "Upgrade" }
        };

        _mockValuationService.Setup(v => v.GetUpgradeRecommendations(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<int>(), It.IsAny<bool>()))
            .Returns(recommendations);

        // Act
        var result = _service.GetSmartUpgrades(8, 256, 1, true);

        // Assert
        result.Should().HaveCount(1);
        result.First().Component.Should().Be("RAM");
    }

    [Fact]
    public void GetSmartUpgrades_NoValuationService_ShouldReturnEmpty()
    {
        var serviceWithoutValuation = new UnifiedAdvisorService(_mockRefDb.Object);

        var result = serviceWithoutValuation.GetSmartUpgrades(4, 128, 1, true);

        result.Should().BeEmpty();
    }

    #endregion

    #region === EstimateSystemValue Tests ===

    [Fact]
    public void EstimateSystemValue_WithValuationService_ShouldReturnValue()
    {
        var expected = new ValuationResult { MinPrice = 18_000_000, MaxPrice = 22_000_000 };
        _mockValuationService
            .Setup(v => v.EstimateValue(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<string>()))
            .Returns(expected);

        var result = _service.EstimateSystemValue("CPU", "GPU", 16, 512, 95);

        result.Should().NotBeNull();
        result!.AvgPrice.Should().Be(20_000_000);
    }

    [Fact]
    public void EstimateSystemValue_WithoutValuationService_ShouldReturnNull()
    {
        var serviceWithoutValuation = new UnifiedAdvisorService(_mockRefDb.Object);

        var result = serviceWithoutValuation.EstimateSystemValue("CPU", "GPU", 16, 512, 95);

        result.Should().BeNull();
    }

    #endregion

    #region === GetAllSources Tests ===

    [Fact]
    public void GetAllSources_ShouldReturnNonEmptyString()
    {
        var result = _realService.GetAllSources();

        result.Should().NotBeNullOrEmpty();
        result.Should().Contain("Geekbench");
    }

    #endregion

}
