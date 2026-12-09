using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LaptopTesterPro.Core.Services;

public partial class AIAdvisorService
{
    #region Language Helper Methods
    private bool IsVietnamese => _localization?.CurrentLanguage == "vi" || _localization == null;
    
    private string GetLanguageInstruction() => IsVietnamese 
        ? "Trả lời bằng tiếng Việt CÓ DẤU."
        : "Reply in English.";
    
    private string GetAnalyzeFor() => IsVietnamese
        ? "cho người mua laptop cũ"
        : "for used laptop buyers";
        
    private string GetFormatNote() => IsVietnamese
        ? "KHÔNG dùng JSON, viết text thường, KHÔNG dùng emoji"
        : "NO JSON format, use plain text, NO emojis";
        
    private string GetCategory() => IsVietnamese ? "PHÂN LOẠI" : "CATEGORY";
    private string GetPerformance() => IsVietnamese ? "HIỆU NĂNG" : "PERFORMANCE";
    private string GetSuitableFor() => IsVietnamese ? "PHÙ HỢP CHO" : "SUITABLE FOR";
    private string GetWarnings() => IsVietnamese ? "LƯU Ý" : "WARNINGS";
    private string GetRecommendation() => IsVietnamese ? "KHUYẾN NGHỊ" : "RECOMMENDATION";
    private string GetUpgrade() => IsVietnamese ? "NÂNG CẤP" : "UPGRADE";
    private string GetHealth() => IsVietnamese ? "SỨC KHỎE" : "HEALTH";
    private string GetCapability() => IsVietnamese ? "KHẢ NĂNG" : "CAPABILITY";
    private string GetCreativeWork() => IsVietnamese ? "CÔNG VIỆC SÁNG TẠO" : "CREATIVE WORK";
    private string GetOverallAssessment() => IsVietnamese ? "NHẬN XÉT TỔNG THỂ" : "OVERALL ASSESSMENT";
    private string GetUseCases() => IsVietnamese ? "MỤC ĐÍCH SỬ DỤNG" : "USE CASES";
    private string GetPros() => IsVietnamese ? "ƯU ĐIỂM CHI TIẾT" : "DETAILED PROS";
    private string GetCons() => IsVietnamese ? "HẠN CHẾ & LƯU Ý" : "LIMITATIONS & NOTES";
    private string GetPriceEstimate() => IsVietnamese ? "GIÁ TRỊ ƯỚC TÍNH" : "ESTIMATED VALUE";
    private string GetBuyingAdvice() => IsVietnamese ? "TƯ VẤN MUA SẮM" : "BUYING ADVICE";
    private string GetStatus() => IsVietnamese ? "TÌNH TRẠNG" : "STATUS";
    
