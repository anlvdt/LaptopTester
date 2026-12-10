namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Expert Advisor Service - Analyzes hardware and provides expert recommendations
/// Updated for 2026 market conditions with benchmark reference database
/// </summary>
public partial class ExpertAdvisorService : IExpertAdvisorService
{
    private readonly ILocalizationService _l;

    public ExpertAdvisorService(ILocalizationService localization)
    {
        _l = localization;
    }

    #region CPU Benchmark Reference Database (Cinebench R23 Multi-Core scores - 2026 data)
    private static readonly Dictionary<string, (int Score, CpuTier Tier, string Category)> CpuBenchmarkDb = new(StringComparer.OrdinalIgnoreCase)
    {
        // Intel Core Ultra Series 2 (Lunar Lake, Arrow Lake) - 2024-2025
        ["Core Ultra 9 285H"] = (24000, CpuTier.Flagship, "Intel Ultra 2"),
        ["Core Ultra 9 285HX"] = (28000, CpuTier.Flagship, "Intel Ultra 2"),
        ["Core Ultra 7 265H"] = (18500, CpuTier.HighEnd, "Intel Ultra 2"),
        ["Core Ultra 7 265HX"] = (22000, CpuTier.HighEnd, "Intel Ultra 2"),
        ["Core Ultra 7 258V"] = (12000, CpuTier.HighEnd, "Intel Ultra 2 (Lunar Lake)"),
        ["Core Ultra 7 256V"] = (11500, CpuTier.HighEnd, "Intel Ultra 2 (Lunar Lake)"),
        ["Core Ultra 5 235H"] = (15000, CpuTier.MidRange, "Intel Ultra 2"),
        ["Core Ultra 5 226V"] = (9500, CpuTier.MidRange, "Intel Ultra 2 (Lunar Lake)"),
        ["Core Ultra 5 225U"] = (9500, CpuTier.MidRange, "Intel Ultra 2"),
        
        // Intel Core Ultra Series 1 (Meteor Lake) - 2023-2024
        ["Core Ultra 9 185H"] = (17500, CpuTier.Flagship, "Intel Ultra 1"),
        ["Core Ultra 7 155H"] = (14500, CpuTier.HighEnd, "Intel Ultra 1"),
        ["Core Ultra 7 155U"] = (10000, CpuTier.HighEnd, "Intel Ultra 1"),
        ["Core Ultra 5 125H"] = (12000, CpuTier.MidRange, "Intel Ultra 1"),
        ["Core Ultra 5 125U"] = (8500, CpuTier.MidRange, "Intel Ultra 1"),
        
        // Intel 14th Gen (Raptor Lake Refresh) - 2023-2024
        ["Core i9-14900HX"] = (26000, CpuTier.Flagship, "Intel 14th Gen"),
        ["Core i9-14900H"] = (20000, CpuTier.Flagship, "Intel 14th Gen"),
        ["Core i7-14700HX"] = (22000, CpuTier.HighEnd, "Intel 14th Gen"),
        ["Core i7-14650HX"] = (19000, CpuTier.HighEnd, "Intel 14th Gen"),
        ["Core i5-14500HX"] = (16000, CpuTier.MidRange, "Intel 14th Gen"),
        ["Core i5-14450HX"] = (14000, CpuTier.MidRange, "Intel 14th Gen"),
        ["Core i7-1365U"] = (9500, CpuTier.HighEnd, "Intel 14th Gen U"),
        ["Core i5-1345U"] = (8200, CpuTier.MidRange, "Intel 14th Gen U"),
        ["Core i3-1315U"] = (5500, CpuTier.Budget, "Intel 14th Gen U"),
        
        // Intel 13th Gen - 2022-2023
        ["Core i9-13980HX"] = (25000, CpuTier.Flagship, "Intel 13th Gen"),
        ["Core i9-13900HX"] = (24000, CpuTier.Flagship, "Intel 13th Gen"),
        ["Core i9-13900H"] = (18000, CpuTier.Flagship, "Intel 13th Gen"),
        ["Core i7-13700HX"] = (20000, CpuTier.HighEnd, "Intel 13th Gen"),
        ["Core i7-13700H"] = (15000, CpuTier.HighEnd, "Intel 13th Gen"),
        ["Core i5-13500H"] = (12000, CpuTier.MidRange, "Intel 13th Gen"),
        ["Core i5-1340P"] = (10000, CpuTier.MidRange, "Intel 13th Gen P"),
        ["Core i7-1360P"] = (11000, CpuTier.HighEnd, "Intel 13th Gen P"),
        ["Core i5-1335U"] = (7500, CpuTier.MidRange, "Intel 13th Gen U"),
        
        // Intel 12th Gen - 2022
        ["Core i9-12900HX"] = (20000, CpuTier.Flagship, "Intel 12th Gen"),
        ["Core i7-12700H"] = (14000, CpuTier.HighEnd, "Intel 12th Gen"),
        ["Core i5-12500H"] = (11000, CpuTier.MidRange, "Intel 12th Gen"),
        ["Core i5-1240P"] = (9500, CpuTier.MidRange, "Intel 12th Gen P"),
        ["Core i5-1235U"] = (7000, CpuTier.MidRange, "Intel 12th Gen U"),
        
        // AMD Ryzen AI 300 Series (Strix Point - Zen 5) - 2024+
        ["Ryzen AI 9 HX 370"] = (23000, CpuTier.Flagship, "AMD Ryzen AI 300"),
        ["Ryzen AI 9 HX 375"] = (24000, CpuTier.Flagship, "AMD Ryzen AI 300"),
        ["Ryzen AI 9 365"] = (20000, CpuTier.HighEnd, "AMD Ryzen AI 300"),
        ["Ryzen AI 7 350"] = (16000, CpuTier.HighEnd, "AMD Ryzen AI 300"),
        
        // AMD Ryzen 8000 Series (Hawk Point) - 2024
        ["Ryzen 9 8945HS"] = (21000, CpuTier.Flagship, "AMD Ryzen 8000"),
        ["Ryzen 7 8845HS"] = (17500, CpuTier.HighEnd, "AMD Ryzen 8000"),
        ["Ryzen 7 8840HS"] = (16000, CpuTier.HighEnd, "AMD Ryzen 8000"),
        ["Ryzen 7 8840U"] = (12000, CpuTier.HighEnd, "AMD Ryzen 8000"),
        ["Ryzen 5 8640HS"] = (13000, CpuTier.MidRange, "AMD Ryzen 8000"),
        ["Ryzen 5 8540U"] = (9000, CpuTier.MidRange, "AMD Ryzen 8000"),
        
        // AMD Ryzen 7000 Series (Phoenix, Dragon Range) - 2023
        ["Ryzen 9 7945HX"] = (28000, CpuTier.Flagship, "AMD Ryzen 7000 HX"),
        ["Ryzen 9 7945HX3D"] = (29000, CpuTier.Flagship, "AMD Ryzen 7000 HX"),
        ["Ryzen 9 7845HX"] = (22000, CpuTier.Flagship, "AMD Ryzen 7000 HX"),
        ["Ryzen 7 7840HS"] = (16000, CpuTier.HighEnd, "AMD Ryzen 7000"),
        ["Ryzen 7 7840U"] = (12000, CpuTier.HighEnd, "AMD Ryzen 7000"),
        ["Ryzen 5 7640HS"] = (12500, CpuTier.MidRange, "AMD Ryzen 7000"),
        ["Ryzen 5 7640U"] = (10000, CpuTier.MidRange, "AMD Ryzen 7000"),
        ["Ryzen 7 7730U"] = (9000, CpuTier.MidRange, "AMD Ryzen 7000 (Zen3)"),
        ["Ryzen 5 7530U"] = (7500, CpuTier.MidRange, "AMD Ryzen 7000 (Zen3)"),
        
        // AMD Ryzen 6000 Series - 2022
        ["Ryzen 9 6900HX"] = (14000, CpuTier.Flagship, "AMD Ryzen 6000"),
        ["Ryzen 7 6800H"] = (12500, CpuTier.HighEnd, "AMD Ryzen 6000"),
        ["Ryzen 5 6600H"] = (9500, CpuTier.MidRange, "AMD Ryzen 6000"),
        
        // Apple Silicon - M-series (cross-platform reference)
        ["Apple M4 Max"] = (26000, CpuTier.Flagship, "Apple Silicon"),
        ["Apple M4 Pro"] = (18000, CpuTier.HighEnd, "Apple Silicon"),
        ["Apple M4"] = (12000, CpuTier.MidRange, "Apple Silicon"),
        ["Apple M3 Max"] = (22000, CpuTier.Flagship, "Apple Silicon"),
        ["Apple M3 Pro"] = (14500, CpuTier.HighEnd, "Apple Silicon"),
        ["Apple M3"] = (10000, CpuTier.MidRange, "Apple Silicon"),
        ["Apple M2 Pro"] = (12500, CpuTier.HighEnd, "Apple Silicon"),
        ["Apple M2"] = (8500, CpuTier.MidRange, "Apple Silicon"),
        ["Apple M1 Pro"] = (12000, CpuTier.HighEnd, "Apple Silicon"),
        ["Apple M1"] = (7500, CpuTier.MidRange, "Apple Silicon"),
        
        // Qualcomm Snapdragon X - 2024+
        ["Snapdragon X Elite X1E-84-100"] = (14500, CpuTier.HighEnd, "Snapdragon X"),
        ["Snapdragon X Elite X1E-80-100"] = (13000, CpuTier.HighEnd, "Snapdragon X"),
        ["Snapdragon X Plus X1P-64-100"] = (10500, CpuTier.MidRange, "Snapdragon X"),
        ["Snapdragon X Plus X1P-42-100"] = (8000, CpuTier.MidRange, "Snapdragon X"),
        
        // Budget/Entry-level CPUs
        ["Intel N100"] = (2500, CpuTier.LowEnd, "Intel Alder Lake-N"),
        ["Intel N200"] = (3000, CpuTier.LowEnd, "Intel Alder Lake-N"),
        ["Intel N97"] = (2300, CpuTier.LowEnd, "Intel Alder Lake-N"),
        ["Celeron N5100"] = (1800, CpuTier.LowEnd, "Intel Jasper Lake"),
        ["Pentium Silver N6000"] = (2000, CpuTier.LowEnd, "Intel Jasper Lake"),
    };
    
