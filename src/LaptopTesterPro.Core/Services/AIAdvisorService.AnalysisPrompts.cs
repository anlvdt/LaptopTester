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
    /// <summary>
    /// Get overall laptop assessment
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeOverallAsync(
        string cpuName, double ramGB, int ramSpeed, string storageModel, string storageType, double storageGB, double storageReadSpeed,
        string gpuName, int batteryHealth, string displayRes)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        cpuName = SanitizeField(cpuName);
        gpuName = SanitizeField(gpuName);
        storageModel = SanitizeField(storageModel);
        storageType = SanitizeField(storageType, 40);
        displayRes = SanitizeField(displayRes, 40);

        // Get reference data from database
        var refContext = "";
        if (_refDb != null)
        {
            var cpuRef = _refDb.GetCpuReference(cpuName);
            var gpuRef = _refDb.GetGpuReference(gpuName);
            var ramType = ramSpeed >= 4800 ? "DDR5" : "DDR4";
            var ramRef = _refDb.GetRamReference(ramSpeed, ramType);
            var storageRef = _refDb.GetStorageReference(storageType, storageType);
            var batteryRef = _refDb.GetBatteryReference();

            refContext = "=== REFERENCE DATA FROM DATABASE ===\n";
            
            if (cpuRef != null)
            {
                refContext += $@"
[CPU - {cpuRef.Source}]
- Standard Name: {cpuRef.Name}
- Tier: {cpuRef.Tier}
- Geekbench 6: Single {cpuRef.SingleCoreScore:N0} / Multi {cpuRef.MultiCoreScore:N0}
- TDP: {cpuRef.TdpW}W
- Release Year: {cpuRef.ReleaseYear}
";
            }
            else
            {
                refContext += "\n[CPU] Not in database - evaluate based on name\n";
            }

            if (gpuRef != null)
            {
                refContext += $@"
[GPU - {gpuRef.Source}]
- Standard Name: {gpuRef.Name}
- Tier: {gpuRef.Tier}
- 3DMark Score: {gpuRef.ExpectedScore:N0}
- VRAM: {(gpuRef.VramGB > 0 ? $"{gpuRef.VramGB}GB" : "Integrated")}
- Release Year: {gpuRef.ReleaseYear}
";
            }
            else
            {
                refContext += "\n[GPU] Not in database - evaluate based on name\n";
            }

            refContext += $@"
[RAM - {ramRef.Source}]
- Type: {ramType}-{ramSpeed}
- Tier: {ramRef.Tier}
- Bandwidth: {ramRef.BandwidthMBps:N0} MB/s

[Storage - {storageRef.Source}]
- Type: {storageRef.Name}
- Tier: {storageRef.Tier}
- Max Speed: {storageRef.MaxReadMBps:N0}/{storageRef.MaxWriteMBps:N0} MB/s

[Battery - {batteryRef.Source}]
- Healthy Threshold: >= {batteryRef.HealthyThreshold}%
- Current Health: {batteryHealth}%
- Evaluation: {(batteryHealth >= batteryRef.GoodThreshold ? "Good" : batteryHealth >= batteryRef.HealthyThreshold ? "Fair" : "Needs replacement")}
";
        }

        var prompt = IsVietnamese ? $@"You are a laptop assessment expert in Vietnam 2026.

{refContext}
=== LAPTOP SPECS TO EVALUATE ===
- CPU: {cpuName}
- RAM: {ramGB:F0} GB @ {ramSpeed} MHz
- GPU: {gpuName}
- Storage: {storageModel} ({storageType}, {storageGB:F0} GB, {storageReadSpeed:F0} MB/s)
- Battery: {batteryHealth}%
- Display: {displayRes}

=== STRICT RULES ===
1. ONLY use REFERENCE DATA for evaluation, do NOT fabricate
2. If CPU from 2022+ → do NOT warn 'old components'
3. If battery >= 80% → do NOT say 'needs replacement'
4. If unsure about soldered RAM → write 'Cần kiểm tra thủ công'
5. Evaluate FAIRLY based on actual use value

=== RESPONSE FORMAT (use Vietnamese headers) ===

[ĐÁNH GIÁ TỔNG THỂ]
X/10 - Based on component harmony and real-world value.

