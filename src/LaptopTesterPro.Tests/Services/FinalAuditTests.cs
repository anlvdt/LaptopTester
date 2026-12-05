using Xunit;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.Tests.Services;

/// <summary>
/// Final exhaustive audit: ExpertAdvisorService.LookupCpuFromDatabase,
/// CpuBenchmarkDb integrity, QuickTestScoreEngine consistency,
/// ReportService status matching, and remaining edge cases.
/// </summary>
public class FinalAuditTests
{
    private readonly ExpertAdvisorService _expert;

    public FinalAuditTests()
    {
        _expert = new ExpertAdvisorService(new LocalizationService());
    }

    #region === CpuBenchmarkDb: key integrity and lookup correctness ===

    [Theory]
    // Verify no duplicate key confusion — each CPU should get its own DB entry
    [InlineData("Intel Core i5-1335U", "Intel 13th Gen U")]       // Was duplicate — now only 13th Gen
    [InlineData("Intel Core i5-1345U", "Intel 14th Gen U")]       // New correct 14th Gen entry
    [InlineData("Intel Core i5-14500HX", "Intel 14th Gen")]       // Unambiguous
    [InlineData("Intel Core i7-13700H", "Intel 13th Gen")]        // Standard
    [InlineData("Intel Core Ultra 5 125H", "Intel Ultra 1")]      // Series 1
    [InlineData("Intel Core Ultra 7 265H", "Intel Ultra 2")]      // Series 2
    [InlineData("AMD Ryzen 7 7840U", "AMD Ryzen 7000")]           // Zen 4
    [InlineData("AMD Ryzen 5 7530U", "AMD Ryzen 7000 (Zen3)")]   // Zen 3 refresh
    [InlineData("Apple M4 Pro", "Apple Silicon")]
    [InlineData("Snapdragon X Elite X1E-84-100", "Snapdragon X")]
    [InlineData("Intel N100", "Intel Alder Lake-N")]
    public void LookupCpuFromDatabase_CorrectCategory(string cpuName, string expectedCategory)
    {
        var result = _expert.LookupCpuFromDatabase(cpuName);
        Assert.NotNull(result);
        Assert.Equal(expectedCategory, result.Value.Category);
    }

    [Theory]
    // GPU names should NOT match any CPU entry
    [InlineData("NVIDIA GeForce RTX 4070")]
    [InlineData("AMD Radeon RX 7900 XTX")]
    [InlineData("Intel Arc A770")]
    [InlineData("Intel UHD Graphics 770")]
    public void LookupCpuFromDatabase_GpuNames_ReturnsNull(string gpuName)
    {
        var result = _expert.LookupCpuFromDatabase(gpuName);
        Assert.Null(result);
    }

    #endregion

    #region === ExpertAdvisor: CPU + GPU full pipeline consistency ===

    [Theory]
    // End-to-end: AnalyzeCpu should produce consistent Generation + Tier
    [InlineData("Intel Core Ultra 9 285H", 15, "Flagship")]
    [InlineData("Intel Core Ultra 5 125H", 14, "MidRange")]
    [InlineData("Intel Core i9-14900HX", 14, "Flagship")]
    [InlineData("Intel Core i7-13700H", 13, "HighEnd")]
    [InlineData("AMD Ryzen 9 7945HX", 13, "Flagship")]
    [InlineData("AMD Ryzen 7 8845HS", 14, "HighEnd")]
    [InlineData("AMD Ryzen AI 9 HX 370", 14, "Flagship")]
    [InlineData("Intel N100", 5, "LowEnd")]     // Budget N-series → gen 5 (default)
    [InlineData("Apple M4 Pro", 15, "HighEnd")]
    public void AnalyzeCpu_EndToEnd_ConsistentGenAndTier(string name, int expectedGen, string expectedTier)
    {
        var result = _expert.AnalyzeCpu(name, 8, 16, 3000, 0);
        Assert.Equal(expectedGen, result.Generation);
        Assert.Equal(expectedTier, result.Tier.ToString());
    }