    /// <summary>
    /// Tìm CPU trong database dựa trên tên. Trả về null nếu không tìm thấy.
    /// </summary>
    // Cache sorted keys (longest first) for deterministic matching
    private static readonly List<string> CpuBenchmarkKeysSorted = CpuBenchmarkDb.Keys
        .OrderByDescending(k => k.Length)
        .ToList();

    public (int Score, CpuTier Tier, string Category)? LookupCpuFromDatabase(string cpuName)
    {
        // Try match with longest key first to avoid prefix collisions
        // e.g., "i5-1345U" matches before "i5-13"
        foreach (var key in CpuBenchmarkKeysSorted)
        {
            if (cpuName.Contains(key, StringComparison.OrdinalIgnoreCase))
            {
                return CpuBenchmarkDb[key];
            }
        }
        return null;
    }
    
    /// <summary>
    /// Tìm các CPU tương đương (trong khoảng ±15% hiệu năng)
    /// </summary>
    public List<(string Name, int Score, CpuTier Tier)> FindSimilarCpus(int benchmarkScore, int maxResults = 3)
    {
        var results = CpuBenchmarkDb
            .Where(kvp => Math.Abs(kvp.Value.Score - benchmarkScore) <= benchmarkScore * 0.15)
            .OrderBy(kvp => Math.Abs(kvp.Value.Score - benchmarkScore))
            .Take(maxResults)
            .Select(kvp => (kvp.Key, kvp.Value.Score, kvp.Value.Tier))
            .ToList();
        return results;
    }
    