[PHÙ HỢP CHO]
Based on GEEKBENCH and 3DMARK from data:
- Office: Word, Excel, Zoom viability
- Programming: VS Code, Docker capability
- Graphics: Photoshop, Premiere 1080p/4K
- Gaming: FPS estimates

[ĐIỂM MẠNH]
List at least 3 strengths

[HẠN CHẾ]
Real limitations based on data, or 'Không có' if none

[LỜI KHUYÊN]
✅ ĐÁNG MUA / ⚠️ CÂN NHẮC / ❌ KHÔNG NÊN
{GetAntiHallucinationRules()}"
        : $@"You are a laptop assessment expert in 2026.

{refContext}
=== LAPTOP SPECS TO EVALUATE ===
- CPU: {cpuName}
- RAM: {ramGB:F0} GB @ {ramSpeed} MHz
- GPU: {gpuName}
- Storage: {storageModel} ({storageType}, {storageGB:F0} GB, {storageReadSpeed:F0} MB/s)
- Battery: {batteryHealth}%
- Display: {displayRes}

=== REQUIREMENTS ===

MANDATORY PRINCIPLES:
1. ONLY use REFERENCE DATA above for evaluation, do NOT infer false information
2. If CPU released from 2022+ → do NOT warn about 'old components' or 'no Windows 11 support'
3. If battery >= 80% → do NOT say 'needs replacement'
4. If unsure about soldered RAM → write 'Manual check needed for RAM upgrade capability'
5. Evaluate FAIRLY based on actual use value, NOT compared to flagship

IMPORTANT: Reply in ENGLISH, following this format:

[{GetOverallAssessment()}]
X/10 - Based on component harmony and real-world value.

[{GetUseCases()}]
Based on GEEKBENCH and 3DMARK scores from REFERENCE DATA, list SPECIFICALLY:
- Office: Always OK for Word, Excel, PowerPoint, Email, Zoom, Teams
- Programming: Based on Multi-Core score, specify if VS Code/Docker/Android Studio runs smoothly
- Graphics: Based on GPU score, specify if Photoshop/Premiere handles 1080p or 4K
- Gaming: Based on GPU vs standard, estimate specific FPS for games

[{GetPros()}]
List at least 3 strongest points.

[{GetCons()}]
Analyze ACTUAL limitations based on available data.

[{GetBuyingAdvice()}]
Clear conclusion: ✅ WORTH BUYING / ⚠️ CONSIDER / ❌ NOT RECOMMENDED

