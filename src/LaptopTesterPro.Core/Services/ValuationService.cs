using System;

namespace LaptopTesterPro.Core.Services;

public interface IValuationService
{
    ValuationResult EstimateValue(string cpuName, string gpuName, double ramGB, double storageGB, double batteryHealthPercent, string condition = "Good");
    List<UpgradeRecommendation> GetUpgradeRecommendations(double currentRamGB, double currentStorageGB, int freeRamSlots, bool canAddStorage);
    string FormatPrice(decimal minPrice, decimal maxPrice);
}

public class UpgradeRecommendation
{
    public string Component { get; set; } = ""; // RAM, Storage
    public string Suggestion { get; set; } = ""; // "Upgrade to 16GB"
    public decimal EstimatedCost { get; set; }
    public string RoiAnalysis { get; set; } = ""; // "Performance +30%"
    public string Priority { get; set; } = "Low"; // High, Medium, Low
}

public class ValuationResult
{
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public decimal AvgPrice => (MinPrice + MaxPrice) / 2;
    public string Currency { get; set; } = "VND";
    public string Details { get; set; } = "";

    /// <summary>
    /// Basic price formatting (used when ILocalizationService is not available).
    /// For localized formatting, use ValuationService.FormatPrice() instead.
    /// </summary>
    public string FormatPrice()
    {
        if (MinPrice >= 1_000_000)
            return $"{MinPrice/1_000_000:F1} - {MaxPrice/1_000_000:F1}M VND";
        return $"{MinPrice:N0} - {MaxPrice:N0} VND";
    }
}

public class ValuationService : IValuationService
{
    private readonly ILocalizationService? _localization;

    public ValuationService(ILocalizationService? localizationService = null)
    {
        _localization = localizationService;
    }

    private string L(string key) => _localization?.Get(key) ?? key;

    public string FormatPrice(decimal minPrice, decimal maxPrice)
    {
        if (minPrice >= 1_000_000)
            return string.Format(L("valuation.priceMillions"), minPrice / 1_000_000, maxPrice / 1_000_000);
        return string.Format(L("valuation.priceUnits"), minPrice, maxPrice);
    }
    public ValuationResult EstimateValue(string cpuName, string gpuName, double ramGB, double storageGB, double batteryHealthPercent, string condition = "Good")
    {
        decimal basePrice = 0;
        var details = "";
        var unit = L("valuation.detailUnit"); // "tr" or "M"
        
        // 1. CPU Valuation (Base)
        var cpuVal = GetCpuValue(cpuName);
        basePrice += cpuVal;
        details += $"- CPU ({cpuName}): +{cpuVal/1_000_000:F1}{unit}\n";
        
        // 2. GPU Valuation
        var gpuVal = GetGpuValue(gpuName);
        basePrice += gpuVal;
        if (gpuVal > 0) details += $"- GPU ({gpuName}): +{gpuVal/1_000_000:F1}{unit}\n";
        
        // 3. RAM Valuation (~100-120k/GB for DDR4/5 laptop)
        decimal ramVal = (decimal)ramGB * 100_000m;
        basePrice += ramVal;
        details += $"- RAM ({ramGB}GB): +{ramVal/1_000_000:F2}{unit}\n";
        
        // 4. Storage Valuation (~2.5k/GB for NVMe SSD - 2024-2025 pricing)
        decimal storageVal = (decimal)storageGB * 2_500m;
        basePrice += storageVal;
        details += $"- Storage ({storageGB:F0}GB): +{storageVal/1_000_000:F2}{unit}\n";
        
        // 5. Battery Penalty (skip unknown / unavailable readings such as -1%)
        if (batteryHealthPercent >= 0 && batteryHealthPercent < 80)
        {
            decimal penalty = 1_000_000m * (decimal)((80 - batteryHealthPercent) / 100.0);
            basePrice -= penalty;
            details += $"- {L("valuation.detailBattery")} ({batteryHealthPercent:F0}%): -{penalty/1_000_000:F2}{unit} ({L("valuation.detailBatteryWear")})\n";
        }

        // Market Range (+/- 10%)
        return new ValuationResult
        {
            MinPrice = Math.Round(basePrice * 0.9m / 100_000m) * 100_000m,
            MaxPrice = Math.Round(basePrice * 1.1m / 100_000m) * 100_000m,
            Details = details
        };
    }

