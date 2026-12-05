using LaptopTesterPro.Core.Services;

var settings = new SettingsService();
var refDb = new HardwareReferenceDatabase();
var aiService = new AIAdvisorService(settings, null, refDb);

Console.WriteLine("=== TEST CPU Analysis v?i Core Ultra 5 225U ===");
var cpuResult = await aiService.AnalyzeCpuAsync(
    cpuName: "Intel Core Ultra 5 225U",
    cores: 12,
    threads: 14,
    clockSpeed: 4.3,
    benchmarkScore: 11000
);
Console.WriteLine($"Success: {cpuResult.Success}");
Console.WriteLine($"Response:\n{cpuResult.RawResponse}");
