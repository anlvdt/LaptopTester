#r "bin/Debug/net8.0-windows/LaptopTesterPro.Core.dll"
#r "nuget: Microsoft.Extensions.AI.Abstractions, 9.1.0-preview.1.25064.3"
#r "nuget: Microsoft.Extensions.AI.Google, 9.1.0-preview.1.25064.3"

using LaptopTesterPro.Core.Services;

Console.WriteLine("=== AI CONSISTENCY TEST ===\n");

var settings = new SettingsService();
var apiKey = settings.GetGoogleAIApiKey();
if (string.IsNullOrEmpty(apiKey))
{
    Console.WriteLine("ERROR: No API key!");
    return;
}

var refDb = new BenchmarkReferenceService();
var aiService = new AIAdvisorService(settings, null, refDb);

// Test RAM
Console.WriteLine("📊 Testing 16GB RAM...");
var ram = await aiService.AnalyzeRamAsync(16.0, 5600, 1, 0);
Console.WriteLine("✓ Done\n");

// Test Battery
Console.WriteLine("📊 Testing 100% Battery...");
var battery = await aiService.AnalyzeBatteryAsync(50.0, 50.0, 3, 100.0, "Li-ion");
Console.WriteLine("✓ Done\n");

Console.WriteLine("=== ANALYSIS ===\n");

var ramText = ram.RawResponse?.ToLower() ?? "";
var batteryText = battery.RawResponse?.ToLower() ?? "";

// Check RAM consistency
bool ramPositive = ramText.Contains("dư dả") || ramText.Contains("cao cấp") || ramText.Contains("tốt");
bool ramNegative = ramText.Contains("thiếu") || ramText.Contains("nâng cấp") || ramText.Contains("hạn chế");
Console.WriteLine($"RAM 16GB: Positive={ramPositive}, Negative={ramNegative}");
Console.WriteLine(ramPositive && !ramNegative ? "✅ RAM: PASS" : "❌ RAM: FAIL");

// Check Battery consistency
bool batteryPositive = batteryText.Contains("tốt") || batteryText.Contains("mới") || batteryText.Contains("100");
bool batteryNegative = batteryText.Contains("yếu") || batteryText.Contains("thay");
Console.WriteLine($"Battery 100%: Positive={batteryPositive}, Negative={batteryNegative}");
Console.WriteLine(batteryPositive && !batteryNegative ? "✅ Battery: PASS" : "❌ Battery: FAIL");

Console.WriteLine("\n=== EXCERPTS ===\n");
Console.WriteLine("[RAM]");
Console.WriteLine(ram.RawResponse?.Substring(0, Math.Min(400, ram.RawResponse?.Length ?? 0)) + "...");
Console.WriteLine("\n[BATTERY]");
Console.WriteLine(battery.RawResponse?.Substring(0, Math.Min(400, battery.RawResponse?.Length ?? 0)) + "...");