SCORING NOTES:
- Old office laptop (3-5 years) still running well: 6.5-7.5/10
- New mid-range balanced: 7.5-8.5/10
- Mid-range gaming: 8.0-8.5/10
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "Overall");
    }

    /// <summary>
    /// Get overall laptop assessment with detailed hardware info (new version)
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeOverallAsync(
        string cpuName, int cpuCores, int cpuThreads, double cpuClockGhz,
        double ramGB, int ramSpeed, int ramSlots, string ramType,
        string gpuName, double gpuVramGB,
        string storageDetails, int batteryHealth, string displayRes)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        cpuName = SanitizeField(cpuName);
        ramType = SanitizeField(ramType, 40);
        gpuName = SanitizeField(gpuName);
        storageDetails = SanitizeField(storageDetails);
        displayRes = SanitizeField(displayRes, 40);

        // Round storage to standard sizes (e.g., 477GB → 512GB)
        storageDetails = RoundStorageCapacity(storageDetails);

        // Get reference data from database
        var refContext = "";
        string cpuTier = "Unknown", gpuTier = "Unknown";
        int cpuSingleScore = 0, cpuMultiScore = 0, gpuScore = 0, cpuYear = 0;
        
        if (_refDb != null)
        {
            var cpuRef = _refDb.GetCpuReference(cpuName);
            var gpuRef = _refDb.GetGpuReference(gpuName);
            var ramRef = _refDb.GetRamReference(ramSpeed, ramType);
            var batteryRef = _refDb.GetBatteryReference();

            refContext = IsVietnamese ? "=== DỮ LIỆU THAM CHIẾU TỪ BENCHMARK DATABASE ===\n\n" : "=== REFERENCE DATA FROM BENCHMARK DATABASE ===\n\n";
            
            if (cpuRef != null)
            {
                cpuTier = cpuRef.Tier;
                cpuSingleScore = cpuRef.SingleCoreScore;
                cpuMultiScore = cpuRef.MultiCoreScore;
                cpuYear = cpuRef.ReleaseYear;
                refContext += IsVietnamese 
                    ? $"[CPU] {cpuRef.Name}\n  - Phân khúc: {cpuRef.Tier}\n  - Geekbench 6 Single-Core: {cpuRef.SingleCoreScore:N0} điểm\n  - Geekbench 6 Multi-Core: {cpuRef.MultiCoreScore:N0} điểm\n  - TDP: {cpuRef.TdpW}W\n  - Năm ra mắt: {cpuRef.ReleaseYear}\n\n"
                    : $"[CPU] {cpuRef.Name}\n  - Tier: {cpuRef.Tier}\n  - Geekbench 6 Single-Core: {cpuRef.SingleCoreScore:N0} pts\n  - Geekbench 6 Multi-Core: {cpuRef.MultiCoreScore:N0} pts\n  - TDP: {cpuRef.TdpW}W\n  - Release Year: {cpuRef.ReleaseYear}\n\n";
            }
            else
            {
                refContext += IsVietnamese ? $"[CPU] {cpuName} - Không có trong database, cần đánh giá dựa trên tên\n\n" : $"[CPU] {cpuName} - Not in database, evaluate based on name\n\n";
            }

            if (gpuRef != null)
            {
                gpuTier = gpuRef.Tier;
                gpuScore = gpuRef.ExpectedScore;
                refContext += IsVietnamese
                    ? $"[GPU] {gpuRef.Name}\n  - Phân khúc: {gpuRef.Tier}\n  - 3DMark Time Spy: {gpuRef.ExpectedScore:N0} điểm\n  - VRAM: {(gpuRef.VramGB > 0 ? $"{gpuRef.VramGB}GB" : "Tích hợp (shared)")}\n  - TDP: {gpuRef.TdpW}W\n  - Năm ra mắt: {gpuRef.ReleaseYear}\n\n"
                    : $"[GPU] {gpuRef.Name}\n  - Tier: {gpuRef.Tier}\n  - 3DMark Time Spy: {gpuRef.ExpectedScore:N0} pts\n  - VRAM: {(gpuRef.VramGB > 0 ? $"{gpuRef.VramGB}GB" : "Integrated (shared)")}\n  - TDP: {gpuRef.TdpW}W\n  - Release Year: {gpuRef.ReleaseYear}\n\n";
            }
            else
            {
                refContext += IsVietnamese ? $"[GPU] {gpuName} - Không có trong database\n\n" : $"[GPU] {gpuName} - Not in database\n\n";
            }

            refContext += IsVietnamese
                ? $"[RAM] {ramType}-{ramSpeed}\n  - Phân khúc: {ramRef.Tier}\n  - Băng thông lý thuyết: {ramRef.BandwidthMBps:N0} MB/s\n\n[PIN] Sức khỏe: {batteryHealth}%\n  - Ngưỡng tốt: >= {batteryRef.GoodThreshold}%\n  - Ngưỡng cần thay: < {batteryRef.HealthyThreshold}%\n"
                : $"[RAM] {ramType}-{ramSpeed}\n  - Tier: {ramRef.Tier}\n  - Theoretical Bandwidth: {ramRef.BandwidthMBps:N0} MB/s\n\n[BATTERY] Health: {batteryHealth}%\n  - Good Threshold: >= {batteryRef.GoodThreshold}%\n  - Replacement Threshold: < {batteryRef.HealthyThreshold}%\n";
        }

        // Determine RAM upgrade capability
        var ramUpgradeInfo = IsVietnamese
            ? ramSlots switch
            {
                > 0 => $"SMBIOS nhận diện {ramSlots} khe RAM; chưa có giới hạn dung lượng tin cậy, cần kiểm tra service manual đúng model",
                _ => "Chưa xác định số khe hoặc khả năng nâng cấp RAM; không được kết luận RAM hàn"
            }
            : ramSlots switch
            {
                > 0 => $"SMBIOS reports {ramSlots} RAM slots; no reliable capacity limit, verify the exact-model service manual",
                _ => "RAM slot count and upgradeability are unknown; do not claim the memory is soldered"
            };

        var ramSpecification = new List<string> { $"{ramGB:F0}GB" };
        if (!string.IsNullOrWhiteSpace(ramType) &&
            !string.Equals(ramType, "Unknown", StringComparison.OrdinalIgnoreCase))
            ramSpecification.Add(ramType);
        if (ramSpeed > 0)
            ramSpecification.Add($"{ramSpeed} MT/s");
        var ramDisplay = string.Join(" ", ramSpecification);

        // Detect NPU (Neural Processing Unit) for Intel Core Ultra and Qualcomm
        var hasNpu = cpuName.ToLower().Contains("ultra") || 
                     cpuName.ToLower().Contains("snapdragon") ||
                     cpuName.ToLower().Contains("ryzen ai");
        var npuInfo = IsVietnamese 
            ? (hasNpu ? "Có NPU (AI accelerator)" : "Không có NPU")
            : (hasNpu ? "Has NPU (AI accelerator)" : "No NPU");
        
        var langInstruction = IsVietnamese 
            ? "Trả lời bằng tiếng Việt CÓ DẤU." 
            : "Reply in English. Translate all section headers and content to English.";
        
        var prompt = IsVietnamese ? $@"You are a laptop expert for Vietnamese used-laptop buyers. Analyze BASED ON BENCHMARK DATA below.

