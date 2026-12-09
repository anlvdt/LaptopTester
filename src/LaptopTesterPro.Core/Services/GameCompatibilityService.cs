using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Service đánh giá khả năng chơi game dựa trên cấu hình phần cứng
/// </summary>
public interface IGameCompatibilityService
{
    /// <summary>
    /// Đánh giá khả năng chơi tất cả game phổ biến
    /// </summary>
    List<GameCompatibilityResult> EvaluateAllGames(int cpuScore, int gpuScore, int ramGB, int storageGB);
    
    /// <summary>
    /// Đánh giá khả năng chơi một game cụ thể
    /// </summary>
    GameCompatibilityResult EvaluateGame(GameRequirement game, int cpuScore, int gpuScore, int ramGB, int storageGB);
    
    /// <summary>
    /// Lấy danh sách game có thể chơi được
    /// </summary>
    List<GameCompatibilityResult> GetPlayableGames(int cpuScore, int gpuScore, int ramGB, int storageGB);
    
    /// <summary>
    /// Ước tính điểm CPU từ tên CPU
    /// </summary>
    int EstimateCpuScore(string cpuName);
    
    /// <summary>
    /// Ước tính điểm GPU từ tên GPU
    /// </summary>
    int EstimateGpuScore(string gpuName);
}

public class GameCompatibilityService : IGameCompatibilityService
{
    private readonly ILocalizationService _localization;

    public GameCompatibilityService(ILocalizationService localization)
    {
        _localization = localization;
    }
    public List<GameCompatibilityResult> EvaluateAllGames(int cpuScore, int gpuScore, int ramGB, int storageGB)
    {
        var games = VietnamPopularGames.GetAll();
        return games.Select(g => EvaluateGame(g, cpuScore, gpuScore, ramGB, storageGB))
                   .OrderByDescending(r => (int)r.Playability)
                   .ThenByDescending(r => VietnamPopularGames.GetAll().First(g => g.GameId == r.GameId).Popularity)
                   .ToList();
    }
    
    public GameCompatibilityResult EvaluateGame(GameRequirement game, int cpuScore, int gpuScore, int ramGB, int storageGB)
    {
        var result = new GameCompatibilityResult
        {
            GameId = game.GameId,
            GameName = game.Name,
            Category = game.Category,
            Icon = game.Icon,
            Notes = game.Notes
        };
        
        // Check individual components
        result.MeetsCpu = cpuScore >= game.MinCpuScore;
        result.MeetsGpu = gpuScore >= game.MinGpuScore;
        result.MeetsRam = ramGB >= game.MinRamGB;
        result.MeetsStorage = storageGB >= game.MinStorageGB;
        
        // CPU Status
        if (cpuScore >= game.HighCpuScore)
            result.CpuStatus = _localization.Get("game.excellent");
        else if (cpuScore >= game.RecCpuScore)
            result.CpuStatus = _localization.Get("game.good");
        else if (cpuScore >= game.MinCpuScore)
            result.CpuStatus = _localization.Get("game.adequate");
        else
            result.CpuStatus = _localization.Get("game.weak");
        
        // GPU Status
        if (gpuScore >= game.HighGpuScore)
            result.GpuStatus = _localization.Get("game.excellent");
        else if (gpuScore >= game.RecGpuScore)
            result.GpuStatus = _localization.Get("game.good");
        else if (gpuScore >= game.MinGpuScore)
            result.GpuStatus = _localization.Get("game.adequate");
        else
            result.GpuStatus = _localization.Get("game.weak");
        
        // RAM Status
        if (ramGB >= game.HighRamGB)
            result.RamStatus = _localization.Get("game.plenty");
        else if (ramGB >= game.RecRamGB)
            result.RamStatus = _localization.Get("game.good");
        else if (ramGB >= game.MinRamGB)
            result.RamStatus = _localization.Get("game.adequate");
        else
            result.RamStatus = _localization.Get("game.insufficient");
        
        // Storage Status
        result.StorageStatus = storageGB >= game.MinStorageGB ? _localization.Get("game.sufficient") : _localization.Get("game.insufficient");
        
        // Calculate overall playability
        if (!result.MeetsCpu || !result.MeetsGpu || !result.MeetsRam)
        {
            result.Playability = GamePlayability.NotPlayable;
            result.PlayabilityText = _localization.Get("game.notPlayable");
            result.EstimatedFps = "< 20 FPS";
            result.RecommendedSettings = "N/A";
        }
        else
        {
            // Calculate performance tier based on weakest component
            var cpuTier = GetTier(cpuScore, game.MinCpuScore, game.RecCpuScore, game.HighCpuScore);
            var gpuTier = GetTier(gpuScore, game.MinGpuScore, game.RecGpuScore, game.HighGpuScore);
            var ramTier = GetTier(ramGB, game.MinRamGB, game.RecRamGB, game.HighRamGB);
            
            var overallTier = Math.Min(Math.Min(cpuTier, gpuTier), ramTier);
            
            result.Playability = overallTier switch
            {
                0 => GamePlayability.BarelyPlayable,
                1 => GamePlayability.Playable,
                2 => GamePlayability.Good,
                3 => GamePlayability.Excellent,
                _ => GamePlayability.Ultra
            };
            
            (result.PlayabilityText, result.EstimatedFps, result.RecommendedSettings) = result.Playability switch
            {
                GamePlayability.BarelyPlayable => (_localization.Get("game.barelyPlayable"), "20-30 FPS", "Lowest"),
                GamePlayability.Playable => (_localization.Get("game.canPlay"), "30-45 FPS", "Low"),
                GamePlayability.Good => (_localization.Get("game.goodPlay"), "45-60 FPS", "Medium"),
                GamePlayability.Excellent => (_localization.Get("game.excellentPlay"), "60-100 FPS", "High"),
                GamePlayability.Ultra => (_localization.Get("game.ultraPlay"), "100+ FPS", "Ultra/Max"),
                _ => ("N/A", "N/A", "N/A")
            };
        }
        
        return result;
    }
    
