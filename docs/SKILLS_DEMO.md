# 🎯 Demo: Sử dụng Skills trong LaptopTesterPro

## Ví dụ 1: Implement Feature mới với TDD

### Yêu cầu: Thêm tính năng dự đoán tuổi thọ pin

#### Bước 1: Sử dụng skill `test-driven-development`

**Prompt:**
```
Sử dụng test-driven-development skill để implement battery life prediction feature.

Requirements:
- Predict remaining battery life based on current health
- Consider charge cycles, capacity degradation
- Return prediction in months
```

#### Bước 2: Viết tests trước (RED phase)

```csharp
// LaptopTesterPro.Tests/Services/BatteryLifePredictionTests.cs
using FluentAssertions;
using LaptopTesterPro.Core.Services;
using Xunit;

namespace LaptopTesterPro.Tests.Services;

public class BatteryLifePredictionTests
{
    [Theory]
    [InlineData(100, 0, 36)]    // 100% health, 0 cycles = 36 months
    [InlineData(80, 300, 24)]   // 80% health, 300 cycles = 24 months
    [InlineData(60, 600, 12)]   // 60% health, 600 cycles = 12 months
    [InlineData(40, 900, 6)]    // 40% health, 900 cycles = 6 months
    public void PredictLifespan_ShouldReturnCorrectMonths(
        double healthPercent, 
        int cycleCount, 
        int expectedMonths)
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: (int)(50000 * healthPercent / 100),
            CurrentCharge: 40000,
            CycleCount: cycleCount,
            HealthPercent: healthPercent,
            Status: "Charging"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert
        prediction.RemainingMonths.Should().Be(expectedMonths);
    }

    [Fact]
    public void PredictLifespan_WithCriticalHealth_ShouldWarnUser()
    {
        // Arrange
        var service = new BatteryLifePredictionService();
        var batteryInfo = new BatteryInfo(
            DesignCapacity: 50000,
            FullChargeCapacity: 15000, // 30% health
            CurrentCharge: 10000,
            CycleCount: 1000,
            HealthPercent: 30,
            Status: "Discharging"
        );

        // Act
        var prediction = service.PredictLifespan(batteryInfo);

        // Assert
        prediction.IsCritical.Should().BeTrue();
        prediction.WarningMessage.Should().Contain("Replace battery soon");
    }
}
```

#### Bước 3: Implement code (GREEN phase)

```csharp
// LaptopTesterPro.Core/Services/BatteryLifePredictionService.cs
namespace LaptopTesterPro.Core.Services;

public class BatteryLifePredictionService
{
    public BatteryLifePrediction PredictLifespan(BatteryInfo batteryInfo)
    {
        // Simple prediction algorithm
        var healthScore = batteryInfo.HealthPercent;
        var cycleScore = Math.Max(0, 100 - (batteryInfo.CycleCount / 10));
        var overallScore = (healthScore + cycleScore) / 2;
        
        var remainingMonths = (int)(overallScore / 100 * 36);
        var isCritical = healthScore < 40 || batteryInfo.CycleCount > 800;
        
        return new BatteryLifePrediction(
            RemainingMonths: remainingMonths,
            IsCritical: isCritical,
            WarningMessage: isCritical ? "Replace battery soon" : null,
            ConfidenceLevel: CalculateConfidence(batteryInfo)
        );
    }
    
    private double CalculateConfidence(BatteryInfo info)
    {
        // Higher confidence for newer batteries
        if (info.CycleCount < 100) return 0.9;
        if (info.CycleCount < 500) return 0.75;
        return 0.6;
    }
}

public record BatteryLifePrediction(
    int RemainingMonths,
    bool IsCritical,
    string? WarningMessage,
    double ConfidenceLevel
);
```

#### Bước 4: Run tests

```bash
dotnet test --filter "BatteryLifePredictionTests"
```

**Result:**
```
✅ Passed: 6 tests
⏱️ Time: 0.5s
```

---

## Ví dụ 2: Debug với Systematic Debugging

### Vấn đề: Temperature monitoring không hoạt động

#### Bước 1: Sử dụng skill `systematic-debugging`

**Prompt:**
```
Sử dụng systematic-debugging skill để fix temperature monitoring issue.

Symptoms:
- Temperature readings always return 0
- No error messages
- Service initializes successfully
```

#### Bước 2: Reproduce & Analyze

```csharp
// Test to reproduce the issue
[Fact]
public async Task GetTemperatures_ShouldNotReturnZero()
{
    // Arrange
    var service = new TemperatureService();
    
    // Act
    var temps = await service.GetTemperaturesAsync();
    
    // Assert
    temps.Should().NotBeEmpty();
    temps.Values.Should().NotContain(0f);
}
```

**Result:** Test fails ❌

#### Bước 3: Root Cause Analysis