    /// <summary>
    /// Lấy thông tin so sánh benchmark dạng text
    /// </summary>
    public string GetBenchmarkComparison(string cpuName, int benchmarkScore)
    {
        var dbLookup = LookupCpuFromDatabase(cpuName);
        if (dbLookup.HasValue)
        {
            var diff = benchmarkScore - dbLookup.Value.Score;
            var diffPercent = dbLookup.Value.Score > 0 ? (diff * 100 / dbLookup.Value.Score) : 0;
            if (Math.Abs(diffPercent) <= 5)
                return _l.Get("advisor.benchmark.matches");
            else if (diff > 0)
                return string.Format(_l.Get("advisor.benchmark.above"), diffPercent);
            else
                return string.Format(_l.Get("advisor.benchmark.below"), Math.Abs(diffPercent));
        }
        
        // Tìm CPU tương đương
        var similar = FindSimilarCpus(benchmarkScore, 3);
        if (similar.Any())
        {
            var names = string.Join(", ", similar.Select(s => s.Name.Split(' ').Last()));
            return string.Format(_l.Get("advisor.benchmark.similar"), names);
        }
        
        return "";
    }
    #endregion

    #region CPU Analysis
    public CpuAssessment AnalyzeCpu(string cpuName, int cores, int threads, double clockSpeedMhz, int benchmarkScore)
    {
        var generation = DetectCpuGeneration(cpuName);
        var tier = DetermineCpuTier(cpuName, cores, benchmarkScore, generation);
        var useCases = GetCpuUseCases(tier);
        var warnings = GetCpuWarnings(cpuName, generation, clockSpeedMhz);
        var recommendation = GetCpuRecommendation(tier, generation);
        var marketValue = EstimateCpuMarketValue(generation);

        // 2026 standards: Gen 12+ is current, Gen 10-11 is acceptable, below is outdated
        var shouldUpgrade = generation < 10 || tier == CpuTier.LowEnd;

        return new CpuAssessment(
            CpuName: cpuName,
            Generation: generation,
            Tier: tier,
            PerformanceRating: CalculateCpuRating(benchmarkScore),
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            EstimatedMarketValue: marketValue,
            IsGoodForGaming: tier >= CpuTier.MidRange && cores >= 4,
            IsGoodForWork: tier >= CpuTier.Budget && cores >= 2,
            IsGoodForCreative: tier >= CpuTier.HighEnd && threads >= 8,
            ShouldUpgrade: shouldUpgrade
        );
    }

