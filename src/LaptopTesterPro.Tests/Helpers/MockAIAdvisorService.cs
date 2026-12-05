using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Helpers;

/// <summary>
/// Mock implementation of IAIAdvisorService for unit testing.
/// Returns predictable responses without network calls.
/// </summary>
public class MockAIAdvisorService : IAIAdvisorService
{
    public bool IsConfigured => true;
    public string ProviderName => "Mock AI (Test)";

    private readonly bool _shouldSucceed;
    private readonly string _responseTemplate;

    public MockAIAdvisorService(bool shouldSucceed = true, string? customResponse = null)
    {
        _shouldSucceed = shouldSucceed;
        _responseTemplate = customResponse ?? "[MOCK RESPONSE]\nĐây là phản hồi mock để test.\nĐiểm: 8/10";
    }

    public Task<AIAnalysisResult> AnalyzeCpuAsync(string cpuName, int cores, int threads, double clockSpeed, int benchmarkScore)
    {
        return CreateMockResult($"CPU {cpuName} với {cores} cores, {threads} threads. Tốc độ {clockSpeed}GHz. Benchmark: {benchmarkScore}");
    }

    public Task<AIAnalysisResult> AnalyzeRamAsync(double totalGB, int speedMhz, int moduleCount, int totalSlots)
    {
        return CreateMockResult($"RAM {totalGB}GB @ {speedMhz}MHz. Số khe: {moduleCount}/{totalSlots}");
    }

    public Task<AIAnalysisResult> AnalyzeStorageAsync(string model, double capacityGB, string type, double readSpeed, double writeSpeed, int healthPercent)
    {
        return CreateMockResult($"Ổ cứng {model} ({type}) {capacityGB}GB. Tốc độ: {readSpeed}/{writeSpeed} MB/s. Sức khỏe: {healthPercent}%");
    }

    public Task<AIAnalysisResult> AnalyzeBatteryAsync(double designCapacityWh, double currentCapacityWh, int cycleCount, double healthPercent, string chemistry)
    {
        var response = $"Pin {chemistry}: {currentCapacityWh}/{designCapacityWh}Wh. {cycleCount} chu kỳ sạc. Sức khỏe: {healthPercent}%";
        // Simulate realistic logic: don't recommend replacement if health > 80%
        if (healthPercent > 80)
            response += "\nPin còn tốt, không cần thay thế.";
        return CreateMockResult(response);
    }

    public Task<AIAnalysisResult> AnalyzeGpuAsync(string gpuName, double vramGB, string driverVersion)
    {
        return CreateMockResult($"GPU {gpuName} với {vramGB}GB VRAM. Driver: {driverVersion}");
    }

    public Task<AIAnalysisResult> AnalyzeOverallAsync(string cpuName, double ramGB, int ramSpeed, string storageModel, string storageType, double storageGB, double storageReadSpeed, string gpuName, int batteryHealth, string displayRes)
    {
        var response = $"[ĐÁNH GIÁ TỔNG THỂ]\nCPU: {cpuName}\nRAM: {ramGB}GB @ {ramSpeed}MHz\nGPU: {gpuName}\nỔ cứng: {storageModel} ({storageType})\nMàn hình: {displayRes}\nPin: {batteryHealth}%\n\nĐiểm tổng: 8/10";
        return CreateMockResult(response);
    }

    public Task<AIAnalysisResult> AnalyzeOverallAsync(string cpuName, int cpuCores, int cpuThreads, double cpuClockGhz, double ramGB, int ramSpeed, int ramSlots, string ramType, string gpuName, double gpuVramGB, string storageDetails, int batteryHealth, string displayRes)
    {
        var response = $"[ĐÁNH GIÁ TỔNG THỂ CHI TIẾT]\nCPU: {cpuName} ({cpuCores}C/{cpuThreads}T @ {cpuClockGhz}GHz)\nRAM: {ramGB}GB {ramType} @ {ramSpeed}MHz\nGPU: {gpuName} ({gpuVramGB}GB)\nỔ cứng: {storageDetails}\nMàn hình: {displayRes}\nPin: {batteryHealth}%\n\nĐiểm tổng: 8/10";
        return CreateMockResult(response);
    }

    public Task<AIAnalysisResult> AnalyzeBenchmarkAsync(string cpuName, int singleCoreScore, int multiCoreScore, string gpuName, int gpuScore, double memReadSpeed, double memWriteSpeed, double memLatency, double maxTemp)
    {
        var response = $"[BENCHMARK]\nCPU: {cpuName} - Single: {singleCoreScore}, Multi: {multiCoreScore}\nGPU: {gpuName} - Score: {gpuScore}\nRAM: Read {memReadSpeed} / Write {memWriteSpeed} MB/s, Latency: {memLatency}ns\nNhiệt độ max: {maxTemp}°C";
        return CreateMockResult(response);
    }

    public Task<AIAnalysisResult> AnalyzeTemperatureAsync(double cpuTemp, double gpuTemp, double ssdTemp, double cpuUsage, double ramUsage, bool isStressTest, string duration)
    {
        var status = cpuTemp < 85 ? "An toàn" : "Cảnh báo";
        var response = $"[NHIỆT ĐỘ - {(isStressTest ? "Stress Test" : "Idle")} {duration}]\nCPU: {cpuTemp}°C ({cpuUsage}% load)\nGPU: {gpuTemp}°C\nSSD: {ssdTemp}°C\nTrạng thái: {status}";
        return CreateMockResult(response);
    }

    public Task<AIAnalysisResult> AnalyzeGameCompatibilityAsync(string cpuName, int cpuScore, string gpuName, int gpuScore, int ramGB, int playableCount, int totalGames, List<string> topPlayableGames, List<string> notPlayableGames)
    {
        var playable = string.Join(", ", topPlayableGames.Take(3));
        var response = $"[KHẢ NĂNG CHƠI GAME]\nCPU: {cpuName}\nGPU: {gpuName}\nRAM: {ramGB}GB\n\nChơi được: {playableCount}/{totalGames} game\nGame chơi tốt: {playable}";
        return CreateMockResult(response);
    }

    private Task<AIAnalysisResult> CreateMockResult(string contextInfo)
    {
        if (!_shouldSucceed)
        {
            return Task.FromResult(AIAnalysisResult.Error("Mock error for testing"));
        }

        return Task.FromResult(new AIAnalysisResult
        {
            Success = true,
            RawResponse = $"{_responseTemplate}\n\n[Context: {contextInfo}]",
            ErrorMessage = string.Empty
        });
    }
}