{refContext}

=== ACTUAL SPECS ===
- CPU: {cpuName} ({cpuCores} cores/{cpuThreads} threads @ {cpuClockGhz:F1}GHz) - {cpuTier}
- NPU: {npuInfo}
- RAM: {ramDisplay} | {ramUpgradeInfo}
- GPU: {gpuName}{(gpuVramGB > 0 ? $" ({gpuVramGB:F0}GB VRAM)" : " (integrated)")} - {gpuTier}
- Storage: {storageDetails}
- Battery: {batteryHealth}%

=== STRICT RULES ===
1. MUST give SPECIFIC numbers (FPS, render time, number of Chrome tabs...)
2. Base on benchmark: Single-Core {cpuSingleScore:N0}, Multi-Core {cpuMultiScore:N0}, GPU {gpuScore:N0}
3. Storage ""{storageDetails}"" - if has NVMe/SSD, do NOT say missing SSD
4. Battery {batteryHealth}% - if >= 80%, do NOT say weak battery  
5. RAM {ramGB:F0}GB - if >= 8GB, do NOT say insufficient RAM
6. If LIMITATIONS section has nothing real, write 'Không có' (None)

=== RESPONSE FORMAT (respond in Vietnamese) ===

[HIỆU NĂNG THỰC TẾ]

[CÔNG VIỆC PHÙ HỢP]

[ĐIỂM MẠNH]

[HẠN CHẾ]

[LỜI KHUYÊN]
{GetAntiHallucinationRules()}"
        : $@"You are a laptop assessment expert. Analyze BASED ON BENCHMARK DATA below. Reply in English.

{refContext}

=== ACTUAL SPECS ===
- CPU: {cpuName} ({cpuCores} cores/{cpuThreads} threads @ {cpuClockGhz:F1}GHz) - {cpuTier}
- NPU: {npuInfo}
- RAM: {ramDisplay} | {ramUpgradeInfo}
- GPU: {gpuName}{(gpuVramGB > 0 ? $" ({gpuVramGB:F0}GB VRAM)" : " (integrated)")} - {gpuTier}
- Storage: {storageDetails}
- Battery: {batteryHealth}%

=== MANDATORY RULES ===
1. MUST provide SPECIFIC numbers (FPS, render time, Chrome tabs...)
2. MUST base on benchmark scores: Single-Core {cpuSingleScore:N0}, Multi-Core {cpuMultiScore:N0}, GPU {gpuScore:N0}
3. Storage ""{storageDetails}"" - if NVMe/SSD then do NOT say missing SSD
4. Battery {batteryHealth}% - if >= 80% do NOT say weak battery
5. RAM {ramGB:F0}GB - if >= 16GB do NOT say insufficient RAM

=== RESPONSE FORMAT ===

[OVERALL ASSESSMENT]
X/10 - 1-2 sentence summary of capabilities