    private int DetectCpuGeneration(string cpuName)
    {
        var name = cpuName.ToLower();
        
        // Intel Core Ultra Series 2 (Lunar Lake, Arrow Lake) - 2024+
        // Bao gồm cả 225U, 226V, 258V, 265H, 285H, 288V
        if (name.Contains("core ultra 9 2") || name.Contains("core ultra 7 2") || name.Contains("core ultra 5 2") ||
            name.Contains("ultra 9 2") || name.Contains("ultra 7 2") || name.Contains("ultra 5 2") ||
            name.Contains("225u") || name.Contains("226v") || name.Contains("228v") ||
            name.Contains("238v") || name.Contains("256v") || name.Contains("258v") ||
            name.Contains("265h") || name.Contains("268v") || name.Contains("285h") || name.Contains("288v"))
            return 15;
        
        // Intel Core Ultra Series 1 (Meteor Lake) - 2023+
        // Bao gồm 125H, 125U, 155H, 155U, 185H
        if (name.Contains("core ultra") || name.Contains("ultra 9 1") || name.Contains("ultra 7 1") || name.Contains("ultra 5 1") ||
            name.Contains("125h") || name.Contains("125u") || name.Contains("155h") || name.Contains("155u") || name.Contains("185h"))
            return 14;
        
        // Intel 14th Gen (Raptor Lake Refresh)
        if (name.Contains("i9-14") || name.Contains("i7-14") || name.Contains("i5-14") || name.Contains("i3-14")) return 14;
        if (name.Contains("-14") && (name.Contains("i3") || name.Contains("i5") || name.Contains("i7") || name.Contains("i9"))) return 14;
        
        // Intel 13th Gen (Raptor Lake)
        if (name.Contains("i9-13") || name.Contains("i7-13") || name.Contains("i5-13") || name.Contains("i3-13")) return 13;
        if (name.Contains("-13") && (name.Contains("i3") || name.Contains("i5") || name.Contains("i7") || name.Contains("i9"))) return 13;
        
        // Intel 12th Gen (Alder Lake)
        if (name.Contains("i9-12") || name.Contains("i7-12") || name.Contains("i5-12") || name.Contains("i3-12")) return 12;
        if (name.Contains("-12") && (name.Contains("i3") || name.Contains("i5") || name.Contains("i7") || name.Contains("i9"))) return 12;
        
        // Intel 11th Gen
        if (name.Contains("i9-11") || name.Contains("i7-11") || name.Contains("i5-11") || name.Contains("i3-11")) return 11;
        
        // Intel 10th Gen
        if (name.Contains("i9-10") || name.Contains("i7-10") || name.Contains("i5-10") || name.Contains("i3-10")) return 10;
        
        // AMD Ryzen 9000 Series (Zen 5) - 2024+
        if (name.Contains("ryzen 9 9") || name.Contains("ryzen 7 9") || name.Contains("ryzen 5 9")) return 15;
        
        // AMD Ryzen 8000 Series (Zen 4 refresh) - 2024
        if (name.Contains("ryzen 9 8") || name.Contains("ryzen 7 8") || name.Contains("ryzen 5 8") ||
            name.Contains("ryzen ai 9") || name.Contains("ryzen ai 7") || name.Contains("ryzen ai 5")) return 14;
        
        // AMD Ryzen 7000 Series - IMPORTANT: U-series has mixed architectures
        // True Zen 4: 7840U, 7640U, 7x45HX, 7x40HS (2023)
        // Zen 3 refresh: 7730U, 7530U, 7520U, 7320U (rebranded 5000 series) - should be Gen 11
        if (name.Contains("7840u") || name.Contains("7640u") || 
            name.Contains("7945hx") || name.Contains("7845hx") || name.Contains("7745hx") || name.Contains("7645hx") ||
            name.Contains("7840hs") || name.Contains("7640hs"))
            return 13; // True Zen 4
        if (name.Contains("7730u") || name.Contains("7530u") || name.Contains("7520u") || name.Contains("7320u"))
            return 11; // Zen 3 refresh (same as Ryzen 5000)
        
        // Other Ryzen 7000 Series (Zen 4 desktop) - 2022-2023
        if (name.Contains("ryzen 9 7") || name.Contains("ryzen 7 7") || name.Contains("ryzen 5 7") || name.Contains("ryzen 3 7")) return 13;
        
        // AMD Ryzen 6000 Series (Zen 3+) - 2022
        if (name.Contains("ryzen 9 6") || name.Contains("ryzen 7 6") || name.Contains("ryzen 5 6")) return 12;
        
        // AMD Ryzen 5000 Series (Zen 3) - 2020-2021
        if (name.Contains("ryzen 9 5") || name.Contains("ryzen 7 5") || name.Contains("ryzen 5 5") || name.Contains("ryzen 3 5")) return 11;
        
        // AMD Ryzen 4000 Series (Zen 2) - 2020
        if (name.Contains("ryzen 9 4") || name.Contains("ryzen 7 4") || name.Contains("ryzen 5 4") || name.Contains("ryzen 3 4")) return 10;
        
        // AMD Ryzen 3000 Series (Zen 2) - 2019
        if (name.Contains("ryzen 9 3") || name.Contains("ryzen 7 3") || name.Contains("ryzen 5 3") || name.Contains("ryzen 3 3")) return 9;
        
        // Older Intel
        if (name.Contains("i7-9") || name.Contains("i5-9") || name.Contains("i3-9")) return 9;
        if (name.Contains("i7-8") || name.Contains("i5-8") || name.Contains("i3-8")) return 8;
        if (name.Contains("i7-7") || name.Contains("i5-7") || name.Contains("i3-7")) return 7;
        if (name.Contains("i7-6") || name.Contains("i5-6") || name.Contains("i3-6")) return 6;
        
        // Qualcomm Snapdragon X - 2024+
        if (name.Contains("snapdragon") && name.Contains("x")) return 14;
        
        // Apple Silicon
        if (name.Contains("apple m4")) return 15;
        if (name.Contains("apple m3")) return 14;
        if (name.Contains("apple m2")) return 13;
        if (name.Contains("apple m1")) return 12;
        
        return 5;
    }