    private string GetAntiHallucinationRules() => IsVietnamese ? $@"
⚠️ MANDATORY RULES (AI must follow strictly):

📋 GENERAL:
- Do NOT fabricate any metrics, specs, or test results not present in the data above
- Do NOT mention laptop prices
- Do NOT speculate on unmeasured topics (skip temperature, display quality, webcam, speakers unless provided above)
- If [{GetWarnings()}] or [HẠN CHẾ] has no real issues in the provided data, write 'Không có'

📊 CONSISTENT EVALUATION STANDARDS (apply same across ALL pages):
- RAM ≥16GB = MUST say 'Dư dả cho mọi tác vụ' (NEVER say 'đủ dùng' or suggest upgrade)
- RAM 8GB = 'Đủ dùng cho văn phòng, lập trình nhẹ'
- RAM <8GB = 'Hạn chế, nên nâng cấp'
- Battery ≥90% = 'Rất tốt, như mới'
- Battery 80-89% = 'Tốt, dùng lâu dài được'
- Battery 70-79% = 'Khá, nên theo dõi'
- Battery <70% = 'Yếu, cần thay trong tương lai'
- SSD NVMe = 'Nhanh, tiêu chuẩn hiện đại'
- SSD SATA = 'Tốt, nhanh hơn HDD nhiều'
- CPU từ 2022+ = 'Còn mới, hỗ trợ tốt'
- CPU 2019-2021 = 'Vẫn đáp ứng tốt nhu cầu phổ thông'
- Storage: round to standard sizes (477GB→512GB, 238GB→256GB, 119GB→128GB)

🚫 [LỜI KHUYÊN] ANTI-CONFLICT RULES:
- NEVER suggest upgrading RAM if RAM ≥16GB (already praised in [ĐIỂM MẠNH])
- NEVER suggest 'use NVMe SSD' if laptop already HAS NVMe SSD
- NEVER say 'use CPU X' when that is the CURRENT CPU
- NEVER give advice that contradicts what you praised in [ĐIỂM MẠNH]
- If laptop has excellent specs, [LỜI KHUYÊN] should focus on USE CASES, not upgrades

🌐 IMPORTANT: Respond in Vietnamese with proper diacritics (tiếng Việt có dấu)"
    : $@"
⚠️ MANDATORY RULES (AI must follow strictly):

📋 GENERAL:
- Do NOT fabricate any metrics, specs, or test results not present in the data above
- Do NOT mention laptop prices
- Do NOT speculate on unmeasured topics (skip temperature, display quality, webcam, speakers unless provided above)
- If [{GetWarnings()}] or [{GetCons()}] has no real issues in the provided data, write 'None'

📊 CONSISTENT EVALUATION STANDARDS (apply same across ALL pages):
- RAM ≥16GB = MUST state 'Plentiful for all tasks' (NEVER suggest a RAM upgrade for ≥16GB)
- RAM 8GB = 'Sufficient for office work and light programming'
- RAM <8GB = 'Limited, upgrade recommended'
- Battery ≥90% = 'Excellent, like new'
- Battery 80-89% = 'Good, suitable for long-term use'
- Battery 70-79% = 'Fair, monitor over time'
- Battery <70% = 'Weak, replacement needed soon'
- SSD NVMe = 'Fast, modern standard'
- SSD SATA = 'Good, much faster than HDD'
- CPU 2022+ = 'Modern generation, well supported'
- CPU 2019-2021 = 'Still capable for everyday tasks'
- Storage: round to standard marketing sizes (477GB→512GB, 238GB→256GB, 119GB→128GB)

🚫 [{GetRecommendation()}] ANTI-CONFLICT RULES:
- NEVER suggest upgrading RAM if RAM ≥16GB (already praised in [{GetPros()}])
- NEVER suggest 'use NVMe SSD' if the laptop already HAS an NVMe SSD
- NEVER suggest switching to CPU X when that is already the CURRENT CPU
- NEVER give advice that contradicts what you praised in [{GetPros()}]
- If the laptop has strong specs, [{GetRecommendation()}] should focus on USE CASES rather than unnecessary upgrades

🌐 IMPORTANT: Respond strictly in English using the English section headers above.";
    
    // Helper function to round storage capacity to standard sizes
    private static string RoundStorageCapacity(string storageDetails)
    {
        // Replace common raw sizes with standard sizes
        var result = storageDetails
            .Replace("477GB", "512GB").Replace("477 GB", "512GB")
            .Replace("476GB", "512GB").Replace("476 GB", "512GB")
            .Replace("238GB", "256GB").Replace("238 GB", "256GB")
            .Replace("119GB", "128GB").Replace("119 GB", "128GB")
            .Replace("953GB", "1TB").Replace("953 GB", "1TB")
            .Replace("931GB", "1TB").Replace("931 GB", "1TB");
        return result;
    }
    #endregion

    public bool IsConfigured => _config.IsConfigured;
    public string ProviderName => string.IsNullOrEmpty(_config.ProviderDisplayName)
        ? "LLM"
        : _config.ProviderDisplayName;

    /// <summary>
    /// Analyze CPU and provide expert advice
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeCpuAsync(string cpuName, int cores, int threads, double clockSpeed, int benchmarkScore)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        cpuName = SanitizeField(cpuName);

        // Get reference data for context
        var refContext = "";
        if (_refDb != null)
        {
            var cpuRef = _refDb.GetCpuReference(cpuName);
            if (cpuRef != null)
            {
                refContext = $@"
REFERENCE DATA (from Geekbench 6 / NotebookCheck):
- Standard Name: {cpuRef.Name}
- Tier: {cpuRef.Tier}
- Expected Single-Core Score: {cpuRef.SingleCoreScore:N0}
- Expected Multi-Core Score: {cpuRef.MultiCoreScore:N0}
- TDP: {cpuRef.TdpW}W
- Release Year: {cpuRef.ReleaseYear}
- Source: {cpuRef.Source}
";
            }
        }