[REAL-WORLD PERFORMANCE]
Office, Programming, Graphics, AI/ML, Gaming - provide specific numbers

[STRENGTHS]
List 4-5 SPECIFIC strengths with metrics

[LIMITATIONS]
ONLY list actual limitations based on data

[RECOMMENDATIONS]
BEST suited for whom, NOT recommended if needs what
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "Overall");
    }

    /// <summary>
    /// Analyze Benchmark results and provide expert advice
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeBenchmarkAsync(
        string cpuName, int singleCoreScore, int multiCoreScore,
        string gpuName, int gpuScore,
        double memReadSpeed, double memWriteSpeed, double memLatency,
        double maxTemp)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        cpuName = SanitizeField(cpuName);
        gpuName = SanitizeField(gpuName);

        // Lấy reference data
        var refContext = "";
        if (_refDb != null)
        {
            var cpuRef = _refDb.GetCpuReference(cpuName);
            var gpuRef = _refDb.GetGpuReference(gpuName);
            var tempAssess = _refDb.AssessTemperature(maxTemp, maxTemp * 0.9, 45, true, cpuName, gpuName);

            if (cpuRef != null)
            {
                var cpuPerf = singleCoreScore > 0 ? (singleCoreScore / (double)cpuRef.SingleCoreScore * 100) : 0;
                // Sanity check: same 10–200% comparability band as AssessCpu/
                // AssessGpu — outside it the internal benchmark and the Geekbench
                // 6 reference are different kinds of test.
                var isCpuComparable = cpuPerf >= 10 && cpuPerf <= 200;
                var cpuPerfNote = !isCpuComparable
                    ? " (khác loại benchmark hoặc điều kiện test khác)"
                    : "";
                refContext += $@"
CPU REFERENCE (Geekbench 6 / NotebookCheck):
- Tên chuẩn: {cpuRef.Name}
- Điểm Single-Core kỳ vọng: {cpuRef.SingleCoreScore:N0}
- Điểm Multi-Core kỳ vọng: {cpuRef.MultiCoreScore:N0}
- Hiệu năng Single: {(isCpuComparable ? $"{Math.Clamp(cpuPerf, 10, 200):F0}%" : "KHÔNG THỂ SO SÁNH - loại benchmark khác nhau")}{cpuPerfNote}
- Phân khúc: {cpuRef.Tier}
";
            }
            if (gpuRef != null)
            {
                var gpuPerf = gpuScore > 0 ? (gpuScore / (double)gpuRef.ExpectedScore * 100) : 0;
                // Sanity check: if percentage is unrealistic (>200% or <10%), likely different benchmark types
                var gpuPerfNote = gpuPerf > 200 || gpuPerf < 10 
                    ? $" (CẢNH BÁO: Điểm thực tế {gpuScore:N0} khác loại với reference {gpuRef.ExpectedScore:N0} - có thể benchmark khác)"
                    : "";
                var displayPerf = Math.Clamp(gpuPerf, 10, 200);
                // If percentage is way off, the internal benchmark cannot be compared with 3DMark
                var isComparable = gpuPerf >= 10 && gpuPerf <= 200;
                refContext += $@"
GPU REFERENCE (3DMark Time Spy):
- Tên chuẩn: {gpuRef.Name}
- Điểm 3DMark kỳ vọng: {gpuRef.ExpectedScore:N0}
- Điểm benchmark thực tế: {gpuScore:N0} (benchmark nội bộ, KHÔNG phải 3DMark)
- So sánh: {(isComparable ? $"{displayPerf:F0}% so với 3DMark" : "KHÔNG THỂ SO SÁNH - loại benchmark khác nhau")}
- Phân khúc (từ reference): {gpuRef.Tier}
";
            }
            refContext += $@"
NHIỆT ĐỘ REFERENCE (Intel ARK / AMD Specs):
- Đánh giá CPU: {tempAssess.CpuRating}
- Ngưỡng cảnh báo: {tempAssess.CpuReference?.WarningC}°C
";
        }

        var prompt = IsVietnamese ? $@"Analyze benchmark results for Vietnamese used-laptop buyers.
Compare actual performance with popular office/gaming laptops.

ACTUAL BENCHMARK RESULTS:
- CPU: {cpuName}
  + Single-core: {singleCoreScore} pts
  + Multi-core: {multiCoreScore} pts
