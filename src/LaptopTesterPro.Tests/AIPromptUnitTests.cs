using LaptopTesterPro.Core.Services;
using LaptopTesterPro.Tests.Helpers;
using Xunit;
using Xunit.Abstractions;

namespace LaptopTesterPro.Tests;

/// <summary>
/// Unit tests using MockAIAdvisorService - no network dependency, fast and reliable.
/// </summary>
[Trait("Category", "Unit")]
public class AIPromptUnitTests
{
    private readonly ITestOutputHelper _output;
    private readonly IAIAdvisorService _mockAiService;

    public AIPromptUnitTests(ITestOutputHelper output)
    {
        _output = output;
        _mockAiService = new MockAIAdvisorService();
    }

    [Fact]
    public async Task MockAI_AnalyzeCpu_ReturnsSuccess()
    {
        var result = await _mockAiService.AnalyzeCpuAsync("Intel Core i5-1340P", 12, 16, 4.6, 15000);
        
        Assert.True(result.Success);
        Assert.NotNull(result.RawResponse);
        Assert.Contains("i5-1340P", result.RawResponse);
        _output.WriteLine(result.RawResponse);
    }

    [Fact]
    public async Task MockAI_AnalyzeRam_ReturnsSuccess()
    {
        var result = await _mockAiService.AnalyzeRamAsync(16, 4800, 2, 2);
        
        Assert.True(result.Success);
        Assert.Contains("16GB", result.RawResponse);
    }

    [Fact]
    public async Task MockAI_AnalyzeBattery_HealthyBattery_NoReplaceRecommendation()
    {
        var result = await _mockAiService.AnalyzeBatteryAsync(60, 54, 150, 90, "Li-ion");
        
        Assert.True(result.Success);
        Assert.Contains("không cần thay thế", result.RawResponse);
        Assert.DoesNotContain("cần thay pin", result.RawResponse);
    }

    [Fact]
    public async Task MockAI_AnalyzeOverall_ContainsScore()
    {
        var result = await _mockAiService.AnalyzeOverallAsync(
            "Intel Core i5-1340P", 16, 4800, "Samsung 980 Pro", "NVMe", 512, 3500, 
            "Intel Iris Xe", 85, "1920x1080");
        
        Assert.True(result.Success);
        Assert.Contains("/10", result.RawResponse);
    }

    [Fact]
    public async Task MockAI_AnalyzeTemperature_SafeTemp_NoWarning()
    {
        var result = await _mockAiService.AnalyzeTemperatureAsync(65, 70, 45, 80, 60, true, "10 phút");
        
        Assert.True(result.Success);
        Assert.Contains("An toàn", result.RawResponse);
        Assert.DoesNotContain("Nguy hiểm", result.RawResponse);
    }

    [Fact]
    public async Task MockAI_WhenConfiguredToFail_ReturnsError()
    {
        var failingMock = new MockAIAdvisorService(shouldSucceed: false);
        
        var result = await failingMock.AnalyzeCpuAsync("Test CPU", 4, 8, 3.0, 5000);
        
        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }
}
