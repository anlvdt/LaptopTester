namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Unified Advisor Service - Kết hợp Reference Database + Expert Rules + AI
/// Cung cấp đánh giá nhất quán từ nhiều nguồn
/// </summary>
public interface IUnifiedAdvisorService
{
                            UnifiedBottleneckAssessment AssessBottleneck(string cpuName, string gpuName, double ramGB = 0, string storageType = "", bool hasNpu = false);
    List<UnifiedUpgradeRecommendation> GetSmartUpgrades(double currentRamGB, double currentStorageGB, int freeRamSlots, bool canAddStorage);
    ValuationResult? EstimateSystemValue(string cpuName, string gpuName, double ramGB, double storageGB, double batteryHealthPercent);
    string GetAllSources();
}

public class UnifiedAdvisorService : IUnifiedAdvisorService
{
    private readonly IHardwareReferenceDatabase _refDb;
    private readonly IValuationService? _valuationService;
    private readonly ILocalizationService? _localization;

    public UnifiedAdvisorService(IHardwareReferenceDatabase refDb, IValuationService? valuationService = null, ILocalizationService? localizationService = null)
    {
        _refDb = refDb;
        _valuationService = valuationService;
        _localization = localizationService;
    }

    private string L(string key) => _localization?.Get(key) ?? key;

    public ValuationResult? EstimateSystemValue(string cpuName, string gpuName, double ramGB, double storageGB, double batteryHealthPercent)
    {
        if (_valuationService == null) return null;
        return _valuationService.EstimateValue(cpuName, gpuName, ramGB, storageGB, batteryHealthPercent);
    }

    public UnifiedBottleneckAssessment AssessBottleneck(string cpuName, string gpuName, double ramGB = 0, string storageType = "", bool hasNpu = false)
    {
        var cpuRef = _refDb.GetCpuReference(cpuName);
        var gpuRef = _refDb.GetGpuReference(gpuName);
        
        var assessment = new UnifiedBottleneckAssessment
        {
            CpuName = cpuName,
            GpuName = gpuName,
            CpuTier = cpuRef?.Tier ?? "Unknown",
            GpuTier = gpuRef?.Tier ?? "Unknown",
            HasBottleneck = false,
            HasNpu = hasNpu
        };

        // Tier Levels: Entry(1) -> Mid(2) -> High(3) -> Flagship(4)
        int GetTierLevel(string t) => t.ToLower() switch
        {
            var s when s.Contains("flagship") => 4,
            var s when s.Contains("high") => 3,
            var s when s.Contains("mid") => 2,
            var s when s.Contains("entry") || s.Contains("low") => 1,
            _ => 0
        };

        int cpuLevel = cpuRef != null ? GetTierLevel(cpuRef.Tier) : 0;
        int gpuLevel = gpuRef != null ? GetTierLevel(gpuRef.Tier) : 0;
        
        var analysisLines = new List<string>();
        
        // === 1. CPU-GPU Bottleneck ===
        if (cpuRef == null || gpuRef == null)
        {
            assessment.Analysis = $"○ CPU-GPU: {cpuName} + {gpuName} ({L("advisor.noComparisonData")})";
            analysisLines.Add(assessment.Analysis);
        }
        else if (gpuRef.VramGB == 0 || gpuRef.Tier.Contains("Integrated"))
        {
            assessment.Analysis = $"✓ CPU-GPU: {L("advisor.balanced")} ({L("advisor.integratedGpuPaired")})";
            analysisLines.Add(assessment.Analysis);
        }
        else
        {
            int diff = cpuLevel - gpuLevel;
            if (diff >= 2)
            {
                assessment.HasBottleneck = true;
                assessment.Warning = L("advisor.gpuBottleneck");
                assessment.Analysis = string.Format(L("advisor.gpuBottleneckDetail"), cpuRef.Tier, gpuRef.Tier);
                assessment.BottleneckPercentage = 20 * diff;
            }
            else if (diff <= -2)
            {
                assessment.HasBottleneck = true;
                assessment.Warning = L("advisor.cpuBottleneck");
                assessment.Analysis = string.Format(L("advisor.cpuBottleneckDetail"), cpuRef.Tier, gpuRef.Tier);
                assessment.BottleneckPercentage = 20 * Math.Abs(diff);
            }
            else
            {
                assessment.Analysis = string.Format(L("advisor.wellBalanced"), cpuRef.Tier, gpuRef.Tier);
            }
            analysisLines.Add(assessment.Analysis);
        }
        
        // === 2. RAM Bottleneck ===
        if (ramGB > 0)
        {
            if (ramGB <= 8 && cpuLevel >= 3) // High/Flagship CPU với 8GB RAM
            {
                assessment.HasRamBottleneck = true;
                assessment.HasBottleneck = true;
                assessment.RamAnalysis = string.Format(L("advisor.ramTooLowForCpu"), ramGB, cpuRef?.Tier ?? L("advisor.powerful"));
            }
            else if (ramGB <= 8 && gpuLevel >= 3) // High/Flagship GPU với 8GB RAM
            {
                assessment.HasRamBottleneck = true;
                assessment.HasBottleneck = true;
                assessment.RamAnalysis = string.Format(L("advisor.ramTooLowForGpu"), ramGB, gpuRef?.Tier ?? L("advisor.powerful"));
            }
            else if (ramGB <= 16 && cpuLevel >= 4) // Flagship CPU với 16GB RAM
            {
                assessment.RamAnalysis = string.Format(L("advisor.ramSufficientButUpgrade"), ramGB);
            }
            else
            {
                assessment.RamAnalysis = string.Format(L("advisor.ramAdequate"), ramGB);
            }
            analysisLines.Add(assessment.RamAnalysis);
        }
        
        // === 3. Storage Bottleneck ===
        if (!string.IsNullOrEmpty(storageType))
        {
            var storageTypeLower = storageType.ToLower();
            if (storageTypeLower.Contains("hdd") && cpuLevel >= 2) // Mid+ CPU với HDD
            {
                assessment.HasStorageBottleneck = true;
                assessment.HasBottleneck = true;
                assessment.StorageAnalysis = L("advisor.storageHddSlow");
            }
            else if (storageTypeLower.Contains("sata") && storageTypeLower.Contains("ssd") && cpuLevel >= 4) // Flagship CPU với SATA SSD
            {
                assessment.StorageAnalysis = L("advisor.storageSataOk");
            }
            else if (storageTypeLower.Contains("nvme"))
            {
                assessment.StorageAnalysis = L("advisor.storageNvmeOptimal");
            }
            else if (storageTypeLower.Contains("emmc"))
            {
                assessment.HasStorageBottleneck = true;
                assessment.HasBottleneck = true;
                assessment.StorageAnalysis = L("advisor.storageEmmcSlow");
            }
            else
            {
                assessment.StorageAnalysis = $"✓ {L("advisor.storageLabel")}: {storageType}";
            }
            analysisLines.Add(assessment.StorageAnalysis);
        }
        
        // === 4. NPU Info ===
        if (hasNpu)
        {
            assessment.NpuInfo = L("advisor.npuAvailable");
            analysisLines.Add(assessment.NpuInfo);
        }
        else
        {
            // Check if CPU might have NPU based on name
            var cpuLower = cpuName.ToLower();
            if (cpuLower.Contains("core ultra") || cpuLower.Contains("snapdragon") || cpuLower.Contains("ryzen ai"))
            {
                assessment.HasNpu = true;
                assessment.NpuInfo = L("advisor.npuDetected");
                analysisLines.Add(assessment.NpuInfo);
            }
            else
            {
                assessment.NpuInfo = L("advisor.npuNotAvailable");
                analysisLines.Add(assessment.NpuInfo);
            }
        }
        
        // Combine all analysis
        assessment.FullAnalysis = string.Join("\n", analysisLines);

        return assessment;
    }