- GPU: {gpuName}
  + SIMD Score: {gpuScore} (relative performance - higher = better)
- RAM:
  + Read: {memReadSpeed:F0} MB/s
  + Write: {memWriteSpeed:F0} MB/s
  + Latency: {memLatency:F1} ns
- Max Temperature: {maxTemp:F0}°C
{refContext}

IMPORTANT RAM EVALUATION RULE (MUST FOLLOW):
- If RAM Read speed above 10000 MB/s = DDR5 excellent, MUST say 'dư dả cho mọi tác vụ'
- If RAM Read speed 8000-10000 MB/s = DDR5/DDR4 good, evaluate as 'hiệu năng cao, đáp ứng tốt'
- If RAM Read speed 4000-8000 MB/s = DDR4 standard, evaluate as 'đủ dùng tốt'
- NEVER suggest RAM upgrade for read speed above 8000 MB/s

Respond in Vietnamese using ONLY these section headers (no extra text after headers):

[PHÂN TÍCH HIỆU NĂNG]

[CPU]

[GPU]

[RAM]

[NHIỆT ĐỘ]

[CÔNG VIỆC PHÙ HỢP]

[HẠN CHẾ]

[LỜI KHUYÊN]
Give 1-2 PRACTICAL tips based on benchmark results. Examples:
- 'RAM có latency thấp, phù hợp cho gaming và đa nhiệm'
- 'CPU mạnh single-core, tốt cho các app đơn luồng như Office, browser'
- 'Nhiệt độ ổn định, có thể dùng lâu dài không lo quá nhiệt'
DO NOT say 'use different laptop' or 'upgrade to...' - focus on what THIS laptop does well.
{GetAntiHallucinationRules()}"
        : $@"Analyze this laptop benchmark results for used laptop buyers. Reply in English.
Compare actual performance with popular office/gaming laptops.

ACTUAL BENCHMARK RESULTS:
- CPU: {cpuName}
  + Single-core: {singleCoreScore} pts
  + Multi-core: {multiCoreScore} pts
- GPU: {gpuName}
  + Score: {gpuScore} pts
- RAM:
  + Read: {memReadSpeed:F0} MB/s
  + Write: {memWriteSpeed:F0} MB/s
  + Latency: {memLatency:F1} ns
- Max Temperature: {maxTemp:F0}°C
{refContext}
Evaluate using this format ({GetFormatNote()}):

[PERFORMANCE ANALYSIS]
X/10 - Overall actual performance vs expected.

[CPU]
Processing power assessment, meeting expectations?

[GPU]
Graphics capability assessment, playable games.

[RAM]
RAM speed assessment

[TEMPERATURE]
Cooling good? Any throttling?

[SUITABLE WORKLOADS]
Best suited work recommendations.

[LIMITATIONS & WARNINGS]
Bottleneck or issues if any.

[USAGE RECOMMENDATIONS]
Recommended usage based on actual performance, suitable for whom, not recommended if needs what.
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "Benchmark");
    }

    /// <summary>
    /// Analyze Temperature monitoring results
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeTemperatureAsync(
        double cpuTemp, double gpuTemp, double ssdTemp,
        double cpuUsage, double ramUsage,
        bool isStressTest, string duration)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        duration = SanitizeField(duration, 40);

        // Lấy reference data
        var refContext = "";
        if (_refDb != null)
        {
            var tempAssess = _refDb.AssessTemperature(cpuTemp, gpuTemp, ssdTemp, isStressTest);
            refContext = $@"
REFERENCE DATA (from Intel ARK / AMD Specs / NVIDIA Specs):

[CPU]
- Idle Temp: {tempAssess.CpuReference?.IdleC}°C
- Normal Temp: {tempAssess.CpuReference?.NormalC}°C
- Warning Threshold: {tempAssess.CpuReference?.WarningC}°C
- Max Temp: {tempAssess.CpuReference?.MaxC}°C
- Current Rating: {tempAssess.CpuRating}

[GPU]
- Idle Temp: {tempAssess.GpuReference?.IdleC}°C
- Normal Temp: {tempAssess.GpuReference?.NormalC}°C
- Warning Threshold: {tempAssess.GpuReference?.WarningC}°C
- Max Temp: {tempAssess.GpuReference?.MaxC}°C
- Current Rating: {tempAssess.GpuRating}

[SSD]
- Idle Temp: {tempAssess.SsdReference?.IdleC}°C
- Normal Temp: {tempAssess.SsdReference?.NormalC}°C
- Warning Threshold: {tempAssess.SsdReference?.WarningC}°C
- Max Temp: {tempAssess.SsdReference?.MaxC}°C
- Current Rating: {tempAssess.SsdRating}

Source: {tempAssess.Source}
";
        }

        var testType = isStressTest ? (IsVietnamese ? "Stress Test" : "Stress Test") : (IsVietnamese ? "Idle/Normal" : "Idle/Normal");
        var prompt = IsVietnamese ? $@"Analyze laptop temperature for used-laptop buyers.