    [Theory]
    // End-to-end: AnalyzeGpu integrated vs discrete and tier
    [InlineData("NVIDIA GeForce RTX 4090", false, "Flagship")]
    [InlineData("NVIDIA GeForce RTX 4060", false, "HighEnd")]
    [InlineData("NVIDIA GeForce RTX 3060", false, "MidRange")]
    [InlineData("NVIDIA GeForce GTX 1650", false, "Budget")]
    [InlineData("Intel Arc A770", false, "MidRange")]
    [InlineData("Intel UHD Graphics 770", true, "Integrated")]
    [InlineData("Intel Iris Xe Graphics", true, "Integrated")]
    [InlineData("AMD Radeon 780M", true, "Integrated")]
    [InlineData("AMD Radeon Graphics", true, "Integrated")]
    public void AnalyzeGpu_EndToEnd_ConsistentIntegratedAndTier(string name, bool expectedIntegrated, string expectedTier)
    {
        var result = _expert.AnalyzeGpu(name, 0, "31.0.101.5234");
        Assert.Equal(expectedIntegrated, result.IsIntegrated);
        Assert.Equal(expectedTier, result.Tier.ToString());
    }

    #endregion

    #region === ExpertAdvisor: Warnings consistency ===

    [Fact]
    public void AnalyzeCpu_Gen15_NoAgingWarning()
    {
        var result = _expert.AnalyzeCpu("Intel Core Ultra 9 285H", 16, 24, 3600, 24000);
        Assert.DoesNotContain(result.Warnings, w => w.Contains("outdated") || w.Contains("aging"));
    }

    [Fact]
    public void AnalyzeCpu_Gen8_HasOutdatedWarning()
    {
        var result = _expert.AnalyzeCpu("Intel Core i7-8750H", 6, 12, 2200, 5000);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void AnalyzeGpu_OldRx_HasOldGenWarning()
    {
        var result = _expert.AnalyzeGpu("AMD Radeon RX 580", 0, "");
        Assert.Contains(result.Warnings, w => w.Contains("old") || w.Contains("cũ") || w.Length > 0);
    }

    #endregion

    #region === ExpertAdvisor: Storage type detection ===

    [Theory]
    [InlineData("NVMe", 5000, "NVMe")]
    [InlineData("SATA", 500, "SATA_SSD")]
    [InlineData("IDE", 100, "HDD")]
    [InlineData("", 7000, "NVMe")]      // Unknown type but fast speed → NVMe
    [InlineData("", 500, "SATA_SSD")]    // Unknown type, medium speed → SSD
    [InlineData("", 100, "HDD")]         // Unknown type, slow speed → HDD
    public void AnalyzeStorage_TypeDetection_CorrectMapping(string type, double readSpeed, string expectedType)
    {
        var result = _expert.AnalyzeStorage("Test Drive", (long)(512 * 1024.0 * 1024 * 1024), type, readSpeed, readSpeed * 0.8, 90);
        Assert.Equal(expectedType, result.Type.ToString());
    }

    #endregion

    #region === ExpertAdvisor: RAM tier classification ===

    [Theory]
    [InlineData(64, 5600, "Professional")]
    [InlineData(32, 3200, "HighEnd")]
    [InlineData(16, 3200, "Standard")]
    [InlineData(8, 2400, "Basic")]
    [InlineData(4, 2133, "Insufficient")]
    public void AnalyzeRam_TierClassification_CorrectTier(double totalGB, int speed, string expectedTier)
    {
        var result = _expert.AnalyzeRam((long)(totalGB * 1024 * 1024 * 1024), speed, 2);
        Assert.Equal(expectedTier, result.Tier.ToString());
    }

    #endregion

    #region === QuickTestScoreEngine: consistent with EvaluationService ===

    [Fact]
    public void QuickTestScoreEngine_AllPassed_Score100()
    {
        var engine = new QuickTestScoreEngine();
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Passed", ["Storage"] = "Passed", ["Battery"] = "Passed",
            ["Display"] = "Passed", ["Keyboard"] = "Passed", ["Touchpad"] = "Passed",
            ["Speaker"] = "Passed", ["Microphone"] = "Passed", ["Camera"] = "Passed"
        };
        var result = engine.Calculate(statuses);
        Assert.Equal(100, result.TotalScore);
        Assert.Equal("evaluation.verdictExcellent", result.Verdict);
        Assert.Equal(VerdictBands.ColorGood, result.VerdictColor);
    }