    public List<UnifiedUpgradeRecommendation> GetSmartUpgrades(double currentRamGB, double currentStorageGB, int freeRamSlots, bool canAddStorage)
    {
        var recommendations = new List<UnifiedUpgradeRecommendation>();
        
        if (_valuationService == null) return recommendations;
        
        var rawRecommendations = _valuationService.GetUpgradeRecommendations(currentRamGB, currentStorageGB, freeRamSlots, canAddStorage);
        
        foreach (var r in rawRecommendations)
        {
            recommendations.Add(new UnifiedUpgradeRecommendation
            {
                Component = r.Component,
                Suggestion = r.Suggestion,
                EstimatedCost = r.EstimatedCost,
                RoiAnalysis = r.RoiAnalysis,
                Priority = r.Priority,
                FormatCost = r.EstimatedCost >= 1000000 
                    ? string.Format(L("advisor.costMillions"), r.EstimatedCost/1000000)
                    : string.Format(L("advisor.costThousands"), r.EstimatedCost/1000)
            });
        }
        
        return recommendations;
    }

    public string GetAllSources()
    {
        return _refDb.GetAllSources();
    }
}

#region === UNIFIED ASSESSMENT MODELS ===

public class UnifiedBottleneckAssessment
{
    public string CpuName { get; set; } = "";
    public string GpuName { get; set; } = "";
    public string CpuTier { get; set; } = "";
    public string GpuTier { get; set; } = "";
    public bool HasBottleneck { get; set; }
    public string Warning { get; set; } = "";
    public string Analysis { get; set; } = "";
    public int BottleneckPercentage { get; set; }
    
    // Extended bottleneck analysis
    public bool HasRamBottleneck { get; set; }
    public string RamAnalysis { get; set; } = "";
    public bool HasStorageBottleneck { get; set; }
    public string StorageAnalysis { get; set; } = "";
    public bool HasNpu { get; set; }
    public string NpuInfo { get; set; } = "";
    
    // Combined analysis for display
    public string FullAnalysis { get; set; } = "";
}

public class UnifiedUpgradeRecommendation
{
    public string Component { get; set; } = "";
    public string Suggestion { get; set; } = ""; 
    public decimal EstimatedCost { get; set; }
    public string FormatCost { get; set; } = "";
    public string RoiAnalysis { get; set; } = ""; 
    public string Priority { get; set; } = "Low";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(FormatCost)
            ? $"{Component}: {Suggestion}"
            : $"{Component}: {Suggestion} ({FormatCost})";
}

#endregion