TEMPERATURE RESULTS ({testType}, duration: {duration}):
- CPU: {cpuTemp:F0}°C (Usage: {cpuUsage:F0}%)
- GPU: {gpuTemp:F0}°C
- SSD: {ssdTemp:F0}°C
- RAM Usage: {ramUsage:F0}%
{refContext}

⚠️ STRICT SCOPE RULES FOR THIS PAGE:
- This is the TEMPERATURE MONITORING page - ONLY discuss thermal/cooling topics
- Do NOT suggest upgrading RAM, CPU, or other hardware
- Do NOT mention general laptop performance or use cases
- ONLY advise on: thermal paste, cleaning fans, cooling pads, ventilation, temperature thresholds

Evaluate (use Vietnamese section headers):

[TÌNH TRẠNG NHIỆT]
Bình thường/Nóng/Nguy hiểm - based on reference data

[CPU - {cpuTemp:F0}°C]
Assessment vs standard thresholds

[GPU - {gpuTemp:F0}°C]
GPU thermal assessment

[SSD - {ssdTemp:F0}°C]
SSD thermal assessment

[HỆ THỐNG TẢN NHIỆT]
Need cleaning/thermal paste replacement?

[HẠN CHẾ]
Thermal issues only, or 'Không có' if temps are good

[LỜI KHUYÊN]
ONLY thermal/cooling advice: cleaning fans, thermal paste, cooling pad, ventilation tips
Do NOT suggest RAM/CPU upgrades here
{GetAntiHallucinationRules()}"
        : $@"Analyze this laptop's temperature for used laptop buyers.
Reply in English.

TEMPERATURE RESULTS ({testType}, duration: {duration}):
- CPU: {cpuTemp:F0}°C (Usage: {cpuUsage:F0}%)
- GPU: {gpuTemp:F0}°C
- SSD: {ssdTemp:F0}°C
- RAM Usage: {ramUsage:F0}%
{refContext}

⚠️ STRICT SCOPE RULES FOR THIS PAGE:
- This is the TEMPERATURE MONITORING page - ONLY discuss thermal/cooling topics
- Do NOT suggest upgrading RAM, CPU, or other hardware
- Do NOT mention general laptop performance or use cases
- ONLY advise on: thermal paste, cleaning fans, cooling pads, ventilation, temperature thresholds

Evaluate using this format ({GetFormatNote()}):

[THERMAL STATUS]
Good/Normal/Hot/Dangerous - based on reference data

[CPU - {cpuTemp:F0}°C]
Assessment vs standard thresholds

[GPU - {gpuTemp:F0}°C]
GPU thermal assessment

[SSD - {ssdTemp:F0}°C]
SSD thermal assessment

[COOLING SYSTEM]
Need cleaning/thermal paste replacement?

[WARNINGS]
Thermal issues only, or 'None' if temps are good