    private int GetTier(int value, int min, int rec, int high)
    {
        if (value < min) return -1;
        if (value < (min + rec) / 2) return 0; // Barely meets min
        if (value < rec) return 1; // Between min and rec
        if (value < high) return 2; // Between rec and high
        if (value < high * 1.5) return 3; // Meets high
        return 4; // Exceeds high
    }
    
    public List<GameCompatibilityResult> GetPlayableGames(int cpuScore, int gpuScore, int ramGB, int storageGB)
    {
        return EvaluateAllGames(cpuScore, gpuScore, ramGB, storageGB)
               .Where(r => r.Playability >= GamePlayability.Playable)
               .ToList();
    }
    
    /// <summary>
    /// Ước tính điểm CPU PassMark từ tên CPU
    /// Dựa trên database PassMark phổ biến
    /// </summary>
    public int EstimateCpuScore(string cpuName)
    {
        if (string.IsNullOrEmpty(cpuName)) return 3000;
        
        var name = cpuName.ToUpperInvariant();
        
        // Intel Core Ultra (2024+)
        if (name.Contains("ULTRA 9")) return 35000;
        if (name.Contains("ULTRA 7")) return 28000;
        if (name.Contains("ULTRA 5")) return 22000;
        
        // Intel 14th Gen
        if (name.Contains("14900")) return 60000;
        if (name.Contains("14700")) return 45000;
        if (name.Contains("14600")) return 30000;
        if (name.Contains("14500")) return 25000;
        if (name.Contains("14400")) return 20000;
        
        // Intel 13th Gen
        if (name.Contains("13900")) return 55000;
        if (name.Contains("13700")) return 40000;
        if (name.Contains("13600")) return 28000;
        if (name.Contains("13500")) return 23000;
        if (name.Contains("13400")) return 18000;
        
        // Intel 12th Gen
        if (name.Contains("12900")) return 42000;
        if (name.Contains("12700")) return 32000;
        if (name.Contains("12600")) return 24000;
        if (name.Contains("12500")) return 18000;
        if (name.Contains("12400")) return 15000;
        if (name.Contains("12100")) return 10000;
        
        // Intel 11th Gen
        if (name.Contains("11900")) return 25000;
        if (name.Contains("11700")) return 22000;
        if (name.Contains("11600")) return 17000;
        if (name.Contains("11400")) return 13000;
        
        // Intel 10th Gen
        if (name.Contains("10900")) return 22000;
        if (name.Contains("10700")) return 17000;
        if (name.Contains("10600")) return 13000;
        if (name.Contains("10400")) return 10000;
        if (name.Contains("1065G7")) return 8500;
        if (name.Contains("1035G1")) return 7200;

        // Intel 9th Gen
        if (name.Contains("9900")) return 18500;
        if (name.Contains("9750H")) return 11000;
        if (name.Contains("9700")) return 14500;
        if (name.Contains("9400")) return 9500;
        if (name.Contains("9300H")) return 7800;

        // Intel 8th Gen (4C/8T mobile U vs 6C/12T H)
        if (name.Contains("8750H")) return 10000;
        if (name.Contains("8700")) return 13000;
        if (name.Contains("8650U") || name.Contains("8565U") || name.Contains("8550U")) return 6000;
        if (name.Contains("8350U") || name.Contains("8265U") || name.Contains("8250U")) return 5500;
        if (name.Contains("8145U") || name.Contains("8130U")) return 3500;

        // Intel 7th Gen (2C/4T mobile U vs 4C/8T HQ)
        if (name.Contains("7700HQ")) return 6900;
        if (name.Contains("7700")) return 9600;
        if (name.Contains("7600U") || name.Contains("7500U")) return 3700;
        if (name.Contains("7300HQ")) return 5200;
        if (name.Contains("7300U") || name.Contains("7200U")) return 3300;
        if (name.Contains("7100U")) return 2600;

        // Intel 6th Gen (2C/4T mobile U like i7-6600U ~3500 PassMark, NOT 12000!)
        if (name.Contains("6700HQ")) return 6500;
        if (name.Contains("6700")) return 8100;
        if (name.Contains("6600U")) return 3500;
        if (name.Contains("6500U")) return 3300;
        if (name.Contains("6300U") || name.Contains("6200U")) return 3000;
        if (name.Contains("6100U")) return 2400;

        // Older 4th/5th Gen dual-core U-series
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\b[4567]\d{3}U\b"))
            return 3200;

        // Intel older generic fallbacks
        if (name.Contains("I9")) return 20000;
        if (name.Contains("I7")) return 10000;
        if (name.Contains("I5")) return 7500;
        if (name.Contains("I3")) return 4500;
        if (name.Contains("PENTIUM")) return 3000;
        if (name.Contains("CELERON")) return 2000;
        
        // AMD APU (Laptop) — must run BEFORE generic "5600" and generic "RYZEN 9/7/5/3"
        if (name.Contains("8845HS")) return 28000;
        if (name.Contains("7840HS")) return 25000;
        if (name.Contains("6800H")) return 22000;
        if (name.Contains("5800H")) return 20000;
        if (name.Contains("5600H")) return 17000;

        // AMD Ryzen 9000 series
        if (name.Contains("9950X")) return 65000;
        if (name.Contains("9900X")) return 55000;
        if (name.Contains("9700X")) return 35000;
        if (name.Contains("9600X")) return 28000;
        
        // AMD Ryzen 7000 series
        if (name.Contains("7950X")) return 60000;
        if (name.Contains("7900X")) return 50000;
        if (name.Contains("7800X")) return 35000;
        if (name.Contains("7700X")) return 30000;
        if (name.Contains("7600X")) return 25000;
        if (name.Contains("7600")) return 22000;
        
        // AMD Ryzen 5000 series
        if (name.Contains("5950X")) return 45000;
        if (name.Contains("5900X")) return 40000;
        if (name.Contains("5800X")) return 28000;
        if (name.Contains("5700X")) return 25000;
        if (name.Contains("5600X")) return 22000;
        if (name.Contains("5600")) return 20000;
        if (name.Contains("5500")) return 17000;

        // AMD Ryzen 4000/3000 series (generic fallback)
        if (name.Contains("RYZEN 9")) return 30000;
        if (name.Contains("RYZEN 7")) return 20000;
        if (name.Contains("RYZEN 5")) return 15000;
        if (name.Contains("RYZEN 3")) return 8000;
        
        // Default
        return 5000;
    }
    