    private decimal GetCpuValue(string cpuName)
    {
        var name = cpuName.ToLower();
        
        // Intel Core Ultra (Series 2 - 2024)
        if (name.Contains("ultra 9 2")) return 25_000_000m;
        if (name.Contains("ultra 7 2")) return 20_000_000m;
        if (name.Contains("ultra 5 2")) return 16_000_000m;

        // Intel Core Ultra (Series 1 - 2023)
        if (name.Contains("ultra 9")) return 18_000_000m;
        if (name.Contains("ultra 7")) return 15_000_000m;
        if (name.Contains("ultra 5")) return 12_000_000m;
        
        // Intel 14th Gen
        if (name.Contains("i9-14")) return 16_000_000m;
        if (name.Contains("i7-14")) return 13_000_000m;
        if (name.Contains("i5-14")) return 10_000_000m;
        if (name.Contains("i3-14")) return 6_500_000m;
        
        // Intel 13th Gen
        if (name.Contains("i9-13")) return 14_000_000m;
        if (name.Contains("i7-13")) return 11_000_000m;
        if (name.Contains("i5-13")) return 8_000_000m;
        if (name.Contains("i3-13")) return 5_000_000m;
        
        // Intel 12th Gen
        if (name.Contains("i9-12")) return 10_000_000m;
        if (name.Contains("i7-12")) return 8_000_000m;
        if (name.Contains("i5-12")) return 6_000_000m;
        if (name.Contains("i3-12")) return 4_000_000m;
        
        // Intel 11th Gen
        if (name.Contains("i9-11")) return 7_500_000m;
        if (name.Contains("i7-11")) return 6_000_000m;
        if (name.Contains("i5-11")) return 4_500_000m;
        if (name.Contains("i3-11")) return 3_000_000m;
        
        // Intel 10th Gen (common in used laptops)
        if (name.Contains("i9-10")) return 5_500_000m;
        if (name.Contains("i7-10")) return 4_000_000m;
        if (name.Contains("i5-10")) return 3_000_000m;
        if (name.Contains("i3-10")) return 2_000_000m;
        
        // AMD Ryzen AI 300 (2024) — check before generic Ryzen 9/7/5
        if (name.Contains("ryzen ai 9")) return 20_000_000m;
        if (name.Contains("ryzen ai 7")) return 15_000_000m;
        if (name.Contains("ryzen ai 5")) return 11_000_000m;

        // AMD Ryzen 9000
        if (name.Contains("ryzen 9 9")) return 25_000_000m;
        if (name.Contains("ryzen 7 9")) return 20_000_000m;
        if (name.Contains("ryzen 5 9")) return 16_000_000m;
        
        // AMD Ryzen 8000 (Zen 4 refresh)
        if (name.Contains("8945") || name.Contains("8845")) return 15_000_000m;
        if (name.Contains("8840") || name.Contains("8640")) return 11_000_000m;
        if (name.Contains("8540") || name.Contains("8440")) return 8_000_000m;
        
        // AMD Ryzen 7000 - True Zen 4
        if (name.Contains("7945") || name.Contains("7845") || name.Contains("7840")) return 12_000_000m;
        if (name.Contains("7745") || name.Contains("7640")) return 9_000_000m;
        if (name.Contains("7545") || name.Contains("7540")) return 7_000_000m;
        // Ryzen 7000 U-series Zen 3 refresh (7730U, 7530U = actually 5000 series)
        if (name.Contains("7730u") || name.Contains("7530u") || name.Contains("7520u")) return 5_000_000m;
        
        // AMD Ryzen 6000 (Zen 3+)
        if (name.Contains("6900") || name.Contains("6980")) return 8_000_000m;
        if (name.Contains("6800") || name.Contains("6850")) return 7_000_000m;
        if (name.Contains("6600") || name.Contains("6650")) return 5_000_000m;
        
        // AMD Ryzen 5000 (Zen 3)
        if (name.Contains("5900") || name.Contains("5980")) return 6_000_000m;
        if (name.Contains("5800") || name.Contains("5850")) return 5_000_000m;
        if (name.Contains("5600") || name.Contains("5650") || name.Contains("5500")) return 4_000_000m;
        
        // Apple Silicon — require "apple m*" so Intel "Core m3-8100Y" never matches Apple M3
        if (name.Contains("apple m4 max")) return 45_000_000m;
        if (name.Contains("apple m4 pro")) return 35_000_000m;
        if (name.Contains("apple m4")) return 25_000_000m;
        if (name.Contains("apple m3 max")) return 35_000_000m;
        if (name.Contains("apple m3 pro")) return 28_000_000m;
        if (name.Contains("apple m3")) return 20_000_000m;
        if (name.Contains("apple m2")) return 15_000_000m;
        if (name.Contains("apple m1")) return 10_000_000m;
        
        // Qualcomm Snapdragon X (2024)
        if (name.Contains("snapdragon x elite")) return 18_000_000m;
        if (name.Contains("snapdragon x plus")) return 14_000_000m;
        
        // Intel N-Series Budget (2023-2024)
        if (name.Contains("n305") || name.Contains("n200") || name.Contains("n100") || name.Contains("n97")) return 2_500_000m;
        
        // Intel 9th Gen (common in used laptops)
        if (name.Contains("i9-9")) return 3_500_000m;
        if (name.Contains("i7-9")) return 2_500_000m;
        if (name.Contains("i5-9")) return 2_000_000m;
        if (name.Contains("i3-9")) return 1_400_000m;
        
        // Intel 8th Gen (still in circulation)
        if (name.Contains("i7-8")) return 2_000_000m;
        if (name.Contains("i5-8")) return 1_500_000m;
        if (name.Contains("i3-8")) return 1_000_000m;
        if (name.Contains("core m3") || name.Contains("core m5") || name.Contains("core m7")) return 1_500_000m;
        
        // Intel Celeron / Pentium
        if (name.Contains("celeron") || name.Contains("pentium")) return 1_500_000m;

        // Fallback for older (7th gen & earlier) — strictly below 8th/9th gen prices
        if (name.Contains("i9")) return 2_500_000m;
        if (name.Contains("i7")) return 1_800_000m;
        if (name.Contains("i5")) return 1_300_000m;
        if (name.Contains("i3")) return 900_000m;
        
        return 1_000_000m;
    }

