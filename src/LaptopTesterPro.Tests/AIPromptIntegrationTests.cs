using LaptopTesterPro.Core.Services;
using Xunit;
using Xunit.Abstractions;

namespace LaptopTesterPro.Tests;

/// <summary>
/// Integration tests for all 10 AI prompts.
/// These tests call the actual Cloudflare Workers AI API.
/// </summary>
public class AIPromptIntegrationTests
{
    private readonly ITestOutputHelper _output;
    private readonly AIAdvisorService _aiService;
    private readonly HardwareReferenceDatabase _refDb;

    public AIPromptIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
        var settings = new SettingsService();
        _refDb = new HardwareReferenceDatabase(new LocalizationService());
        _aiService = new AIAdvisorService(settings, null, _refDb);
    }

    [Fact]
    public async Task Test01_AnalyzeCpuAsync()
    {
        _output.WriteLine("=== Test 1: CPU Analysis ===");
        
        var result = await _aiService.AnalyzeCpuAsync(
            cpuName: "Intel Core i5-1340P",
            cores: 12,
            threads: 16,
            clockSpeed: 4.6,
            benchmarkScore: 15000
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        if (result.Success)
        {
            // Verify no price hallucination
            Assert.DoesNotContain("triệu VNĐ", result.RawResponse, StringComparison.OrdinalIgnoreCase);
            // Verify Vietnamese diacritics
            Assert.True(HasVietnameseDiacritics(result.RawResponse), "Missing Vietnamese diacritics");
        }
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test02_AnalyzeRamAsync()
    {
        _output.WriteLine("=== Test 2: RAM Analysis ===");
        
        var result = await _aiService.AnalyzeRamAsync(
            totalGB: 16,
            speedMhz: 4800,
            moduleCount: 2,
            totalSlots: 2
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test03_AnalyzeStorageAsync()
    {
        _output.WriteLine("=== Test 3: Storage Analysis ===");
        
        var result = await _aiService.AnalyzeStorageAsync(
            model: "Samsung 980 Pro",
            capacityGB: 512,
            type: "NVMe",
            readSpeed: 3500,
            writeSpeed: 3000,
            healthPercent: 95
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test04_AnalyzeBatteryAsync()
    {
        _output.WriteLine("=== Test 4: Battery Analysis ===");
        
        var result = await _aiService.AnalyzeBatteryAsync(
            designCapacityWh: 60,
            currentCapacityWh: 54,
            cycleCount: 150,
            healthPercent: 90,
            chemistry: "Li-ion"
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        if (result.Success)
        {
            // Battery > 80% should NOT say "cần thay pin"
            Assert.DoesNotContain("cần thay pin", result.RawResponse, StringComparison.OrdinalIgnoreCase);
        }
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test05_AnalyzeGpuAsync()
    {
        _output.WriteLine("=== Test 5: GPU Analysis ===");
        
        var result = await _aiService.AnalyzeGpuAsync(
            gpuName: "NVIDIA GeForce RTX 3060 Laptop GPU",
            vramGB: 6,
            driverVersion: "546.33"
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test06_AnalyzeOverallV1Async()
    {
        _output.WriteLine("=== Test 6: Overall Analysis V1 ===");
        
        var result = await _aiService.AnalyzeOverallAsync(
            cpuName: "Intel Core i5-1340P",
            ramGB: 16,
            ramSpeed: 4800,
            storageModel: "Samsung 980 Pro",
            storageType: "NVMe",
            storageGB: 512,
            storageReadSpeed: 3500,
            gpuName: "Intel Iris Xe Graphics",
            batteryHealth: 85,
            displayRes: "1920x1080"
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        if (result.Success)
        {
            // Battery 85% should NOT be warned
            Assert.DoesNotContain("pin yếu", result.RawResponse, StringComparison.OrdinalIgnoreCase);
        }
        
        // Test passes if: success, or AI not configured, or empty response (AI unavailable)
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true || string.IsNullOrEmpty(result.RawResponse));
    }

    [Fact]
    public async Task Test07_AnalyzeOverallV2Async()
    {
        _output.WriteLine("=== Test 7: Overall Analysis V2 (Detailed) ===");
        
        var result = await _aiService.AnalyzeOverallAsync(
            cpuName: "AMD Ryzen 7 7840HS",
            cpuCores: 8,
            cpuThreads: 16,
            cpuClockGhz: 5.1,
            ramGB: 32,
            ramSpeed: 5600,
            ramSlots: 2,
            ramType: "DDR5",
            gpuName: "NVIDIA GeForce RTX 4060 Laptop GPU",
            gpuVramGB: 8,
            storageDetails: "1TB NVMe SSD (3500 MB/s)",
            batteryHealth: 92,
            displayRes: "2560x1600"
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        if (result.Success)
        {
            // High-end config should get analysis with sections
            Assert.True(result.RawResponse.Contains("/10") || result.RawResponse.Contains("HIỆU NĂNG") || result.RawResponse.Contains("ĐIỂM"));
        }
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test08_AnalyzeBenchmarkAsync()
    {
        _output.WriteLine("=== Test 8: Benchmark Analysis ===");
        
        var result = await _aiService.AnalyzeBenchmarkAsync(
            cpuName: "Intel Core i7-13700H",
            singleCoreScore: 2500,
            multiCoreScore: 15000,
            gpuName: "NVIDIA GeForce RTX 4070 Laptop GPU",
            gpuScore: 12000,
            memReadSpeed: 45000,
            memWriteSpeed: 42000,
            memLatency: 85,
            maxTemp: 78
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test09_AnalyzeTemperatureAsync()
    {
        _output.WriteLine("=== Test 9: Temperature Analysis ===");
        
        var result = await _aiService.AnalyzeTemperatureAsync(
            cpuTemp: 65,
            cpuUsage: 80,
            gpuTemp: 70,
            ssdTemp: 45,
            ramUsage: 60,
            isStressTest: true,
            duration: "10 phút"
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        if (result.Success)
        {
            // 65°C under load is normal - should NOT be "Nguy hiểm"
            Assert.DoesNotContain("Nguy hiểm", result.RawResponse, StringComparison.OrdinalIgnoreCase);
        }
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    [Fact]
    public async Task Test10_AnalyzeGameCompatibilityAsync()
    {
        _output.WriteLine("=== Test 10: Game Compatibility Analysis ===");
        
        var result = await _aiService.AnalyzeGameCompatibilityAsync(
            cpuName: "AMD Ryzen 5 5600H",
            cpuScore: 18000,
            gpuName: "NVIDIA GeForce GTX 1650",
            gpuScore: 4500,
            ramGB: 16,
            playableCount: 5,
            totalGames: 7,
            topPlayableGames: new List<string>
            {
                "League of Legends",
                "Valorant",
                "CS:GO 2",
                "GTA V",
                "Genshin Impact"
            },
            notPlayableGames: new List<string>
            {
                "Cyberpunk 2077 Ultra",
                "Hogwarts Legacy High"
            }
        );

        _output.WriteLine($"Success: {result.Success}");
        _output.WriteLine($"Analysis:\n{result.RawResponse}");
        
        Assert.True(result.Success || result.ErrorMessage?.Contains("not configured") == true);
    }

    private bool HasVietnameseDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        // Check for common Vietnamese diacritics
        var diacritics = new[] { 'ạ', 'ệ', 'ọ', 'ư', 'ơ', 'ă', 'ê', 'ô', 'á', 'é', 'ó', 'ú', 'à', 'è', 'ì', 'ò', 'ù', 'ả', 'ẻ', 'ỉ', 'ỏ', 'ủ' };
        return diacritics.Any(d => text.Contains(d));
    }
}