    private CpuTier DetermineCpuTier(string cpuName, int cores, int benchmarkScore, int generation = -1)
    {
        // 1. Thử lookup từ database trước (chính xác nhất)
        var dbLookup = LookupCpuFromDatabase(cpuName);
        if (dbLookup.HasValue)
        {
            return dbLookup.Value.Tier;
        }
        
        var name = cpuName.ToLower();
        if (generation < 0)
            generation = DetectCpuGeneration(cpuName);
        
        // 2. Intel Core Ultra Series 2 (2024-2025) - kiểm tra suffix cho performance tier
        if (name.Contains("ultra 9") && (name.Contains("hx") || name.Contains("285") || name.Contains("288"))) return CpuTier.Flagship;
        if (name.Contains("ultra 9")) return CpuTier.Flagship;
        if (name.Contains("ultra 7") && name.Contains("hx")) return CpuTier.Flagship;
        if (name.Contains("ultra 7")) return CpuTier.HighEnd;
        if (name.Contains("ultra 5")) return CpuTier.MidRange;
        
        // 3. Traditional Intel Core - account for generation and core count so legacy
        //    6th-9th gen mobile CPUs (e.g., 2C/4T i7-6600U) are never labeled HighEnd in 2026.
        if (name.Contains("i9") || name.Contains("i7") || name.Contains("i5") || name.Contains("i3"))
        {
            if (generation <= 7)
            {
                if (cores > 0 && cores <= 2) return CpuTier.LowEnd;
                return name.Contains("i7") || name.Contains("i5") ? CpuTier.Budget : CpuTier.LowEnd;
            }
            if (generation is 8 or 9)
            {
                if (name.Contains("i9")) return CpuTier.MidRange;
                if (name.Contains("i7") && (name.Contains("h") || name.Contains("k") || cores >= 6)) return CpuTier.MidRange;
                if (name.Contains("i7") || name.Contains("i5")) return CpuTier.Budget;
                return CpuTier.LowEnd;
            }
            if (name.Contains("i9") && (name.Contains("hx") || name.Contains("hk"))) return CpuTier.Flagship;
            if (name.Contains("i9")) return CpuTier.Flagship;
            if (name.Contains("i7") && name.Contains("hx")) return CpuTier.Flagship;
            if (name.Contains("i7") && (name.Contains("h") || name.Contains("hk") || name.Contains("hs"))) return CpuTier.HighEnd;
            if (name.Contains("i7")) return generation >= 12 ? CpuTier.HighEnd : CpuTier.MidRange;
            if (name.Contains("i5") && name.Contains("hx")) return CpuTier.HighEnd;
            if (name.Contains("i5") && (name.Contains("h") || name.Contains("p"))) return CpuTier.MidRange;
            if (name.Contains("i5")) return CpuTier.MidRange;
            return CpuTier.Budget;
        }
        
        // 4. AMD Ryzen AI 300 Series (Strix Point - 2024+)
        if (name.Contains("ryzen ai 9") && name.Contains("hx")) return CpuTier.Flagship;
        if (name.Contains("ryzen ai 9")) return CpuTier.Flagship;
        if (name.Contains("ryzen ai 7")) return CpuTier.HighEnd;
        if (name.Contains("ryzen ai 5")) return CpuTier.MidRange;
        
        // 5. AMD Ryzen - xem xét suffix
        if (name.Contains("ryzen 9") && (name.Contains("hx") || name.Contains("hx3d"))) return CpuTier.Flagship;
        if (name.Contains("ryzen 9")) return CpuTier.Flagship;
        if (name.Contains("ryzen 7") && name.Contains("hx")) return CpuTier.Flagship;
        if (name.Contains("ryzen 7") && (name.Contains("hs") || name.Contains("h"))) return CpuTier.HighEnd;
        if (name.Contains("ryzen 7")) return CpuTier.HighEnd;
        if (name.Contains("ryzen 5") && (name.Contains("hs") || name.Contains("h"))) return CpuTier.MidRange;
        if (name.Contains("ryzen 5")) return CpuTier.MidRange;
        if (name.Contains("ryzen 3")) return CpuTier.Budget;
        
        // 6. Qualcomm Snapdragon X
        if (name.Contains("snapdragon x elite")) return CpuTier.HighEnd;
        if (name.Contains("snapdragon x plus")) return CpuTier.MidRange;
        if (name.Contains("snapdragon x")) return CpuTier.MidRange;
        
        // 7. Apple Silicon
        if (name.Contains("m4 max") || name.Contains("m3 max") || name.Contains("m2 max") || name.Contains("m1 max")) return CpuTier.Flagship;
        if (name.Contains("m4 pro") || name.Contains("m3 pro") || name.Contains("m2 pro") || name.Contains("m1 pro")) return CpuTier.HighEnd;
        if (name.Contains("apple m4") || name.Contains("apple m3") || name.Contains("apple m2") || name.Contains("apple m1")) return CpuTier.MidRange;
        
        // 8. Budget/Low-end
        if (name.Contains("celeron") || name.Contains("pentium") || name.Contains("athlon")) return CpuTier.LowEnd;
        if (name.Contains("n100") || name.Contains("n200") || name.Contains("n95") || name.Contains("n97") || name.Contains("n305")) return CpuTier.LowEnd;
        
        // 9. Fallback by benchmark score (2026 thresholds - Cinebench R23 Multi)
        if (benchmarkScore >= 18000) return CpuTier.Flagship;   // Top-tier gaming/workstation laptops
        if (benchmarkScore >= 12000) return CpuTier.HighEnd;    // Gaming laptops, high-end ultrabooks
        if (benchmarkScore >= 7000) return CpuTier.MidRange;    // Standard laptops, productivity
        if (benchmarkScore >= 3500) return CpuTier.Budget;      // Entry-level laptops
        return CpuTier.LowEnd;
    }

    private List<string> GetCpuUseCases(CpuTier tier)
    {
        return tier switch
        {
            CpuTier.Flagship => new List<string>
            {
                _l.Get("advisor.cpu.usecase.gaming4k"),
                _l.Get("advisor.cpu.usecase.render8k"),
                _l.Get("advisor.cpu.usecase.compile"),
                _l.Get("advisor.cpu.usecase.design3d"),
                _l.Get("advisor.cpu.usecase.aiml")
            },
            CpuTier.HighEnd => new List<string>
            {
                _l.Get("advisor.cpu.usecase.gaming1440p"),
                _l.Get("advisor.cpu.usecase.edit4k"),
                _l.Get("advisor.cpu.usecase.multiproject"),
                _l.Get("advisor.cpu.usecase.design")
            },
            CpuTier.MidRange => new List<string>
            {
                _l.Get("advisor.cpu.usecase.gaming1080p"),
                _l.Get("advisor.cpu.usecase.editbasic"),
                _l.Get("advisor.cpu.usecase.webdev"),
                _l.Get("advisor.cpu.usecase.office")
            },
            CpuTier.Budget => new List<string>
            {
                _l.Get("advisor.cpu.usecase.esports"),
                _l.Get("advisor.cpu.usecase.study"),
                _l.Get("advisor.cpu.usecase.browse")
            },
            _ => new List<string>
            {
                _l.Get("advisor.cpu.usecase.basicoffice"),
                _l.Get("advisor.cpu.usecase.email"),
                _l.Get("advisor.cpu.usecase.notmultitask")
            }
        };
    }