    private decimal GetGpuValue(string gpuName)
    {
        var name = gpuName.ToLower();
        
        // NVIDIA RTX 50 Series (2025)
        if (name.Contains("rtx 5090")) return 35_000_000m;
        if (name.Contains("rtx 5080")) return 25_000_000m;
        if (name.Contains("rtx 5070")) return 16_000_000m;
        if (name.Contains("rtx 5060")) return 10_000_000m;
        if (name.Contains("rtx 5050")) return 7_000_000m;
        
        // NVIDIA RTX 40 Series
        if (name.Contains("rtx 4090")) return 25_000_000m;
        if (name.Contains("rtx 4080")) return 18_000_000m;
        if (name.Contains("rtx 4070")) return 12_000_000m;
        if (name.Contains("rtx 4060")) return 8_000_000m;
        if (name.Contains("rtx 4050")) return 5_000_000m;
        
        // NVIDIA RTX 30 Series
        if (name.Contains("rtx 3090")) return 12_000_000m;
        if (name.Contains("rtx 3080")) return 10_000_000m;
        if (name.Contains("rtx 3070")) return 7_000_000m;
        if (name.Contains("rtx 3060")) return 5_000_000m;
        if (name.Contains("rtx 3050")) return 3_000_000m;
        
        // Older NVIDIA
        if (name.Contains("rtx 2080")) return 4_000_000m;
        if (name.Contains("rtx 2070")) return 3_500_000m;
        if (name.Contains("rtx 2060")) return 3_000_000m;
        if (name.Contains("gtx 1660")) return 2_500_000m;
        if (name.Contains("gtx 1650")) return 2_000_000m;
        if (name.Contains("gtx 1080") || name.Contains("gtx 1070")) return 1_800_000m;
        if (name.Contains("gtx 1050") || name.Contains("gtx 1060")) return 1_500_000m;
        if (name.Contains("mx")) return 500_000m;
        
        // AMD Radeon RX 7000 Series
        if (name.Contains("rx 7900")) return 15_000_000m;
        if (name.Contains("rx 7800") || name.Contains("rx 7700")) return 10_000_000m;
        if (name.Contains("rx 7600")) return 6_000_000m;
        
        // AMD Radeon RX 6000 Series
        if (name.Contains("rx 6900") || name.Contains("rx 6950")) return 8_000_000m;
        if (name.Contains("rx 6800")) return 6_000_000m;
        if (name.Contains("rx 6700")) return 4_500_000m;
        if (name.Contains("rx 6600") || name.Contains("rx 6650")) return 3_500_000m;
        if (name.Contains("rx 6500") || name.Contains("rx 6400")) return 2_000_000m;
        
        // AMD Radeon RX 9000 Series
        if (name.Contains("rx 9070")) return 12_000_000m;
        
        // Intel Arc Discrete
        if (name.Contains("arc a770") || name.Contains("arc a750")) return 4_000_000m;
        if (name.Contains("arc a580") || name.Contains("arc a380")) return 2_500_000m;
        if (name.Contains("arc a3")) return 1_500_000m; // Mobile Arc
        
        return 0; // Integrated or very old
    }
    
