namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Cơ sở dữ liệu tham chiếu phần cứng toàn diện
/// Cung cấp thông tin đánh giá và nguồn tham chiếu cho mọi bài test
/// 
/// === NGUỒN DỮ LIỆU (Open Source / Public) ===
/// 
/// CPU:
/// - Geekbench 6 Browser (browser.geekbench.com) - CC BY 4.0
/// - OpenBenchmarking.org / Phoronix Test Suite - GPL v3
/// - PassMark CPU Benchmark (cpubenchmark.net) - Public
/// - Cinebench R23/R24 scores - Public benchmarks
/// - NotebookCheck.net - Public laptop reviews
/// - AnandTech Bench (archived) - Public
/// 
/// GPU:
/// - TechPowerUp GPU Database (techpowerup.com/gpu-specs) - Public
/// - 3DMark Database (3dmark.com) - Public scores
/// - OpenBenchmarking.org - GPL v3
/// - NotebookCheck GPU Benchmarks - Public
/// - Tom's Hardware GPU Hierarchy - Public
/// 
/// RAM:
/// - JEDEC Standards (jedec.org) - Industry standard
/// - Crucial Memory Advisor - Public specs
/// - Kingston Memory Search - Public specs
/// 
/// Storage:
/// - CrystalDiskMark Database - Public
/// - Tom's Hardware SSD Charts - Public
/// - AnandTech SSD Bench - Public
/// - StorageReview.com - Public benchmarks
/// 
/// Battery:
/// - Battery University (batteryuniversity.com) - Public education
/// - IEEE Battery Standards - Industry standard
/// - Laptop manufacturer specs - Public
/// 
/// Temperature:
/// - Intel ARK (ark.intel.com) - Official specs
/// - AMD Product Specs - Official
/// - NVIDIA Thermal Specs - Official
/// - Tom's Hardware Thermal Testing - Public
/// 
/// Cập nhật: Tháng 3/2026
/// </summary>
public interface IHardwareReferenceDatabase
{
    // CPU
    RefCpuData? GetCpuReference(string cpuName);
    RefCpuAssessment AssessCpu(string cpuName, int cores, int threads, double clockGHz, int benchScore);
    
    // RAM
    RefRamData GetRamReference(int speedMHz, string type);
    RefRamAssessment AssessRam(double totalGB, int speedMHz, int modules, int slots);
    
    // GPU
    RefGpuData? GetGpuReference(string gpuName);
    RefGpuAssessment AssessGpu(string gpuName, double vramGB, int benchScore);
    
    // Storage
    RefStorageData GetStorageReference(string type, string interfaceType);
    RefStorageAssessment AssessStorage(string model, string type, double capacityGB, double readMBps, double writeMBps, int healthPercent);
    
    // Battery
    RefBatteryData GetBatteryReference();
    RefBatteryAssessment AssessBattery(double designWh, double currentWh, int cycles, double healthPercent);
    
    // Temperature
    RefTemperatureData GetTemperatureReference(string component);
    RefTemperatureAssessment AssessTemperature(double cpuTemp, double gpuTemp, double ssdTemp, bool isStressTest, string? cpuName = null, string? gpuName = null);
    
    // Sources
    string GetAllSources();
}

public class HardwareReferenceDatabase : IHardwareReferenceDatabase
{
    private readonly ILocalizationService _localization;
    
    public HardwareReferenceDatabase(ILocalizationService localization)
    {
        _localization = localization;
    }
    
    /// <summary>Shorthand for localized string lookup</summary>
    private string L(string key) => _localization.Get(key);

    #region === CPU DATABASE ===
    