    private List<string> GetCpuWarnings(string cpuName, int generation, double clockSpeedMhz)
    {
        var warnings = new List<string>();
        var name = cpuName.ToLower();
        
        // 2026 standards: Gen 10 is minimum acceptable
        if (generation < 10) 
            warnings.Add(_l.Get("advisor.cpu.warn.outdated"));
        else if (generation < 12) 
            warnings.Add(_l.Get("advisor.cpu.warn.aging"));
            
        if (clockSpeedMhz > 0 && clockSpeedMhz < 1500) 
            warnings.Add(_l.Get("advisor.cpu.warn.lowclock"));
            
        if (name.Contains("celeron") || name.Contains("pentium") || name.Contains("n100") || name.Contains("n95")) 
            warnings.Add(_l.Get("advisor.cpu.warn.budget"));
            
        return warnings;
    }

    private string GetCpuRecommendation(CpuTier tier, int generation)
    {
        // 2026 buying recommendations
        if (generation >= 15) // Core Ultra Series 2, Ryzen 9000, M4
        {
            if (tier >= CpuTier.HighEnd) return _l.Get("advisor.cpu.rec.excellentLatest");
            return _l.Get("advisor.cpu.rec.goodLatest");
        }

        if (generation >= 14) // Core Ultra Series 1, Ryzen 8000, M3
        {
            if (tier >= CpuTier.HighEnd) return _l.Get("advisor.cpu.rec.excellent");
            return _l.Get("advisor.cpu.rec.recommended");
        }

        if (generation >= 12) // Alder/Raptor Lake, Zen 4, M2/M1
        {
            if (tier >= CpuTier.HighEnd) return _l.Get("advisor.cpu.rec.goodHigh");
            if (tier >= CpuTier.MidRange) return _l.Get("advisor.cpu.rec.good");
            return _l.Get("advisor.cpu.rec.acceptable");
        }

        if (generation >= 10) // Comet/Tiger Lake, Zen 2/3
            return _l.Get("advisor.cpu.rec.budget");

        return _l.Get("advisor.cpu.rec.notrecommended");
    }

    private string EstimateCpuMarketValue(int generation)
    {
        if (generation >= 14) return _l.Get("advisor.cpu.value.high");
        if (generation >= 12) return _l.Get("advisor.cpu.value.medium");
        if (generation >= 10) return _l.Get("advisor.cpu.value.low");
        return _l.Get("advisor.cpu.value.verylow");
    }

    private int CalculateCpuRating(int benchmarkScore)
    {
        // 2026 Realistic Laptop Benchmarks (estimated Cores * 1000)
        if (benchmarkScore >= 12000) return 95; // High-end (12+ cores)
        if (benchmarkScore >= 8000) return 85;  // Mid-range (8 cores)
        if (benchmarkScore >= 6000) return 75;  // Entry-Mid (6 cores)
        if (benchmarkScore >= 4000) return 60;  // Entry (4 cores)
        if (benchmarkScore >= 2000) return 40;  // Low-end (2 cores)
        return 25;
    }
    #endregion


    #region RAM Analysis
    public RamAssessment AnalyzeRam(long totalBytes, int speedMhz, int slotCount, string cpuName = "")
    {
        var totalGB = totalBytes / (1024.0 * 1024 * 1024);
        var tier = DetermineRamTier(totalGB, speedMhz);
        var useCases = GetRamUseCases(tier, totalGB);
        var warnings = GetRamWarnings(totalGB, speedMhz, slotCount);
        var (isUpgradeable, suggestedUpgrade) = GetRamUpgradeInfo(totalGB, slotCount, cpuName);
        var recommendation = GetRamRecommendation(tier, totalGB, isUpgradeable);

        return new RamAssessment(
            TotalGB: totalGB,
            SpeedMhz: speedMhz,
            SlotCount: slotCount,
            Tier: tier,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            IsUpgradeable: isUpgradeable,
            SuggestedUpgrade: suggestedUpgrade,
            IsGoodForGaming: totalGB >= 16,
            IsGoodForWork: totalGB >= 8,
            IsGoodForCreative: totalGB >= 32
        );
    }

    private RamTier DetermineRamTier(double totalGB, int speedMhz)
    {
        if (totalGB >= 64 && speedMhz >= 4800) return RamTier.Professional;
        if (totalGB >= 32 && speedMhz >= 3200) return RamTier.HighEnd;
        if (totalGB >= 24) return RamTier.Standard;
        if (totalGB >= 16 && speedMhz >= 2666) return RamTier.Standard;
        if (totalGB >= 8) return RamTier.Basic;
        return RamTier.Insufficient;
    }

