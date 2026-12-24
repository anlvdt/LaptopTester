using System.Text.RegularExpressions;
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
        bool isAmd = name.Contains("AMD") || name.Contains("RYZEN") || name.Contains("ATHLON") ||
                     name.Contains("EPYC") || name.Contains("THREADRIPPER");

        if (!isAmd)
        {
        // Intel Core Ultra Series 2 & Series 1 (word-bounded 3-digit SKUs to prevent colliding with 4/5-digit 6100U/7100U/1255U)
        if (Regex.IsMatch(name, @"\b285K\b")) return 56000;
        if (Regex.IsMatch(name, @"\b285HX\b")) return 55000;
        if (Regex.IsMatch(name, @"\b285H\b")) return 33000;
        if (Regex.IsMatch(name, @"\b275HX\b")) return 48000;
        if (Regex.IsMatch(name, @"\b265K\b")) return 46000;
        if (Regex.IsMatch(name, @"\b265HX\b")) return 42000;
        if (Regex.IsMatch(name, @"\b265H\b")) return 30000;
        if (Regex.IsMatch(name, @"\b255HX\b")) return 36000;
        if (Regex.IsMatch(name, @"\b255H\b")) return 28000;
        if (Regex.IsMatch(name, @"\b255U\b")) return 19000;
        if (Regex.IsMatch(name, @"\b(?:268V|258V|256V)\b")) return 20000;
        if (Regex.IsMatch(name, @"\b245K\b")) return 35000;
        if (Regex.IsMatch(name, @"\b245HX\b")) return 33000;
        if (Regex.IsMatch(name, @"\b235H\b")) return 24000;
        if (Regex.IsMatch(name, @"\b225H\b")) return 23000;
        if (Regex.IsMatch(name, @"\b225U\b")) return 17000;
        if (Regex.IsMatch(name, @"\b(?:238V|236V|228V|226V)\b")) return 17000;

        if (Regex.IsMatch(name, @"\b185H\b")) return 32000;
        if (Regex.IsMatch(name, @"\b165H\b")) return 28000;
        if (Regex.IsMatch(name, @"\b155H\b")) return 26000;
        if (Regex.IsMatch(name, @"\b165U\b")) return 18000;
        if (Regex.IsMatch(name, @"\b155U\b")) return 17000;
        if (Regex.IsMatch(name, @"\b135H\b")) return 22000;
        if (Regex.IsMatch(name, @"\b125H\b")) return 21000;
        if (Regex.IsMatch(name, @"\b135U\b")) return 16000;
        if (Regex.IsMatch(name, @"\b125U\b")) return 15000;

        // Intel Core 3 / 5 / 7 (Series 1 1xxU & Series 2 2xxH non-Ultra — word-bounded so 6100U/7100U/12500H don't match)
        if (Regex.IsMatch(name, @"\b250H\b")) return 24000;
        if (Regex.IsMatch(name, @"\b240H\b")) return 22000;
        if (Regex.IsMatch(name, @"\b220H\b")) return 20000;
        if (Regex.IsMatch(name, @"\b210H\b")) return 18000;
        if (Regex.IsMatch(name, @"\b150U\b")) return 17500;
        if (Regex.IsMatch(name, @"\b120U\b")) return 15000;
        if (Regex.IsMatch(name, @"\b100U\b")) return 11000;

        // Intel Core Ultra (generic fallback)
        if (name.Contains("ULTRA 9")) return 35000;
        if (name.Contains("ULTRA 7")) return 28000;
        if (name.Contains("ULTRA 5")) return 22000;

        // Intel 14th Gen (Mobile HX before Desktop)
        if (name.Contains("14900HX")) return 46000;
        if (name.Contains("14900")) return 60000;
        if (name.Contains("14700HX")) return 38000;
        if (name.Contains("14700")) return 45000;
        if (name.Contains("14650HX")) return 33000;
        if (name.Contains("14600")) return 30000;
        if (name.Contains("14500HX")) return 27000;
        if (name.Contains("14500")) return 25000;
        if (name.Contains("14450HX")) return 24000;
        if (name.Contains("14400")) return 20000;

        // Intel 13th Gen (Mobile HX/H/P/U before Desktop)
        if (name.Contains("13980HX")) return 46000;
        if (name.Contains("13950HX")) return 45000;
        if (name.Contains("13900HX")) return 43000;
        if (name.Contains("13900H")) return 29000;
        if (name.Contains("13900")) return 55000;
        if (name.Contains("13850HX")) return 38000;
        if (name.Contains("13700HX")) return 35000;
        if (name.Contains("13700H")) return 27000;
        if (name.Contains("13700")) return 40000;
        if (name.Contains("13650HX")) return 30000;
        if (name.Contains("13620H")) return 24000;
        if (name.Contains("13600H")) return 25000;
        if (name.Contains("13600")) return 28000;
        if (name.Contains("13500HX")) return 26000;
        if (name.Contains("13500H")) return 22000;
        if (name.Contains("13500")) return 23000;
        if (name.Contains("13450HX")) return 23000;
        if (name.Contains("13420H")) return 18000;
        if (name.Contains("13400")) return 18000;
        if (name.Contains("1370P")) return 21000;
        if (name.Contains("1360P")) return 19000;
        if (name.Contains("1340P")) return 17000;
        if (name.Contains("1365U")) return 15500;
        if (name.Contains("1355U")) return 15000;
        if (name.Contains("1335U") || name.Contains("1334U")) return 13500;
        if (name.Contains("1315U")) return 11500;

        // Intel 12th Gen (Mobile HX/H/P/U before Desktop)
        if (name.Contains("12950HX") || name.Contains("12900HX")) return 35000;
        if (name.Contains("12900H")) return 27000;
        if (name.Contains("12900")) return 42000;
        if (name.Contains("12850HX")) return 33000;
        if (name.Contains("12800HX")) return 31000;
        if (name.Contains("12800H")) return 25000;
        if (name.Contains("12700H")) return 25000;
        if (name.Contains("12700")) return 32000;
        if (name.Contains("12650H")) return 22000;
        if (name.Contains("12600H")) return 23000;
        if (name.Contains("12600")) return 24000;
        if (name.Contains("12500H")) return 20000;
        if (name.Contains("12500")) return 18000;
        if (name.Contains("12450H")) return 16500;
        if (name.Contains("12400")) return 15000;
        if (name.Contains("1280P")) return 19000;
        if (name.Contains("1270P") || name.Contains("1260P")) return 17000;
        if (name.Contains("1240P")) return 15500;
        if (name.Contains("1265U") || name.Contains("1255U")) return 13500;
        if (name.Contains("1245U") || name.Contains("1235U")) return 13000;
        if (name.Contains("1215U")) return 10500;
        if (name.Contains("12100")) return 10000;

        // Intel 11th Gen (Mobile H/G7/G4 before Desktop)
        if (name.Contains("11980HK") || name.Contains("11900H")) return 21500;
        if (name.Contains("11900")) return 25000;
        if (name.Contains("11850H") || name.Contains("11800H")) return 20500;
        if (name.Contains("11700")) return 22000;
        if (name.Contains("11600H")) return 16000;
        if (name.Contains("11600")) return 17000;
        if (name.Contains("11400H")) return 15500;
        if (name.Contains("11400")) return 13000;
        if (name.Contains("11260H")) return 13000;
        if (name.Contains("1185G7")) return 10500;
        if (name.Contains("1165G7")) return 10200;
        if (name.Contains("1155G7")) return 10000;
        if (name.Contains("1135G7")) return 9600;
        if (name.Contains("1115G4")) return 6000;

        // Intel Alder Lake-N / Entry
        if (Regex.IsMatch(name, @"\bN305\b")) return 10000;
        if (Regex.IsMatch(name, @"\bN97\b")) return 5600;
        if (Regex.IsMatch(name, @"\bN200\b")) return 5500;
        if (Regex.IsMatch(name, @"\bN100\b")) return 5400;
        if (Regex.IsMatch(name, @"\bN95\b")) return 5200;
        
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

        // Intel Core 3/5/7 generic (after Core i-series/Ultra check)
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bCORE\s+7\b")) return 18000;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bCORE\s+5\b")) return 15000;
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bCORE\s+3\b")) return 11000;

        // Intel older generic fallbacks
        if (name.Contains("I9")) return 20000;
        if (name.Contains("I7")) return 10000;
        if (name.Contains("I5")) return 7500;
        if (name.Contains("I3")) return 4500;
        if (name.Contains("PENTIUM")) return 3000;
        if (name.Contains("CELERON")) return 2000;
        }

        // AMD Ryzen AI 300 & Laptop APU (5xxx/6xxx/7xxx/8xxx U/HS/HX/H)
        // Must run BEFORE desktop "7600"/"5600"/"5500" and generic "RYZEN 9/7/5/3"
        if (name.Contains("HX 375") || name.Contains("HX 370")) return 35000;
        if (name.Contains("AI 9 365") || name.Contains("AI 9 HX 365")) return 31000;
        if (name.Contains("AI 7 350")) return 25000;
        if (name.Contains("AI 5 340")) return 19000;

        // Ryzen 9 mobile
        if (name.Contains("7945HX")) return 54000;
        if (name.Contains("7940HX")) return 50000;
        if (name.Contains("8945HS")) return 29500;
        if (name.Contains("7940HS") || name.Contains("7940H")) return 29000;
        if (name.Contains("6980HX") || name.Contains("6900HX") || name.Contains("6900HS")) return 24000;
        if (name.Contains("5980HX") || name.Contains("5900HX") || name.Contains("5900HS")) return 22000;

        // Ryzen 7 mobile
        if (name.Contains("7745HX")) return 34000;
        if (name.Contains("8845HS")) return 28000;
        if (name.Contains("8840HS")) return 27000;
        if (name.Contains("8840U")) return 23000;
        if (name.Contains("8745HS") || name.Contains("8745H")) return 26000;
        if (name.Contains("7840HS") || name.Contains("7840H")) return 25000;
        if (name.Contains("7840U")) return 22000;
        if (name.Contains("7735HS") || name.Contains("7735H") || name.Contains("7735U")) return 23000;
        if (name.Contains("7730U")) return 18500;
        if (name.Contains("6800HS") || name.Contains("6800H")) return 22000;
        if (name.Contains("6800U")) return 19000;
        if (name.Contains("5825U")) return 18000;
        if (name.Contains("5800HS") || name.Contains("5800H")) return 20000;
        if (name.Contains("5800U")) return 17500;
        if (name.Contains("5700U")) return 15500;

        // Ryzen 5 mobile
        if (name.Contains("8645HS")) return 23000;
        if (name.Contains("8640HS")) return 22000;
        if (name.Contains("8640U")) return 19000;
        if (name.Contains("7640HS") || name.Contains("7640H")) return 22000;
        if (name.Contains("7640U")) return 19000;
        if (name.Contains("7545U") || name.Contains("7540U")) return 17000;
        if (name.Contains("7535HS") || name.Contains("7535H") || name.Contains("7535U")) return 18000;
        if (name.Contains("7530U")) return 16000;
        if (name.Contains("7520U")) return 9000;
        if (name.Contains("6600HS") || name.Contains("6600H")) return 18500;
        if (name.Contains("6600U")) return 16000;
        if (name.Contains("5625U")) return 15000;
        if (name.Contains("5600HS") || name.Contains("5600H")) return 17000;
        if (name.Contains("5600U")) return 14500;
        if (name.Contains("5500U")) return 13000;

        // Ryzen 3 mobile
        if (name.Contains("7335U")) return 12000;
        if (name.Contains("7330U")) return 11000;
        if (name.Contains("7320U")) return 7500;
        if (name.Contains("5425U") || name.Contains("5400U")) return 10500;
        if (name.Contains("5300U")) return 9500;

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

        // Software fallback / unaccelerated display adapter
        if (name.Contains("MICROSOFT BASIC") || name.Contains("BASIC RENDER") || name.Contains("STANDARD VGA"))
            return 200;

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
        if (name.Contains("2050")) return 7200;

        // NVIDIA GeForce MX laptop series
        if (name.Contains("MX570")) return 5200;
        if (name.Contains("MX550")) return 3800;
        if (name.Contains("MX450")) return 3400;
        if (name.Contains("MX350")) return 2800;
        if (name.Contains("MX330")) return 2400;
        if (name.Contains("MX250")) return 2300;
        if (name.Contains("MX230")) return 1900;
        if (name.Contains("MX150")) return 2200;
        if (name.Contains("MX130")) return 1600;
        if (name.Contains("MX110")) return 1200;
        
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
        
        // AMD RX 7000 series (mobile 7600M/7600S before desktop 7600)
        if (name.Contains("7900 XTX")) return 30000;
        if (name.Contains("7900 XT")) return 26000;
        if (name.Contains("7900 GRE")) return 22000;
        if (name.Contains("7800 XT")) return 20000;
        if (name.Contains("7700 XT")) return 16000;
        if (name.Contains("7700S")) return 13000;
        if (name.Contains("7600 XT")) return 13000;
        if (name.Contains("7600M XT")) return 10000;
        if (name.Contains("7600M")) return 9000;
        if (name.Contains("7600S")) return 8500;
        if (name.Contains("7600")) return 11000;
        
        // AMD RX 6000 series (mobile M/S variants before desktop)
        if (name.Contains("6950 XT")) return 25000;
        if (name.Contains("6900 XT")) return 23000;
        if (name.Contains("6800 XT")) return 21000;
        if (name.Contains("6800M")) return 15000;
        if (name.Contains("6800S")) return 12000;
        if (name.Contains("6800")) return 18000;
        if (name.Contains("6750 XT")) return 15000;
        if (name.Contains("6700 XT")) return 14000;
        if (name.Contains("6700S")) return 10500;
        if (name.Contains("6650 XT")) return 11000;
        if (name.Contains("6650M")) return 9000;
        if (name.Contains("6600 XT")) return 10000;
        if (name.Contains("6600M")) return 8000;
        if (name.Contains("6600S")) return 7500;
        if (name.Contains("6600")) return 9000;
        if (name.Contains("6500 XT")) return 5000;
        if (name.Contains("6400")) return 4000;
        
        // AMD RX 5000 series
        if (name.Contains("5700 XT")) return 12000;
        if (name.Contains("5700")) return 10000;
        if (name.Contains("5600 XT")) return 9000;
        if (name.Contains("5500 XT")) return 6000;
        
        // Intel Arc (Discrete Battlemage/Alchemist desktop + mobile M before integrated ARC GRAPHICS)
        if (name.Contains("B580")) return 16000;
        if (name.Contains("B570")) return 13500;
        if (name.Contains("A770M")) return 11000;
        if (name.Contains("A770")) return 14000;
        if (name.Contains("A750")) return 12000;
        if (name.Contains("A730M")) return 9500;
        if (name.Contains("A580")) return 9000;
        if (name.Contains("A570M")) return 7500;
        if (name.Contains("A550M")) return 7000;
        if (name.Contains("A530M")) return 5500;
        if (name.Contains("A370M")) return 6500;
        if (name.Contains("A380")) return 5000;
        if (name.Contains("A350M")) return 4500;
        if (name.Contains("A310")) return 3000;

        // Intel Integrated
        if (name.Contains("ARC 140T")) return 5500;
        if (name.Contains("ARC 130T")) return 4800;
        if (name.Contains("ARC 140V")) return 4500;
        if (name.Contains("ARC 130V")) return 4000;
        if (name.Contains("ARC") && name.Contains("GRAPHICS")) return 3800;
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