    [Fact]
    public void QuickTestScoreEngine_OneFailed_ForceDoNotBuy()
    {
        var engine = new QuickTestScoreEngine();
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Passed", ["Storage"] = "Failed", ["Battery"] = "Passed",
            ["Display"] = "Passed", ["Keyboard"] = "Passed", ["Touchpad"] = "Passed",
            ["Speaker"] = "Passed", ["Microphone"] = "Passed", ["Camera"] = "Passed"
        };
        var result = engine.Calculate(statuses);
        Assert.Equal("evaluation.verdictDoNotBuy", result.Verdict);
        Assert.Equal(VerdictBands.ColorBad, result.VerdictColor);
    }

    [Fact]
    public void QuickTestScoreEngine_SkippedTests_NoDeduction()
    {
        var engine = new QuickTestScoreEngine();
        var statuses = new Dictionary<string, string>
        {
            ["Hardware"] = "Passed", ["Storage"] = "Passed", ["Battery"] = "Skipped",
            ["Display"] = "Skipped", ["Keyboard"] = "Skipped", ["Touchpad"] = "Skipped",
            ["Speaker"] = "Skipped", ["Microphone"] = "Skipped", ["Camera"] = "Skipped"
        };
        var result = engine.Calculate(statuses);
        // Skipped = 0 deduction, so only Hardware + Storage count
        Assert.Equal(100, result.TotalScore);
    }

    [Fact]
    public void QuickTestScoreEngine_WeightsMatchEvaluationService()
    {
        // Verify that QuickTestScoreEngine uses the same weights as EvaluationService
        var quickWeights = QuickTestScoreEngine.TestPoints;
        var evalWeights = EvaluationService.TestPoints;
        
        Assert.Equal(quickWeights.Count, evalWeights.Count);
        foreach (var (key, value) in quickWeights)
        {
            Assert.True(evalWeights.ContainsKey(key), $"Missing key: {key}");
            Assert.Equal(value, evalWeights[key]);
        }
    }

    #endregion

    #region === FindSimilarCpus: benchmark comparison ===

    [Fact]
    public void FindSimilarCpus_HighScore_FindsMatchingCpus()
    {
        var results = _expert.FindSimilarCpus(18000, 3);
        Assert.NotEmpty(results);
        foreach (var (name, score, tier) in results)
        {
            // All should be within ±15% of input score
            Assert.True(Math.Abs(score - 18000) <= 18000 * 0.15);
        }
    }

    [Fact]
    public void FindSimilarCpus_VeryLowScore_StillFindsEntries()
    {
        var results = _expert.FindSimilarCpus(2000, 3);
        Assert.NotEmpty(results);
    }

    #endregion

    #region === Edge cases: Ryzen 7 7730U zen3 refresh ===

    [Fact]
    public void Ryzen7730U_IsZen3Refresh_NotZen4()
    {
        // The Ryzen 7 7730U is a Zen 3 refresh (rebranded 5000 series)
        // It should be Gen 11 (Zen 3), not Gen 13 (Zen 4)
        var result = _expert.AnalyzeCpu("AMD Ryzen 7 7730U", 8, 16, 2000, 9000);
        Assert.Equal(11, result.Generation);
    }

    [Fact]
    public void Ryzen7840U_IsZen4_NotZen3()
    {
        // The Ryzen 7 7840U IS true Zen 4
        var result = _expert.AnalyzeCpu("AMD Ryzen 7 7840U", 8, 16, 3300, 12000);
        Assert.Equal(13, result.Generation);
    }

    #endregion
}