    private List<string> GetRamUseCases(RamTier tier, double totalGB)
    {
        return tier switch
        {
            RamTier.Professional => new List<string>
            {
                _l.Get("advisor.ram.usecase.vm"),
                _l.Get("advisor.ram.usecase.render"),
                _l.Get("advisor.ram.usecase.bigdata"),
                _l.Get("advisor.ram.usecase.server")
            },
            RamTier.HighEnd => new List<string>
            {
                _l.Get("advisor.ram.usecase.gaming"),
                _l.Get("advisor.ram.usecase.edit4k"),
                _l.Get("advisor.ram.usecase.dev"),
                _l.Get("advisor.ram.usecase.multitask")
            },
            RamTier.Standard => new List<string>
            {
                _l.Get("advisor.ram.usecase.gaming1080p"),
                _l.Get("advisor.ram.usecase.office"),
                _l.Get("advisor.ram.usecase.webdev"),
                _l.Get("advisor.ram.usecase.photoedit")
            },
            RamTier.Basic => new List<string>
            {
                _l.Get("advisor.ram.usecase.browse"),
                _l.Get("advisor.ram.usecase.basicoffice"),
                _l.Get("advisor.ram.usecase.lightgaming")
            },
            _ => new List<string>
            {
                _l.Get("advisor.ram.usecase.limited"),
                _l.Get("advisor.ram.usecase.upgraderequired")
            }
        };
    }

    private List<string> GetRamWarnings(double totalGB, int speedMhz, int slotCount)
    {
        var warnings = new List<string>();
        
        if (totalGB < 8) warnings.Add(_l.Get("advisor.ram.warn.insufficient"));
        else if (totalGB < 16) warnings.Add(_l.Get("advisor.ram.warn.limited"));
        
        if (speedMhz > 0 && speedMhz < 2400) warnings.Add(_l.Get("advisor.ram.warn.slowspeed"));
        if (slotCount == 0) warnings.Add(_l.Get("advisor.ram.warn.soldered"));
        if (slotCount == 1) warnings.Add(_l.Get("advisor.ram.warn.singlechannel"));
        
        return warnings;
    }

    private (bool isUpgradeable, string suggestion) GetRamUpgradeInfo(double totalGB, int slotCount, string cpuName)
    {
        if (slotCount == 0 || cpuName.ToLower().Contains("virtual"))
            return (false, _l.Get("advisor.ramNotUpgradeable"));
        if (slotCount == 1)
            return (false, _l.Get("advisor.ramOneSlot"));
        if (totalGB >= 32)
            return (true, _l.Get("advisor.ramSufficient"));
        if (totalGB >= 16)
            return (true, _l.Get("advisor.ramUpgrade32"));
        return (true, _l.Get("advisor.ramUpgrade16"));
    }

    private string GetRamRecommendation(RamTier tier, double totalGB, bool isUpgradeable)
    {
        if (totalGB >= 32)
            return _l.Get("advisor.ram.rec.pro");
        if (tier >= RamTier.HighEnd)
            return _l.Get("advisor.ram.rec.excellent");
        if (tier == RamTier.Standard)
            return _l.Get("advisor.ram.rec.good");
        if (tier == RamTier.Basic && isUpgradeable)
            return _l.Get("advisor.ram.rec.upgradeable");
        if (tier == RamTier.Basic)
            return _l.Get("advisor.ram.rec.limited");
        return _l.Get("advisor.ram.rec.insufficient");
    }
    #endregion

    #region Storage Analysis
    public StorageAssessment AnalyzeStorage(string model, long capacityBytes, string type, double readSpeed, double writeSpeed, int healthPercent)
    {
        var capacityGB = capacityBytes / (1024.0 * 1024 * 1024);
        var storageType = DetermineStorageType(type, readSpeed);
        var tier = DetermineStorageTier(storageType, readSpeed, writeSpeed, capacityGB);
        var tierDescription = GetStorageTierDescription(tier);
        var useCases = GetStorageUseCases(tier, storageType);
        var warnings = GetStorageWarnings(healthPercent, storageType, capacityGB, readSpeed, writeSpeed);
        var recommendation = GetStorageRecommendation(tier, healthPercent);
        var lifespan = EstimateStorageLifespan(healthPercent);

        return new StorageAssessment(
            Model: model,
            CapacityGB: capacityGB,
            Type: storageType,
            ReadSpeedMBps: readSpeed,
            WriteSpeedMBps: writeSpeed,
            HealthPercent: healthPercent,
            Tier: tier,
            TierDescription: tierDescription,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            EstimatedLifespan: lifespan,
            ShouldReplace: healthPercent > 0 && healthPercent < 50
        );
    }
    
    private string GetStorageTierDescription(StorageTier tier)
    {
        return tier switch
        {
            StorageTier.Premium => _l.Get("advisor.storage.tier.premium"),
            StorageTier.HighEnd => _l.Get("advisor.storage.tier.highend"),
            StorageTier.Standard => _l.Get("advisor.storage.tier.standard"),
            StorageTier.Basic => _l.Get("advisor.storage.tier.basic"),
            _ => _l.Get("advisor.storage.tier.legacy")
        };
    }

    private static StorageType DetermineStorageType(string type, double readSpeed)
    {
        // The reported drive type wins; speed is only a last resort when the type names no class (P2-06).
        var t = (type ?? "").ToLowerInvariant();
        if (t.Contains("nvme") || t.Contains("pcie")) return StorageType.NVMe;
        if (t.Contains("ssd") || t.Contains("solid")) return StorageType.SATA_SSD;
        if (t.Contains("hdd") || t.Contains("hard") || t.Contains("rotational")) return StorageType.HDD;
        if (readSpeed > 1500) return StorageType.NVMe;
        if (readSpeed > 400) return StorageType.SATA_SSD;
        return StorageType.HDD;
    }

