namespace LaptopTesterPro.Core.Models;

/// <summary>
/// Định nghĩa yêu cầu cấu hình cho một game
/// </summary>
public class GameRequirement
{
    public string GameId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = ""; // MOBA, FPS, MMO, Casual, etc.
    public string Icon { get; set; } = "";
    public int Popularity { get; set; } // 1-10, độ phổ biến tại VN
    
    // Minimum Requirements
    public int MinCpuScore { get; set; } // PassMark score
    public int MinGpuScore { get; set; } // PassMark score
    public int MinRamGB { get; set; }
    public int MinStorageGB { get; set; }
    
    // Recommended Requirements (60 FPS)
    public int RecCpuScore { get; set; }
    public int RecGpuScore { get; set; }
    public int RecRamGB { get; set; }
    
    // High-end Requirements (144+ FPS)
    public int HighCpuScore { get; set; }
    public int HighGpuScore { get; set; }
    public int HighRamGB { get; set; }
    
    public string Notes { get; set; } = "";

    public override string ToString() => Name;
}

/// <summary>
/// Kết quả đánh giá khả năng chơi game
/// </summary>
public class GameCompatibilityResult
{
    public string GameId { get; set; } = "";
    public string GameName { get; set; } = "";
    public string Category { get; set; } = "";
    public string Icon { get; set; } = "";
    
    public GamePlayability Playability { get; set; }
    public string PlayabilityText { get; set; } = "";
    public string EstimatedFps { get; set; } = "";
    public string RecommendedSettings { get; set; } = "";
    
    public bool MeetsCpu { get; set; }
    public bool MeetsGpu { get; set; }
    public bool MeetsRam { get; set; }
    public bool MeetsStorage { get; set; }
    
    public string CpuStatus { get; set; } = "";
    public string GpuStatus { get; set; } = "";
    public string RamStatus { get; set; } = "";
    public string StorageStatus { get; set; } = "";
    
    public string Notes { get; set; } = "";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(PlayabilityText)
            ? GameName
            : $"{GameName} — {PlayabilityText} ({EstimatedFps})";
}

public enum GamePlayability
{
    NotPlayable,      // Không chơi được
    BarelyPlayable,   // Chơi được nhưng lag
    Playable,         // Chơi được ở Low settings
    Good,             // Chơi tốt ở Medium
    Excellent,        // Chơi mượt ở High
    Ultra             // Max settings 144+ FPS
}