    /// <summary>
    /// Ước tính điểm GPU PassMark từ tên GPU
    /// </summary>
    public int EstimateGpuScore(string gpuName)
    {
        if (string.IsNullOrEmpty(gpuName)) return 2000;
        
        var name = gpuName.ToUpperInvariant();
        
        // NVIDIA RTX 50 series (2025)
        if (name.Contains("5090")) return 45000;
        if (name.Contains("5080")) return 35000;
        if (name.Contains("5070 TI")) return 28000;
        if (name.Contains("5070")) return 23000;
        
        // NVIDIA RTX 40 series
        if (name.Contains("4090")) return 38000;
        if (name.Contains("4080 SUPER")) return 32000;
        if (name.Contains("4080")) return 30000;
        if (name.Contains("4070 TI SUPER")) return 27000;
        if (name.Contains("4070 TI")) return 25000;
        if (name.Contains("4070 SUPER")) return 23000;
        if (name.Contains("4070")) return 20000;
        if (name.Contains("4060 TI")) return 17000;
        if (name.Contains("4060")) return 13000;
        if (name.Contains("4050")) return 10000;
        
        // NVIDIA RTX 30 series
        if (name.Contains("3090 TI")) return 28000;
        if (name.Contains("3090")) return 26000;
        if (name.Contains("3080 TI")) return 25000;
        if (name.Contains("3080")) return 22000;
        if (name.Contains("3070 TI")) return 19000;
        if (name.Contains("3070")) return 17000;
        if (name.Contains("3060 TI")) return 15000;
        if (name.Contains("3060")) return 12000;
        if (name.Contains("3050")) return 8000;
        
        // NVIDIA RTX 20 series
        if (name.Contains("2080 TI")) return 18000;
        if (name.Contains("2080 SUPER")) return 16000;
        if (name.Contains("2080")) return 15000;
        if (name.Contains("2070 SUPER")) return 14000;
        if (name.Contains("2070")) return 12000;
        if (name.Contains("2060 SUPER")) return 11000;
        if (name.Contains("2060")) return 9000;
        
        // NVIDIA GTX 16 series
        if (name.Contains("1660 TI")) return 8000;
        if (name.Contains("1660 SUPER")) return 7500;
        if (name.Contains("1660")) return 7000;
        if (name.Contains("1650 SUPER")) return 6000;
        if (name.Contains("1650")) return 4500;
        
        // NVIDIA GTX 10 series
        if (name.Contains("1080 TI")) return 14000;
        if (name.Contains("1080")) return 11000;
        if (name.Contains("1070 TI")) return 10000;
        if (name.Contains("1070")) return 9000;
        if (name.Contains("1060")) return 6000;
        if (name.Contains("1050 TI")) return 4000;
        if (name.Contains("1050")) return 3000;
        
        // NVIDIA older
        if (name.Contains("GTX 9")) return 4000;
        if (name.Contains("GTX 7")) return 2500;
        if (name.Contains("GT 1030")) return 2000;
        if (name.Contains("GT 730")) return 800;
        
        // AMD RX 7000 series
        if (name.Contains("7900 XTX")) return 30000;
        if (name.Contains("7900 XT")) return 26000;
        if (name.Contains("7900 GRE")) return 22000;
        if (name.Contains("7800 XT")) return 20000;
        if (name.Contains("7700 XT")) return 16000;
        if (name.Contains("7600 XT")) return 13000;
        if (name.Contains("7600")) return 11000;
        
        // AMD RX 6000 series
        if (name.Contains("6950 XT")) return 25000;
        if (name.Contains("6900 XT")) return 23000;
        if (name.Contains("6800 XT")) return 21000;
        if (name.Contains("6800")) return 18000;
        if (name.Contains("6750 XT")) return 15000;
        if (name.Contains("6700 XT")) return 14000;
        if (name.Contains("6650 XT")) return 11000;
        if (name.Contains("6600 XT")) return 10000;
        if (name.Contains("6600")) return 9000;
        if (name.Contains("6500 XT")) return 5000;
        if (name.Contains("6400")) return 4000;
        
        // AMD RX 5000 series
        if (name.Contains("5700 XT")) return 12000;
        if (name.Contains("5700")) return 10000;
        if (name.Contains("5600 XT")) return 9000;
        if (name.Contains("5500 XT")) return 6000;
        
        // Intel Arc
        if (name.Contains("A770")) return 14000;
        if (name.Contains("A750")) return 12000;
        if (name.Contains("A580")) return 9000;
        if (name.Contains("A380")) return 5000;
        if (name.Contains("A310")) return 3000;
        
        // Intel Integrated
        if (name.Contains("ARC 140V")) return 4500;
        if (name.Contains("ARC 130V")) return 4000;
        if (name.Contains("IRIS XE")) return 2500;
        if (name.Contains("IRIS PLUS")) return 1500;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bUHD\s+(?:GRAPHICS\s+)?7\d{2}\b")) return 1200;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bUHD\s+(?:GRAPHICS\s+)?6\d{2}\b")) return 1000;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bUHD\b")) return 800;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bHD\s+(?:GRAPHICS\s+)?6\d{2,3}\b")) return 600;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bHD\s+(?:GRAPHICS\s+)?5\d{2,3}\b")) return 400;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bHD\s+(?:GRAPHICS\s+)?4\d{2,3}\b")) return 300;
        if (name.Contains("HD GRAPHICS")) return 400;
        
        // AMD Integrated
        if (name.Contains("RADEON 890M")) return 5000;
        if (name.Contains("RADEON 880M")) return 4500;
        if (name.Contains("RADEON 780M")) return 4000;
        if (name.Contains("RADEON 760M")) return 3500;
        if (name.Contains("RADEON 680M")) return 3000;
        if (name.Contains("RADEON 660M")) return 2500;
        if (name.Contains("RADEON VEGA")) return 1500;
        if (name.Contains("RADEON GRAPHICS")) return 1200;
        
        // Default
        return 1500;
    }
}