        var prompt = IsVietnamese ? $@"Analyze this CPU for Vietnamese used-laptop buyers.

ACTUAL SPECS:
- CPU: {cpuName}
- Cores/Threads: {cores}/{threads}
- Clock Speed: {clockSpeed:F2} GHz
- Benchmark Score: {benchmarkScore}
{refContext}
Evaluate using this format (use Vietnamese section headers):

[PHÂN KHÚC]
Budget/Mid-range/High-end/Flagship - based on reference data

[HIỆU NĂNG]
Compare actual score vs expected (if available)

[PHÙ HỢP CHO]
- Use case 1
- Use case 2
- Use case 3

[HẠN CHẾ]
Warnings if any, or 'Không có'

[LỜI KHUYÊN]
Advice for buyers, 1-2 sentences
{GetAntiHallucinationRules()}" 
        : $@"Analyze this CPU {GetAnalyzeFor()}. {GetLanguageInstruction()}

ACTUAL SPECS:
- CPU: {cpuName}
- Cores/Threads: {cores}/{threads}
- Clock Speed: {clockSpeed:F2} GHz
- Actual Benchmark Score: {benchmarkScore}
{refContext}
Evaluate using this format ({GetFormatNote()}):

[{GetCategory()}]
Budget/Mid-range/High-end/Flagship - based on reference data

[{GetPerformance()}]
Compare actual score vs expected (if available)

[{GetSuitableFor()}]
- Use case 1
- Use case 2
- Use case 3

[{GetWarnings()}]
Warnings if any, or 'No issues'

[{GetRecommendation()}]
Advice for buyers, 1-2 sentences
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "CPU");
    }

    /// <summary>
    /// Analyze RAM and provide expert advice
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeRamAsync(double totalGB, int speedMhz, int moduleCount, int totalSlots)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        // Get reference data
        var refContext = "";
        if (_refDb != null)
        {
            var ramType = speedMhz >= 4800 ? "DDR5" : "DDR4";
            var ramRef = _refDb.GetRamReference(speedMhz, ramType);
            var ramAssess = _refDb.AssessRam(totalGB, speedMhz, moduleCount, totalSlots);
            refContext = $@"
REFERENCE DATA (from JEDEC / Crucial):
- RAM Type: {ramType}-{speedMhz}
- Theoretical Bandwidth: {ramRef.BandwidthMBps:N0} MB/s
- Speed Tier: {ramRef.Tier}
- Dual Channel: {(ramAssess.IsDualChannel ? "Yes" : "No")}
- Capacity Rating: {ramAssess.CapacityRating}
- Source: {ramRef.Source}
";
        }

        var prompt = IsVietnamese ? $@"Analyze this RAM for Vietnamese used-laptop buyers.

ACTUAL SPECS:
- Total RAM: {totalGB} GB
- Speed: {speedMhz} MHz
- Modules: {moduleCount}/{totalSlots} slots
{refContext}
Evaluate using this format (use Vietnamese section headers):

[PHÂN KHÚC]
Insufficient/Basic/Standard/Premium - based on reference data

[PHÙ HỢP CHO]
- Use case 1
- Use case 2

[NÂNG CẤP]
Can it be upgraded? Recommended capacity?

[HẠN CHẾ]
Warnings if any, or 'Không có'

[LỜI KHUYÊN]
Advice for buyers
{GetAntiHallucinationRules()}"
        : $@"Analyze this RAM {GetAnalyzeFor()}. {GetLanguageInstruction()}

ACTUAL SPECS:
- Total RAM: {totalGB} GB
- Speed: {speedMhz} MHz
- Modules: {moduleCount}/{totalSlots} slots
{refContext}
Evaluate using this format ({GetFormatNote()}):

[{GetCategory()}]
Insufficient/Basic/Standard/Premium - based on reference data

[{GetSuitableFor()}]
- Use case 1
- Use case 2

[{GetUpgrade()}]
Can it be upgraded? Recommended capacity?

[{GetWarnings()}]
Warnings if any