/// <summary>
/// Database các game phổ biến tại Việt Nam
/// </summary>
public static class VietnamPopularGames
{
    public static List<GameRequirement> GetAll() => new()
    {
        // ===== WEB GAMES / CASUAL =====
        new GameRequirement
        {
            GameId = "webgame", Name = "Web Games (Võ Lâm, Kiếm Thế...)", Category = "Web Game",
            Icon = "🌐", Popularity = 7,
            MinCpuScore = 1000, MinGpuScore = 200, MinRamGB = 2, MinStorageGB = 1,
            RecCpuScore = 2000, RecGpuScore = 500, RecRamGB = 4,
            HighCpuScore = 3000, HighGpuScore = 1000, HighRamGB = 8,
            Notes = "Chạy trên trình duyệt, yêu cầu thấp"
        },
        
        // ===== CASUAL / RHYTHM =====
        new GameRequirement
        {
            GameId = "audition", Name = "Audition", Category = "Rhythm",
            Icon = "🎵", Popularity = 6,
            MinCpuScore = 1500, MinGpuScore = 300, MinRamGB = 2, MinStorageGB = 3,
            RecCpuScore = 2500, RecGpuScore = 800, RecRamGB = 4,
            HighCpuScore = 4000, HighGpuScore = 1500, HighRamGB = 8,
            Notes = "Game nhảy cổ điển, yêu cầu thấp"
        },
        new GameRequirement
        {
            GameId = "zing_speed", Name = "ZingSpeed Mobile/PC", Category = "Racing",
            Icon = "🏎️", Popularity = 5,
            MinCpuScore = 2000, MinGpuScore = 500, MinRamGB = 2, MinStorageGB = 2,
            RecCpuScore = 3000, RecGpuScore = 1000, RecRamGB = 4,
            HighCpuScore = 5000, HighGpuScore = 2000, HighRamGB = 8,
            Notes = "Game đua xe casual"
        },
        
        // ===== SANDBOX =====
        new GameRequirement
        {
            GameId = "minecraft", Name = "Minecraft", Category = "Sandbox",
            Icon = "⛏️", Popularity = 8,
            MinCpuScore = 2000, MinGpuScore = 400, MinRamGB = 4, MinStorageGB = 4,
            RecCpuScore = 4000, RecGpuScore = 1500, RecRamGB = 8,
            HighCpuScore = 8000, HighGpuScore = 5000, HighRamGB = 16,
            Notes = "Với shader/mod cần cấu hình cao hơn"
        },
        new GameRequirement
        {
            GameId = "roblox", Name = "Roblox", Category = "Sandbox",
            Icon = "🎮", Popularity = 9,
            MinCpuScore = 1500, MinGpuScore = 300, MinRamGB = 2, MinStorageGB = 2,
            RecCpuScore = 3000, RecGpuScore = 1000, RecRamGB = 4,
            HighCpuScore = 6000, HighGpuScore = 3000, HighRamGB = 8,
            Notes = "Phụ thuộc vào game trong Roblox"
        },
        
        // ===== MOBA =====
        new GameRequirement
        {
            GameId = "lol", Name = "Liên Minh Huyền Thoại (LoL)", Category = "MOBA",
            Icon = "⚔️", Popularity = 10,
            MinCpuScore = 2000, MinGpuScore = 500, MinRamGB = 4, MinStorageGB = 16,
            RecCpuScore = 4000, RecGpuScore = 1500, RecRamGB = 8,
            HighCpuScore = 8000, HighGpuScore = 4000, HighRamGB = 16,
            Notes = "Game MOBA phổ biến nhất VN"
        },
        new GameRequirement
        {
            GameId = "dota2", Name = "Dota 2", Category = "MOBA",
            Icon = "🛡️", Popularity = 7,
            MinCpuScore = 3000, MinGpuScore = 1000, MinRamGB = 4, MinStorageGB = 15,
            RecCpuScore = 5000, RecGpuScore = 2500, RecRamGB = 8,
            HighCpuScore = 10000, HighGpuScore = 6000, HighRamGB = 16,
            Notes = "Yêu cầu cao hơn LoL"
        },
        new GameRequirement
        {
            GameId = "lienquan_emu", Name = "Liên Quân Mobile (Giả lập)", Category = "MOBA",
            Icon = "📱", Popularity = 9,
            MinCpuScore = 3000, MinGpuScore = 800, MinRamGB = 4, MinStorageGB = 5,
            RecCpuScore = 5000, RecGpuScore = 2000, RecRamGB = 8,
            HighCpuScore = 8000, HighGpuScore = 4000, HighRamGB = 16,
            Notes = "Chạy qua BlueStacks/LDPlayer"
        },
        
        // ===== FPS / SHOOTER =====
        new GameRequirement
        {
            GameId = "valorant", Name = "Valorant", Category = "FPS",
            Icon = "🎯", Popularity = 10,
            MinCpuScore = 2500, MinGpuScore = 400, MinRamGB = 4, MinStorageGB = 30,
            RecCpuScore = 5000, RecGpuScore = 1500, RecRamGB = 8,
            HighCpuScore = 10000, HighGpuScore = 5000, HighRamGB = 16,
            Notes = "Tối ưu tốt, chạy được trên máy yếu"
        },
        new GameRequirement
        {
            GameId = "csgo", Name = "CS2 (Counter-Strike 2)", Category = "FPS",
            Icon = "💣", Popularity = 8,
            MinCpuScore = 4000, MinGpuScore = 2000, MinRamGB = 8, MinStorageGB = 85,
            RecCpuScore = 8000, RecGpuScore = 5000, RecRamGB = 16,
            HighCpuScore = 15000, HighGpuScore = 10000, HighRamGB = 32,
            Notes = "CS2 yêu cầu cao hơn CSGO cũ"
        },
        new GameRequirement
        {
            GameId = "crossfire", Name = "Đột Kích (CrossFire)", Category = "FPS",
            Icon = "🔫", Popularity = 7,
            MinCpuScore = 1500, MinGpuScore = 300, MinRamGB = 2, MinStorageGB = 8,
            RecCpuScore = 3000, RecGpuScore = 1000, RecRamGB = 4,
            HighCpuScore = 5000, HighGpuScore = 2000, HighRamGB = 8,
            Notes = "Game FPS cổ điển, yêu cầu thấp"
        },
        new GameRequirement
        {
            GameId = "pubg_pc", Name = "PUBG: Battlegrounds", Category = "Battle Royale",
            Icon = "🪖", Popularity = 8,
            MinCpuScore = 4000, MinGpuScore = 2000, MinRamGB = 8, MinStorageGB = 40,
            RecCpuScore = 8000, RecGpuScore = 5000, RecRamGB = 16,
            HighCpuScore = 15000, HighGpuScore = 10000, HighRamGB = 32,
            Notes = "Yêu cầu cấu hình khá cao"
        },
        new GameRequirement
        {
            GameId = "pubg_mobile_emu", Name = "PUBG Mobile (Giả lập)", Category = "Battle Royale",
            Icon = "📱", Popularity = 9,
            MinCpuScore = 3000, MinGpuScore = 800, MinRamGB = 4, MinStorageGB = 5,
            RecCpuScore = 5000, RecGpuScore = 2000, RecRamGB = 8,
            HighCpuScore = 8000, HighGpuScore = 4000, HighRamGB = 16,
            Notes = "Chạy qua giả lập Android"
        },
        new GameRequirement
        {
            GameId = "freefire_emu", Name = "Free Fire (Giả lập)", Category = "Battle Royale",
            Icon = "🔥", Popularity = 8,
            MinCpuScore = 2000, MinGpuScore = 500, MinRamGB = 2, MinStorageGB = 3,
            RecCpuScore = 4000, RecGpuScore = 1500, RecRamGB = 4,
            HighCpuScore = 6000, HighGpuScore = 3000, HighRamGB = 8,
            Notes = "Nhẹ hơn PUBG Mobile"
        },
        new GameRequirement
        {
            GameId = "apex", Name = "Apex Legends", Category = "Battle Royale",
            Icon = "🦅", Popularity = 6,
            MinCpuScore = 4000, MinGpuScore = 2000, MinRamGB = 6, MinStorageGB = 75,
            RecCpuScore = 8000, RecGpuScore = 5000, RecRamGB = 8,
            HighCpuScore = 15000, HighGpuScore = 10000, HighRamGB = 16,
            Notes = "Battle Royale của EA"
        },
        new GameRequirement
        {
            GameId = "fortnite", Name = "Fortnite", Category = "Battle Royale",
            Icon = "🏗️", Popularity = 7,
            MinCpuScore = 3000, MinGpuScore = 1000, MinRamGB = 8, MinStorageGB = 90,
            RecCpuScore = 6000, RecGpuScore = 3000, RecRamGB = 16,
            HighCpuScore = 12000, HighGpuScore = 8000, HighRamGB = 32,
            Notes = "Cần SSD để load nhanh"
        },
        new GameRequirement
        {
            GameId = "overwatch2", Name = "Overwatch 2", Category = "FPS",
            Icon = "🦸", Popularity = 5,
            MinCpuScore = 3000, MinGpuScore = 1500, MinRamGB = 6, MinStorageGB = 50,
            RecCpuScore = 6000, RecGpuScore = 3500, RecRamGB = 8,
            HighCpuScore = 12000, HighGpuScore = 8000, HighRamGB = 16,
            Notes = "Hero shooter của Blizzard"
        },
        
        // ===== MMO / MMORPG =====
        new GameRequirement
        {
            GameId = "genshin", Name = "Genshin Impact", Category = "Action RPG",
            Icon = "⭐", Popularity = 9,
            MinCpuScore = 3000, MinGpuScore = 1500, MinRamGB = 8, MinStorageGB = 100,
            RecCpuScore = 6000, RecGpuScore = 4000, RecRamGB = 16,
            HighCpuScore = 12000, HighGpuScore = 8000, HighRamGB = 32,
            Notes = "Game anime RPG phổ biến"
        },
        new GameRequirement
        {
            GameId = "honkai_sr", Name = "Honkai: Star Rail", Category = "Turn-based RPG",
            Icon = "🚂", Popularity = 7,
            MinCpuScore = 3000, MinGpuScore = 1500, MinRamGB = 8, MinStorageGB = 80,
            RecCpuScore = 6000, RecGpuScore = 4000, RecRamGB = 16,
            HighCpuScore = 12000, HighGpuScore = 8000, HighRamGB = 32,
            Notes = "Game turn-based của miHoYo"
        },
        new GameRequirement
        {
            GameId = "blade_soul", Name = "Blade & Soul", Category = "MMORPG",
            Icon = "🗡️", Popularity = 5,
            MinCpuScore = 3000, MinGpuScore = 1500, MinRamGB = 4, MinStorageGB = 40,
            RecCpuScore = 6000, RecGpuScore = 3500, RecRamGB = 8,
            HighCpuScore = 10000, HighGpuScore = 6000, HighRamGB = 16,
            Notes = "MMORPG võ hiệp"
        },
        new GameRequirement
        {
            GameId = "mu_online", Name = "MU Online", Category = "MMORPG",
            Icon = "🏰", Popularity = 5,
            MinCpuScore = 1500, MinGpuScore = 400, MinRamGB = 2, MinStorageGB = 5,
            RecCpuScore = 3000, RecGpuScore = 1000, RecRamGB = 4,
            HighCpuScore = 5000, HighGpuScore = 2000, HighRamGB = 8,
            Notes = "Game MMORPG cổ điển"
        },
        new GameRequirement
        {
            GameId = "fifa_online", Name = "FIFA Online 4", Category = "Sports",
            Icon = "⚽", Popularity = 8,
            MinCpuScore = 3000, MinGpuScore = 1500, MinRamGB = 4, MinStorageGB = 30,
            RecCpuScore = 5000, RecGpuScore = 3000, RecRamGB = 8,
            HighCpuScore = 10000, HighGpuScore = 6000, HighRamGB = 16,
            Notes = "Game bóng đá online"
        },
        
        // ===== RACING =====
        new GameRequirement
        {
            GameId = "asphalt9", Name = "Asphalt 9: Legends", Category = "Racing",
            Icon = "🏁", Popularity = 6,
            MinCpuScore = 2500, MinGpuScore = 1000, MinRamGB = 4, MinStorageGB = 15,
            RecCpuScore = 4000, RecGpuScore = 2000, RecRamGB = 8,
            HighCpuScore = 8000, HighGpuScore = 5000, HighRamGB = 16,
            Notes = "Game đua xe arcade"
        },
        
        // ===== STRATEGY =====
        new GameRequirement
        {
            GameId = "aoe2", Name = "Age of Empires II: DE", Category = "Strategy",
            Icon = "🏛️", Popularity = 6,
            MinCpuScore = 3000, MinGpuScore = 1000, MinRamGB = 4, MinStorageGB = 30,
            RecCpuScore = 5000, RecGpuScore = 2500, RecRamGB = 8,
            HighCpuScore = 8000, HighGpuScore = 5000, HighRamGB = 16,
            Notes = "Game chiến thuật cổ điển"
        },
        
        // ===== AAA GAMES =====
        new GameRequirement
        {
            GameId = "gta5", Name = "GTA V", Category = "Action",
            Icon = "🚗", Popularity = 8,
            MinCpuScore = 3000, MinGpuScore = 1500, MinRamGB = 4, MinStorageGB = 72,
            RecCpuScore = 6000, RecGpuScore = 4000, RecRamGB = 8,
            HighCpuScore = 12000, HighGpuScore = 8000, HighRamGB = 16,
            Notes = "Game hành động thế giới mở"
        },
        new GameRequirement
        {
            GameId = "elden_ring", Name = "Elden Ring", Category = "Action RPG",
            Icon = "💍", Popularity = 6,
            MinCpuScore = 5000, MinGpuScore = 3000, MinRamGB = 12, MinStorageGB = 60,
            RecCpuScore = 10000, RecGpuScore = 6000, RecRamGB = 16,
            HighCpuScore = 15000, HighGpuScore = 12000, HighRamGB = 32,
            Notes = "Game souls-like khó"
        },
        new GameRequirement
        {
            GameId = "cyberpunk", Name = "Cyberpunk 2077", Category = "Action RPG",
            Icon = "🤖", Popularity = 5,
            MinCpuScore = 5000, MinGpuScore = 3000, MinRamGB = 8, MinStorageGB = 70,
            RecCpuScore = 10000, RecGpuScore = 8000, RecRamGB = 16,
            HighCpuScore = 20000, HighGpuScore = 15000, HighRamGB = 32,
            Notes = "Yêu cầu cấu hình rất cao"
        }
    };
    
    /// <summary>
    /// Lấy game theo category
    /// </summary>
    public static List<GameRequirement> GetByCategory(string category)
    {
        return GetAll().Where(g => g.Category.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();
    }
    
    /// <summary>
    /// Lấy game phổ biến nhất (popularity >= threshold)
    /// </summary>
    public static List<GameRequirement> GetPopular(int minPopularity = 7)
    {
        return GetAll().Where(g => g.Popularity >= minPopularity).OrderByDescending(g => g.Popularity).ToList();
    }
}