    private static StorageTier DetermineStorageTier(StorageType type, double readSpeed, double writeSpeed, double capacityGB)
    {
        if (type == StorageType.HDD) return StorageTier.Legacy;
        if (type == StorageType.NVMe && readSpeed > 5000 && capacityGB >= 1000) return StorageTier.Premium;
        if (type == StorageType.NVMe && readSpeed > 3000) return StorageTier.HighEnd;

        // Same thresholds as the Storage gauge: Fast/Good → Standard, Slow → Basic.
        var level = StorageSpeedGrading.EvaluateSpeedVerdictLevel(
            readSpeed, isRead: true, interfaceType: null,
            isNvme: type == StorageType.NVMe, isHdd: false);
        return level == "Slow" ? StorageTier.Basic : StorageTier.Standard;
    }

    private List<string> GetStorageUseCases(StorageTier tier, StorageType type)
    {
        return tier switch
        {
            StorageTier.Premium => new List<string>
            {
                _l.Get("advisor.storage.usecase.render8k"),
                _l.Get("advisor.storage.usecase.gamedev"),
                _l.Get("advisor.storage.usecase.bigdata"),
                _l.Get("advisor.storage.usecase.fastboot")
            },
            StorageTier.HighEnd => new List<string>
            {
                _l.Get("advisor.storage.usecase.gaming"),
                _l.Get("advisor.storage.usecase.edit4k"),
                _l.Get("advisor.storage.usecase.dev"),
                _l.Get("advisor.storage.usecase.vm")
            },
            StorageTier.Standard => new List<string>
            {
                _l.Get("advisor.storage.usecase.gaming1080p"),
                _l.Get("advisor.storage.usecase.office"),
                _l.Get("advisor.storage.usecase.photoedit")
            },
            StorageTier.Basic => new List<string>
            {
                _l.Get("advisor.storage.usecase.basicoffice"),
                _l.Get("advisor.storage.usecase.browse"),
                _l.Get("advisor.storage.usecase.storage")
            },
            _ => new List<string>
            {
                _l.Get("advisor.storage.usecase.backup"),
                _l.Get("advisor.storage.usecase.archive"),
                _l.Get("advisor.storage.usecase.notrecommended")
            }
        };
    }

    private List<string> GetStorageWarnings(int healthPercent, StorageType type, double capacityGB, 
        double readSpeed = 0, double writeSpeed = 0)
    {
        var warnings = new List<string>();
        
        if (healthPercent <= 0)
            warnings.Add(_l.Get("storage.smartUnavailable"));
        else if (healthPercent < 30)
            warnings.Add(_l.Get("advisor.storage.warn.critical"));
        else if (healthPercent < 50)
            warnings.Add(_l.Get("advisor.storage.warn.degraded"));
        else if (healthPercent < 70)
            warnings.Add(_l.Get("advisor.storage.warn.aging"));
        
        if (type == StorageType.HDD) warnings.Add(_l.Get("advisor.storage.warn.hdd"));
        if (capacityGB < 256) warnings.Add(_l.Get("advisor.storage.warn.lowcapacity"));
        
        // === Speed sanity checks (expert-level diagnostics) ===
        if (readSpeed > 0)
        {
            switch (type)
            {
                case StorageType.NVMe:
                    if (readSpeed < 500)
                        warnings.Add(string.Format(_l.Get("advisor.storage.warn.nvmeReadAbnormal"), readSpeed.ToString("F0")));
                    else if (readSpeed < 1500)
                        warnings.Add(string.Format(_l.Get("advisor.storage.warn.nvmeReadBelow"), readSpeed.ToString("F0")));
                    if (writeSpeed > 0 && writeSpeed < 300)
                        warnings.Add(string.Format(_l.Get("advisor.storage.warn.nvmeWriteLow"), writeSpeed.ToString("F0")));
                    break;
                case StorageType.SATA_SSD:
                    if (readSpeed < 100)
                        warnings.Add(string.Format(_l.Get("advisor.storage.warn.sataReadAbnormal"), readSpeed.ToString("F0")));
                    else if (readSpeed < 280) // same "Good" floor as the Storage gauge
                        warnings.Add(string.Format(_l.Get("advisor.storage.warn.sataReadBelow"), readSpeed.ToString("F0")));
                    break;
                case StorageType.HDD:
                    if (readSpeed > 250)
                        warnings.Add(string.Format(_l.Get("advisor.storage.warn.hddReadHigh"), readSpeed.ToString("F0")));
                    break;
            }
        }
        
        return warnings;
    }

    private string GetStorageRecommendation(StorageTier tier, int healthPercent)
    {
        if (healthPercent <= 0) return _l.Get("storage.smartUnavailable");
        if (healthPercent < 30) return _l.Get("advisor.storage.rec.replace");
        if (healthPercent < 50) return _l.Get("advisor.storage.rec.backup");
        if (tier >= StorageTier.HighEnd && healthPercent >= 80)
            return _l.Get("advisor.storage.rec.excellent");
        if (tier >= StorageTier.Standard && healthPercent >= 70)
            return _l.Get("advisor.storage.rec.good");
        return _l.Get("advisor.storage.rec.acceptable");
    }

    private string EstimateStorageLifespan(int healthPercent)
    {
        if (healthPercent <= 0) return _l.Get("storage.smartUnavailable");
        if (healthPercent >= 90) return _l.Get("advisor.storageNew");
        if (healthPercent >= 70) return _l.Get("advisor.storageGood");
        if (healthPercent >= 50) return _l.Get("advisor.storageOld");
        return _l.Get("advisor.storageCritical");
    }
    #endregion


}