[{GetRecommendation()}]
Advice for buyers
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "RAM");
    }


    /// <summary>
    /// Analyze Storage and provide expert advice
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeStorageAsync(string model, double capacityGB, string type, double readSpeed, double writeSpeed, int healthPercent)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        model = SanitizeField(model);
        type = SanitizeField(type, 40);

        // Get reference data
        var refContext = "";
        if (_refDb != null)
        {
            var storageRef = _refDb.GetStorageReference(type, type);
            var storageAssess = _refDb.AssessStorage(model, type, capacityGB, readSpeed, writeSpeed, healthPercent);
            refContext = $@"
REFERENCE DATA (from CrystalDiskMark / Tom's Hardware):
- Standard Type: {storageRef.Name}
- Max Read Speed: {storageRef.MaxReadMBps:N0} MB/s
- Max Write Speed: {storageRef.MaxWriteMBps:N0} MB/s
- Tier: {storageRef.Tier}
- Read Performance: {storageAssess.ReadPerformancePercent:F0}% vs standard
- Write Performance: {storageAssess.WritePerformancePercent:F0}% vs standard
- Health Rating: {storageAssess.HealthRating}
- Source: {storageRef.Source}
";
        }

        var prompt = IsVietnamese ? $@"Analyze this storage for Vietnamese used-laptop buyers.

ACTUAL SPECS:
- Model: {model}
- Type: {type}
- Capacity: {capacityGB:F0} GB
- Read Speed: {readSpeed:F0} MB/s
- Write Speed: {writeSpeed:F0} MB/s
- Health: {healthPercent}%
{refContext}

CRITICAL RULES:
- If Read Speed = 0 or Write Speed = 0, it means benchmark NOT RUN YET. Say 'Chưa có dữ liệu benchmark' for performance.
- Do NOT fabricate speed numbers. Only use the ACTUAL SPECS values above.
- Health assessment is independent of benchmark data.

Evaluate using this format (use Vietnamese section headers):

[PHÂN KHÚC]
Legacy/Basic/Standard/High-end/Premium

[HIỆU NĂNG]
Brief assessment of speed vs standard

[TÌNH TRẠNG]
Condition assessment and remaining lifespan

[HẠN CHẾ]
Warnings if any, or 'Không có'

[LỜI KHUYÊN]
Advice for buyers, 1-2 sentences
{GetAntiHallucinationRules()}"
        : $@"Analyze this storage {GetAnalyzeFor()}. {GetLanguageInstruction()}

ACTUAL SPECS:
- Model: {model}
- Type: {type}
- Capacity: {capacityGB:F0} GB
- Read Speed: {readSpeed:F0} MB/s
- Write Speed: {writeSpeed:F0} MB/s
- Health: {healthPercent}%
{refContext}
Evaluate using this format ({GetFormatNote()}):

[{GetCategory()}]
Legacy/Basic/Standard/High-end/Premium

[{GetPerformance()}]
Brief assessment of speed vs standard

[{GetHealth()}]
Condition assessment and remaining lifespan

[{GetWarnings()}]
Warnings if any, or 'None' if drive is good

[{GetRecommendation()}]
Advice for buyers, 1-2 sentences
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "Storage");
    }

    /// <summary>
    /// Analyze Battery and provide expert advice
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeBatteryAsync(double designCapacityWh, double currentCapacityWh, int cycleCount, double healthPercent, string chemistry)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        chemistry = SanitizeField(chemistry, 40);

        // Handle case where current capacity > design (WMI read error or replacement battery)
        var adjustedHealth = healthPercent;
        var capacityNote = "";
        if (currentCapacityWh > designCapacityWh && designCapacityWh > 0)
        {
            adjustedHealth = 100.0;
            capacityNote = "(Battery may have been replaced or upgraded)";
        }

        // Get reference data
        var refContext = "";
        if (_refDb != null)
        {
            var batteryRef = _refDb.GetBatteryReference();
            var batteryAssess = _refDb.AssessBattery(designCapacityWh, currentCapacityWh, cycleCount, adjustedHealth);
            refContext = $@"
REFERENCE:
- Good battery threshold: >= {batteryRef.GoodThreshold}%
- Replacement threshold: < {batteryRef.HealthyThreshold}%
- Max cycles: {batteryRef.MaxCycles}
- Rating: {batteryAssess.HealthRating}
- Estimated remaining: ~{batteryAssess.EstimatedRemainingMonths} months
";
        }

        var prompt = IsVietnamese ? $@"You are a laptop battery expert. Write SHORT, NATURAL evaluation.

BATTERY SPECS:
- Design capacity: {designCapacityWh:F1} Wh
- Current capacity: {currentCapacityWh:F1} Wh {capacityNote}
- Health: {adjustedHealth:F0}%
- Charge cycles: {cycleCount}
- Type: {chemistry}
{refContext}

⚠️ STRICT SCOPE RULES FOR THIS PAGE:
- This is the BATTERY TEST page - ONLY discuss battery topics
- Do NOT suggest upgrading RAM, CPU, or other hardware
- Do NOT mention general laptop usage (văn phòng, lập trình, gaming)
- ONLY advise on: battery health, charging habits, replacement timing, power management

RULES:
1. If current > design: Note battery may have been replaced/upgraded
2. If health >= 80%: Battery is GOOD, no replacement needed
3. If cycles < 100: Battery is VERY NEW
4. Write as advising customers directly