    // Nguồn: Geekbench 6, Cinebench R23, PassMark, NotebookCheck
    // Format: Name -> (SingleCore, MultiCore, Tier, TDP, MaxTemp, ReleaseYear, Source)
    private static readonly Dictionary<string, RefCpuData> CpuDb = new()
    {
        // === DESKTOP VARIANTS (F/KF/KS/non-K) ===
        // F-suffix = no iGPU, KF = unlocked + no iGPU, KS = binned K
        
        // 9th Gen Desktop
        ["i5-9400f"] = new("Intel Core i5-9400F", 1350, 4800, "Desktop Mid-Range", 65, 100, 2019, "Geekbench 6 / PassMark"),

        // === Additional desktop models ===
        ["i7-14700"] = new("Intel Core i7-14700", 2850, 22000, "Desktop High-End", 65, 100, 2023, "Geekbench 6 / PassMark"),
        ["i7-2600k"] = new("Intel Core i7-2600K", 1450, 5100, "Desktop High-End", 95, 115, 2011, "Geekbench 6 / PassMark"),
        ["ryzen 7 7800x3d"] = new("AMD Ryzen 7 7800X3D", 2150, 7100, "Desktop High-End", 120, 90, 2023, "Geekbench 6 / PassMark"),
        ["i5-9400"] = new("Intel Core i5-9400", 1350, 4800, "Desktop Mid-Range", 65, 100, 2019, "Geekbench 6 / PassMark"),
        ["i9-9900k"] = new("Intel Core i9-9900K", 1700, 10000, "Desktop Flagship", 95, 100, 2018, "Geekbench 6 / Cinebench R23"),
        
        // 10th Gen Desktop
        ["i5-10400f"] = new("Intel Core i5-10400F", 1500, 6000, "Desktop Mid-Range", 65, 100, 2020, "Geekbench 6 / PassMark"),
        ["i5-10400"] = new("Intel Core i5-10400", 1500, 6000, "Desktop Mid-Range", 65, 100, 2020, "Geekbench 6 / PassMark"),
        ["i9-10900k"] = new("Intel Core i9-10900K", 1800, 11000, "Desktop Flagship", 125, 100, 2020, "Geekbench 6 / Cinebench R23"),
        
        // 11th Gen Desktop
        ["i5-11400f"] = new("Intel Core i5-11400F", 1700, 8500, "Desktop Mid-Range", 65, 100, 2021, "Geekbench 6 / PassMark"),
        ["i5-11400"] = new("Intel Core i5-11400", 1700, 8500, "Desktop Mid-Range", 65, 100, 2021, "Geekbench 6 / PassMark"),
        ["i9-11900k"] = new("Intel Core i9-11900K", 2050, 11500, "Desktop Flagship", 125, 100, 2021, "Geekbench 6 / Cinebench R23"),
        
        // 12th Gen Desktop 
        ["i5-12400f"] = new("Intel Core i5-12400F", 2100, 11000, "Desktop Mid-Range", 65, 100, 2022, "Geekbench 6 / PassMark"),
        ["i5-12400"] = new("Intel Core i5-12400", 2100, 11000, "Desktop Mid-Range", 65, 100, 2022, "Geekbench 6 / PassMark"),
        ["i5-12600"] = new("Intel Core i5-12600", 2200, 12500, "Desktop Mid-Range", 65, 100, 2022, "Geekbench 6 / PassMark"),
        ["i5-12600k"] = new("Intel Core i5-12600K", 2400, 15000, "Desktop Mid-High", 125, 100, 2021, "Geekbench 6 / Cinebench R23"),
        ["i9-12900k"] = new("Intel Core i9-12900K", 2650, 21000, "Desktop Flagship", 125, 100, 2021, "Geekbench 6 / Cinebench R23"),
        ["i9-12900ks"] = new("Intel Core i9-12900KS", 2700, 22000, "Desktop Flagship", 150, 100, 2022, "Geekbench 6 / Cinebench R23"),
        ["i7-12700k"] = new("Intel Core i7-12700K", 2500, 18000, "Desktop High-End", 125, 100, 2021, "Geekbench 6 / Cinebench R23"),
        ["i7-12700"] = new("Intel Core i7-12700", 2400, 16000, "Desktop High-End", 65, 100, 2022, "Geekbench 6 / PassMark"),
        
        // 13th Gen Desktop
        ["i5-13400f"] = new("Intel Core i5-13400F", 2300, 13500, "Desktop Mid-Range", 65, 100, 2023, "Geekbench 6 / PassMark"),
        ["i5-13400"] = new("Intel Core i5-13400", 2300, 13500, "Desktop Mid-Range", 65, 100, 2023, "Geekbench 6 / PassMark"),
        ["i5-13500"] = new("Intel Core i5-13500", 2450, 15000, "Desktop Mid-Range", 65, 100, 2023, "Geekbench 6 / PassMark"),
        ["i7-13700"] = new("Intel Core i7-13700", 2700, 20000, "Desktop High-End", 65, 100, 2023, "Geekbench 6 / PassMark"),
        ["i7-13700kf"] = new("Intel Core i7-13700KF", 2850, 22000, "Desktop High-End", 125, 100, 2022, "Geekbench 6 / Cinebench R23"),
        ["i9-13900kf"] = new("Intel Core i9-13900KF", 3100, 27000, "Desktop Flagship", 125, 100, 2022, "Geekbench 6 / Cinebench R23"),
        ["i9-13900hx"] = new("Intel Core i9-13900HX", 2800, 20000, "Mobile Flagship", 55, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // 14th Gen Desktop
        ["i5-14400f"] = new("Intel Core i5-14400F", 2350, 14000, "Desktop Mid-Range", 65, 100, 2024, "Geekbench 6 / PassMark"),
        ["i5-14400"] = new("Intel Core i5-14400", 2350, 14000, "Desktop Mid-Range", 65, 100, 2024, "Geekbench 6 / PassMark"),
        
        // Core Ultra Series 2 - Arrow Lake Mobile H/HX (2024)
        ["core ultra 9 285hx"] = new("Intel Core Ultra 9 285HX", 2950, 23000, "Mobile Flagship", 55, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 9 285h"] = new("Intel Core Ultra 9 285H", 2850, 20000, "Mobile High-End", 45, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 265hx"] = new("Intel Core Ultra 7 265HX", 2800, 20000, "Mobile High-End", 55, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 265h"] = new("Intel Core Ultra 7 265H", 2700, 17000, "Mobile High-End", 45, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 235h"] = new("Intel Core Ultra 5 235H", 2500, 14000, "Mobile Mid-Range", 45, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 225hx"] = new("Intel Core Ultra 5 225HX", 2450, 13000, "Mobile Mid-Range", 55, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 255h"] = new("Intel Core Ultra 7 255H", 2600, 16000, "Mobile High-End", 45, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 225h"] = new("Intel Core Ultra 5 225H", 2400, 13000, "Mobile Mid-Range", 45, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 235hx"] = new("Intel Core Ultra 5 235HX", 2500, 14500, "Mobile Mid-Range", 55, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 255u"] = new("Intel Core Ultra 7 255U", 2400, 10000, "Mobile Ultrabook", 15, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 265u"] = new("Intel Core Ultra 7 265U", 2500, 11000, "Mobile Ultrabook", 15, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 235u"] = new("Intel Core Ultra 5 235U", 2250, 9500, "Mobile Ultrabook", 15, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["core ultra 3 215u"] = new("Intel Core Ultra 3 215U", 2000, 7000, "Mobile Entry", 15, 100, 2025, "Geekbench 6 / NotebookCheck"),
        
        // Intel 7th Gen (still found in used systems)
        ["i7-7700hq"] = new("Intel Core i7-7700HQ", 1350, 4500, "Mobile High-End", 45, 100, 2017, "Geekbench 6 / NotebookCheck"),
        ["i7-7700k"] = new("Intel Core i7-7700K", 1500, 5500, "Desktop High-End", 91, 100, 2017, "Geekbench 6 / Cinebench R23"),
        ["i7-7600u"] = new("Intel Core i7-7600U", 1180, 2500, "Mobile Ultrabook", 15, 100, 2017, "Geekbench 6 / NotebookCheck"),
        ["i7-7500u"] = new("Intel Core i7-7500U", 1120, 2350, "Mobile Ultrabook", 15, 100, 2016, "Geekbench 6 / NotebookCheck"),
        ["i5-7300u"] = new("Intel Core i5-7300U", 1080, 2250, "Mobile Ultrabook", 15, 100, 2017, "Geekbench 6 / NotebookCheck"),
        ["i5-7200u"] = new("Intel Core i5-7200U", 1020, 2150, "Mobile Ultrabook", 15, 100, 2016, "Geekbench 6 / NotebookCheck"),
        ["i7-8700k"] = new("Intel Core i7-8700K", 1550, 6500, "Desktop High-End", 95, 100, 2017, "Geekbench 6 / Cinebench R23"),
        
        // Intel 6th Gen (used laptops)
        ["i7-6600u"] = new("Intel Core i7-6600U", 1080, 2300, "Mobile Ultrabook", 15, 100, 2015, "Geekbench 6 / NotebookCheck"),
        ["i7-6500u"] = new("Intel Core i7-6500U", 1020, 2150, "Mobile Ultrabook", 15, 100, 2015, "Geekbench 6 / NotebookCheck"),
        ["i5-6300u"] = new("Intel Core i5-6300U", 980, 2050, "Mobile Ultrabook", 15, 100, 2015, "Geekbench 6 / NotebookCheck"),
        ["i5-6200u"] = new("Intel Core i5-6200U", 950, 1950, "Mobile Ultrabook", 15, 100, 2015, "Geekbench 6 / NotebookCheck"),
        ["i7-6700hq"] = new("Intel Core i7-6700HQ", 1250, 3800, "Mobile High-End", 45, 100, 2015, "Geekbench 6 / NotebookCheck"),
        
        // AMD Athlon
        ["athlon silver 7120u"] = new("AMD Athlon Silver 7120U", 900, 2000, "Mobile Budget", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // Intel N-series
        ["n95"] = new("Intel N95", 1000, 2400, "Mobile Budget", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 5000 Desktop
        ["ryzen 9 5950x"] = new("AMD Ryzen 9 5950X", 2200, 22000, "Desktop Flagship", 105, 95, 2020, "Geekbench 6 / Cinebench R23"),
        ["ryzen 9 5900x"] = new("AMD Ryzen 9 5900X", 2100, 18000, "Desktop High-End", 105, 95, 2020, "Geekbench 6 / Cinebench R23"),
        
        // AMD Ryzen 3000 Desktop
        ["ryzen 9 3950x"] = new("AMD Ryzen 9 3950X", 1750, 16000, "Desktop Flagship", 105, 95, 2019, "Geekbench 6 / Cinebench R23"),
        
        // AMD Ryzen 4000 Mobile
        ["ryzen 7 4800h"] = new("AMD Ryzen 7 4800H", 1800, 10000, "Mobile High-End", 45, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 4500u"] = new("AMD Ryzen 5 4500U", 1500, 5000, "Mobile Ultrabook", 15, 100, 2020, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 3000 Mobile
        ["ryzen 5 3500u"] = new("AMD Ryzen 5 3500U", 1200, 3200, "Mobile Ultrabook", 15, 100, 2019, "Geekbench 6 / NotebookCheck"),
        // Intel Core Ultra Series 2 (2024-2025) - Arrow Lake
        ["core ultra 9 285k"] = new("Intel Core Ultra 9 285K", 3400, 27000, "Desktop Flagship", 125, 100, 2024, "Geekbench 6 / Cinebench R23"),
        ["core ultra 7 265k"] = new("Intel Core Ultra 7 265K", 3100, 23000, "Desktop High-End", 125, 100, 2024, "Geekbench 6 / Cinebench R23"),
        ["core ultra 5 245k"] = new("Intel Core Ultra 5 245K", 2800, 19000, "Desktop Mid-Range", 125, 100, 2024, "Geekbench 6 / Cinebench R23"),
        
        // Core Ultra 200S Plus - Arrow Lake Refresh (March 2026)
        ["core ultra 7 270k plus"] = new("Intel Core Ultra 7 270K Plus", 3250, 25000, "Desktop High-End", 125, 100, 2026, "Geekbench 6 / Cinebench R23"),
        ["core ultra 5 250k plus"] = new("Intel Core Ultra 5 250K Plus", 2950, 20000, "Desktop Mid-Range", 125, 100, 2026, "Geekbench 6 / Cinebench R23"),
        ["core ultra 7 270kf plus"] = new("Intel Core Ultra 7 270KF Plus", 3250, 25000, "Desktop High-End", 125, 100, 2026, "Geekbench 6 / Cinebench R23"),
        ["core ultra 5 250kf plus"] = new("Intel Core Ultra 5 250KF Plus", 2950, 20000, "Desktop Mid-Range", 125, 100, 2026, "Geekbench 6 / Cinebench R23"),
        
        // Intel Core Ultra Mobile - Lunar Lake (2024)
        ["core ultra 9 288v"] = new("Intel Core Ultra 9 288V", 2900, 14500, "Mobile Flagship", 30, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 268v"] = new("Intel Core Ultra 7 268V", 2700, 13000, "Mobile High-End", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 258v"] = new("Intel Core Ultra 7 258V", 2600, 12500, "Mobile High-End", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 238v"] = new("Intel Core Ultra 5 238V", 2400, 11000, "Mobile Mid-Range", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 228v"] = new("Intel Core Ultra 5 228V", 2300, 10500, "Mobile Mid-Range", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // Intel Core Ultra Series 1 - Meteor Lake (2023-2024)
        ["core ultra 9 185h"] = new("Intel Core Ultra 9 185H", 2650, 15000, "Mobile Flagship", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 155h"] = new("Intel Core Ultra 7 155H", 2450, 13500, "Mobile High-End", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["core ultra 7 155u"] = new("Intel Core Ultra 7 155U", 2350, 10500, "Mobile Ultrabook", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 125h"] = new("Intel Core Ultra 5 125H", 2250, 11500, "Mobile Mid-Range", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 125u"] = new("Intel Core Ultra 5 125U", 2150, 9000, "Mobile Ultrabook", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // Intel Core Ultra 200V - Arrow Lake Mobile (2024)
        ["core ultra 7 256v"] = new("Intel Core Ultra 7 256V", 2550, 12000, "Mobile High-End", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 236v"] = new("Intel Core Ultra 5 236V", 2350, 10800, "Mobile Mid-Range", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 226v"] = new("Intel Core Ultra 5 226V", 2250, 10200, "Mobile Mid-Range", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["core ultra 5 225u"] = new("Intel Core Ultra 5 225U", 2100, 9500, "Mobile Ultrabook", 15, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // Intel 14th Gen - Raptor Lake Refresh (2023-2024)
        ["i9-14900k"] = new("Intel Core i9-14900K", 3200, 28000, "Desktop Flagship", 125, 100, 2023, "Geekbench 6 / Cinebench R23"),
        ["i7-14700k"] = new("Intel Core i7-14700K", 2950, 24500, "Desktop High-End", 125, 100, 2023, "Geekbench 6 / Cinebench R23"),
        ["i5-14600k"] = new("Intel Core i5-14600K", 2750, 18500, "Desktop Mid-Range", 125, 100, 2023, "Geekbench 6 / Cinebench R23"),
        ["i9-14900hx"] = new("Intel Core i9-14900HX", 2900, 22000, "Mobile Flagship", 55, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i7-14700hx"] = new("Intel Core i7-14700HX", 2700, 19000, "Mobile High-End", 55, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // Intel 13th Gen - Raptor Lake (2022-2023)
        ["i9-13900k"] = new("Intel Core i9-13900K", 3100, 27000, "Desktop Flagship", 125, 100, 2022, "Geekbench 6 / Cinebench R23"),
        ["i7-13700k"] = new("Intel Core i7-13700K", 2850, 22000, "Desktop High-End", 125, 100, 2022, "Geekbench 6 / Cinebench R23"),
        ["i5-13600k"] = new("Intel Core i5-13600K", 2650, 17500, "Desktop Mid-Range", 125, 100, 2022, "Geekbench 6 / Cinebench R23"),
        ["i9-13900h"] = new("Intel Core i9-13900H", 2700, 17000, "Mobile Flagship", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i7-13700h"] = new("Intel Core i7-13700H", 2500, 14500, "Mobile High-End", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i5-13500h"] = new("Intel Core i5-13500H", 2300, 12000, "Mobile Mid-Range", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 9000 Series - Zen 5 (2024)
        ["ryzen 9 9950x"] = new("AMD Ryzen 9 9950X", 3350, 29000, "Desktop Flagship", 170, 95, 2024, "Geekbench 6 / Cinebench R23"),
        ["ryzen 9 9900x"] = new("AMD Ryzen 9 9900X", 3200, 25000, "Desktop High-End", 120, 95, 2024, "Geekbench 6 / Cinebench R23"),
        ["ryzen 7 9700x"] = new("AMD Ryzen 7 9700X", 2950, 18500, "Desktop Mid-High", 65, 95, 2024, "Geekbench 6 / Cinebench R23"),
        ["ryzen 5 9600x"] = new("AMD Ryzen 5 9600X", 2800, 15500, "Desktop Mid-Range", 65, 95, 2024, "Geekbench 6 / Cinebench R23"),
        
        // AMD Ryzen AI 300 Mobile - Zen 5 (2024)
        ["ryzen ai 9 hx 370"] = new("AMD Ryzen AI 9 HX 370", 2850, 16000, "Mobile Flagship", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen ai 9 hx 365"] = new("AMD Ryzen AI 9 HX 365", 2750, 15000, "Mobile High-End", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen ai 7 350"] = new("AMD Ryzen AI 7 350", 2500, 12500, "Mobile Mid-Range", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 7000 Series - Zen 4 (2022-2023)
        ["ryzen 9 7950x"] = new("AMD Ryzen 9 7950X", 2900, 26000, "Desktop Flagship", 170, 95, 2022, "Geekbench 6 / Cinebench R23"),
        ["ryzen 9 7900x"] = new("AMD Ryzen 9 7900X", 2800, 22000, "Desktop High-End", 170, 95, 2022, "Geekbench 6 / Cinebench R23"),
        ["ryzen 7 7700x"] = new("AMD Ryzen 7 7700X", 2650, 15000, "Desktop Mid-High", 105, 95, 2022, "Geekbench 6 / Cinebench R23"),
        ["ryzen 5 7600x"] = new("AMD Ryzen 5 7600X", 2550, 12500, "Desktop Mid-Range", 105, 95, 2022, "Geekbench 6 / Cinebench R23"),
        ["ryzen 9 7945hx"] = new("AMD Ryzen 9 7945HX", 2750, 23000, "Mobile Flagship", 55, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 7840hs"] = new("AMD Ryzen 7 7840HS", 2500, 14000, "Mobile High-End", 35, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 7640hs"] = new("AMD Ryzen 5 7640HS", 2350, 11500, "Mobile Mid-Range", 35, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // Apple Silicon (2023-2024)
        ["m3 max"] = new("Apple M3 Max", 3100, 24000, "Mobile Flagship", 40, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["m3 pro"] = new("Apple M3 Pro", 2900, 17000, "Mobile High-End", 30, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["m3"] = new("Apple M3", 2700, 11000, "Mobile Mid-Range", 22, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["m4"] = new("Apple M4", 3000, 14000, "Mobile High-End", 25, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["m4 pro"] = new("Apple M4 Pro", 3200, 22000, "Mobile Flagship", 35, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["m4 max"] = new("Apple M4 Max", 3400, 28000, "Mobile Flagship", 45, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // Apple M5 Silicon (2025-2026)
        ["m5"] = new("Apple M5", 3250, 16000, "Mobile High-End", 25, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["m5 pro"] = new("Apple M5 Pro", 3800, 26000, "Mobile Flagship", 35, 100, 2026, "Geekbench 6 / NotebookCheck"),
        ["m5 max"] = new("Apple M5 Max", 4268, 29233, "Mobile Flagship", 45, 100, 2026, "Geekbench 6 / NotebookCheck"),
        
        // Qualcomm Snapdragon X (2024)
        ["snapdragon x elite"] = new("Qualcomm Snapdragon X Elite", 2700, 15000, "Mobile High-End", 23, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["snapdragon x plus"] = new("Qualcomm Snapdragon X Plus", 2400, 12000, "Mobile Mid-Range", 23, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // Intel 12th Gen - Alder Lake (2022) - COMMONLY MISSING
        ["i9-12900h"] = new("Intel Core i9-12900H", 2500, 16500, "Mobile Flagship", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i9-12900hk"] = new("Intel Core i9-12900HK", 2550, 17000, "Mobile Flagship", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i7-12700h"] = new("Intel Core i7-12700H", 2350, 14000, "Mobile High-End", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i7-12650h"] = new("Intel Core i7-12650H", 2250, 12500, "Mobile High-End", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i5-12500h"] = new("Intel Core i5-12500H", 2150, 11500, "Mobile Mid-Range", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i5-12450h"] = new("Intel Core i5-12450H", 2050, 9500, "Mobile Mid-Range", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i7-1260p"] = new("Intel Core i7-1260P", 2200, 10000, "Mobile Ultrabook", 28, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i7-1255u"] = new("Intel Core i7-1255U", 2100, 8500, "Mobile Ultrabook", 15, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i5-1240p"] = new("Intel Core i5-1240P", 2050, 9000, "Mobile Ultrabook", 28, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i5-1235u"] = new("Intel Core i5-1235U", 1950, 7500, "Mobile Ultrabook", 15, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["i3-1215u"] = new("Intel Core i3-1215U", 1800, 5500, "Mobile Entry", 15, 100, 2022, "Geekbench 6 / NotebookCheck"),
        
        // Intel 11th Gen - Tiger Lake (2020-2021)
        ["i7-11800h"] = new("Intel Core i7-11800H", 2200, 12000, "Mobile High-End", 45, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["i7-11850h"] = new("Intel Core i7-11850H", 2250, 12500, "Mobile High-End", 45, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["i7-11370h"] = new("Intel Core i7-11370H", 2000, 7500, "Mobile Mid-Range", 35, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["i5-11400h"] = new("Intel Core i5-11400H", 1950, 9500, "Mobile Mid-Range", 45, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["i7-1185g7"] = new("Intel Core i7-1185G7", 2000, 6500, "Mobile Ultrabook", 28, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["i7-1165g7"] = new("Intel Core i7-1165G7", 1900, 6000, "Mobile Ultrabook", 28, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["i5-1135g7"] = new("Intel Core i5-1135G7", 1750, 5500, "Mobile Ultrabook", 28, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["i3-1115g4"] = new("Intel Core i3-1115G4", 1550, 3500, "Mobile Entry", 28, 100, 2020, "Geekbench 6 / NotebookCheck"),
        
        // Intel 10th Gen - Comet Lake / Ice Lake (2019-2020)
        ["i7-10875h"] = new("Intel Core i7-10875H", 2000, 10500, "Mobile High-End", 45, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["i7-10750h"] = new("Intel Core i7-10750H", 1850, 8500, "Mobile High-End", 45, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["i5-10500h"] = new("Intel Core i5-10500H", 1700, 7000, "Mobile Mid-Range", 45, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["i5-10300h"] = new("Intel Core i5-10300H", 1600, 6000, "Mobile Mid-Range", 45, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["i7-1065g7"] = new("Intel Core i7-1065G7", 1650, 5000, "Mobile Ultrabook", 15, 100, 2019, "Geekbench 6 / NotebookCheck"),
        ["i5-1035g1"] = new("Intel Core i5-1035G1", 1500, 4200, "Mobile Ultrabook", 15, 100, 2019, "Geekbench 6 / NotebookCheck"),
        ["i3-1005g1"] = new("Intel Core i3-1005G1", 1350, 3000, "Mobile Entry", 15, 100, 2019, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 6000 Series - Zen 3+ (2022)
        ["ryzen 9 6900hx"] = new("AMD Ryzen 9 6900HX", 2350, 14000, "Mobile Flagship", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["ryzen 9 6900hs"] = new("AMD Ryzen 9 6900HS", 2300, 13500, "Mobile High-End", 35, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 6800h"] = new("AMD Ryzen 7 6800H", 2200, 12500, "Mobile High-End", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 6800hs"] = new("AMD Ryzen 7 6800HS", 2150, 12000, "Mobile High-End", 35, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 6600h"] = new("AMD Ryzen 5 6600H", 2000, 9500, "Mobile Mid-Range", 45, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 6800u"] = new("AMD Ryzen 7 6800U", 2100, 10500, "Mobile Ultrabook", 28, 100, 2022, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 6600u"] = new("AMD Ryzen 5 6600U", 1950, 8500, "Mobile Ultrabook", 28, 100, 2022, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 5000 Series - Zen 3 (2021)
        ["ryzen 9 5900hx"] = new("AMD Ryzen 9 5900HX", 2200, 13000, "Mobile Flagship", 45, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 9 5900hs"] = new("AMD Ryzen 9 5900HS", 2150, 12500, "Mobile High-End", 35, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 5800h"] = new("AMD Ryzen 7 5800H", 2050, 11500, "Mobile High-End", 45, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 5800hs"] = new("AMD Ryzen 7 5800HS", 2000, 11000, "Mobile High-End", 35, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 5600h"] = new("AMD Ryzen 5 5600H", 1900, 8500, "Mobile Mid-Range", 45, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 5800u"] = new("AMD Ryzen 7 5800U", 1950, 8000, "Mobile Ultrabook", 15, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 5700u"] = new("AMD Ryzen 7 5700U", 1800, 7500, "Mobile Ultrabook", 15, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 5600u"] = new("AMD Ryzen 5 5600U", 1750, 6500, "Mobile Ultrabook", 15, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 5500u"] = new("AMD Ryzen 5 5500U", 1650, 6000, "Mobile Ultrabook", 15, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["ryzen 3 5300u"] = new("AMD Ryzen 3 5300U", 1500, 4000, "Mobile Entry", 15, 100, 2021, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 7000U Series - Zen 2/3 Refresh (2023) - Common budget laptops
        ["ryzen 7 7730u"] = new("AMD Ryzen 7 7730U", 1850, 7800, "Mobile Ultrabook", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 7530u"] = new("AMD Ryzen 5 7530U", 1700, 6200, "Mobile Ultrabook", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 7520u"] = new("AMD Ryzen 5 7520U", 1550, 5000, "Mobile Entry", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["ryzen 3 7320u"] = new("AMD Ryzen 3 7320U", 1450, 4200, "Mobile Entry", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 7840u"] = new("AMD Ryzen 7 7840U", 2400, 12500, "Mobile High-End", 28, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 7640u"] = new("AMD Ryzen 5 7640U", 2250, 10000, "Mobile Mid-Range", 28, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // Intel 14th Gen Mobile P/U (2024) - COMMONLY MISSING
        ["i7-14700h"] = new("Intel Core i7-14700H", 2650, 18000, "Mobile High-End", 45, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i5-14500h"] = new("Intel Core i5-14500H", 2400, 14000, "Mobile Mid-Range", 45, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i5-14450hx"] = new("Intel Core i5-14450HX", 2350, 13000, "Mobile Mid-Range", 55, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i7-1460p"] = new("Intel Core i7-1460P", 2300, 11000, "Mobile Ultrabook", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i5-1440p"] = new("Intel Core i5-1440P", 2150, 9500, "Mobile Ultrabook", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i7-1455u"] = new("Intel Core i7-1455U", 2200, 8800, "Mobile Ultrabook", 15, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i5-1435u"] = new("Intel Core i5-1435U", 2050, 7800, "Mobile Ultrabook", 15, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["i3-1415u"] = new("Intel Core i3-1415U", 1850, 5800, "Mobile Entry", 15, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // Intel 13th Gen Mobile P/U (2023) - COMMONLY MISSING
        ["i7-13620h"] = new("Intel Core i7-13620H", 2400, 13500, "Mobile High-End", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i5-13420h"] = new("Intel Core i5-13420H", 2200, 10500, "Mobile Mid-Range", 45, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i7-1360p"] = new("Intel Core i7-1360P", 2250, 10500, "Mobile Ultrabook", 28, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i5-1340p"] = new("Intel Core i5-1340P", 2100, 9200, "Mobile Ultrabook", 28, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i7-1355u"] = new("Intel Core i7-1355U", 2150, 8800, "Mobile Ultrabook", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i5-1345u"] = new("Intel Core i5-1345U", 2000, 7500, "Mobile Ultrabook", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i5-1335u"] = new("Intel Core i5-1335U", 1950, 7200, "Mobile Ultrabook", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["i3-1315u"] = new("Intel Core i3-1315U", 1800, 5300, "Mobile Entry", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen 8000 Mobile - Zen 4 Refresh (2024)
        ["ryzen 9 8945hs"] = new("AMD Ryzen 9 8945HS", 2650, 15500, "Mobile Flagship", 35, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 8845hs"] = new("AMD Ryzen 7 8845HS", 2500, 14000, "Mobile High-End", 35, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 8645hs"] = new("AMD Ryzen 5 8645HS", 2350, 11500, "Mobile Mid-Range", 35, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen 7 8840u"] = new("AMD Ryzen 7 8840U", 2400, 12500, "Mobile Ultrabook", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 8640u"] = new("AMD Ryzen 5 8640U", 2250, 10000, "Mobile Ultrabook", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen 5 8540u"] = new("AMD Ryzen 5 8540U", 2100, 8500, "Mobile Ultrabook", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen AI 300 Pro Series (2024)
        ["ryzen ai 9 hx 375"] = new("AMD Ryzen AI 9 HX 375", 2900, 16500, "Mobile Flagship", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen ai 7 pro 360"] = new("AMD Ryzen AI 7 PRO 360", 2600, 13000, "Mobile High-End", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        ["ryzen ai 5 340"] = new("AMD Ryzen AI 5 340", 2300, 10500, "Mobile Mid-Range", 28, 100, 2024, "Geekbench 6 / NotebookCheck"),
        
        // AMD Ryzen AI Max+ (Strix Halo) - Zen 5 + RDNA 3.5 iGPU (2025-2026)
        ["ryzen ai max+ pro 395"] = new("AMD Ryzen AI Max+ Pro 395", 3000, 19000, "Mobile Flagship", 45, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["ryzen ai max+ 395"] = new("AMD Ryzen AI Max+ 395", 3000, 19000, "Mobile Flagship", 45, 100, 2025, "Geekbench 6 / NotebookCheck"),
        ["ryzen ai max+ 392"] = new("AMD Ryzen AI Max+ 392", 2917, 18071, "Mobile Flagship", 45, 100, 2026, "Geekbench 6 / TechPowerUp"),
        ["ryzen ai max+ 388"] = new("AMD Ryzen AI Max+ 388", 2750, 14500, "Mobile High-End", 45, 100, 2026, "Geekbench 6 / NotebookCheck"),
        ["ryzen ai max 390"] = new("AMD Ryzen AI Max 390", 2850, 17000, "Mobile Flagship", 45, 100, 2025, "Geekbench 6 / NotebookCheck"),
        
        // Intel N-Series Budget (2023-2024) - Common in budget laptops
        ["n100"] = new("Intel N100", 1100, 2800, "Mobile Budget", 6, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["n200"] = new("Intel N200", 1150, 3000, "Mobile Budget", 6, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["n305"] = new("Intel N305", 1300, 4500, "Mobile Budget", 15, 100, 2023, "Geekbench 6 / NotebookCheck"),
        ["n97"] = new("Intel N97", 1050, 2500, "Mobile Budget", 12, 100, 2023, "Geekbench 6 / NotebookCheck"),
        
        // Intel 9th Gen - Coffee Lake Refresh (2019) - STILL COMMON IN USED LAPTOPS
        ["i9-9980hk"] = new("Intel Core i9-9980HK", 1700, 9000, "Mobile High-End", 45, 100, 2019, "Geekbench 6 / NotebookCheck"),
        ["i7-9750h"] = new("Intel Core i7-9750H", 1550, 6500, "Mobile High-End", 45, 100, 2019, "Geekbench 6 / NotebookCheck"),
        ["i5-9300h"] = new("Intel Core i5-9300H", 1400, 4800, "Mobile Mid-Range", 45, 100, 2019, "Geekbench 6 / NotebookCheck"),
        
        // Intel 8th Gen - Coffee Lake (2018) - STILL IN CIRCULATION
        ["i7-8750h"] = new("Intel Core i7-8750H", 1450, 5500, "Mobile High-End", 45, 100, 2018, "Geekbench 6 / NotebookCheck"),
        ["i7-8550u"] = new("Intel Core i7-8550U", 1350, 3800, "Mobile Ultrabook", 15, 100, 2018, "Geekbench 6 / NotebookCheck"),
        ["i5-8265u"] = new("Intel Core i5-8265U", 1250, 3200, "Mobile Ultrabook", 15, 100, 2018, "Geekbench 6 / NotebookCheck"),
        ["i5-8250u"] = new("Intel Core i5-8250U", 1200, 3000, "Mobile Ultrabook", 15, 100, 2018, "Geekbench 6 / NotebookCheck"),
        ["i3-8145u"] = new("Intel Core i3-8145U", 1100, 2200, "Mobile Entry", 15, 100, 2018, "Geekbench 6 / NotebookCheck"),
        
        // Intel Celeron / Pentium Budget (common in budget laptops)
        ["celeron n5100"] = new("Intel Celeron N5100", 700, 1800, "Mobile Budget", 6, 100, 2021, "Geekbench 6 / NotebookCheck"),
        ["celeron n4120"] = new("Intel Celeron N4120", 550, 1200, "Mobile Budget", 6, 100, 2020, "Geekbench 6 / NotebookCheck"),
        ["pentium silver n6000"] = new("Intel Pentium Silver N6000", 800, 2200, "Mobile Budget", 6, 100, 2021, "Geekbench 6 / NotebookCheck"),
    };
    
    #endregion


    #region === GPU DATABASE ===
    
    // Nguồn: TechPowerUp, 3DMark, NotebookCheck, Tom's Hardware
    // Format: Name -> (3DMarkScore, VRAM_GB, Tier, TDP, MaxTemp, ReleaseYear, Source)
    private static readonly Dictionary<string, RefGpuData> GpuDb = new()
    {
        // NVIDIA RTX 50 Series (2025) - Blackwell
        ["rtx 5090"] = new("NVIDIA GeForce RTX 5090", 35000, 32, "Desktop Flagship", 450, 83, 2025, "3DMark / TechPowerUp"),
        ["rtx 5080"] = new("NVIDIA GeForce RTX 5080", 28000, 16, "Desktop High-End", 320, 83, 2025, "3DMark / TechPowerUp"),
        ["rtx 5070 ti"] = new("NVIDIA GeForce RTX 5070 Ti", 22000, 16, "Desktop Mid-High", 285, 83, 2025, "3DMark / TechPowerUp"),
        ["rtx 5070"] = new("NVIDIA GeForce RTX 5070", 18000, 12, "Desktop Mid-Range", 220, 83, 2025, "3DMark / TechPowerUp"),
        ["rtx 5060 ti"] = new("NVIDIA GeForce RTX 5060 Ti", 15000, 16, "Desktop Mid-Range", 180, 83, 2025, "3DMark / TechPowerUp"),
        ["rtx 5060"] = new("NVIDIA GeForce RTX 5060", 12500, 8, "Desktop Entry", 150, 83, 2025, "3DMark / TechPowerUp"),
        ["rtx 5050"] = new("NVIDIA GeForce RTX 5050", 9000, 8, "Desktop Entry", 115, 83, 2025, "3DMark / TechPowerUp"),
        
        // NVIDIA RTX 40 Series (2022-2024) - Ada Lovelace
        ["rtx 4090"] = new("NVIDIA GeForce RTX 4090", 28500, 24, "Desktop Flagship", 450, 83, 2022, "3DMark / TechPowerUp"),
        ["rtx 4080 super"] = new("NVIDIA GeForce RTX 4080 Super", 24000, 16, "Desktop High-End", 320, 83, 2024, "3DMark / TechPowerUp"),
        ["rtx 4080"] = new("NVIDIA GeForce RTX 4080", 23000, 16, "Desktop High-End", 320, 83, 2022, "3DMark / TechPowerUp"),
        ["rtx 4070 ti super"] = new("NVIDIA GeForce RTX 4070 Ti Super", 20000, 16, "Desktop Mid-High", 285, 83, 2024, "3DMark / TechPowerUp"),
        ["rtx 4070 ti"] = new("NVIDIA GeForce RTX 4070 Ti", 18500, 12, "Desktop Mid-High", 285, 83, 2023, "3DMark / TechPowerUp"),
        ["rtx 4070 super"] = new("NVIDIA GeForce RTX 4070 Super", 17500, 12, "Desktop Mid-Range", 220, 83, 2024, "3DMark / TechPowerUp"),
        ["rtx 4070"] = new("NVIDIA GeForce RTX 4070", 15000, 12, "Desktop Mid-Range", 200, 83, 2023, "3DMark / TechPowerUp"),
        ["rtx 4060 ti"] = new("NVIDIA GeForce RTX 4060 Ti", 12500, 8, "Desktop Entry", 160, 83, 2023, "3DMark / TechPowerUp"),
        ["rtx 4060"] = new("NVIDIA GeForce RTX 4060", 10500, 8, "Desktop Entry", 115, 83, 2023, "3DMark / TechPowerUp"),
        
        // NVIDIA RTX 40 Mobile (2023-2024)
        ["rtx 4090 mobile"] = new("NVIDIA GeForce RTX 4090 Mobile", 18000, 16, "Mobile Flagship", 150, 86, 2023, "3DMark / NotebookCheck"),
        ["rtx 4080 mobile"] = new("NVIDIA GeForce RTX 4080 Mobile", 14500, 12, "Mobile High-End", 150, 86, 2023, "3DMark / NotebookCheck"),
        ["rtx 4070 mobile"] = new("NVIDIA GeForce RTX 4070 Mobile", 11500, 8, "Mobile Mid-Range", 115, 86, 2023, "3DMark / NotebookCheck"),
        ["rtx 4060 mobile"] = new("NVIDIA GeForce RTX 4060 Mobile", 9500, 8, "Mobile Entry", 115, 86, 2023, "3DMark / NotebookCheck"),
        ["rtx 4050 mobile"] = new("NVIDIA GeForce RTX 4050 Mobile", 7500, 6, "Mobile Entry", 75, 86, 2023, "3DMark / NotebookCheck"),
        
        // NVIDIA RTX 30 Series Desktop (2020-2022) - Ampere - COMMON IN USED LAPTOPS
        ["rtx 3090 ti"] = new("NVIDIA GeForce RTX 3090 Ti", 20000, 24, "Desktop Flagship", 450, 83, 2022, "3DMark / TechPowerUp"),
        ["rtx 3090"] = new("NVIDIA GeForce RTX 3090", 18500, 24, "Desktop Flagship", 350, 83, 2020, "3DMark / TechPowerUp"),
        ["rtx 3080 ti"] = new("NVIDIA GeForce RTX 3080 Ti", 17500, 12, "Desktop High-End", 350, 83, 2021, "3DMark / TechPowerUp"),
        ["rtx 3080"] = new("NVIDIA GeForce RTX 3080", 16500, 10, "Desktop High-End", 320, 83, 2020, "3DMark / TechPowerUp"),
        ["rtx 3070 ti"] = new("NVIDIA GeForce RTX 3070 Ti", 13500, 8, "Desktop Mid-High", 290, 83, 2021, "3DMark / TechPowerUp"),
        ["rtx 3070"] = new("NVIDIA GeForce RTX 3070", 12500, 8, "Desktop Mid-High", 220, 83, 2020, "3DMark / TechPowerUp"),
        ["rtx 3060 ti"] = new("NVIDIA GeForce RTX 3060 Ti", 11500, 8, "Desktop Mid-Range", 200, 83, 2020, "3DMark / TechPowerUp"),
        ["rtx 3060"] = new("NVIDIA GeForce RTX 3060", 8500, 12, "Desktop Entry", 170, 83, 2021, "3DMark / TechPowerUp"),
        ["rtx 3050"] = new("NVIDIA GeForce RTX 3050", 6000, 8, "Desktop Entry", 130, 83, 2022, "3DMark / TechPowerUp"),
        
        // NVIDIA RTX 30 Mobile (2021-2022) - VERY COMMON IN USED GAMING LAPTOPS
        ["rtx 3080 ti mobile"] = new("NVIDIA GeForce RTX 3080 Ti Mobile", 12500, 16, "Mobile Flagship", 175, 86, 2022, "3DMark / NotebookCheck"),
        ["rtx 3080 mobile"] = new("NVIDIA GeForce RTX 3080 Mobile", 11500, 16, "Mobile Flagship", 165, 86, 2021, "3DMark / NotebookCheck"),
        ["rtx 3070 ti mobile"] = new("NVIDIA GeForce RTX 3070 Ti Mobile", 10500, 8, "Mobile High-End", 150, 86, 2022, "3DMark / NotebookCheck"),
        ["rtx 3070 mobile"] = new("NVIDIA GeForce RTX 3070 Mobile", 9500, 8, "Mobile High-End", 140, 86, 2021, "3DMark / NotebookCheck"),
        ["rtx 3060 mobile"] = new("NVIDIA GeForce RTX 3060 Mobile", 7500, 6, "Mobile Mid-Range", 130, 86, 2021, "3DMark / NotebookCheck"),
        ["rtx 3050 ti mobile"] = new("NVIDIA GeForce RTX 3050 Ti Mobile", 5500, 4, "Mobile Entry", 80, 86, 2021, "3DMark / NotebookCheck"),
        ["rtx 3050 mobile"] = new("NVIDIA GeForce RTX 3050 Mobile", 5000, 4, "Mobile Entry", 75, 86, 2021, "3DMark / NotebookCheck"),
        
        // NVIDIA GTX 16 Series (2019-2021) - VERY COMMON IN BUDGET GAMING LAPTOPS
        ["gtx 1660 ti"] = new("NVIDIA GeForce GTX 1660 Ti", 6500, 6, "Desktop Mid-Range", 120, 83, 2019, "3DMark / TechPowerUp"),
        ["gtx 1660 super"] = new("NVIDIA GeForce GTX 1660 Super", 6200, 6, "Desktop Mid-Range", 125, 83, 2019, "3DMark / TechPowerUp"),
        ["gtx 1660"] = new("NVIDIA GeForce GTX 1660", 5500, 6, "Desktop Entry", 120, 83, 2019, "3DMark / TechPowerUp"),
        ["gtx 1650 super"] = new("NVIDIA GeForce GTX 1650 Super", 5000, 4, "Desktop Entry", 100, 83, 2019, "3DMark / TechPowerUp"),
        ["gtx 1650"] = new("NVIDIA GeForce GTX 1650", 4000, 4, "Desktop Entry", 75, 83, 2019, "3DMark / TechPowerUp"),
        ["gtx 1660 ti mobile"] = new("NVIDIA GeForce GTX 1660 Ti Mobile", 5500, 6, "Mobile Mid-Range", 80, 86, 2019, "3DMark / NotebookCheck"),
        ["gtx 1650 ti mobile"] = new("NVIDIA GeForce GTX 1650 Ti Mobile", 4200, 4, "Mobile Entry", 50, 86, 2020, "3DMark / NotebookCheck"),
        ["gtx 1650 mobile"] = new("NVIDIA GeForce GTX 1650 Mobile", 3800, 4, "Mobile Entry", 50, 86, 2019, "3DMark / NotebookCheck"),
        
        // AMD Radeon RX 9000 Series (2025) - RDNA 4
        ["rx 9070 xt"] = new("AMD Radeon RX 9070 XT", 20000, 16, "Desktop Mid-High", 250, 110, 2025, "3DMark / TechPowerUp"),
        ["rx 9070"] = new("AMD Radeon RX 9070", 17000, 12, "Desktop Mid-Range", 200, 110, 2025, "3DMark / TechPowerUp"),
        ["rx 9060 xt"] = new("AMD Radeon RX 9060 XT", 12000, 8, "Desktop Entry", 150, 110, 2025, "3DMark / TechPowerUp"),
        ["rx 9060"] = new("AMD Radeon RX 9060", 10000, 8, "Desktop Entry", 130, 110, 2025, "3DMark / TechPowerUp"),
        
        // AMD Radeon RX 7000 Series (2022-2024) - RDNA 3
        ["rx 7900 xtx"] = new("AMD Radeon RX 7900 XTX", 22000, 24, "Desktop Flagship", 355, 110, 2022, "3DMark / TechPowerUp"),
        ["rx 7900 xt"] = new("AMD Radeon RX 7900 XT", 19000, 20, "Desktop High-End", 315, 110, 2022, "3DMark / TechPowerUp"),
        ["rx 7900 gre"] = new("AMD Radeon RX 7900 GRE", 16500, 16, "Desktop Mid-High", 260, 110, 2024, "3DMark / TechPowerUp"),
        ["rx 7800 xt"] = new("AMD Radeon RX 7800 XT", 14500, 16, "Desktop Mid-Range", 263, 110, 2023, "3DMark / TechPowerUp"),
        ["rx 7700 xt"] = new("AMD Radeon RX 7700 XT", 12500, 12, "Desktop Mid-Range", 245, 110, 2023, "3DMark / TechPowerUp"),
        ["rx 7600 xt"] = new("AMD Radeon RX 7600 XT", 10000, 16, "Desktop Entry", 190, 110, 2024, "3DMark / TechPowerUp"),
        ["rx 7600"] = new("AMD Radeon RX 7600", 9000, 8, "Desktop Entry", 165, 110, 2023, "3DMark / TechPowerUp"),
        
        // AMD Radeon RX 6000 Series (2020-2022) - RDNA 2 - COMMON IN USED SYSTEMS
        ["rx 6950 xt"] = new("AMD Radeon RX 6950 XT", 18000, 16, "Desktop Flagship", 335, 110, 2022, "3DMark / TechPowerUp"),
        ["rx 6900 xt"] = new("AMD Radeon RX 6900 XT", 17000, 16, "Desktop Flagship", 300, 110, 2020, "3DMark / TechPowerUp"),
        ["rx 6800 xt"] = new("AMD Radeon RX 6800 XT", 15500, 16, "Desktop High-End", 300, 110, 2020, "3DMark / TechPowerUp"),
        ["rx 6800"] = new("AMD Radeon RX 6800", 13500, 16, "Desktop High-End", 250, 110, 2020, "3DMark / TechPowerUp"),
        ["rx 6700 xt"] = new("AMD Radeon RX 6700 XT", 10500, 12, "Desktop Mid-Range", 230, 110, 2021, "3DMark / TechPowerUp"),
        ["rx 6650 xt"] = new("AMD Radeon RX 6650 XT", 9000, 8, "Desktop Mid-Range", 180, 110, 2022, "3DMark / TechPowerUp"),
        ["rx 6600 xt"] = new("AMD Radeon RX 6600 XT", 8500, 8, "Desktop Mid-Range", 160, 110, 2021, "3DMark / TechPowerUp"),
        ["rx 6600"] = new("AMD Radeon RX 6600", 7500, 8, "Desktop Entry", 132, 110, 2021, "3DMark / TechPowerUp"),
        ["rx 6500 xt"] = new("AMD Radeon RX 6500 XT", 4500, 4, "Desktop Entry", 107, 110, 2022, "3DMark / TechPowerUp"),
        // AMD RX 6000 Mobile
        ["rx 6850m xt"] = new("AMD Radeon RX 6850M XT", 9000, 12, "Mobile High-End", 165, 100, 2022, "3DMark / NotebookCheck"),
        ["rx 6700m"] = new("AMD Radeon RX 6700M", 8000, 10, "Mobile Mid-Range", 135, 100, 2021, "3DMark / NotebookCheck"),
        ["rx 6600m"] = new("AMD Radeon RX 6600M", 7000, 8, "Mobile Mid-Range", 100, 100, 2021, "3DMark / NotebookCheck"),
        ["rx 6500m"] = new("AMD Radeon RX 6500M", 4000, 4, "Mobile Entry", 50, 100, 2022, "3DMark / NotebookCheck"),
        
        // NVIDIA RTX 20 Series (2018-2020) - Turing - STILL FOUND IN USED SYSTEMS
        ["rtx 2080 ti"] = new("NVIDIA GeForce RTX 2080 Ti", 12000, 11, "Desktop High-End", 250, 89, 2018, "3DMark / TechPowerUp"),
        ["rtx 2080 super"] = new("NVIDIA GeForce RTX 2080 Super", 11000, 8, "Desktop High-End", 250, 89, 2019, "3DMark / TechPowerUp"),
        ["rtx 2080"] = new("NVIDIA GeForce RTX 2080", 10500, 8, "Desktop High-End", 215, 89, 2018, "3DMark / TechPowerUp"),
        ["rtx 2070 super"] = new("NVIDIA GeForce RTX 2070 Super", 9500, 8, "Desktop Mid-High", 215, 89, 2019, "3DMark / TechPowerUp"),
        ["rtx 2070"] = new("NVIDIA GeForce RTX 2070", 8500, 8, "Desktop Mid-High", 175, 89, 2018, "3DMark / TechPowerUp"),
        ["rtx 2060 super"] = new("NVIDIA GeForce RTX 2060 Super", 8000, 8, "Desktop Mid-Range", 175, 89, 2019, "3DMark / TechPowerUp"),
        ["rtx 2060"] = new("NVIDIA GeForce RTX 2060", 7000, 6, "Desktop Mid-Range", 160, 89, 2019, "3DMark / TechPowerUp"),
        // RTX 20 Mobile
        ["rtx 2080 mobile"] = new("NVIDIA GeForce RTX 2080 Mobile", 8500, 8, "Mobile High-End", 150, 89, 2019, "3DMark / NotebookCheck"),
        ["rtx 2070 mobile"] = new("NVIDIA GeForce RTX 2070 Mobile", 7500, 8, "Mobile Mid-High", 115, 89, 2019, "3DMark / NotebookCheck"),
        ["rtx 2060 mobile"] = new("NVIDIA GeForce RTX 2060 Mobile", 6500, 6, "Mobile Mid-Range", 90, 89, 2019, "3DMark / NotebookCheck"),
        
        // NVIDIA GTX 10 Series & MX Series - VERY COMMON IN OLDER/BUDGET LAPTOPS
        ["gtx 1080 ti"] = new("NVIDIA GeForce GTX 1080 Ti", 9000, 11, "Desktop High-End", 250, 91, 2017, "3DMark / TechPowerUp"),
        ["gtx 1080"] = new("NVIDIA GeForce GTX 1080", 8000, 8, "Desktop High-End", 180, 94, 2016, "3DMark / TechPowerUp"),
        ["gtx 1070"] = new("NVIDIA GeForce GTX 1070", 6500, 8, "Desktop Mid-Range", 150, 94, 2016, "3DMark / TechPowerUp"),
        ["gtx 1060"] = new("NVIDIA GeForce GTX 1060", 4500, 6, "Desktop Entry", 120, 94, 2016, "3DMark / TechPowerUp"),
        ["gtx 1050 ti"] = new("NVIDIA GeForce GTX 1050 Ti", 3200, 4, "Desktop Entry", 75, 97, 2016, "3DMark / TechPowerUp"),
        ["gtx 1050"] = new("NVIDIA GeForce GTX 1050", 2800, 2, "Desktop Entry", 75, 97, 2016, "3DMark / TechPowerUp"),
        // MX Series - Common in thin laptops
        ["mx550"] = new("NVIDIA GeForce MX550", 2800, 2, "Mobile Entry", 25, 97, 2022, "3DMark / NotebookCheck"),
        ["mx450"] = new("NVIDIA GeForce MX450", 2500, 2, "Mobile Entry", 25, 97, 2020, "3DMark / NotebookCheck"),
        ["mx350"] = new("NVIDIA GeForce MX350", 2200, 2, "Mobile Entry", 25, 97, 2020, "3DMark / NotebookCheck"),
        ["mx250"] = new("NVIDIA GeForce MX250", 1800, 2, "Mobile Entry", 25, 97, 2019, "3DMark / NotebookCheck"),
        ["mx150"] = new("NVIDIA GeForce MX150", 1500, 2, "Mobile Entry", 25, 97, 2017, "3DMark / NotebookCheck"),
        
        // Integrated Graphics (2024-2025)
        ["intel arc 140v"] = new("Intel Arc 140V (Lunar Lake)", 4500, 0, "Integrated High", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["intel arc 130v"] = new("Intel Arc 130V (Arrow Lake)", 4000, 0, "Integrated High", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["intel arc graphics"] = new("Intel Arc Graphics (Meteor Lake)", 3500, 0, "Integrated Mid", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["intel graphics"] = new("Intel Graphics (Core Ultra)", 3000, 0, "Integrated Mid", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["intel uhd graphics"] = new("Intel UHD Graphics", 1500, 0, "Integrated Entry", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["amd radeon 890m"] = new("AMD Radeon 890M", 5000, 0, "Integrated High", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["amd radeon 880m"] = new("AMD Radeon 880M", 4500, 0, "Integrated High", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["amd radeon 780m"] = new("AMD Radeon 780M", 4000, 0, "Integrated Mid", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["amd radeon 760m"] = new("AMD Radeon 760M", 3200, 0, "Integrated Mid", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["amd radeon 740m"] = new("AMD Radeon 740M", 2800, 0, "Integrated Entry", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["amd radeon 8060s"] = new("AMD Radeon 8060S (Strix Halo)", 9000, 0, "Integrated Flagship", 0, 100, 2025, "3DMark / NotebookCheck"),
        ["amd radeon graphics"] = new("AMD Radeon Graphics", 2500, 0, "Integrated Entry", 0, 100, 2023, "3DMark / NotebookCheck"),
        
        // Apple Silicon GPU
        ["m4 max gpu"] = new("Apple M4 Max GPU", 18000, 0, "Integrated Flagship", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["m4 pro gpu"] = new("Apple M4 Pro GPU", 14000, 0, "Integrated High", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["m4 gpu"] = new("Apple M4 GPU", 8000, 0, "Integrated Mid", 0, 100, 2024, "3DMark / NotebookCheck"),
        ["m3 max gpu"] = new("Apple M3 Max GPU", 16000, 0, "Integrated Flagship", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["m3 pro gpu"] = new("Apple M3 Pro GPU", 11000, 0, "Integrated High", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["m3 gpu"] = new("Apple M3 GPU", 6500, 0, "Integrated Mid", 0, 100, 2023, "3DMark / NotebookCheck"),
        ["m5 max gpu"] = new("Apple M5 Max GPU", 22000, 0, "Integrated Flagship", 0, 100, 2026, "3DMark / NotebookCheck"),
        ["m5 pro gpu"] = new("Apple M5 Pro GPU", 16000, 0, "Integrated High", 0, 100, 2026, "3DMark / NotebookCheck"),
        ["m5 gpu"] = new("Apple M5 GPU", 10000, 0, "Integrated Mid", 0, 100, 2025, "3DMark / NotebookCheck"),
        
        // Qualcomm Adreno
        ["adreno x1-85"] = new("Qualcomm Adreno X1-85", 5500, 0, "Integrated High", 0, 100, 2024, "3DMark / NotebookCheck"),
        
        // NVIDIA RTX 50 Mobile (2025) - Blackwell Mobile
        ["rtx 5090 mobile"] = new("NVIDIA GeForce RTX 5090 Mobile", 22000, 24, "Mobile Flagship", 175, 86, 2025, "3DMark / NotebookCheck"),
        ["rtx 5080 mobile"] = new("NVIDIA GeForce RTX 5080 Mobile", 18000, 16, "Mobile Flagship", 150, 86, 2025, "3DMark / NotebookCheck"),
        ["rtx 5070 mobile"] = new("NVIDIA GeForce RTX 5070 Mobile", 14000, 12, "Mobile High-End", 120, 86, 2025, "3DMark / NotebookCheck"),
        ["rtx 5060 mobile"] = new("NVIDIA GeForce RTX 5060 Mobile", 10500, 8, "Mobile Mid-Range", 100, 86, 2025, "3DMark / NotebookCheck"),
        ["rtx 5050 mobile"] = new("NVIDIA GeForce RTX 5050 Mobile", 8000, 8, "Mobile Entry", 75, 86, 2025, "3DMark / NotebookCheck"),
        ["rtx 5060 ti mobile"] = new("NVIDIA GeForce RTX 5060 Ti Mobile", 12000, 12, "Mobile Mid-Range", 100, 86, 2025, "3DMark / NotebookCheck"),
        
        // Intel Arc Discrete GPUs (2022-2023)
        ["arc a770"] = new("Intel Arc A770", 8500, 16, "Desktop Mid-Range", 225, 100, 2022, "3DMark / TechPowerUp"),
        ["arc a750"] = new("Intel Arc A750", 7500, 8, "Desktop Mid-Range", 225, 100, 2022, "3DMark / TechPowerUp"),
        ["arc a580"] = new("Intel Arc A580", 5500, 8, "Desktop Entry", 185, 100, 2023, "3DMark / TechPowerUp"),
        ["arc a380"] = new("Intel Arc A380", 3000, 6, "Desktop Entry", 75, 100, 2022, "3DMark / TechPowerUp"),
        ["arc a370m"] = new("Intel Arc A370M", 2800, 4, "Mobile Entry", 35, 100, 2022, "3DMark / NotebookCheck"),
        ["arc a350m"] = new("Intel Arc A350M", 2500, 4, "Mobile Entry", 25, 100, 2022, "3DMark / NotebookCheck"),
        
        // AMD Radeon RX 7000 Mobile (2023-2024)
        ["rx 7600m xt"] = new("AMD Radeon RX 7600M XT", 8000, 8, "Mobile Mid-Range", 120, 100, 2023, "3DMark / NotebookCheck"),
        ["rx 7600m"] = new("AMD Radeon RX 7600M", 6500, 8, "Mobile Mid-Range", 100, 100, 2023, "3DMark / NotebookCheck"),
        ["rx 7700s"] = new("AMD Radeon RX 7700S", 7000, 8, "Mobile Mid-Range", 100, 100, 2023, "3DMark / NotebookCheck"),
        ["rx 7600s"] = new("AMD Radeon RX 7600S", 5500, 8, "Mobile Entry", 75, 100, 2023, "3DMark / NotebookCheck"),
        
        // Intel Iris Xe / UHD / HD Integrated Graphics
        ["iris xe graphics"] = new("Intel Iris Xe Graphics", 2800, 0, "Integrated Mid", 0, 100, 2020, "3DMark / NotebookCheck"),
        ["iris plus graphics"] = new("Intel Iris Plus Graphics", 1800, 0, "Integrated Entry", 0, 100, 2019, "3DMark / NotebookCheck"),
        ["intel hd graphics 630"] = new("Intel HD Graphics 630", 1200, 0, "Integrated Entry", 0, 100, 2017, "3DMark / NotebookCheck"),
        ["intel hd graphics 620"] = new("Intel HD Graphics 620", 1000, 0, "Integrated Entry", 0, 100, 2016, "3DMark / NotebookCheck"),
        ["intel hd graphics 615"] = new("Intel HD Graphics 615", 850, 0, "Integrated Entry", 0, 100, 2016, "3DMark / NotebookCheck"),
        ["intel hd graphics 610"] = new("Intel HD Graphics 610", 700, 0, "Integrated Entry", 0, 100, 2017, "3DMark / NotebookCheck"),
        ["intel hd graphics 530"] = new("Intel HD Graphics 530", 1100, 0, "Integrated Entry", 0, 100, 2015, "3DMark / NotebookCheck"),
        ["intel hd graphics 520"] = new("Intel HD Graphics 520", 850, 0, "Integrated Entry", 0, 100, 2015, "3DMark / NotebookCheck"),
        ["intel hd graphics 515"] = new("Intel HD Graphics 515", 750, 0, "Integrated Entry", 0, 100, 2015, "3DMark / NotebookCheck"),
        ["intel hd graphics 510"] = new("Intel HD Graphics 510", 600, 0, "Integrated Entry", 0, 100, 2015, "3DMark / NotebookCheck"),
        ["intel hd graphics 5500"] = new("Intel HD Graphics 5500", 650, 0, "Integrated Entry", 0, 100, 2015, "3DMark / NotebookCheck"),
        ["intel hd graphics 4600"] = new("Intel HD Graphics 4600", 600, 0, "Integrated Entry", 0, 100, 2013, "3DMark / NotebookCheck"),
        ["intel hd graphics 4400"] = new("Intel HD Graphics 4400", 500, 0, "Integrated Entry", 0, 100, 2013, "3DMark / NotebookCheck"),
        ["intel hd graphics 4000"] = new("Intel HD Graphics 4000", 400, 0, "Integrated Entry", 0, 100, 2012, "3DMark / NotebookCheck"),
        ["intel hd graphics"] = new("Intel HD Graphics", 800, 0, "Integrated Entry", 0, 100, 2016, "3DMark / NotebookCheck"),
        ["intel uhd graphics 770"] = new("Intel UHD Graphics 770", 2000, 0, "Integrated Entry", 0, 100, 2021, "3DMark / NotebookCheck"),
        ["intel uhd graphics 750"] = new("Intel UHD Graphics 750", 1800, 0, "Integrated Entry", 0, 100, 2021, "3DMark / NotebookCheck"),
        ["intel uhd graphics 730"] = new("Intel UHD Graphics 730", 1700, 0, "Integrated Entry", 0, 100, 2021, "3DMark / NotebookCheck"),
        ["intel uhd graphics 630"] = new("Intel UHD Graphics 630", 1300, 0, "Integrated Entry", 0, 100, 2017, "3DMark / NotebookCheck"),
        ["intel uhd graphics 620"] = new("Intel UHD Graphics 620", 1200, 0, "Integrated Entry", 0, 100, 2017, "3DMark / NotebookCheck"),
        ["intel uhd graphics 605"] = new("Intel UHD Graphics 605", 700, 0, "Integrated Entry", 0, 100, 2017, "3DMark / NotebookCheck"),
        ["intel uhd graphics 600"] = new("Intel UHD Graphics 600", 600, 0, "Integrated Entry", 0, 100, 2017, "3DMark / NotebookCheck"),
        
        // AMD Radeon integrated M-series (missing)
        ["amd radeon 660m"] = new("AMD Radeon 660M", 2800, 0, "Integrated Mid", 0, 100, 2022, "3DMark / NotebookCheck"),
        ["amd radeon 680m"] = new("AMD Radeon 680M", 3500, 0, "Integrated Mid", 0, 100, 2022, "3DMark / NotebookCheck"),
        
        // AMD RX 5000 Series (RDNA 1) - still found in used systems
        ["rx 5700 xt"] = new("AMD Radeon RX 5700 XT", 9000, 8, "Desktop Mid-Range", 225, 110, 2019, "3DMark / TechPowerUp"),
        ["rx 5700"] = new("AMD Radeon RX 5700", 8000, 8, "Desktop Mid-Range", 180, 110, 2019, "3DMark / TechPowerUp"),
        ["rx 5600 xt"] = new("AMD Radeon RX 5600 XT", 7000, 6, "Desktop Entry", 150, 110, 2020, "3DMark / TechPowerUp"),
        ["rx 5500 xt"] = new("AMD Radeon RX 5500 XT", 4500, 8, "Desktop Entry", 130, 110, 2019, "3DMark / TechPowerUp"),
        
        // NVIDIA Workstation Mobile
        ["nvidia t600 mobile"] = new("NVIDIA T600 Mobile", 3500, 4, "Mobile Entry", 40, 97, 2021, "3DMark / NotebookCheck"),
        ["nvidia t600"] = new("NVIDIA T600", 3500, 4, "Desktop Entry", 40, 97, 2021, "3DMark / NotebookCheck"),
        
        // NVIDIA GTX 10 Mobile - STILL FOUND IN USED GAMING LAPTOPS
        ["gtx 1080 mobile"] = new("NVIDIA GeForce GTX 1080 Mobile", 6500, 8, "Mobile High-End", 150, 94, 2016, "3DMark / NotebookCheck"),
        ["gtx 1070 mobile"] = new("NVIDIA GeForce GTX 1070 Mobile", 5500, 8, "Mobile Mid-Range", 120, 94, 2016, "3DMark / NotebookCheck"),
        ["gtx 1060 mobile"] = new("NVIDIA GeForce GTX 1060 Mobile", 4000, 6, "Mobile Entry", 80, 94, 2016, "3DMark / NotebookCheck"),
        ["gtx 1050 ti mobile"] = new("NVIDIA GeForce GTX 1050 Ti Mobile", 3000, 4, "Mobile Entry", 60, 97, 2017, "3DMark / NotebookCheck"),
        ["gtx 1050 mobile"] = new("NVIDIA GeForce GTX 1050 Mobile", 2500, 2, "Mobile Entry", 50, 97, 2017, "3DMark / NotebookCheck"),
        
        // Additional MX / legacy integrated
        ["mx570a"] = new("NVIDIA GeForce MX570A", 3200, 2, "Mobile Entry", 30, 97, 2022, "3DMark / NotebookCheck"),
        ["mx330"] = new("NVIDIA GeForce MX330", 2000, 2, "Mobile Entry", 25, 97, 2020, "3DMark / NotebookCheck"),
        
        // AMD Radeon Vega (older integrated)
        ["radeon vega 8"] = new("AMD Radeon Vega 8", 1800, 0, "Integrated Entry", 0, 100, 2018, "3DMark / NotebookCheck"),
        ["radeon vega 6"] = new("AMD Radeon Vega 6", 1400, 0, "Integrated Entry", 0, 100, 2018, "3DMark / NotebookCheck"),
        ["radeon vega 3"] = new("AMD Radeon Vega 3", 900, 0, "Integrated Entry", 0, 100, 2018, "3DMark / NotebookCheck"),
    };
    
    #endregion

    #region === RAM STANDARDS ===
    
    // Nguồn: JEDEC Standards, Crucial, Kingston
    private static readonly Dictionary<string, RefRamStandard> RamStandards = new()
    {
        // DDR5 (2021+)
        ["DDR5-8400"] = new("DDR5-8400", 8400, 67200, "Enthusiast", 2024, "JEDEC / Crucial"),
        ["DDR5-8000"] = new("DDR5-8000", 8000, 64000, "Enthusiast", 2024, "JEDEC / Crucial"),
        ["DDR5-7200"] = new("DDR5-7200", 7200, 57600, "High-End", 2024, "JEDEC / Crucial"),
        ["DDR5-6400"] = new("DDR5-6400", 6400, 51200, "High-End", 2023, "JEDEC / Crucial"),
        ["DDR5-6000"] = new("DDR5-6000", 6000, 48000, "Performance", 2023, "JEDEC / Crucial"),
        ["DDR5-5600"] = new("DDR5-5600", 5600, 44800, "Standard", 2023, "JEDEC / Crucial"),
        ["DDR5-5200"] = new("DDR5-5200", 5200, 41600, "Standard", 2022, "JEDEC / Crucial"),
        ["DDR5-4800"] = new("DDR5-4800", 4800, 38400, "Entry", 2021, "JEDEC / Crucial"),
        
        // DDR4 (2014-2023)
        ["DDR4-3600"] = new("DDR4-3600", 3600, 28800, "High-End", 2020, "JEDEC / Crucial"),
        ["DDR4-3200"] = new("DDR4-3200", 3200, 25600, "Standard", 2019, "JEDEC / Crucial"),
        ["DDR4-2933"] = new("DDR4-2933", 2933, 23464, "Standard", 2018, "JEDEC / Crucial"),
        ["DDR4-2666"] = new("DDR4-2666", 2666, 21328, "Entry", 2017, "JEDEC / Crucial"),
        ["DDR4-2400"] = new("DDR4-2400", 2400, 19200, "Entry", 2016, "JEDEC / Crucial"),
        
        // LPDDR5X (Mobile 2023+)
        ["LPDDR5X-8533"] = new("LPDDR5X-8533", 8533, 68264, "Mobile Flagship", 2024, "JEDEC / Samsung"),
        ["LPDDR5X-7500"] = new("LPDDR5X-7500", 7500, 60000, "Mobile High-End", 2023, "JEDEC / Samsung"),
        ["LPDDR5X-6400"] = new("LPDDR5X-6400", 6400, 51200, "Mobile Standard", 2023, "JEDEC / Samsung"),
        
        // LPDDR5 (Mobile 2021+)
        ["LPDDR5-6400"] = new("LPDDR5-6400", 6400, 51200, "Mobile High-End", 2022, "JEDEC / Samsung"),
        ["LPDDR5-5500"] = new("LPDDR5-5500", 5500, 44000, "Mobile Standard", 2021, "JEDEC / Samsung"),
        
        // LPDDR4X (Mobile 2018-2022) - COMMON IN USED ULTRABOOKS
        ["LPDDR4X-4266"] = new("LPDDR4X-4266", 4266, 34128, "Mobile Standard", 2020, "JEDEC / Samsung"),
        ["LPDDR4X-3733"] = new("LPDDR4X-3733", 3733, 29864, "Mobile Entry", 2019, "JEDEC / Samsung"),
        
        // DDR3 (Legacy 2007-2015) - STILL IN OLD USED LAPTOPS
        ["DDR3-1600"] = new("DDR3-1600", 1600, 12800, "Legacy", 2012, "JEDEC / Crucial"),
        ["DDR3-1333"] = new("DDR3-1333", 1333, 10664, "Legacy", 2009, "JEDEC / Crucial"),
        ["DDR3-1066"] = new("DDR3-1066", 1066, 8528, "Legacy", 2007, "JEDEC / Crucial"),
    };
    
    #endregion

    #region === STORAGE STANDARDS ===
    
    // Nguồn: CrystalDiskMark, Tom's Hardware, StorageReview
    private static readonly Dictionary<string, RefStorageStandard> StorageStandards = new()
    {
        // NVMe PCIe 5.0 (2024+)
        ["PCIe 5.0 x4"] = new("NVMe PCIe 5.0 x4", 14000, 12000, "Flagship", 2024, "CrystalDiskMark / Tom's Hardware"),
        
        // NVMe PCIe 4.0 (2020+)
        ["PCIe 4.0 x4 High"] = new("NVMe PCIe 4.0 x4 High-End", 7500, 7000, "High-End", 2022, "CrystalDiskMark / Tom's Hardware"),
        ["PCIe 4.0 x4"] = new("NVMe PCIe 4.0 x4", 5000, 4500, "Standard", 2020, "CrystalDiskMark / Tom's Hardware"),
        
        // NVMe PCIe 3.0 (2017+)
        ["PCIe 3.0 x4"] = new("NVMe PCIe 3.0 x4", 3500, 3000, "Standard", 2017, "CrystalDiskMark / Tom's Hardware"),
        ["PCIe 3.0 x2"] = new("NVMe PCIe 3.0 x2", 1800, 1500, "Entry", 2018, "CrystalDiskMark / Tom's Hardware"),
        
        // SATA SSD
        ["SATA SSD"] = new("SATA III SSD", 560, 530, "Legacy", 2015, "CrystalDiskMark / Tom's Hardware"),
        
        // HDD
        ["HDD 7200"] = new("HDD 7200 RPM", 180, 180, "Legacy", 2010, "CrystalDiskMark"),
        ["HDD 5400"] = new("HDD 5400 RPM", 120, 120, "Legacy", 2010, "CrystalDiskMark"),
    };
    
    #endregion

    #region === BATTERY STANDARDS ===
    
    // Nguồn: Battery University, IEEE, Manufacturer specs
    private static readonly RefBatteryStandard BatteryStd = new(
        HealthyThreshold: 80,           // % - Dưới mức này cần thay pin
        GoodThreshold: 90,              // % - Trên mức này là tốt
        MaxCyclesLithium: 500,          // Chu kỳ - Tuổi thọ trung bình Li-ion
        MaxCyclesLithiumPoly: 800,      // Chu kỳ - Tuổi thọ Li-Po
        WarningCycles: 300,             // Chu kỳ - Cảnh báo
        Source: "Battery University / IEEE Standards"
    );
    
    #endregion

    #region === TEMPERATURE STANDARDS ===
    
    // Nguồn: Intel ARK, AMD Specs, NVIDIA Specs, Tom's Hardware
    private static readonly Dictionary<string, RefTemperatureStandard> TempStandards = new()
    {
        ["CPU Intel Desktop"] = new("CPU Intel Desktop", 40, 70, 85, 100, "Intel ARK"),
        ["CPU Intel Mobile"] = new("CPU Intel Mobile", 35, 75, 90, 100, "Intel ARK"),
        ["CPU AMD Desktop"] = new("CPU AMD Desktop", 40, 70, 85, 95, "AMD Product Specs"),
        ["CPU AMD Mobile"] = new("CPU AMD Mobile", 35, 75, 90, 100, "AMD Product Specs"),
        ["GPU NVIDIA Desktop"] = new("GPU NVIDIA Desktop", 35, 70, 80, 83, "NVIDIA Specs"),
        ["GPU NVIDIA Mobile"] = new("GPU NVIDIA Mobile", 35, 75, 83, 86, "NVIDIA Specs"),
        ["GPU AMD Desktop"] = new("GPU AMD Desktop", 35, 75, 90, 110, "AMD Specs"),
        ["GPU AMD Mobile"] = new("GPU AMD Mobile", 35, 80, 95, 110, "AMD Specs"),
        ["GPU Integrated"] = new("GPU Integrated", 35, 70, 85, 100, "Intel/AMD Specs"),
        ["SSD NVMe"] = new("SSD NVMe", 30, 50, 65, 70, "Manufacturer Specs / Tom's Hardware"),
        ["SSD SATA"] = new("SSD SATA", 25, 45, 55, 70, "Manufacturer Specs"),
    };
    
    #endregion


    #region === IMPLEMENTATION ===

    // Cache sorted keys (longest first) for deterministic matching
    // e.g., "i5-12400f" matches before "i5-12400"
    private static readonly List<string> CpuKeysSorted = CpuDb.Keys
        .OrderByDescending(k => k.Length)
        .ToList();
    private static readonly List<string> GpuKeysSorted = GpuDb.Keys
        .OrderByDescending(k => k.Length)
        .ToList();

    public RefCpuData? GetCpuReference(string cpuName)
    {
        if (string.IsNullOrWhiteSpace(cpuName))
            return null;

        var name = NormalizeName(cpuName);
        foreach (var key in CpuKeysSorted)
        {
            if (ContainsWordBoundary(name, key))
                return CpuDb[key];
        }
        return null;
    }

    public RefCpuAssessment AssessCpu(string cpuName, int cores, int threads, double clockGHz, int benchScore)
    {
        var reference = GetCpuReference(cpuName);
        var assessment = new RefCpuAssessment
        {
            Reference = reference,
            ActualCores = cores,
            ActualThreads = threads,
            ActualClockGHz = clockGHz,
            ActualBenchScore = benchScore
        };

        if (reference != null)
        {
            // benchScore comes from our internal benchmark while the reference
            // score is Geekbench 6 — the ratio is only meaningful when both are
            // the same kind of test. Clamp the display value and flag results
            // outside the plausible band instead of showing a misleading %.
            var rawPercent = benchScore > 0 ? benchScore / (double)reference.SingleCoreScore * 100 : 0;
            assessment.PercentIsComparable = rawPercent is >= 10 and <= 200;
            assessment.PerformancePercent = benchScore > 0 ? Math.Clamp(rawPercent, 10, 200) : 0;
            assessment.Rating = GetRating(assessment.PerformancePercent);
            assessment.Tier = reference.Tier;
            assessment.Source = reference.Source;

            // Đánh giá chi tiết
            assessment.UseCases = GetCpuUseCases(reference, benchScore);
            assessment.Warnings = GetCpuWarnings(reference, benchScore, cores);
            if (benchScore > 0 && !assessment.PercentIsComparable)
                assessment.Warnings.Add(L("refdb.warnBenchNotComparable"));
        }
        else
        {
            assessment.Rating = benchScore >= 2500 ? L("refdb.ratingHighEnd") : benchScore >= 2000 ? L("refdb.ratingFair") : benchScore >= 1500 ? L("refdb.ratingAverage") : L("refdb.ratingBasic");
            assessment.Tier = L("refdb.unknownTier");
            assessment.Source = L("refdb.cpuFallbackSource");
            assessment.UseCases = new List<string> { L("refdb.needMoreInfo") };
        }

        return assessment;
    }

    public RefGpuData? GetGpuReference(string gpuName)
    {
        if (string.IsNullOrWhiteSpace(gpuName))
            return null;

        var name = NormalizeGpuName(gpuName);
        bool isMobileInput = ContainsWordBoundary(name, "mobile");

        foreach (var key in GpuKeysSorted)
        {
            if (!ContainsWordBoundary(name, key))
                continue;

            var candidate = GpuDb[key];
            bool candidateIsDesktop = candidate.Tier.StartsWith("Desktop", StringComparison.OrdinalIgnoreCase);
            bool candidateIsMobile = candidate.Tier.StartsWith("Mobile", StringComparison.OrdinalIgnoreCase);

            // Prevent desktop SKUs from matching laptop GPUs and vice versa
            if (isMobileInput && candidateIsDesktop)
                continue;
            if (!isMobileInput && candidateIsMobile && ContainsWordBoundary(key, "mobile"))
                continue;

            return candidate;
        }
        
        // Fallback cho integrated graphics — check legacy HD/UHD/Iris before Core Ultra generic "intel graphics"
        if (ContainsWordBoundary(name, "intel") && ContainsWordBoundary(name, "graphics"))
        {
            if (ContainsWordBoundary(name, "arc 140v") || ContainsWordBoundary(name, "arc 140")) return GpuDb["intel arc 140v"];
            if (ContainsWordBoundary(name, "arc 130v") || ContainsWordBoundary(name, "arc 130")) return GpuDb["intel arc 130v"];
            if (ContainsWordBoundary(name, "arc")) return GpuDb["intel arc graphics"];
            if (ContainsWordBoundary(name, "iris xe")) return GpuDb["iris xe graphics"];
            if (ContainsWordBoundary(name, "iris")) return GpuDb["iris plus graphics"];
            if (ContainsWordBoundary(name, "uhd")) return GpuDb["intel uhd graphics"];
            if (ContainsWordBoundary(name, "hd")) return GpuDb["intel hd graphics"];
            return GpuDb["intel graphics"];
        }
        if (ContainsWordBoundary(name, "radeon") && !ContainsWordBoundary(name, "rx"))
        {
            if (ContainsWordBoundary(name, "890m")) return GpuDb["amd radeon 890m"];
            if (ContainsWordBoundary(name, "880m")) return GpuDb["amd radeon 880m"];
            if (ContainsWordBoundary(name, "780m")) return GpuDb["amd radeon 780m"];
            if (ContainsWordBoundary(name, "760m")) return GpuDb["amd radeon 760m"];
            if (ContainsWordBoundary(name, "680m")) return GpuDb["amd radeon 680m"];
            if (ContainsWordBoundary(name, "660m")) return GpuDb["amd radeon 660m"];
            return GpuDb["amd radeon graphics"];
        }
        
        return null;
    }

    public RefGpuAssessment AssessGpu(string gpuName, double vramGB, int benchScore)
    {
        var reference = GetGpuReference(gpuName);
        var assessment = new RefGpuAssessment
        {
            Reference = reference,
            ActualVramGB = vramGB,
            ActualBenchScore = benchScore
        };

        if (reference != null)
        {
            // Same cross-benchmark guard as AssessCpu: internal benchmark score
            // vs 3DMark Time Spy reference is only comparable within the band.
            var rawPercent = benchScore > 0 ? benchScore / (double)reference.ExpectedScore * 100 : 0;
            assessment.PercentIsComparable = rawPercent is >= 10 and <= 200;
            assessment.PerformancePercent = benchScore > 0 ? Math.Clamp(rawPercent, 10, 200) : 0;
            assessment.Rating = GetRating(assessment.PerformancePercent);
            assessment.Tier = reference.Tier;
            assessment.IsIntegrated = reference.VramGB == 0;
            assessment.Source = reference.Source;

            assessment.GamingCapability = GetGamingCapability(reference, benchScore);
            assessment.Warnings = GetGpuWarnings(reference, benchScore, vramGB);
            if (benchScore > 0 && !assessment.PercentIsComparable)
                assessment.Warnings.Add(L("refdb.warnBenchNotComparable"));
        }
        else
        {
            assessment.Rating = L("refdb.unknownTier");
            assessment.Tier = L("refdb.gpuNotInDb");
            assessment.Source = L("refdb.gpuNeedUpdate");
            assessment.GamingCapability = new List<string> { L("refdb.gpuInsufficientInfo") };
        }

        return assessment;
    }

    public RefRamData GetRamReference(int speedMHz, string type)
    {
        var key = $"{type}-{speedMHz}";
        if (RamStandards.TryGetValue(key, out var standard))
        {
            return new RefRamData(standard.Name, speedMHz, standard.BandwidthMBps, standard.Tier, standard.Source);
        }
        
        // Tìm gần nhất
        var closest = RamStandards.Values
            .Where(s => s.Name.StartsWith(type))
            .OrderBy(s => Math.Abs(s.SpeedMHz - speedMHz))
            .FirstOrDefault();
            
        if (closest != null)
        {
            return new RefRamData(closest.Name, closest.SpeedMHz, closest.BandwidthMBps, closest.Tier, closest.Source);
        }
        
        return new RefRamData($"{type}-{speedMHz}", speedMHz, speedMHz * 8, L("refdb.unknownTier"), "JEDEC Standards");
    }

    public RefRamAssessment AssessRam(double totalGB, int speedMHz, int modules, int slots)
    {
        var type = speedMHz >= 4800 ? "DDR5" : "DDR4";
        var reference = GetRamReference(speedMHz, type);
        
        var assessment = new RefRamAssessment
        {
            Reference = reference,
            TotalGB = totalGB,
            SpeedMHz = speedMHz,
            Modules = modules,
            Slots = slots,
            IsDualChannel = modules >= 2,
            Source = reference.Source
        };

        // Đánh giá dung lượng
        if (totalGB >= 64) assessment.CapacityRating = "Workstation/Server";
        else if (totalGB >= 32) assessment.CapacityRating = L("refdb.ramHighEnd");
        else if (totalGB >= 16) assessment.CapacityRating = L("refdb.ramStandard");
        else if (totalGB >= 8) assessment.CapacityRating = L("refdb.ramBasic");
        else assessment.CapacityRating = L("refdb.ramInsufficient");

        // Đánh giá tốc độ
        assessment.SpeedRating = reference.Tier;
        
        // Cảnh báo
        assessment.Warnings = new List<string>();
        if (totalGB < 8) assessment.Warnings.Add(L("refdb.warnRamLow"));
        if (!assessment.IsDualChannel && slots >= 2) assessment.Warnings.Add(L("refdb.warnNoDualChannel"));
        if (type == "DDR4" && speedMHz < 2666) assessment.Warnings.Add(L("refdb.warnRamSlowSpeed"));

        return assessment;
    }

    public RefStorageData GetStorageReference(string type, string interfaceType)
    {
        var key = interfaceType.ToUpper() switch
        {
            var i when i.Contains("PCIE 5") || i.Contains("NVME") && i.Contains("5") => "PCIe 5.0 x4",
            var i when i.Contains("PCIE 4") || i.Contains("NVME") && i.Contains("4") => "PCIe 4.0 x4",
            var i when i.Contains("PCIE 3") || i.Contains("NVME") => "PCIe 3.0 x4",
            var i when i.Contains("SATA") && type.ToUpper().Contains("SSD") => "SATA SSD",
            var i when i.Contains("SATA") => "HDD 7200",
            _ => "PCIe 3.0 x4"
        };
        
        if (StorageStandards.TryGetValue(key, out var standard))
        {
            return new RefStorageData(standard.Name, standard.MaxReadMBps, standard.MaxWriteMBps, standard.Tier, standard.Source);
        }
        
        return new RefStorageData("Unknown", 500, 500, L("refdb.unknownTier"), "N/A");
    }

    public RefStorageAssessment AssessStorage(string model, string type, double capacityGB, double readMBps, double writeMBps, int healthPercent)
    {
        var reference = GetStorageReference(type, type);
        
        var assessment = new RefStorageAssessment
        {
            Reference = reference,
            Model = model,
            Type = type,
            CapacityGB = capacityGB,
            ReadMBps = readMBps,
            WriteMBps = writeMBps,
            HealthPercent = healthPercent,
            Source = reference.Source
        };

        // Đánh giá hiệu năng
        if (reference.MaxReadMBps > 0)
        {
            assessment.ReadPerformancePercent = (readMBps / reference.MaxReadMBps) * 100;
            assessment.WritePerformancePercent = (writeMBps / reference.MaxWriteMBps) * 100;
        }

        // Đánh giá sức khỏe
        assessment.HealthRating = healthPercent switch
        {
            >= 90 => L("refdb.ratingExcellent"),
            >= 70 => L("refdb.ratingGood"),
            >= 50 => L("refdb.storageHealthMonitor"),
            >= 30 => L("refdb.storageHealthBackup"),
            _ => L("refdb.storageHealthDanger")
        };

        // Đánh giá dung lượng
        assessment.CapacityRating = capacityGB switch
        {
            >= 2000 => L("refdb.storageCapVeryLarge"),
            >= 1000 => L("refdb.storageCapLarge"),
            >= 512 => L("refdb.storageCapStandard"),
            >= 256 => L("refdb.storageCapBasic"),
            _ => L("refdb.storageCapInsufficient")
        };

        // Cảnh báo
        assessment.Warnings = new List<string>();
        if (healthPercent < 70) assessment.Warnings.Add(string.Format(L("refdb.warnStorageHealth"), healthPercent));
        if (capacityGB < 256) assessment.Warnings.Add(L("refdb.warnStorageLowCap"));
        if (type.ToUpper().Contains("HDD")) assessment.Warnings.Add(L("refdb.warnHddSlow"));

        return assessment;
    }

    public RefBatteryData GetBatteryReference()
    {
        return new RefBatteryData(
            BatteryStd.HealthyThreshold,
            BatteryStd.GoodThreshold,
            BatteryStd.MaxCyclesLithium,
            BatteryStd.WarningCycles,
            BatteryStd.Source
        );
    }

    public RefBatteryAssessment AssessBattery(double designWh, double currentWh, int cycles, double healthPercent)
    {
        var reference = GetBatteryReference();
        
        var assessment = new RefBatteryAssessment
        {
            Reference = reference,
            DesignCapacityWh = designWh,
            CurrentCapacityWh = currentWh,
            CycleCount = cycles,
            HealthPercent = healthPercent,
            Source = reference.Source
        };

        // Đánh giá sức khỏe
        assessment.HealthRating = healthPercent switch
        {
            >= 90 => L("refdb.battHealthExcellent"),
            >= 80 => L("refdb.battHealthGood"),
            >= 70 => L("refdb.battHealthFair"),
            >= 50 => L("refdb.battHealthMonitor"),
            _ => L("refdb.battHealthPoor")
        };

        // Đánh giá chu kỳ
        assessment.CycleRating = cycles switch
        {
            < 100 => L("refdb.battCycleNew"),
            < 300 => L("refdb.battCycleNormal"),
            < 500 => L("refdb.battCycleUsed"),
            _ => L("refdb.battCycleEnd")
        };

        // Ước tính tuổi thọ còn lại
        var remainingCycles = Math.Max(0, BatteryStd.MaxCyclesLithium - cycles);
        assessment.EstimatedRemainingCycles = remainingCycles;
        assessment.EstimatedRemainingMonths = remainingCycles / 30; // Giả sử 1 chu kỳ/ngày

        // Cảnh báo
        assessment.Warnings = new List<string>();
        if (healthPercent < 80) assessment.Warnings.Add(string.Format(L("refdb.warnBattHealth"), healthPercent));
        if (cycles > 300) assessment.Warnings.Add(string.Format(L("refdb.warnBattCycles"), cycles));
        if (currentWh < designWh * 0.5) assessment.Warnings.Add(L("refdb.warnBattCapacity"));

        return assessment;
    }

    public RefTemperatureData GetTemperatureReference(string component)
    {
        var key = component.ToLower() switch
        {
            var c when c.Contains("cpu") && c.Contains("intel") && c.Contains("desktop") => "CPU Intel Desktop",
            var c when c.Contains("cpu") && c.Contains("intel") => "CPU Intel Mobile",
            var c when c.Contains("cpu") && c.Contains("amd") && c.Contains("desktop") => "CPU AMD Desktop",
            var c when c.Contains("cpu") && c.Contains("amd") => "CPU AMD Mobile",
            var c when c.Contains("cpu") => "CPU Intel Mobile", // Default
            var c when c.Contains("gpu") && c.Contains("nvidia") && c.Contains("desktop") => "GPU NVIDIA Desktop",
            var c when c.Contains("gpu") && c.Contains("nvidia") => "GPU NVIDIA Mobile",
            var c when c.Contains("gpu") && c.Contains("amd") && c.Contains("desktop") => "GPU AMD Desktop",
            var c when c.Contains("gpu") && c.Contains("amd") => "GPU AMD Mobile",
            var c when c.Contains("gpu") && (c.Contains("intel") || c.Contains("integrated")) => "GPU Integrated",
            var c when c.Contains("gpu") => "GPU Integrated", // Default for unknown
            var c when c.Contains("ssd") && c.Contains("nvme") => "SSD NVMe",
            var c when c.Contains("ssd") => "SSD SATA",
            _ => "CPU Intel Mobile"
        };
        
        if (TempStandards.TryGetValue(key, out var standard))
        {
            return new RefTemperatureData(standard.Component, standard.IdleC, standard.NormalC, standard.WarningC, standard.MaxC, standard.Source);
        }
        
        return new RefTemperatureData("Unknown", 35, 70, 85, 100, "General Guidelines");
    }

    private static string BuildCpuCategory(string? cpuName)
    {
        if (string.IsNullOrEmpty(cpuName)) return "cpu";
        var n = cpuName.ToLowerInvariant();
        if (n.Contains("amd") || n.Contains("ryzen")) return "cpu amd";
        if (n.Contains("intel")) return "cpu intel";
        return "cpu";
    }

    private static string BuildGpuCategory(string? gpuName)
    {
        if (string.IsNullOrEmpty(gpuName)) return "gpu integrated";
        var n = gpuName.ToLowerInvariant();
        if (n.Contains("nvidia") || n.Contains("rtx") || n.Contains("gtx")) return "gpu nvidia";
        if (n.Contains("radeon") || n.Contains("amd")) return "gpu amd";
        if (n.Contains("intel") || n.Contains("iris") || n.Contains("uhd") || n.Contains("arc")) return "gpu intel";
        return "gpu";
    }

    public RefTemperatureAssessment AssessTemperature(double cpuTemp, double gpuTemp, double ssdTemp, bool isStressTest, string? cpuName = null, string? gpuName = null)
    {
        // Route thresholds by vendor when the part names are known — an AMD
        // Ryzen must not be graded against Intel Mobile limits (tMax 105°C+
        // vs ~100°C, different Normal bands).
        var cpuRef = GetTemperatureReference(BuildCpuCategory(cpuName));
        var gpuRef = GetTemperatureReference(BuildGpuCategory(gpuName));
        var ssdRef = GetTemperatureReference("SSD NVMe");
        
        var assessment = new RefTemperatureAssessment
        {
            CpuReference = cpuRef,
            GpuReference = gpuRef,
            SsdReference = ssdRef,
            CpuTempC = cpuTemp,
            GpuTempC = gpuTemp,
            SsdTempC = ssdTemp,
            IsStressTest = isStressTest
        };

        // Đánh giá CPU
        var cpuThreshold = isStressTest ? cpuRef.WarningC : cpuRef.NormalC;
        assessment.CpuRating = cpuTemp switch
        {
            var t when t <= cpuRef.IdleC + 10 => L("refdb.tempCool"),
            var t when t <= cpuRef.NormalC => L("refdb.tempNormal"),
            var t when t <= cpuRef.WarningC => L("refdb.tempWarm"),
            var t when t <= cpuRef.MaxC => L("refdb.tempHot"),
            _ => L("refdb.tempDanger")
        };

        // Đánh giá GPU
        assessment.GpuRating = gpuTemp switch
        {
            var t when t <= gpuRef.IdleC + 10 => L("refdb.tempCool"),
            var t when t <= gpuRef.NormalC => L("refdb.tempNormal"),
            var t when t <= gpuRef.WarningC => L("refdb.tempWarm"),
            var t when t <= gpuRef.MaxC => L("refdb.tempHot"),
            _ => L("refdb.tempDanger")
        };

        // Đánh giá SSD
        assessment.SsdRating = ssdTemp switch
        {
            var t when t <= ssdRef.IdleC + 5 => L("refdb.tempCool"),
            var t when t <= ssdRef.NormalC => L("refdb.tempNormal"),
            var t when t <= ssdRef.WarningC => L("refdb.tempSsdWarm"),
            _ => L("refdb.tempSsdHot")
        };

        // Cảnh báo
        assessment.Warnings = new List<string>();
        if (cpuTemp > cpuRef.WarningC) assessment.Warnings.Add(string.Format(L("refdb.warnTempCpu"), cpuTemp, cpuRef.WarningC));
        if (gpuTemp > gpuRef.WarningC) assessment.Warnings.Add(string.Format(L("refdb.warnTempGpu"), gpuTemp, gpuRef.WarningC));
        if (ssdTemp > ssdRef.WarningC) assessment.Warnings.Add(string.Format(L("refdb.warnTempSsd"), ssdTemp, ssdRef.WarningC));
        
        assessment.Source = $"{cpuRef.Source} / {gpuRef.Source} / {ssdRef.Source}";

        return assessment;
    }

    public string GetAllSources()
    {
        return @"
=== NGUỒN DỮ LIỆU THAM CHIẾU ===

CPU Benchmarks:
- Geekbench 6 Browser (browser.geekbench.com) - CC BY 4.0
- OpenBenchmarking.org / Phoronix Test Suite - GPL v3
- PassMark CPU Benchmark (cpubenchmark.net) - Public
- Cinebench R23/R24 - Maxon - Public benchmarks
- NotebookCheck.net - Public laptop reviews

GPU Benchmarks:
- TechPowerUp GPU Database (techpowerup.com/gpu-specs) - Public
- 3DMark Database (3dmark.com) - Public scores
- OpenBenchmarking.org - GPL v3
- NotebookCheck GPU Benchmarks - Public
- Tom's Hardware GPU Hierarchy - Public

RAM Standards:
- JEDEC Standards (jedec.org) - Industry standard
- Crucial Memory Advisor - Public specs
- Kingston Memory Search - Public specs
- Samsung Memory Specs - Public

Storage Benchmarks:
- CrystalDiskMark Database - Public
- Tom's Hardware SSD Charts - Public
- StorageReview.com - Public benchmarks
- AnandTech SSD Bench (archived) - Public

Battery Standards:
- Battery University (batteryuniversity.com) - Public education
- IEEE Battery Standards - Industry standard
- Laptop manufacturer specifications - Public

Temperature Standards:
- Intel ARK (ark.intel.com) - Official Intel specs
- AMD Product Specifications - Official AMD specs
- NVIDIA Thermal Specifications - Official NVIDIA specs
- Tom's Hardware Thermal Testing - Public

Cập nhật: Tháng 1/2026
";
    }

    #endregion

    #region === HELPER METHODS ===

    private static string NormalizeName(string name)
    {
        var cleaned = name.ToLowerInvariant()
            .Replace("(r)", "")
            .Replace("(tm)", "")
            .Replace("\u00AE", "")
            .Replace("\u2122", "")
            .Replace("processor", "");
        return System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s+", " ").Trim();
    }

    private static string NormalizeGpuName(string gpuName)
    {
        var s = NormalizeName(gpuName);
        s = System.Text.RegularExpressions.Regex.Replace(
            s, @"\b(?:laptop\s+gpu|mobile\s+gpu|with\s+max-q\s+design|max-q\s+design|max-q|max\s+q)\b", "mobile");
        // Collapse repeated "mobile" tokens if multiple qualifiers appeared (e.g. "Laptop GPU Max-Q")
        s = System.Text.RegularExpressions.Regex.Replace(s, @"(?:\bmobile\b\s*)+", "mobile ");
        return System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
    }

    private static bool ContainsWordBoundary(string text, string key)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key))
            return false;

        int start = 0;
        while (start <= text.Length - key.Length)
        {
            int idx = text.IndexOf(key, start, StringComparison.Ordinal);
            if (idx < 0) return false;

            bool leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
            int afterIdx = idx + key.Length;
            bool rightOk = afterIdx >= text.Length || !char.IsLetterOrDigit(text[afterIdx]);
            if (leftOk && rightOk)
                return true;

            start = idx + 1;
        }

        return false;
    }

    private string GetRating(double percent)
    {
        return percent switch
        {
            >= 95 => L("refdb.ratingExcellent"),
            >= 85 => L("refdb.ratingGood"),
            >= 70 => L("refdb.ratingFair"),
            >= 50 => L("refdb.ratingAverage"),
            _ => L("refdb.ratingBelowExpectation")
        };
    }

    private List<string> GetCpuUseCases(RefCpuData reference, int actualScore)
    {
        var useCases = new List<string>();
        var tier = reference.Tier.ToLower();
        var score = actualScore > 0 ? actualScore : reference.SingleCoreScore;

        if (tier.Contains("flagship") || score >= 2800)
        {
            useCases.Add(L("refdb.useCaseRender"));
            useCases.Add(L("refdb.useCaseCompile"));
            useCases.Add("AI/Machine Learning");
        }
        if (tier.Contains("high") || score >= 2400)
        {
            useCases.Add(L("refdb.useCaseVideo4K"));
            useCases.Add(L("refdb.useCaseIDEHeavy"));
            useCases.Add(L("refdb.useCaseMultitask"));
        }
        if (tier.Contains("mid") || score >= 2000)
        {
            useCases.Add(L("refdb.useCaseOfficePro"));
            useCases.Add(L("refdb.useCaseWebDev"));
            useCases.Add(L("refdb.useCasePhotoLight"));
        }
        if (score < 2000)
        {
            useCases.Add(L("refdb.useCaseOfficeBasic"));
            useCases.Add(L("refdb.useCaseBrowse"));
        }

        return useCases.Take(4).ToList();
    }

    private List<string> GetCpuWarnings(RefCpuData reference, int actualScore, int cores)
    {
        var warnings = new List<string>();
        
        if (actualScore > 0 && actualScore < reference.SingleCoreScore * 0.7)
            warnings.Add(L("refdb.warnCpuLowPerf"));
        if (cores < 4)
            warnings.Add(L("refdb.warnCpuFewCores"));
        if (reference.ReleaseYear < 2022)
            warnings.Add(L("refdb.warnCpuOld"));

        return warnings;
    }

    private List<string> GetGamingCapability(RefGpuData reference, int actualScore)
    {
        var capabilities = new List<string>();
        var score = actualScore > 0 ? actualScore : reference.ExpectedScore;
        var hasVram = reference.VramGB > 0;

        if (hasVram && score >= 20000)
        {
            capabilities.Add("Gaming 4K Ultra - 60+ FPS");
            capabilities.Add(L("refdb.gamingVRHigh"));
            capabilities.Add(L("refdb.gamingRTOn"));
        }
        else if (hasVram && score >= 12000)
        {
            capabilities.Add("Gaming 1440p High - 60+ FPS");
            capabilities.Add("Gaming 4K Medium - 30-60 FPS");
            capabilities.Add(L("refdb.gamingRTLimited"));
        }
        else if (hasVram && score >= 8000)
        {
            capabilities.Add("Gaming 1080p High - 60+ FPS");
            capabilities.Add("Gaming 1440p Medium - 30-60 FPS");
        }
        else if (score >= 4000)
        {
            capabilities.Add("Gaming 1080p Medium - 30-60 FPS");
            capabilities.Add("eSports/Indie - 60+ FPS");
        }
        else if (score >= 2000)
        {
            capabilities.Add(L("refdb.gamingLight"));
            capabilities.Add(L("refdb.gamingEsportsBasic"));
        }
        else
        {
            capabilities.Add(L("refdb.gamingNotSuitable"));
            capabilities.Add(L("refdb.gamingOfficeOnly"));
        }

        return capabilities;
    }

    private List<string> GetGpuWarnings(RefGpuData reference, int actualScore, double actualVram)
    {
        var warnings = new List<string>();
        
        if (reference.VramGB == 0)
            warnings.Add(L("refdb.warnGpuIntegrated"));
        else if (reference.VramGB <= 6)
            warnings.Add(string.Format(L("refdb.warnGpuLowVram"), reference.VramGB));
        
        if (actualScore > 0 && actualScore < reference.ExpectedScore * 0.7)
            warnings.Add(L("refdb.warnGpuLowPerf"));

        return warnings;
    }

    #endregion
}


#region === DATA MODELS ===

// CPU
public record RefCpuData(string Name, int SingleCoreScore, int MultiCoreScore, string Tier, int TdpW, int MaxTempC, int ReleaseYear, string Source);
public class RefCpuAssessment
{
    public RefCpuData? Reference { get; set; }
    public int ActualCores { get; set; }
    public int ActualThreads { get; set; }
    public double ActualClockGHz { get; set; }
    public int ActualBenchScore { get; set; }
    public double PerformancePercent { get; set; }
    public bool PercentIsComparable { get; set; } = true;
    public string Rating { get; set; } = "";
    public string Tier { get; set; } = "";
    public string Source { get; set; } = "";
    public List<string> UseCases { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

// GPU
public record RefGpuData(string Name, int ExpectedScore, int VramGB, string Tier, int TdpW, int MaxTempC, int ReleaseYear, string Source);
public class RefGpuAssessment
{
    public RefGpuData? Reference { get; set; }
    public double ActualVramGB { get; set; }
    public int ActualBenchScore { get; set; }
    public double PerformancePercent { get; set; }
    public bool PercentIsComparable { get; set; } = true;
    public string Rating { get; set; } = "";
    public string Tier { get; set; } = "";
    public bool IsIntegrated { get; set; }
    public string Source { get; set; } = "";
    public List<string> GamingCapability { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

// RAM
public record RefRamStandard(string Name, int SpeedMHz, int BandwidthMBps, string Tier, int ReleaseYear, string Source);
public record RefRamData(string Name, int SpeedMHz, int BandwidthMBps, string Tier, string Source);
public class RefRamAssessment
{
    public RefRamData? Reference { get; set; }
    public double TotalGB { get; set; }
    public int SpeedMHz { get; set; }
    public int Modules { get; set; }
    public int Slots { get; set; }
    public bool IsDualChannel { get; set; }
    public string CapacityRating { get; set; } = "";
    public string SpeedRating { get; set; } = "";
    public string Source { get; set; } = "";
    public List<string> Warnings { get; set; } = new();
}

// Storage
public record RefStorageStandard(string Name, int MaxReadMBps, int MaxWriteMBps, string Tier, int ReleaseYear, string Source);
public record RefStorageData(string Name, int MaxReadMBps, int MaxWriteMBps, string Tier, string Source);
public class RefStorageAssessment
{
    public RefStorageData? Reference { get; set; }
    public string Model { get; set; } = "";
    public string Type { get; set; } = "";
    public double CapacityGB { get; set; }
    public double ReadMBps { get; set; }
    public double WriteMBps { get; set; }
    public int HealthPercent { get; set; }
    public double ReadPerformancePercent { get; set; }
    public double WritePerformancePercent { get; set; }
    public string HealthRating { get; set; } = "";
    public string CapacityRating { get; set; } = "";
    public string Source { get; set; } = "";
    public List<string> Warnings { get; set; } = new();
}

// Battery
public record RefBatteryStandard(int HealthyThreshold, int GoodThreshold, int MaxCyclesLithium, int MaxCyclesLithiumPoly, int WarningCycles, string Source);
public record RefBatteryData(int HealthyThreshold, int GoodThreshold, int MaxCycles, int WarningCycles, string Source);
public class RefBatteryAssessment
{
    public RefBatteryData? Reference { get; set; }
    public double DesignCapacityWh { get; set; }
    public double CurrentCapacityWh { get; set; }
    public int CycleCount { get; set; }
    public double HealthPercent { get; set; }
    public string HealthRating { get; set; } = "";
    public string CycleRating { get; set; } = "";
    public int EstimatedRemainingCycles { get; set; }
    public int EstimatedRemainingMonths { get; set; }
    public string Source { get; set; } = "";
    public List<string> Warnings { get; set; } = new();
}

// Temperature
public record RefTemperatureStandard(string Component, int IdleC, int NormalC, int WarningC, int MaxC, string Source);
public record RefTemperatureData(string Component, int IdleC, int NormalC, int WarningC, int MaxC, string Source);
public class RefTemperatureAssessment
{
    public RefTemperatureData? CpuReference { get; set; }
    public RefTemperatureData? GpuReference { get; set; }
    public RefTemperatureData? SsdReference { get; set; }
    public double CpuTempC { get; set; }
    public double GpuTempC { get; set; }
    public double SsdTempC { get; set; }
    public bool IsStressTest { get; set; }
    public string CpuRating { get; set; } = "";
    public string GpuRating { get; set; } = "";
    public string SsdRating { get; set; } = "";
    public string Source { get; set; } = "";
    public List<string> Warnings { get; set; } = new();
}

#endregion