[RECOMMENDATIONS]
ONLY thermal/cooling advice: cleaning fans, thermal paste, cooling pad, ventilation tips
Do NOT suggest RAM/CPU upgrades here
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "Temperature");
    }

    /// <summary>
    /// Analyze Game Compatibility results and provide expert advice
    /// </summary>
    public async Task<AIAnalysisResult> AnalyzeGameCompatibilityAsync(
        string cpuName, int cpuScore, string gpuName, int gpuScore, int ramGB,
        int playableCount, int totalGames, List<string> topPlayableGames, List<string> notPlayableGames)
    {
        if (!_config.IsConfigured)
            return AIAnalysisResult.NotConfigured();

        cpuName = SanitizeField(cpuName);
        gpuName = SanitizeField(gpuName);
        topPlayableGames = topPlayableGames?.Select(g => SanitizeField(g, 60)).ToList() ?? new List<string>();
        notPlayableGames = notPlayableGames?.Select(g => SanitizeField(g, 60)).ToList() ?? new List<string>();

        // Lấy reference data
        var refContext = "";
        if (_refDb != null)
        {
            var cpuRef = _refDb.GetCpuReference(cpuName);
            var gpuRef = _refDb.GetGpuReference(gpuName);
            
            if (cpuRef != null)
            {
                refContext += $@"
CPU REFERENCE:
- Tên: {cpuRef.Name}
- Phân khúc: {cpuRef.Tier}
- Điểm Geekbench: {cpuRef.MultiCoreScore:N0}
";
            }
            if (gpuRef != null)
            {
                refContext += $@"
GPU REFERENCE:
- Tên: {gpuRef.Name}
- Phân khúc: {gpuRef.Tier}
- Điểm 3DMark: {gpuRef.ExpectedScore:N0}
- VRAM: {(gpuRef.VramGB > 0 ? $"{gpuRef.VramGB}GB" : "Tích hợp")}
";
            }
        }

        var playableList = topPlayableGames.Count > 0 ? string.Join(", ", topPlayableGames.Take(10)) : (IsVietnamese ? "Không có" : "None");
        var notPlayableList = notPlayableGames.Count > 0 ? string.Join(", ", notPlayableGames.Take(5)) : (IsVietnamese ? "Không có" : "None");

        var prompt = IsVietnamese ? $@"Analyze laptop gaming capability for Vietnamese used-laptop buyers. Reply concisely.

SPECS:
- CPU: {cpuName} (estimated score: {cpuScore:N0})
- GPU: {gpuName} (estimated score: {gpuScore:N0})
- RAM: {ramGB} GB
{refContext}
EVALUATION RESULTS:
- Playable: {playableCount}/{totalGames} popular games in Vietnam
- Top playable: {playableList}
- Not playable: {notPlayableList}

⚠️ MANDATORY RULES:
- RAM ≥16GB: Do NOT say 'limited', 'needs upgrade'. 16GB RAM is PLENTY for gaming.
- RAM 8GB: Sufficient for light games, may upgrade for heavy games
- RAM <8GB: Should upgrade RAM
- Only suggest upgrades that are ACTUALLY needed

Evaluate using this format (use Vietnamese section headers):

[ĐÁNH GIÁ TỔNG QUAN]
Gaming tier: Không chơi game / Giải trí nhẹ / Phổ thông / Trung cấp / Cao cấp

[GAME PHÙ HỢP]
Suitable game genres, recommended settings

[GAME KHÔNG PHÙ HỢP]
Genres to avoid, reasons

[LƯU Ý KHI CHƠI GAME]
Performance optimization tips: reduce graphics, close background apps, etc.

[LỜI KHUYÊN]
Advice for buyers wanting this laptop for gaming
{GetAntiHallucinationRules()}"
        : $@"Analyze this laptop's gaming capability. Reply concisely in English.

SPECS:
- CPU: {cpuName} (estimated score: {cpuScore:N0})
- GPU: {gpuName} (estimated score: {gpuScore:N0})
- RAM: {ramGB} GB
{refContext}
EVALUATION RESULTS:
- Playable: {playableCount}/{totalGames} popular games
- Top playable: {playableList}
- Not playable: {notPlayableList}

Evaluate using this format ({GetFormatNote()}):

[OVERALL ASSESSMENT]
Gaming tier? (Non-gaming / Casual / Entry / Mid / High-end Gaming)

[SUITABLE GAMES]
Best suited game genres, recommended settings

[UNSUITABLE GAMES]
Game genres to avoid, reasons

[UPGRADE SUGGESTIONS]
What upgrades improve gaming? (RAM, SSD, eGPU...)

[GAMING TIPS]
Performance optimization tips

[RECOMMENDATIONS]
Advice for those wanting this laptop for gaming
{GetAntiHallucinationRules()}";

        return await CallAIAsync(prompt, "GameCompatibility");
    }

}