REPLY in 2 short sections (use Vietnamese headers):

[TÌNH TRẠNG]
(1-2 sentences: good/fair/poor, reason about BATTERY only)

[LỜI KHUYÊN]
(1-2 sentences BATTERY advice only: charging habits, when to replace, power saving tips)
Do NOT mention văn phòng/lập trình/gaming
{GetAntiHallucinationRules()}"
        : $@"You are a laptop battery assessment expert. Write a SHORT, NATURAL evaluation in English.

BATTERY SPECS:
- Design capacity: {designCapacityWh:F1} Wh
- Current capacity: {currentCapacityWh:F1} Wh {capacityNote}
- Health: {adjustedHealth:F0}%
- Charge cycles: {cycleCount}
- Type: {chemistry}
{refContext}

⚠️ STRICT SCOPE RULES FOR THIS PAGE:
- This is the BATTERY TEST page - ONLY discuss battery topics
- Do NOT suggest upgrading RAM, CPU, or other hardware
- Do NOT mention general laptop usage (office, programming, gaming)
- ONLY advise on: battery health, charging habits, replacement timing, power management

RULES:
1. If current capacity > design: Note that battery may have been replaced/upgraded
2. If health >= 80%: Battery is GOOD, no replacement needed
3. If cycles < 100: Battery is VERY NEW
4. Write as if advising customers directly

REPLY in 2 short sections:

[{GetStatus()}]
(1-2 sentences describing battery condition: good/fair/poor, reason about BATTERY only)

[{GetRecommendation()}]
(1-2 sentences BATTERY advice only: charging habits, when to replace, power saving tips)
Do NOT mention office/programming/gaming
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "Battery");
    }

    /// <summary>
    /// Analyze GPU and provide expert advice
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeGpuAsync(string gpuName, double vramGB, string driverVersion)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        gpuName = SanitizeField(gpuName);
        driverVersion = SanitizeField(driverVersion, 40);

        // Get reference data
        var refContext = "";
        if (_refDb != null)
        {
            var gpuRef = _refDb.GetGpuReference(gpuName);
            if (gpuRef != null)
            {
                refContext = $@"
REFERENCE DATA (from 3DMark / TechPowerUp):
- Standard Name: {gpuRef.Name}
- Tier: {gpuRef.Tier}
- Expected 3DMark Score: {gpuRef.ExpectedScore:N0}
- VRAM: {(gpuRef.VramGB > 0 ? $"{gpuRef.VramGB}GB" : "Integrated")}
- TDP: {gpuRef.TdpW}W
- Release Year: {gpuRef.ReleaseYear}
- Source: {gpuRef.Source}
";
            }
        }

        var prompt = IsVietnamese ? $@"Analyze this GPU for Vietnamese used-laptop buyers.

ACTUAL SPECS:
- GPU: {gpuName}
- VRAM: {vramGB} GB
- Driver: {driverVersion}
{refContext}
Evaluate using this format (use Vietnamese section headers):

[PHÂN KHÚC]
Integrated/Budget/Mid-range/High-end/Flagship

[KHẢ NĂNG GAMING]
Based on tier and benchmark:
- eSports (LOL, Valorant, CSGO): Smooth/Playable/Unplayable
- AAA Games (GTA V, RDR2): Smooth/Playable at low-medium/Unplayable
- Ray Tracing: Supported/Not supported

[CÔNG VIỆC SÁNG TẠO]
Video editing, 3D rendering, design capabilities

[HẠN CHẾ]
Warnings if any, or 'Không có'

[LỜI KHUYÊN]
Advice for buyers

{GetAntiHallucinationRules()}"
        : $@"Analyze this GPU {GetAnalyzeFor()}. {GetLanguageInstruction()}

ACTUAL SPECS:
- GPU: {gpuName}
- VRAM: {vramGB} GB
- Driver: {driverVersion}
{refContext}
Evaluate using this format ({GetFormatNote()}):

[{GetCategory()}]
Integrated/Budget/Mid-range/High-end/Flagship

[{GetCapability()}]
Based on tier and benchmark scores:
- eSports (LOL, Valorant, CSGO): Smooth/Playable/Unplayable
- AAA Games (GTA V, RDR2): Smooth/Playable at low-medium/Unplayable
- Ray Tracing: Supported/Not supported

[{GetCreativeWork()}]
Video editing, 3D rendering, design capabilities

[{GetWarnings()}]
Warnings if any

[{GetRecommendation()}]
Advice for buyers

{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "GPU");
    }

}