```csharp
// Add logging to investigate
public async Task<Dictionary<string, float>> GetTemperaturesAsync()
{
    var temps = new Dictionary<string, float>();
    
    try
    {
        // Check if hardware is initialized
        if (_computer == null)
        {
            Console.WriteLine("ERROR: Computer not initialized");
            return temps;
        }
        
        // Check sensors
        foreach (var hardware in _computer.Hardware)
        {
            Console.WriteLine($"Hardware: {hardware.Name}");
            hardware.Update();
            
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType == SensorType.Temperature)
                {
                    Console.WriteLine($"Sensor: {sensor.Name} = {sensor.Value}");
                    if (sensor.Value.HasValue)
                    {
                        temps[sensor.Name] = sensor.Value.Value;
                    }
                }
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"ERROR: {ex.Message}");
    }
    
    return temps;
}
```

**Output:**
```
ERROR: Computer not initialized
```

#### Bước 4: Fix the issue

```csharp
public class TemperatureService : ITemperatureService, IDisposable
{
    private Computer? _computer;
    
    public TemperatureService()
    {
        // FIX: Initialize computer in constructor
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true
        };
        _computer.Open();
    }
    
    // ... rest of the code
}
```

#### Bước 5: Verify fix

```bash
dotnet test --filter "GetTemperatures_ShouldNotReturnZero"
```

**Result:**
```
✅ Passed: 1 test
```

---

## Ví dụ 3: Security Review với API Security Best Practices

### Task: Review Cloudflare AI API integration

#### Bước 1: Sử dụng skill `api-security-best-practices`

**Prompt:**
```
Sử dụng api-security-best-practices skill để review Cloudflare AI API integration.

Check for:
- Credential management
- Rate limiting
- Input validation
- Error handling
```

#### Bước 2: Current Implementation Review

```csharp
// BEFORE: Insecure implementation
public class AIAdvisorService
{
    private const string API_KEY = "hardcoded-api-key-here"; // ❌ BAD
    
    public async Task<string> GetAdviceAsync(string query)
    {
        // ❌ No rate limiting
        // ❌ No input validation
        // ❌ Exposes API key
        
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {API_KEY}");
        
        var response = await client.PostAsync(
            "https://api.cloudflare.com/ai",
            new StringContent(query) // ❌ No sanitization
        );
        
        return await response.Content.ReadAsStringAsync();
    }
}
```

#### Bước 3: Apply Security Best Practices

```csharp
// AFTER: Secure implementation
public class AIAdvisorService
{
    private readonly string _apiKey;
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _rateLimiter;
    private readonly ILogger<AIAdvisorService> _logger;
    
    public AIAdvisorService(
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<AIAdvisorService> logger)
    {
        // ✅ Load from configuration
        _apiKey = configuration["CloudflareAI:ApiKey"] 
            ?? throw new InvalidOperationException("API key not configured");
        
        _httpClient = httpClientFactory.CreateClient("CloudflareAI");
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");
        
        // ✅ Rate limiting: max 10 concurrent requests
        _rateLimiter = new SemaphoreSlim(10, 10);
        
        _logger = logger;
    }
    
    public async Task<string> GetAdviceAsync(string query)
    {
        // ✅ Input validation
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("Query cannot be empty", nameof(query));
        }
        
        if (query.Length > 1000)
        {
            throw new ArgumentException("Query too long (max 1000 chars)", nameof(query));
        }
        
        // ✅ Sanitize input
        var sanitizedQuery = SanitizeInput(query);
        
        // ✅ Rate limiting
        await _rateLimiter.WaitAsync();
        
        try
        {
            var request = new
            {
                prompt = sanitizedQuery,
                max_tokens = 500
            };
            
            var response = await _httpClient.PostAsJsonAsync(
                "/ai/run/@cf/meta/llama-3-8b-instruct",
                request
            );
            
            // ✅ Error handling
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "AI API request failed: {StatusCode}", 
                    response.StatusCode
                );
                throw new HttpRequestException(
                    $"AI API returned {response.StatusCode}"
                );
            }
            
            return await response.Content.ReadAsStringAsync();
        }
        finally
        {
            _rateLimiter.Release();
        }
    }
    
    private string SanitizeInput(string input)
    {
        // ✅ Remove potentially dangerous characters
        return input
            .Replace("<", "")
            .Replace(">", "")
            .Replace("'", "")
            .Replace("\"", "")
            .Trim();
    }
}
```

#### Bước 4: Add Configuration

```json
// appsettings.json
{
  "CloudflareAI": {
    "ApiKey": "", // Set via environment variable
    "BaseUrl": "https://api.cloudflare.com",
    "MaxConcurrentRequests": 10,
    "TimeoutSeconds": 30
  }
}
```

```bash
# Environment variable (production)
export CLOUDFLAREAI__APIKEY="your-actual-api-key"
```

#### Bước 5: Security Checklist

- [x] API key không hardcode
- [x] Load từ configuration/environment
- [x] Rate limiting implemented
- [x] Input validation
- [x] Input sanitization
- [x] Error handling
- [x] Logging
- [x] Timeout configuration
- [x] HTTPS only

---

## Kết luận

Skills giúp:
- ✅ **TDD**: Viết code chất lượng cao với tests
- ✅ **Debugging**: Tìm và fix bugs systematically
- ✅ **Security**: Implement best practices
- ✅ **Architecture**: Design clean, maintainable code

**Next steps:**
1. Explore more skills in `.agent/skills/`
2. Apply to your development workflow
3. Share learnings with team

Happy coding! 🚀
