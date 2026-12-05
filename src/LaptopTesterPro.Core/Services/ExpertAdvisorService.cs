namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Expert Advisor Service - Analyzes hardware and provides expert recommendations
/// Updated for 2026 market conditions with benchmark reference database
/// </summary>
public class ExpertAdvisorService : IExpertAdvisorService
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
        ["Core i5-1335U"] = (8000, CpuTier.MidRange, "Intel 14th Gen U"),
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
        var tier = DetermineCpuTier(cpuName, cores, benchmarkScore);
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

    private CpuTier DetermineCpuTier(string cpuName, int cores, int benchmarkScore)
    {
        // 1. Thử lookup từ database trước (chính xác nhất)
        var dbLookup = LookupCpuFromDatabase(cpuName);
        if (dbLookup.HasValue)
        {
            return dbLookup.Value.Tier;
        }
        
        var name = cpuName.ToLower();
        
        // 2. Intel Core Ultra Series 2 (2024-2025) - kiểm tra suffix cho performance tier
        if (name.Contains("ultra 9") && (name.Contains("hx") || name.Contains("285") || name.Contains("288"))) return CpuTier.Flagship;
        if (name.Contains("ultra 9")) return CpuTier.Flagship;
        if (name.Contains("ultra 7") && name.Contains("hx")) return CpuTier.Flagship;
        if (name.Contains("ultra 7")) return CpuTier.HighEnd;
        if (name.Contains("ultra 5")) return CpuTier.MidRange;
        
        // 3. Traditional Intel Core - xem xét suffix performance
        if (name.Contains("i9") && (name.Contains("hx") || name.Contains("hk"))) return CpuTier.Flagship;
        if (name.Contains("i9")) return CpuTier.Flagship;
        if (name.Contains("i7") && name.Contains("hx")) return CpuTier.Flagship;
        if (name.Contains("i7") && (name.Contains("h") || name.Contains("hk") || name.Contains("hs"))) return CpuTier.HighEnd;
        if (name.Contains("i7")) return CpuTier.HighEnd;
        if (name.Contains("i5") && name.Contains("hx")) return CpuTier.HighEnd;
        if (name.Contains("i5") && (name.Contains("h") || name.Contains("p"))) return CpuTier.MidRange;
        if (name.Contains("i5")) return CpuTier.MidRange;
        if (name.Contains("i3")) return CpuTier.Budget;
        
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
            if (tier >= CpuTier.HighEnd) return _l.Get("advisor.cpu.rec.excellent_latest");
            return _l.Get("advisor.cpu.rec.good_latest");
        }

        if (generation >= 14) // Core Ultra Series 1, Ryzen 8000, M3
        {
            if (tier >= CpuTier.HighEnd) return _l.Get("advisor.cpu.rec.excellent");
            return _l.Get("advisor.cpu.rec.recommended");
        }

        if (generation >= 12) // Alder/Raptor Lake, Zen 4, M2/M1
        {
            if (tier >= CpuTier.HighEnd) return _l.Get("advisor.cpu.rec.good_high");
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
            ShouldReplace: healthPercent < 50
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

    private StorageType DetermineStorageType(string type, double readSpeed)
    {
        var t = type.ToLower();
        if (t.Contains("nvme") || readSpeed > 1500) return StorageType.NVMe;
        if (t.Contains("ssd") || t.Contains("solid") || readSpeed > 400) return StorageType.SATA_SSD;
        return StorageType.HDD;
    }

    private StorageTier DetermineStorageTier(StorageType type, double readSpeed, double writeSpeed, double capacityGB)
    {
        if (type == StorageType.NVMe && readSpeed > 5000 && capacityGB >= 1000) return StorageTier.Premium;
        if (type == StorageType.NVMe && readSpeed > 3000) return StorageTier.HighEnd;
        if (type == StorageType.NVMe || (type == StorageType.SATA_SSD && readSpeed > 400)) return StorageTier.Standard;
        if (type == StorageType.SATA_SSD) return StorageTier.Basic;
        return StorageTier.Legacy;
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
        
        if (healthPercent < 30) warnings.Add(_l.Get("advisor.storage.warn.critical"));
        else if (healthPercent < 50) warnings.Add(_l.Get("advisor.storage.warn.degraded"));
        else if (healthPercent < 70) warnings.Add(_l.Get("advisor.storage.warn.aging"));
        
        if (type == StorageType.HDD) warnings.Add(_l.Get("advisor.storage.warn.hdd"));
        if (capacityGB < 256) warnings.Add(_l.Get("advisor.storage.warn.lowcapacity"));
        
        // === Speed sanity checks (expert-level diagnostics) ===
        if (readSpeed > 0)
        {
            switch (type)
            {
                case StorageType.NVMe:
                    if (readSpeed < 500)
                        warnings.Add($"⚠️ NVMe read speed {readSpeed:F0} MB/s is abnormally low — check for thermal throttling, SATA mode in BIOS, or faulty drive");
                    else if (readSpeed < 1500)
                        warnings.Add($"ℹ️ NVMe read speed {readSpeed:F0} MB/s is below typical — possible Gen3 drive or background load");
                    if (writeSpeed > 0 && writeSpeed < 300)
                        warnings.Add($"⚠️ NVMe write speed {writeSpeed:F0} MB/s is very low — SLC cache may be exhausted or drive near full");
                    break;
                case StorageType.SATA_SSD:
                    if (readSpeed < 100)
                        warnings.Add($"⚠️ SATA SSD read speed {readSpeed:F0} MB/s is abnormally low — may be faulty or using wrong interface mode");
                    else if (readSpeed < 300)
                        warnings.Add($"ℹ️ SATA SSD read speed {readSpeed:F0} MB/s is below average — check AHCI mode in BIOS");
                    break;
                case StorageType.HDD:
                    if (readSpeed > 250)
                        warnings.Add($"ℹ️ HDD read speed {readSpeed:F0} MB/s is unusually high — verify drive type is correctly identified");
                    break;
            }
        }
        
        return warnings;
    }

    private string GetStorageRecommendation(StorageTier tier, int healthPercent)
    {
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
        if (healthPercent >= 90) return _l.Get("advisor.storageNew");
        if (healthPercent >= 70) return _l.Get("advisor.storageGood");
        if (healthPercent >= 50) return _l.Get("advisor.storageOld");
        return _l.Get("advisor.storageCritical");
    }
    #endregion


    #region GPU Analysis
    public GpuAssessment AnalyzeGpu(string gpuName, long vramBytes, string driverVersion)
    {
        var vramGB = vramBytes / (1024.0 * 1024 * 1024);
        var tier = DetermineGpuTier(gpuName, vramGB);
        var isIntegrated = IsIntegratedGpu(gpuName);
        var useCases = GetGpuUseCases(tier, isIntegrated);
        var warnings = GetGpuWarnings(gpuName, vramGB, driverVersion, isIntegrated);
        var recommendation = GetGpuRecommendation(tier, isIntegrated);

        return new GpuAssessment(
            GpuName: gpuName,
            VramGB: vramGB,
            DriverVersion: driverVersion,
            Tier: tier,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            IsGoodForGaming: tier >= GpuTier.MidRange,
            IsGoodForCreative: tier >= GpuTier.MidRange || (isIntegrated && gpuName.ToLower().Contains("iris")),
            IsIntegrated: isIntegrated
        );
    }

    private bool IsIntegratedGpu(string gpuName)
    {
        var name = gpuName.ToLower();
        
        // Intel Arc discrete GPUs (A770, A750, A580, A380, A370M) are NOT integrated
        if (name.Contains("arc a") || name.Contains("arc b"))
            return false;
        
        // Apple GPUs are technically integrated but are high-performance
        if (name.Contains("apple") && (name.Contains("gpu") || name.Contains("m1") || name.Contains("m2") || name.Contains("m3") || name.Contains("m4")))
            return true;
        
        // Intel integrated: UHD, HD, Iris, Arc Graphics (Meteor Lake integrated != Arc A-series discrete)
        if (name.Contains("uhd") || name.Contains("iris") || name.Contains("intel hd") ||
            (name.Contains("intel") && name.Contains("graphics") && !name.Contains("arc a")))
            return true;
        
        // AMD integrated: Vega, Radeon Graphics (generic), Radeon xxxM (660M, 680M, 780M, 890M)
        if (name.Contains("vega") || name.Contains("radeon graphics") || name.Contains("adreno") || name.Contains("mali"))
            return true;
        
        // AMD Radeon M-series integrated (e.g., "Radeon 780M", "Radeon 680M") 
        if (name.Contains("radeon") && System.Text.RegularExpressions.Regex.IsMatch(name, @"radeon\s+\d{3}m"))
            return true;
        
        return false;
    }

    private GpuTier DetermineGpuTier(string gpuName, double vramGB)
    {
        var name = gpuName.ToLower();
        
        // NVIDIA RTX 50 Series (2025+) - Desktop vs Laptop differentiation
        if (name.Contains("rtx 5090") && !name.Contains("laptop")) return GpuTier.Flagship;
        if (name.Contains("rtx 5090") && name.Contains("laptop")) return GpuTier.HighEnd; // Laptop variant ~70% desktop
        if (name.Contains("rtx 5080")) return GpuTier.Flagship;
        if (name.Contains("rtx 5070")) return GpuTier.HighEnd;
        if (name.Contains("rtx 5060") || name.Contains("rtx 5050")) return GpuTier.MidRange;
        
        // NVIDIA RTX 40 Series - Laptop GPUs
        if (name.Contains("rtx 4090") && !name.Contains("laptop")) return GpuTier.Flagship;
        if (name.Contains("rtx 4090") && name.Contains("laptop")) return GpuTier.HighEnd;
        if (name.Contains("rtx 4080")) return GpuTier.Flagship;
        if (name.Contains("rtx 4070")) return GpuTier.HighEnd;
        if (name.Contains("rtx 4060")) return GpuTier.HighEnd; // Good for 1440p
        if (name.Contains("rtx 4050")) return GpuTier.MidRange;
        
        // NVIDIA RTX 30 Series (still common in 2026)
        if (name.Contains("rtx 3090") || name.Contains("rtx 3080")) return GpuTier.HighEnd;
        if (name.Contains("rtx 3070")) return GpuTier.HighEnd;
        if (name.Contains("rtx 3060")) return GpuTier.MidRange;
        if (name.Contains("rtx 3050")) return GpuTier.MidRange;
        
        // NVIDIA RTX 20 Series - considered older now
        if (name.Contains("rtx 2080") || name.Contains("rtx 2070")) return GpuTier.MidRange;
        if (name.Contains("rtx 2060") || name.Contains("rtx 2050")) return GpuTier.Budget;
        
        // NVIDIA GTX Series - budget category in 2026
        if (name.Contains("gtx 1660") || name.Contains("gtx 1650")) return GpuTier.Budget;
        if (name.Contains("gtx 1050") || name.Contains("gtx 1060")) return GpuTier.Budget;
        if (name.Contains("gtx")) return GpuTier.Budget;
        
        // AMD RX 8000 Series (2025+) - RDNA 4
        if (name.Contains("rx 8900")) return GpuTier.Flagship;
        if (name.Contains("rx 8800")) return GpuTier.Flagship;
        if (name.Contains("rx 8700") || name.Contains("rx 8600")) return GpuTier.HighEnd;
        if (name.Contains("rx 8500") || name.Contains("rx 8400")) return GpuTier.MidRange;
        
        // AMD RX 7000 Series - RDNA 3
        if (name.Contains("rx 7900")) return GpuTier.Flagship;
        if (name.Contains("rx 7800") || name.Contains("rx 7700")) return GpuTier.HighEnd;
        if (name.Contains("rx 7600")) return GpuTier.MidRange;
        
        // AMD RX 6000 Series
        if (name.Contains("rx 6900") || name.Contains("rx 6800")) return GpuTier.HighEnd;
        if (name.Contains("rx 6700") || name.Contains("rx 6600")) return GpuTier.MidRange;
        if (name.Contains("rx 6500") || name.Contains("rx 6400")) return GpuTier.Budget;
        
        // Intel Arc Discrete GPUs
        if (name.Contains("arc a770") || name.Contains("arc a750")) return GpuTier.MidRange;
        if (name.Contains("arc a580") || name.Contains("arc a380")) return GpuTier.Budget;
        if (name.Contains("arc a370m") || name.Contains("arc a350m")) return GpuTier.Budget;
        
        // ========== INTEGRATED GPUs (2024-2026) ==========
        
        // Intel Arc Graphics (Meteor Lake, Lunar Lake) - best integrated
        if (name.Contains("arc graphics") || name.Contains("arc 140v") || name.Contains("arc 130v"))
            return GpuTier.Integrated; // But better than older integrated
        
        // Intel Iris Xe (Tiger Lake, Alder Lake)
        if (name.Contains("iris xe") || name.Contains("iris plus")) return GpuTier.Integrated;
        
        // Intel UHD Graphics
        if (name.Contains("uhd 7") || name.Contains("uhd 6")) return GpuTier.Integrated;
        if (name.Contains("uhd") || name.Contains("intel hd")) return GpuTier.Integrated;
        
        // AMD Radeon 8xxM (Strix Point - 2024+) - best RDNA 3.5 integrated
        if (name.Contains("radeon 890m") || name.Contains("radeon 880m")) return GpuTier.Integrated;
        
        // AMD Radeon 7xxM (Phoenix, Hawk Point)
        if (name.Contains("radeon 780m") || name.Contains("radeon 760m") || name.Contains("radeon 740m"))
            return GpuTier.Integrated;
        
        // AMD Radeon Vega (older)
        if (name.Contains("vega") || name.Contains("radeon graphics")) return GpuTier.Integrated;
        
        // Qualcomm Adreno (Snapdragon X)
        if (name.Contains("adreno") || name.Contains("adreno x1")) return GpuTier.Integrated;
        
        // Apple GPU (reference)
        if (name.Contains("apple") && (name.Contains("gpu") || name.Contains("m1") || name.Contains("m2") || name.Contains("m3") || name.Contains("m4")))
            return GpuTier.Integrated;
        
        // Mali (embedded/mobile)
        if (name.Contains("mali")) return GpuTier.Integrated;
        
        // Fallback by VRAM (2026 standards)
        if (vramGB >= 16) return GpuTier.Flagship;   // RTX 4090/5090
        if (vramGB >= 12) return GpuTier.HighEnd;    // RTX 4080/4070
        if (vramGB >= 8) return GpuTier.HighEnd;     // RTX 4060/3070
        if (vramGB >= 6) return GpuTier.MidRange;    // RTX 3060/4050
        if (vramGB >= 4) return GpuTier.Budget;      // Minimum for modern games
        return GpuTier.Integrated;
    }

    private List<string> GetGpuUseCases(GpuTier tier, bool isIntegrated)
    {
        if (isIntegrated)
        {
            return new List<string>
            {
                _l.Get("advisor.gpu.usecase.office"),
                _l.Get("advisor.gpu.usecase.browse"),
                _l.Get("advisor.gpu.usecase.video1080p"),
                _l.Get("advisor.gpu.usecase.lightgaming")
            };
        }

        return tier switch
        {
            GpuTier.Flagship => new List<string>
            {
                _l.Get("advisor.gpu.usecase.gaming4k"),
                _l.Get("advisor.gpu.usecase.render8k"),
                _l.Get("advisor.gpu.usecase.aiml"),
                _l.Get("advisor.gpu.usecase.vr")
            },
            GpuTier.HighEnd => new List<string>
            {
                _l.Get("advisor.gpu.usecase.gaming1440p"),
                _l.Get("advisor.gpu.usecase.edit4k"),
                _l.Get("advisor.gpu.usecase.design3d"),
                _l.Get("advisor.gpu.usecase.streaming")
            },
            GpuTier.MidRange => new List<string>
            {
                _l.Get("advisor.gpu.usecase.gaming1080p"),
                _l.Get("advisor.gpu.usecase.editbasic"),
                _l.Get("advisor.gpu.usecase.esports")
            },
            GpuTier.Budget => new List<string>
            {
                _l.Get("advisor.gpu.usecase.esportslow"),
                _l.Get("advisor.gpu.usecase.oldgames"),
                _l.Get("advisor.gpu.usecase.photoedit")
            },
            _ => new List<string>
            {
                _l.Get("advisor.gpu.usecase.basicoffice"),
                _l.Get("advisor.gpu.usecase.video")
            }
        };
    }

    private List<string> GetGpuWarnings(string gpuName, double vramGB, string driverVersion, bool isIntegrated)
    {
        var warnings = new List<string>();
        var name = gpuName.ToLower();
        
        if (isIntegrated) warnings.Add(_l.Get("advisor.gpu.warn.integrated"));
        if (vramGB < 4 && !isIntegrated) warnings.Add(_l.Get("advisor.gpu.warn.lowvram"));
        if (name.Contains("gtx 9") || name.Contains("gtx 10") || name.Contains("rx 5")) 
            warnings.Add(_l.Get("advisor.gpu.warn.oldgen"));
        
        return warnings;
    }

    private string GetGpuRecommendation(GpuTier tier, bool isIntegrated)
    {
        if (tier >= GpuTier.HighEnd) return _l.Get("advisor.gpu.rec.excellent");
        if (tier == GpuTier.MidRange) return _l.Get("advisor.gpu.rec.good");
        if (tier == GpuTier.Budget) return _l.Get("advisor.gpu.rec.basic");
        if (isIntegrated) return _l.Get("advisor.gpu.rec.integrated");
        return _l.Get("advisor.gpu.rec.limited");
    }
    #endregion

    #region Battery Analysis
    public BatteryAssessment AnalyzeBattery(int designCapacityMWh, int fullChargeCapacityMWh, int cycleCount, string chemistry)
    {
        var designWh = designCapacityMWh / 1000.0;
        var currentWh = fullChargeCapacityMWh / 1000.0;
        var healthPercent = designCapacityMWh > 0 ? (fullChargeCapacityMWh * 100.0 / designCapacityMWh) : 0;
        var tier = DetermineBatteryTier(healthPercent, cycleCount);
        var useCases = GetBatteryUseCases(tier, currentWh);
        var warnings = GetBatteryWarnings(healthPercent, cycleCount);
        var recommendation = GetBatteryRecommendation(tier, healthPercent, cycleCount);
        var lifespan = EstimateBatteryLifespan(healthPercent, cycleCount);

        return new BatteryAssessment(
            DesignCapacityWh: designWh,
            CurrentCapacityWh: currentWh,
            HealthPercent: healthPercent,
            CycleCount: cycleCount,
            Chemistry: chemistry,
            Tier: tier,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            EstimatedLifespan: lifespan,
            ShouldReplace: healthPercent < 50 || cycleCount > 800
        );
    }

    private BatteryTier DetermineBatteryTier(double healthPercent, int cycleCount)
    {
        if (healthPercent >= 90 && cycleCount < 100) return BatteryTier.Excellent;
        if (healthPercent >= 80 && cycleCount < 300) return BatteryTier.Good;
        if (healthPercent >= 60 && cycleCount < 500) return BatteryTier.Fair;
        if (healthPercent >= 40) return BatteryTier.Poor;
        return BatteryTier.Critical;
    }

    private List<string> GetBatteryUseCases(BatteryTier tier, double currentWh)
    {
        return tier switch
        {
            BatteryTier.Excellent => new List<string>
            {
                _l.Get("advisor.battery.usecase.allday"),
                _l.Get("advisor.battery.usecase.travel"),
                _l.Get("advisor.battery.usecase.outdoor"),
                _l.Get("advisor.battery.usecase.meeting")
            },
            BatteryTier.Good => new List<string>
            {
                _l.Get("advisor.battery.usecase.halfday"),
                _l.Get("advisor.battery.usecase.shorttrip"),
                _l.Get("advisor.battery.usecase.cafe")
            },
            BatteryTier.Fair => new List<string>
            {
                _l.Get("advisor.battery.usecase.fewhours"),
                _l.Get("advisor.battery.usecase.nearpower")
            },
            _ => new List<string>
            {
                _l.Get("advisor.battery.usecase.pluggedin"),
                _l.Get("advisor.battery.usecase.desktop")
            }
        };
    }

    private List<string> GetBatteryWarnings(double healthPercent, int cycleCount)
    {
        var warnings = new List<string>();
        
        if (healthPercent < 40) warnings.Add(_l.Get("advisor.battery.criticalHealth"));
        else if (healthPercent < 60) warnings.Add(_l.Get("advisor.battery.lowHealth"));
        else if (healthPercent < 80) warnings.Add(_l.Get("advisor.battery.degrading"));
        
        if (cycleCount > 800) warnings.Add(_l.Get("advisor.battery.highCycles"));
        else if (cycleCount > 500) warnings.Add(_l.Get("advisor.battery.manyCycles"));
        
        return warnings;
    }

    private string GetBatteryRecommendation(BatteryTier tier, double healthPercent, int cycleCount)
    {
        return tier switch
        {
            BatteryTier.Excellent => _l.Get("advisor.battery.excellent"),
            BatteryTier.Good => _l.Get("advisor.battery.good"),
            BatteryTier.Fair => _l.Get("advisor.battery.fair"),
            BatteryTier.Poor => _l.Get("advisor.battery.poor"),
            _ => _l.Get("advisor.battery.critical")
        };
    }

    private string EstimateBatteryLifespan(double healthPercent, int cycleCount)
    {
        if (healthPercent >= 90 && cycleCount < 100) return _l.Get("advisor.batteryNew");
        if (healthPercent >= 80 && cycleCount < 300) return _l.Get("advisor.batteryGood");
        if (healthPercent >= 60) return _l.Get("advisor.batteryOld");
        if (healthPercent >= 40) return _l.Get("advisor.batteryWeak");
        return _l.Get("advisor.batteryReplace");
    }
    #endregion


    #region Display Analysis
    public DisplayAssessment AnalyzeDisplay(int width, int height, int refreshRate, string panelType)
    {
        var resolution = $"{width}x{height}";
        var tier = DetermineDisplayTier(width, height, refreshRate, panelType);
        var useCases = GetDisplayUseCases(tier, refreshRate, width);
        var warnings = GetDisplayWarnings(width, height, refreshRate, panelType);
        var recommendation = GetDisplayRecommendation(tier);

        return new DisplayAssessment(
            Resolution: resolution,
            Width: width,
            Height: height,
            RefreshRate: refreshRate,
            PanelType: panelType,
            Tier: tier,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            IsGoodForGaming: refreshRate >= 120 || (refreshRate >= 60 && width >= 1920),
            IsGoodForCreative: width >= 2560 && panelType.ToLower().Contains("ips"),
            IsHighRefreshRate: refreshRate >= 120,
            Is4K: width >= 3840
        );
    }

    private DisplayTier DetermineDisplayTier(int width, int height, int refreshRate, string panelType)
    {
        var panel = panelType.ToLower();
        var is4K = width >= 3840;
        var isQHD = width >= 2560;
        var isFHD = width >= 1920;
        var isOLED = panel.Contains("oled") || panel.Contains("amoled");
        var isIPS = panel.Contains("ips");
        
        if (is4K && isOLED && refreshRate >= 120) return DisplayTier.Premium;
        if ((is4K || (isQHD && refreshRate >= 165)) && (isOLED || isIPS)) return DisplayTier.HighEnd;
        if (isQHD && refreshRate >= 144) return DisplayTier.Gaming;
        if (isFHD && refreshRate >= 144) return DisplayTier.Gaming;
        if (isFHD && isIPS) return DisplayTier.Standard;
        if (isFHD) return DisplayTier.Basic;
        return DisplayTier.Low;
    }

    private List<string> GetDisplayUseCases(DisplayTier tier, int refreshRate, int width)
    {
        return tier switch
        {
            DisplayTier.Premium => new List<string>
            {
                _l.Get("advisor.display.usecase.colorcritical"),
                _l.Get("advisor.display.usecase.hdr"),
                _l.Get("advisor.display.usecase.cinema"),
                _l.Get("advisor.display.usecase.gaming4k")
            },
            DisplayTier.HighEnd => new List<string>
            {
                _l.Get("advisor.display.usecase.photoedit"),
                _l.Get("advisor.display.usecase.videoedit"),
                _l.Get("advisor.display.usecase.design"),
                _l.Get("advisor.display.usecase.gaming1440p")
            },
            DisplayTier.Gaming => new List<string>
            {
                _l.Get("advisor.display.usecase.esports"),
                _l.Get("advisor.display.usecase.fps"),
                _l.Get("advisor.display.usecase.smoothgaming")
            },
            DisplayTier.Standard => new List<string>
            {
                _l.Get("advisor.display.usecase.office"),
                _l.Get("advisor.display.usecase.browse"),
                _l.Get("advisor.display.usecase.video"),
                _l.Get("advisor.display.usecase.casualgaming")
            },
            DisplayTier.Basic => new List<string>
            {
                _l.Get("advisor.display.usecase.basicoffice"),
                _l.Get("advisor.display.usecase.browse"),
                _l.Get("advisor.display.usecase.video")
            },
            _ => new List<string>
            {
                _l.Get("advisor.display.usecase.basic"),
                _l.Get("advisor.display.usecase.text")
            }
        };
    }

    private List<string> GetDisplayWarnings(int width, int height, int refreshRate, string panelType)
    {
        var warnings = new List<string>();
        var panel = panelType.ToLower();
        
        if (width < 1920) warnings.Add(_l.Get("advisor.display.warn.lowres"));
        if (refreshRate < 60) warnings.Add(_l.Get("advisor.display.warn.lowrefresh"));
        if (panel.Contains("tn")) warnings.Add(_l.Get("advisor.display.warn.tn"));
        if (!panel.Contains("ips") && !panel.Contains("oled") && !panel.Contains("va"))
            warnings.Add(_l.Get("advisor.display.warn.unknownpanel"));
        
        return warnings;
    }

    private string GetDisplayRecommendation(DisplayTier tier)
    {
        return tier switch
        {
            DisplayTier.Premium => _l.Get("advisor.display.rec.excellent"),
            DisplayTier.HighEnd => _l.Get("advisor.display.rec.great"),
            DisplayTier.Gaming => _l.Get("advisor.display.rec.gaming"),
            DisplayTier.Standard => _l.Get("advisor.display.rec.good"),
            DisplayTier.Basic => _l.Get("advisor.display.rec.basic"),
            _ => _l.Get("advisor.display.rec.limited")
        };
    }
    #endregion

    #region Temperature Analysis
    public TemperatureAssessment AnalyzeTemperature(double cpuTempC, double gpuTempC, bool isUnderLoad)
    {
        var cpuStatus = GetTempStatus(cpuTempC, isUnderLoad, true);
        var gpuStatus = GetTempStatus(gpuTempC, isUnderLoad, false);
        var warnings = GetTempWarnings(cpuTempC, gpuTempC, isUnderLoad);
        var recommendation = GetTempRecommendation(cpuTempC, gpuTempC, isUnderLoad);
        var needsCooling = (isUnderLoad && (cpuTempC > 90 || gpuTempC > 85)) || 
                          (!isUnderLoad && (cpuTempC > 60 || gpuTempC > 50));

        return new TemperatureAssessment(
            CpuTempC: cpuTempC,
            GpuTempC: gpuTempC,
            IsUnderLoad: isUnderLoad,
            CpuStatus: cpuStatus,
            GpuStatus: gpuStatus,
            Warnings: warnings,
            Recommendation: recommendation,
            NeedsCoolingImprovement: needsCooling
        );
    }

    private string GetTempStatus(double tempC, bool isUnderLoad, bool isCpu)
    {
        if (isUnderLoad)
        {
            if (tempC < 70) return _l.Get("advisor.temp.status.excellent");
            if (tempC < 80) return _l.Get("advisor.temp.status.good");
            if (tempC < 90) return _l.Get("advisor.temp.status.warm");
            if (tempC < 95) return _l.Get("advisor.temp.status.hot");
            return _l.Get("advisor.temp.status.critical");
        }
        else
        {
            if (tempC < 45) return _l.Get("advisor.temp.status.excellent");
            if (tempC < 55) return _l.Get("advisor.temp.status.good");
            if (tempC < 65) return _l.Get("advisor.temp.status.warm");
            if (tempC < 75) return _l.Get("advisor.temp.status.hot");
            return _l.Get("advisor.temp.status.critical");
        }
    }

    private List<string> GetTempWarnings(double cpuTempC, double gpuTempC, bool isUnderLoad)
    {
        var warnings = new List<string>();
        
        if (isUnderLoad)
        {
            if (cpuTempC > 95) warnings.Add(_l.Get("advisor.temp.warn.cputhrottling"));
            else if (cpuTempC > 90) warnings.Add(_l.Get("advisor.temp.warn.cpuhot"));
            
            if (gpuTempC > 90) warnings.Add(_l.Get("advisor.temp.warn.gputhrottling"));
            else if (gpuTempC > 85) warnings.Add(_l.Get("advisor.temp.warn.gpuhot"));
        }
        else
        {
            // Idle temperature assessment (based on real-world expertise)
            if (cpuTempC > 70)
                warnings.Add("CPU idle >70°C — critical cooling issue, thermal paste likely dead or fan broken");
            else if (cpuTempC > 60)
                warnings.Add("CPU idle >60°C — thermal paste likely dried, needs servicing");
            else if (cpuTempC > 55)
                warnings.Add(_l.Get("advisor.temp.warn.cpuidlehigh"));
            
            if (gpuTempC > 55) warnings.Add(_l.Get("advisor.temp.warn.gpuidlehigh"));
        }
        
        // CPU vs GPU temperature delta check (asymmetric cooling detection)
        if (cpuTempC > 0 && gpuTempC > 0)
        {
            var delta = Math.Abs(cpuTempC - gpuTempC);
            if (delta > 30 && !isUnderLoad)
                warnings.Add($"CPU/GPU temp difference is {delta:F0}°C — possible asymmetric cooling issue");
        }
        
        return warnings;
    }

    private string GetTempRecommendation(double cpuTempC, double gpuTempC, bool isUnderLoad)
    {
        var maxTemp = Math.Max(cpuTempC, gpuTempC);
        
        if (isUnderLoad)
        {
            if (maxTemp < 75) return _l.Get("advisor.temp.rec.excellent");
            if (maxTemp < 85) return _l.Get("advisor.temp.rec.good");
            if (maxTemp < 92) return _l.Get("advisor.temp.rec.repaste");
            return _l.Get("advisor.temp.rec.coolingpad");
        }
        else
        {
            if (maxTemp < 50) return _l.Get("advisor.temp.rec.excellent");
            if (maxTemp < 60) return _l.Get("advisor.temp.rec.good");
            return _l.Get("advisor.temp.rec.checkfans");
        }
    }
    #endregion


    #region Overall Assessment
    public OverallAssessment AnalyzeOverall(CpuAssessment? cpu, RamAssessment? ram, StorageAssessment? storage, 
        GpuAssessment? gpu, BatteryAssessment? battery, DisplayAssessment? display)
    {
        var scores = new List<int>();
        var strengths = new List<string>();
        var weaknesses = new List<string>();
        var recommendations = new List<string>();
        var useCases = new List<string>();

        // CPU Analysis
        if (cpu != null)
        {
            scores.Add(cpu.PerformanceRating);
            if (cpu.Tier >= CpuTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.cpu"));
            else if (cpu.Tier >= CpuTier.MidRange) strengths.Add(_l.Get("advisor.overall.strength.cpu.mid"));
            if (cpu.ShouldUpgrade) weaknesses.Add(_l.Get("advisor.overall.weakness.cpu"));
        }

        // RAM Analysis
        if (ram != null)
        {
            scores.Add(ram.Tier switch { 
                RamTier.Professional => 100, 
                RamTier.HighEnd => 90, 
                RamTier.Standard => 75, 
                RamTier.Basic => 60, 
                _ => 40 
            });
            if (ram.Tier >= RamTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.ram"));
            else if (ram.Tier >= RamTier.Standard) strengths.Add(_l.Get("advisor.overall.strength.ram.mid"));
            if (ram.Tier <= RamTier.Basic) weaknesses.Add(_l.Get("advisor.overall.weakness.ram"));
        }

        // Storage Analysis
        if (storage != null)
        {
            scores.Add(storage.HealthPercent);
            if (storage.Tier >= StorageTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.storage"));
            if (storage.ShouldReplace) weaknesses.Add(_l.Get("advisor.overall.weakness.storage"));
            if (storage.Type == StorageType.HDD) recommendations.Add(_l.Get("advisor.overall.rec.upgradessd"));
        }

        // GPU Analysis
        if (gpu != null)
        {
            scores.Add(gpu.Tier switch { 
                GpuTier.Flagship => 100, 
                GpuTier.HighEnd => 90, 
                GpuTier.MidRange => 75, 
                GpuTier.Budget => 60, 
                GpuTier.Integrated => 50,
                _ => 40 
            });
            if (gpu.Tier >= GpuTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.gpu"));
            else if (gpu.Tier >= GpuTier.MidRange) strengths.Add(_l.Get("advisor.overall.strength.gpu.mid"));
            if (gpu.IsIntegrated) weaknesses.Add(_l.Get("advisor.overall.weakness.gpu"));
        }

        // Battery Analysis
        if (battery != null)
        {
            scores.Add((int)battery.HealthPercent);
            if (battery.Tier >= BatteryTier.Good) strengths.Add(_l.Get("advisor.overall.strength.battery"));
            if (battery.ShouldReplace) weaknesses.Add(_l.Get("advisor.overall.weakness.battery"));
            if (battery.Tier <= BatteryTier.Poor) recommendations.Add(_l.Get("advisor.overall.rec.replacebattery"));
        }

        // Display Analysis
        if (display != null)
        {
            scores.Add(display.Tier switch { DisplayTier.Premium => 100, DisplayTier.HighEnd => 90, DisplayTier.Gaming => 80, DisplayTier.Standard => 65, DisplayTier.Basic => 50, _ => 30 });
            if (display.Tier >= DisplayTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.display"));
            if (display.Tier <= DisplayTier.Basic) weaknesses.Add(_l.Get("advisor.overall.weakness.display"));
        }

        var overallScore = scores.Count > 0 ? (int)scores.Average() : 0;
        var tier = DetermineOverallTier(overallScore, weaknesses.Count);
        var verdict = GetOverallVerdict(tier, cpu, ram, gpu);
        
        // Determine use cases
        var isGoodForGaming = (cpu?.IsGoodForGaming ?? false) && (gpu?.IsGoodForGaming ?? false) && (ram?.IsGoodForGaming ?? false);
        var isGoodForWork = (cpu?.IsGoodForWork ?? false) && (ram?.IsGoodForWork ?? false);
        var isGoodForCreative = (cpu?.IsGoodForCreative ?? false) && (gpu?.IsGoodForCreative ?? false) && (ram?.IsGoodForCreative ?? false);
        
        if (isGoodForGaming) useCases.Add(_l.Get("advisor.overall.usecase.gaming"));
        if (isGoodForWork) useCases.Add(_l.Get("advisor.overall.usecase.work"));
        if (isGoodForCreative) useCases.Add(_l.Get("advisor.overall.usecase.creative"));
        if (battery?.Tier >= BatteryTier.Good) useCases.Add(_l.Get("advisor.overall.usecase.portable"));
        if (useCases.Count == 0) useCases.Add(_l.Get("advisor.overall.usecase.basic"));

        var isWorthBuying = tier >= OverallTier.Average && weaknesses.Count <= 2;

        return new OverallAssessment(
            OverallScore: overallScore,
            Tier: tier,
            Verdict: verdict,
            Strengths: strengths,
            Weaknesses: weaknesses,
            Recommendations: recommendations,
            SuggestedUseCases: useCases,
            IsGoodForGaming: isGoodForGaming,
            IsGoodForWork: isGoodForWork,
            IsGoodForCreative: isGoodForCreative,
            IsWorthBuying: isWorthBuying
        );
    }

    private OverallTier DetermineOverallTier(int score, int weaknessCount)
    {
        if (score >= 85 && weaknessCount <= 1) return OverallTier.Excellent;
        if (score >= 70 && weaknessCount <= 2) return OverallTier.Good;
        if (score >= 55) return OverallTier.Average;
        if (score >= 40) return OverallTier.BelowAverage;
        return OverallTier.Poor;
    }

    private string GetOverallVerdict(OverallTier tier, CpuAssessment? cpu, RamAssessment? ram, GpuAssessment? gpu)
    {
        // 1. Bottleneck check first (Critical insights)
        if (cpu != null && cpu.Tier >= CpuTier.MidRange)
        {
            // High CPU but low RAM
            if (ram != null && ram.TotalGB < 16 && cpu.Tier >= CpuTier.HighEnd)
                return _l.Get("advisor.overall.verdict.unbalanced_ram");
            
            // High end CPU with integrated graphics (unless it's Apple Silicon which handles it well)
            bool isApple = cpu.CpuName.ToLower().Contains("apple") || cpu.CpuName.ToLower().Contains("m1") || cpu.CpuName.ToLower().Contains("m2") || cpu.CpuName.ToLower().Contains("m3");
            if (cpu.Tier >= CpuTier.HighEnd && (gpu == null || gpu.IsIntegrated) && !isApple)
                 return _l.Get("advisor.overall.verdict.unbalanced_gpu");
        }

        // 2. Specialized profiles for good machines
        if (tier >= OverallTier.Good)
        {
            if (gpu != null && gpu.Tier >= GpuTier.HighEnd && cpu != null && cpu.Tier >= CpuTier.HighEnd)
                return _l.Get("advisor.overall.verdict.gaming_beast");
            
            if (cpu != null && cpu.Tier >= CpuTier.HighEnd && ram != null && ram.TotalGB >= 32)
                return _l.Get("advisor.overall.verdict.workstation");
        }

        // 3. Fallback to standard tiered verdicts
        return tier switch
        {
            OverallTier.Excellent => _l.Get("advisor.overall.verdict.excellent"),
            OverallTier.Good => _l.Get("advisor.overall.verdict.good"),
            OverallTier.Average => _l.Get("advisor.overall.verdict.average"),
            OverallTier.BelowAverage => _l.Get("advisor.overall.verdict.belowaverage"),
            _ => _l.Get("advisor.overall.verdict.poor")
        };
    }
    #endregion

    #region Thermal Throttling Detection
    /// <summary>
    /// Detect thermal throttling by comparing current clock speed vs base clock.
    /// Delegates to CpuThrottleCheckService.EvaluateQuickThrottle — the shared,
    /// temperature-gated tier logic (single source of truth for throttle
    /// verdicts across stress test, temperature monitor, and advisor).
    /// </summary>
    public static (bool IsThrottling, string Severity, string? Warning) DetectThermalThrottling(
        float baseClockMhz, float currentClockMhz, float cpuTempC)
        => CpuThrottleCheckService.EvaluateQuickThrottle(baseClockMhz, currentClockMhz, cpuTempC);
    #endregion

    #region Lid / Hinge Sensor Detection
    /// <summary>
    /// Detect lid sensor, accelerometer (for convertibles), and hinge reliability.
    /// </summary>
    public static LidSensorInfo DetectLidSensor()
    {
        bool hasLidSensor = false;
        bool hasAccelerometer = false;
        bool isConvertible = false;
        string? warning = null;

        try
        {
            // Check lid sensor reliability via registry
            using var powerKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Power");
            if (powerKey != null)
            {
                var lidReliable = powerKey.GetValue("LidNotifyReliable");
                hasLidSensor = true; // If the key exists, lid sensor is present
                if (lidReliable is int val && val == 0)
                    warning = "⚠️ Lid sensor reported as unreliable — hinge sensor may be damaged or disconnected";
            }
        }
        catch { /* Registry not accessible */ }

        try
        {
            // Check for accelerometer/gyroscope via WMI (convertible detection)
            using var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT * FROM Win32_PnPEntity WHERE Name LIKE '%Accelerometer%' OR Name LIKE '%Gyroscope%' OR Name LIKE '%Sensor Hub%'");
            var results = searcher.Get();
            hasAccelerometer = results.Count > 0;
            
            // Check for convertible/tablet mode capability
            using var chassisSearcher = new System.Management.ManagementObjectSearcher(
                "SELECT * FROM Win32_SystemEnclosure");
            foreach (System.Management.ManagementObject obj in chassisSearcher.Get())
            {
                var types = obj["ChassisTypes"] as ushort[];
                if (types != null)
                {
                    // Type 31 = Convertible, 32 = Detachable
                    isConvertible = types.Any(t => t == 31 || t == 32);
                }
            }
        }
        catch { /* WMI query failed */ }

        if (!hasLidSensor)
            warning = "ℹ️ Lid sensor not detected — lid close/open actions may not trigger sleep";

        return new LidSensorInfo(hasLidSensor, hasAccelerometer, isConvertible, warning);
    }
    #endregion
}