    public List<UpgradeRecommendation> GetUpgradeRecommendations(double currentRamGB, double currentStorageGB, int freeRamSlots, bool canAddStorage)
    {
        var recommendations = new List<UpgradeRecommendation>();

        // 1. RAM Upgrade Logic
        if (currentRamGB < 8)
        {
            // Critical
            recommendations.Add(new UpgradeRecommendation
            {
                Component = "RAM",
                Suggestion = L("valuation.ram.upgradeTo8"),
                EstimatedCost = 350_000, // ~4GB stick
                RoiAnalysis = L("valuation.ram.roiLow"),
                Priority = "High"
            });
        }
        else if (currentRamGB < 16 && freeRamSlots > 0)
        {
            // Recommended
            recommendations.Add(new UpgradeRecommendation
            {
                Component = "RAM",
                Suggestion = L("valuation.ram.addDualChannel"),
                EstimatedCost = 750_000, 
                RoiAnalysis = L("valuation.ram.roiMid"),
                Priority = "Medium"
            });
        }

        // 2. Storage Upgrade Logic
        if (currentStorageGB < 256)
        {
             recommendations.Add(new UpgradeRecommendation
            {
                Component = "SSD",
                Suggestion = L("valuation.ssd.upgradeTo512"),
                EstimatedCost = 900_000,
                RoiAnalysis = L("valuation.ssd.roiUpgrade"),
                Priority = "High"
            });
        }
        else if (currentStorageGB < 512 && canAddStorage)
        {
             recommendations.Add(new UpgradeRecommendation
            {
                Component = "SSD",
                Suggestion = L("valuation.ssd.addStorage"),
                EstimatedCost = 850_000,
                RoiAnalysis = L("valuation.ssd.roiAdd"),
                Priority = "Low"
            });
        }

        return recommendations;
    }
}
