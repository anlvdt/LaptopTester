using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Views;
using Serilog;

namespace LaptopTesterPro.UI.ViewModels;

public partial class HardwareViewModel : ObservableObject
{
    private readonly IHardwareService _hardwareService;
    private readonly IExpertAdvisorService? _expertAdvisor;
    private readonly IAIAdvisorService? _aiAdvisor;
    private readonly ILocalizationService? _localization;
    private readonly IHardwareReferenceDatabase? _refDb;
    private readonly IUnifiedAdvisorService? _unifiedAdvisor;

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private HardwareReport? _report;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string _gpuName = "";

    [ObservableProperty]
    private string _gpuDriver = "---";

    // AI Advisor
    [ObservableProperty]
    private string _aiAdvice = "";

    [ObservableProperty]
    private bool _hasAiAdvice;

    [ObservableProperty]
    private string _aiProviderName = "";

    [ObservableProperty]
    private bool _isAiAnalyzing;

    // AI Sections for grid layout
    [ObservableProperty]
    private List<AiAdviceSection> _aiSections = new();

    public bool HasAiSections => AiSections?.Count > 0;

    partial void OnAiSectionsChanged(List<AiAdviceSection> value)
    {
        OnPropertyChanged(nameof(HasAiSections));
    }


    // VM Detection
    public bool IsVirtualMachine => VmDetectionService.IsVirtualMachine;
    public string VmWarningMessage => VmDetectionService.WarningMessage;

    // AI vs Expert Advice visibility
    public bool IsAiConfigured => _aiAdvisor?.IsConfigured ?? false;
    public bool ShowExpertAdvice => true; // Rule-based assessment — always show regardless of AI config

    // Expert Advisor Assessments
    [ObservableProperty]
    private CpuAssessment? _cpuAssessment;

    [ObservableProperty]
    private RamAssessment? _ramAssessment;

    [ObservableProperty]
    private GpuAssessment? _gpuAssessment;

    [ObservableProperty]
    private OverallAssessment? _overallAssessment;

    // Upgrade Info
    [ObservableProperty]
    private string _ramUpgradeInfo = "";

    [ObservableProperty]
    private string _ramUpgradeStatus = "unknown"; // upgradeable, limited, not-upgradeable

    [ObservableProperty]
    private string _storageUpgradeInfo = "";

    [ObservableProperty]
    private string _storageUpgradeStatus = "unknown";

    [ObservableProperty]
    private string _cpuUpgradeInfo = "";

    [ObservableProperty]
    private string _gpuUpgradeInfo = "";

    [ObservableProperty]
    private int _ramMaxCapacity;

    [ObservableProperty]
    private int _ramCurrentGB;

    [ObservableProperty]
    private int _ramSlotsUsed;

    [ObservableProperty]
    private int _ramSlotsTotal;

    [ObservableProperty]
    private string _ramModuleSummary = "";

    [ObservableProperty]
    private string _ramSpecificationSummary = "";

    // Reference Database Info
    [ObservableProperty]
    private string _cpuReferenceInfo = "";

    [ObservableProperty]
    private string _gpuReferenceInfo = "";

    [ObservableProperty]
    private string _ramReferenceInfo = "";

    [ObservableProperty]
    private string _referenceSource = "";

    [ObservableProperty]
    private bool _hasReferenceData;

    [ObservableProperty]
    private string _valuationInfo = "";

    [ObservableProperty]
    private bool _hasValuation;

    [ObservableProperty]
    private bool _hasBottleneck;

    [ObservableProperty]
    private string _bottleneckWarning = "";
    
    [ObservableProperty]
    private string _bottleneckAnalysis = "";

    [ObservableProperty]
    private List<UnifiedUpgradeRecommendation> _upgradeRecommendations = new();

    [ObservableProperty]
    private bool _hasUpgradeRecommendations;

    // Storage Summary Properties
    [ObservableProperty]
    private int _totalStorageGB;

    [ObservableProperty]
    private int _storageCount;

    [ObservableProperty]
    private string _storageTypes = "";
    
    // Danh sách ổ trong và ổ ngoài (để hiển thị riêng trong View)
    [ObservableProperty]
    private List<StorageDisplayItem> _internalStorages = new();
    
    [ObservableProperty]
    private List<StorageDisplayItem> _externalStorages = new();
    
    [ObservableProperty]
    private bool _hasExternalStorages;

    // Lid / Hinge sensor detection
    [ObservableProperty]
    private string _lidSensorStatus = "";

    [ObservableProperty]
    private bool _hasLidSensor;

    [ObservableProperty]
    private bool _isConvertible;

    [ObservableProperty]
    private string _lidSensorWarning = "";

    public HardwareViewModel(IHardwareService hardwareService, IExpertAdvisorService? expertAdvisor = null, 
        IAIAdvisorService? aiAdvisor = null, ILocalizationService? localization = null,
        IHardwareReferenceDatabase? refDb = null, IUnifiedAdvisorService? unifiedAdvisor = null)
    {
        _hardwareService = hardwareService;
        _expertAdvisor = expertAdvisor;
        _aiAdvisor = aiAdvisor;
        _localization = localization;
        _refDb = refDb;
        _unifiedAdvisor = unifiedAdvisor;
        
        // Initialize with localized strings
        GpuName = L("hardware.notScanned");
        RamUpgradeInfo = L("hardware.analyzing");
        StorageUpgradeInfo = L("hardware.analyzing");
        CpuUpgradeInfo = L("hardware.cpuNotUpgradeable");
        GpuUpgradeInfo = L("hardware.gpuNotUpgradeable");
        AiProviderName = _aiAdvisor?.ProviderName ?? "";
    }

    [RelayCommand]
    private async Task ScanHardwareAsync()
    {
        if (IsLoading) return;
        
        try
        {
            IsLoading = true;
            ErrorMessage = null;
            AiAdvice = "";
            HasAiAdvice = false;
            
            Report = await _hardwareService.GetFullReportAsync();

            if (Report != null)
            {
                RamSpecificationSummary = BuildRamSpecificationSummary(Report.Ram);
                RamModuleSummary = BuildRamModuleSummary(Report.Ram);
                // Update GPU info
                var gpu = Report.Gpus?.FirstOrDefault();
                if (gpu != null)
                {
                    GpuName = gpu.Name;
                    GpuDriver = gpu.DriverVersion;
                }

                // Update Storage Summary - Phân biệt ổ trong vs ổ ngoài
                var storages = Report.Storages?.ToList() ?? new();
                
                // Phân loại ổ cứng và tạo display items
                InternalStorages = storages
                    .Where(s => IsInternalDrive(s))
                    .Select(s => CreateStorageDisplayItem(s, true))
                    .ToList();
                    
                ExternalStorages = storages
                    .Where(s => !IsInternalDrive(s))
                    .Select(s => CreateStorageDisplayItem(s, false))
                    .ToList();
                
                HasExternalStorages = ExternalStorages.Any();
                
                // Card tổng hợp chỉ hiển thị ổ trong - dùng dung lượng marketing
                StorageCount = InternalStorages.Count;
                var totalActualGB = InternalStorages.Sum(s => s.CapacityBytes) / (1024.0 * 1024 * 1024);
                TotalStorageGB = RoundToMarketingSize(totalActualGB);
                
                // Tạo danh sách chi tiết ổ trong: "NVMe 512GB, SATA SSD 1TB"
                var internalDetails = InternalStorages.Select(s => $"{s.Type} {s.SizeText}");
                StorageTypes = string.Join(", ", internalDetails);

                // Analyze upgrade possibilities
                AnalyzeUpgradePossibilities();

                // Generate Expert Assessments (rule-based)
                GenerateExpertAssessments();
                
                // Generate Reference Data
                GenerateReferenceData();

                // Generate Bottleneck Analysis (runs for ALL users)
                GenerateBottleneckAnalysis();

                // Generate Valuation (PRO feature)
                GenerateValuation();
                
                // Update TestResultsStore
                var ramCapacityGb = (Report.Ram?.TotalCapacity ?? 0) / (1024.0 * 1024 * 1024);
                TestResultsStore.Instance.UpdateResult(TestNames.Hardware, TestStatus.Passed,
                    $"{Report.Cpu?.Name ?? "Unknown CPU"} | {ramCapacityGb:F0}GB RAM");
                
                // Get AI Advice (async, don't block)
                _ = GetAiAdviceAsync();
                
                // Detect lid sensor
                var lidInfo = ExpertAdvisorService.DetectLidSensor();
                HasLidSensor = lidInfo.HasLidSensor;
                IsConvertible = lidInfo.IsConvertible;
                LidSensorWarning = lidInfo.Warning ?? "";
                LidSensorStatus = IsConvertible 
                    ? L("hardware.convertible") + (lidInfo.HasAccelerometer ? L("hardware.accelerometerOk") : "") 
                    : lidInfo.HasLidSensor 
                        ? L("hardware.lidSensorPresent") 
                        : L("hardware.noLidSensor");
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = string.Format(L("hardware.scanError"), ex.Message);
            TestResultsStore.Instance.UpdateResult(TestNames.Hardware, TestStatus.Failed, ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }
    
    /// <summary>
    /// Kiểm tra xem ổ cứng có phải là ổ trong (internal) hay không
    /// </summary>
    private static bool IsInternalDrive(StorageInfo storage)
    {
        var interfaceType = storage.InterfaceType?.ToLower() ?? "";
        var model = storage.Model?.ToLower() ?? "";
        var mediaType = storage.MediaType?.ToLower() ?? "";
        
        // USB drives are external
        if (interfaceType.Contains("usb") || model.Contains("usb"))
            return false;
        
        // SD Card / Memory Card are external
        if (model.Contains("sd card") || model.Contains("sdcard") || 
            model.Contains("memory card") || model.Contains("card reader"))
            return false;
        
        // External hard disk
        if (mediaType.Contains("external") || model.Contains("external"))
            return false;
        
        // Removable media
        if (mediaType.Contains("removable"))
            return false;
        
        // NVMe, SATA are internal
        return true;
    }
    
    /// <summary>
    /// Tạo StorageDisplayItem từ StorageInfo
    /// </summary>
    private StorageDisplayItem CreateStorageDisplayItem(StorageInfo storage, bool isInternal)
    {
        var sizeGB = storage.Capacity / (1024.0 * 1024 * 1024);
        var marketingSize = RoundToMarketingSize(sizeGB);
        var sizeText = marketingSize >= 1000 ? $"{marketingSize/1000:F1} TB" : $"{marketingSize} GB";
        
        // Dùng InterfaceType đã được detect đúng từ HardwareService
        var type = storage.InterfaceType ?? "Disk";
        
        var detailParts = new List<string> { type };
        if (!string.IsNullOrWhiteSpace(storage.FirmwareRevision) && storage.FirmwareRevision != "Unknown")
            detailParts.Add($"FW {storage.FirmwareRevision}");
        if (!string.IsNullOrWhiteSpace(storage.PhysicalLocation) && storage.PhysicalLocation != "Unknown")
            detailParts.Add(storage.PhysicalLocation);

        return new StorageDisplayItem
        {
            Model = storage.Model ?? "Unknown",
            Type = type,
            SizeText = sizeText,
            Details = string.Join(" • ", detailParts),
            CapacityBytes = storage.Capacity,
            IsInternal = isInternal
        };
    }

    private static string BuildRamModuleSummary(RamInfo? ram)
    {
        if (ram is null) return "";
        var moduleParts = ram.Modules
            .Where(module => module.Capacity > 0)
            .Select(module =>
            {
                var capacityGb = module.Capacity / 1024 / 1024 / 1024;
                var model = module.PartNumber == "Unknown" ? module.Manufacturer : module.PartNumber;
                var bus = module.ConfiguredSpeed > 0 ? module.ConfiguredSpeed : module.Speed;
                var specifications = new List<string> { $"{capacityGb} GB" };
                if (!string.IsNullOrWhiteSpace(module.MemoryType) && module.MemoryType != "Unknown")
                    specifications.Add(module.MemoryType);
                if (bus > 0)
                    specifications.Add($"{bus} MT/s");
                return $"{model} • {string.Join(" • ", specifications)}";
            });
        return string.Join(" | ", moduleParts);
    }

    private static string BuildRamSpecificationSummary(RamInfo? ram)
    {
        if (ram is null) return "";
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(ram.MemoryType) && ram.MemoryType != "Unknown")
            parts.Add(ram.MemoryType);
        if (ram.Speed > 0)
            parts.Add($"{ram.Speed} MT/s");
        if (!string.IsNullOrWhiteSpace(ram.Manufacturer) && ram.Manufacturer != "Unknown")
            parts.Add(ram.Manufacturer);
        return string.Join(" • ", parts);
    }
    
    /// <summary>
    /// Làm tròn dung lượng thực lên dung lượng marketing chuẩn
    /// VD: 477GB -> 512GB, 931GB -> 1TB, 238GB -> 256GB
    /// </summary>
    private static int RoundToMarketingSize(double actualGB)
    {
        // Các mốc dung lượng marketing phổ biến (GB)
        int[] marketingSizes = { 32, 64, 128, 256, 512, 1000, 2000, 4000, 8000 };
        
        // Tìm mốc gần nhất (lớn hơn hoặc bằng)
        foreach (var size in marketingSizes)
        {
            // Cho phép sai số ~10% (do cách tính 1GB = 1000MB vs 1024MB)
            if (actualGB <= size * 1.05)
                return size;
        }
        
        // Nếu lớn hơn tất cả, làm tròn lên TB gần nhất
        return (int)(Math.Ceiling(actualGB / 1000) * 1000);
    }


    private async Task GetAiAdviceAsync()
    {
        if (_aiAdvisor == null || !_aiAdvisor.IsConfigured || Report == null) return;

        try
        {
            IsAiAnalyzing = true;
            AiAdvice = L("hardware.aiAnalyzing");

            // CPU details
            var cpuName = Report.Cpu?.Name ?? "Unknown";
            var cpuCores = Report.Cpu?.Cores ?? 0;
            var cpuThreads = Report.Cpu?.Threads ?? 0;
            var cpuClockGhz = (Report.Cpu?.MaxClockSpeed ?? 0) / 1000.0;
            
            // RAM details
            var ramGB = (Report.Ram?.TotalCapacity ?? 0) / 1024.0 / 1024.0 / 1024.0;
            var ramSpeed = Report.Ram?.Speed ?? 0;
            var ramSlots = Report.Ram?.SlotCount ?? -1;
            var ramType = ramSpeed >= 4800 ? "DDR5" : "DDR4";
            
            // GPU details
            var gpu = Report.Gpus?.FirstOrDefault();
            var gpuName = gpu?.Name ?? "Integrated";
            var gpuVramGB = (gpu?.VideoMemory ?? 0) / 1024.0 / 1024.0 / 1024.0;
            
            // Storage details - list all drives
            var storageDetails = BuildStorageDetails();
            
            // Use actual battery health if available, otherwise default to 100
            var batteryHealth = (int)(Report.Battery?.HealthPercent ?? 100);
            
            // Get actual display resolution
            var displayRes = GetActualDisplayResolution();

            var result = await _aiAdvisor.AnalyzeOverallAsync(
                cpuName, cpuCores, cpuThreads, cpuClockGhz,
                ramGB, ramSpeed, ramSlots, ramType,
                gpuName, gpuVramGB,
                storageDetails, batteryHealth, displayRes);

            if (result.Success)
            {
                AiAdvice = result.RawResponse;
                AiSections = ParseAiSections(result.RawResponse);
                HasAiAdvice = true;
            }
            else
            {
                AiAdvice = $"[!] {result.ErrorMessage}";
                HasAiAdvice = false;
            }
        }
        catch (Exception ex)
        {
            AiAdvice = $"[!] {L("hardware.aiError")}: {ex.Message}";
            HasAiAdvice = false;
        }
        finally
        {
            IsAiAnalyzing = false;
        }
    }
    
    private string BuildStorageDetails()
    {
        if (Report?.Storages == null || Report.Storages.Count == 0)
            return "Unknown";
        
        // Chỉ lấy ổ trong cho AI prompt
        var internalDrives = Report.Storages.Where(s => IsInternalDrive(s)).ToList();
        
        if (internalDrives.Count == 0)
            return L("hardware.noInternalDrive");
            
        var details = new List<string>();
        foreach (var storage in internalDrives)
        {
            var capacityGB = storage.Capacity / 1024.0 / 1024.0 / 1024.0;
            var type = GetStorageTypeShort(storage.InterfaceType, storage.MediaType, storage.Model);
            details.Add($"{type} {capacityGB:F0}GB");
        }
        return string.Join(" + ", details);
    }

    [RelayCommand]
    private async Task RefreshAiAdviceAsync()
    {
        await GetAiAdviceAsync();
    }

    /// <summary>
    /// Get actual display resolution from system
    /// </summary>
    private static string GetActualDisplayResolution()
    {
        try
        {
            var width = (int)System.Windows.SystemParameters.PrimaryScreenWidth;
            var height = (int)System.Windows.SystemParameters.PrimaryScreenHeight;
            return $"{width}x{height}";
        }
        catch
        {
            return "1920x1080";
        }
    }

    private List<AiAdviceSection> ParseAiSections(string rawResponse)
    {
        var sections = new List<AiAdviceSection>();
        if (string.IsNullOrWhiteSpace(rawResponse)) return sections;

        // Define section patterns with their icons and colors (using Segoe MDL2 Assets)
        // Support multiple formats: [SECTION], ★ SECTION, **SECTION**, SECTION:
        var sectionPatterns = new Dictionary<string, (string Icon, string Title, string Color)>
        {
            // Format: [SECTION] hoặc ★ SECTION
            { "NHẬN XÉT TỔNG THỂ", ("\uE735", "NHẬN XÉT TỔNG THỂ", "Warning") },
            { "NHAN XET TONG THE", ("\uE735", "NHẬN XÉT TỔNG THỂ", "Warning") },
            { "HIỆU NĂNG THỰC TẾ", ("\uE9D9", "HIỆU NĂNG THỰC TẾ", "Info") },
            { "HIEU NANG THUC TE", ("\uE9D9", "HIỆU NĂNG THỰC TẾ", "Info") },
            { "MỤC ĐÍCH SỬ DỤNG", ("\uE821", "MỤC ĐÍCH SỬ DỤNG", "Info") },
            { "MUC DICH SU DUNG", ("\uE821", "MỤC ĐÍCH SỬ DỤNG", "Info") },
            { "ƯU ĐIỂM CHI TIẾT", ("\uE73E", "ƯU ĐIỂM CHI TIẾT", "Success") },
            { "UU DIEM CHI TIET", ("\uE73E", "ƯU ĐIỂM CHI TIẾT", "Success") },
            { "ƯU ĐIỂM", ("\uE73E", "ƯU ĐIỂM", "Success") },
            { "UU DIEM", ("\uE73E", "ƯU ĐIỂM", "Success") },
            { "HẠN CHẾ & LƯU Ý", ("\uE7BA", "HẠN CHẾ & LƯU Ý", "Warning") },
            { "HAN CHE & LUU Y", ("\uE7BA", "HẠN CHẾ & LƯU Ý", "Warning") },
            { "HẠN CHẾ", ("\uE7BA", "HẠN CHẾ", "Warning") },
            { "HAN CHE", ("\uE7BA", "HẠN CHẾ", "Warning") },
            { "CHI PHÍ ƯỚC TÍNH", ("\uE8C7", "CHI PHÍ ƯỚC TÍNH", "Info") },
            { "CHI PHI UOC TINH", ("\uE8C7", "CHI PHÍ ƯỚC TÍNH", "Info") },
            { "GIÁ TRỊ ƯỚC TÍNH", ("\uE8C7", "GIÁ TRỊ ƯỚC TÍNH", "Info") },
            { "GIA TRI UOC TINH", ("\uE8C7", "GIÁ TRỊ ƯỚC TÍNH", "Info") },
            { "TƯ VẤN MUA SẮM", ("\uE7C1", "TƯ VẤN MUA SẮM", "Success") },
            { "TU VAN MUA SAM", ("\uE7C1", "TƯ VẤN MUA SẮM", "Success") },
            { "KHUYẾN NGHỊ MUA", ("\uE7C1", "KHUYẾN NGHỊ MUA", "Success") },
            { "KHUYEN NGHI MUA", ("\uE7C1", "KHUYẾN NGHỊ MUA", "Success") },
            { "GAMING", ("\uE7FC", "GAMING", "Info") },
            
            // Legacy Vietnamese patterns
            { "ĐIỂM TỔNG THỂ", ("\uE735", "ĐIỂM TỔNG THỂ", "Warning") },
            { "PHÙ HỢP CHO", ("\uE821", "PHÙ HỢP CHO", "Info") },
            { "ĐIỂM MẠNH", ("\uE73E", "ĐIỂM MẠNH", "Success") },
            { "LƯU Ý", ("\uE7BA", "LƯU Ý", "Warning") },
            { "GIÁ HỢP LÝ", ("\uE8C7", "GIÁ HỢP LÝ", "Info") },
            { "KẾT LUẬN", ("\uE7C1", "KẾT LUẬN", "Success") },
            
            // English patterns
            { "OVERALL ASSESSMENT", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
            { "REAL-WORLD PERFORMANCE", ("\uE9D9", "REAL-WORLD PERFORMANCE", "Info") },
            { "USE CASES", ("\uE821", "USE CASES", "Info") },
            { "SUITABLE FOR", ("\uE821", "SUITABLE FOR", "Info") },
            { "STRENGTHS", ("\uE73E", "STRENGTHS", "Success") },
            { "PROS", ("\uE73E", "PROS", "Success") },
            { "WEAKNESSES", ("\uE7BA", "WEAKNESSES", "Warning") },
            { "CONS", ("\uE7BA", "CONS", "Warning") },
            { "LIMITATIONS", ("\uE7BA", "LIMITATIONS", "Warning") },
            { "ESTIMATED VALUE", ("\uE8C7", "ESTIMATED VALUE", "Info") },
            { "PRICE RANGE", ("\uE8C7", "PRICE RANGE", "Info") },
            { "PURCHASE ADVICE", ("\uE7C1", "PURCHASE ADVICE", "Success") },
            { "RECOMMENDATION", ("\uE7C1", "RECOMMENDATION", "Success") },
            { "CONCLUSION", ("\uE7C1", "CONCLUSION", "Success") },
            { "VERDICT", ("\uE7C1", "VERDICT", "Success") },
        };

        var lines = rawResponse.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        AiAdviceSection? currentSection = null;
        var contentBuilder = new System.Text.StringBuilder();

        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmedLine)) continue;

            // Check if this line starts a new section
            // Remove common prefixes: [, ], ★, **, :
            var cleanHeader = trimmedLine.ToUpper()
                .Replace("[", "").Replace("]", "")
                .Replace("★", "").Replace("**", "")
                .Replace(":", "").Trim();
            
            bool isNewSection = false;
            foreach (var pattern in sectionPatterns)
            {
                if (cleanHeader.Contains(pattern.Key.ToUpper()))
                {
                    // Save previous section
                    if (currentSection != null)
                    {
                        currentSection.Content = contentBuilder.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(currentSection.Content))
                            sections.Add(currentSection);
                    }

                    currentSection = new AiAdviceSection
                    {
                        Icon = pattern.Value.Icon,
                        Title = pattern.Value.Title,
                        IconColor = pattern.Value.Color
                    };
                    contentBuilder.Clear();
                    isNewSection = true;
                    break;
                }
            }

            if (!isNewSection && currentSection != null)
            {
                // Clean up bullet points and dashes
                var cleanLine = trimmedLine.TrimStart('-', '*', '+', ' ');
                if (!string.IsNullOrWhiteSpace(cleanLine))
                    contentBuilder.AppendLine(cleanLine);
            }
        }

        // Add last section
        if (currentSection != null)
        {
            currentSection.Content = contentBuilder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(currentSection.Content))
                sections.Add(currentSection);
        }

        return sections;
    }

    private void AnalyzeUpgradePossibilities()
    {
        if (Report == null) return;

        // Analyze RAM upgrade
        AnalyzeRamUpgrade();

        // Analyze Storage upgrade
        AnalyzeStorageUpgrade();

        // Analyze CPU upgrade (usually not possible on laptops)
        AnalyzeCpuUpgrade();

        // Analyze GPU upgrade
        AnalyzeGpuUpgrade();
    }

    private void AnalyzeRamUpgrade()
    {
        if (Report?.Ram == null) return;

        var ram = Report.Ram;
        var cpuName = Report.Cpu?.Name?.ToLower() ?? "";
        var systemModel = Report.System?.Model?.ToLower() ?? "";
        var manufacturer = Report.System?.Manufacturer?.ToLower() ?? "";

        RamCurrentGB = (int)(ram.TotalCapacity / 1024 / 1024 / 1024);
        RamSlotsTotal = ram.SlotCount;
        RamSlotsUsed = ram.UsedSlotCount;
        RamMaxCapacity = ram.MaxCapacity > 0
            ? (int)Math.Min(int.MaxValue, ram.MaxCapacity / 1024 / 1024 / 1024)
            : 0;

        // Only claim soldered memory when a reliable platform/type signal exists.
        // A missing WMI slot count by itself means "unknown", not "soldered".
        var isSoldered = cpuName.Contains("apple") || cpuName.Contains("m1") || cpuName.Contains("m2") || cpuName.Contains("m3") ||
                         systemModel.Contains("macbook") ||
                         manufacturer.Contains("apple") ||
                         ram.MemoryType.StartsWith("LPDDR", StringComparison.OrdinalIgnoreCase) ||
                         (ram.Manufacturer?.ToLower().Contains("virtual") ?? false);

        if (isSoldered)
        {
            RamUpgradeStatus = "not-upgradeable";
            RamUpgradeInfo = L("hardware.ramSoldered");
            RamMaxCapacity = RamCurrentGB;
            RamSlotsTotal = 0;
            RamSlotsUsed = 0;
        }
        else if (ram.SlotCount > 0)
        {
            RamUpgradeStatus = ram.SlotCount > ram.UsedSlotCount ? "upgradeable" : "limited";
            var freeSlots = Math.Max(0, ram.SlotCount - RamSlotsUsed);
            RamUpgradeInfo = RamMaxCapacity > 0
                ? string.Format(L("hardware.ramDetectedDetails"), RamSlotsUsed, ram.SlotCount, RamMaxCapacity)
                : string.Format(L("hardware.ramDetectedUnknownMax"), RamSlotsUsed, ram.SlotCount);
            if (freeSlots > 0)
                RamUpgradeInfo += $" • {string.Format(L("hardware.ramFreeSlots"), freeSlots)}";
        }
        else
        {
            RamUpgradeStatus = "unknown";
            RamUpgradeInfo = L("hardware.ramSlotsUnknown");
        }
    }

    private void AnalyzeStorageUpgrade()
    {
        if (Report?.Storages == null || !Report.Storages.Any())
        {
            StorageUpgradeStatus = "unknown";
            StorageUpgradeInfo = L("hardware.storageNotFound");
            return;
        }

        // Filter out USB and SD Card drives for upgrade analysis
        var internalDrives = Report.Storages
            .Where(s => !s.InterfaceType.Contains("USB") && !s.InterfaceType.Contains("SD Card"))
            .ToList();
        
        if (!internalDrives.Any())
        {
            StorageUpgradeStatus = "unknown";
            StorageUpgradeInfo = L("hardware.checkManually");
            return;
        }

        var storage = internalDrives.First();
        var interfaceType = storage.InterfaceType ?? "";
        var detected = string.Join(", ", internalDrives.Select(drive =>
        {
            var capacityGb = drive.Capacity / 1024d / 1024d / 1024d;
            return $"{drive.Model} ({drive.InterfaceType}, {capacityGb:F0} GB)";
        }));

        if (interfaceType.Contains("NVMe"))
        {
            StorageUpgradeStatus = "upgradeable";
            StorageUpgradeInfo = string.Format(L("hardware.storageDetectedUpgradeable"), detected);
        }
        else if (interfaceType.Contains("SATA SSD"))
        {
            StorageUpgradeStatus = "upgradeable";
            StorageUpgradeInfo = string.Format(L("hardware.storageDetectedUpgradeable"), detected);
        }
        else if (interfaceType.Contains("SATA HDD"))
        {
            StorageUpgradeStatus = "upgradeable";
            StorageUpgradeInfo = string.Format(L("hardware.storageHddUpgrade"), detected);
        }
        else if (interfaceType.Contains("eMMC") || interfaceType.Contains("UFS"))
        {
            StorageUpgradeStatus = "not-upgradeable";
            StorageUpgradeInfo = L("hardware.emmcNotUpgradeable");
        }
        else
        {
            StorageUpgradeStatus = "unknown";
            StorageUpgradeInfo = string.Format(L("hardware.storageDetectedUnknown"), detected);
        }
    }

    /// <summary>
    /// Lấy tên ngắn gọn cho loại ổ cứng dựa trên InterfaceType, MediaType và Model
    /// </summary>
    private static string GetStorageTypeShort(string interfaceType, string mediaType, string? model = null)
    {
        var iface = interfaceType?.ToLower() ?? "";
        var media = mediaType?.ToLower() ?? "";
        var modelLower = model?.ToLower() ?? "";
        
        // 1. Ưu tiên check InterfaceType đã được detect từ HardwareService
        if (iface.Contains("nvme"))
            return "NVMe";
        if (iface.Contains("sata ssd"))
            return "SATA SSD";
        if (iface.Contains("sata hdd"))
            return "HDD";
        
        // 2. USB drives
        if (iface.Contains("usb") || modelLower.Contains("usb"))
            return "USB";
        
        // 3. SD Card
        if (modelLower.Contains("sd card") || modelLower.Contains("sdcard") || modelLower.Contains("memory card"))
            return "SD Card";
        
        // 4. NVMe từ model name
        if (modelLower.Contains("nvme") || modelLower.Contains("pcie"))
            return "NVMe";
        
        // 5. Common NVMe SSD brands/models
        if (modelLower.Contains("samsung 9") || modelLower.Contains("samsung 8") || 
            modelLower.Contains("samsung pm") || modelLower.Contains("samsung mz") ||
            modelLower.Contains("wd sn") || modelLower.Contains("wd_black") || modelLower.Contains("wd pc") ||
            modelLower.Contains("sk hynix") || modelLower.Contains("hynix pc") || modelLower.Contains("hynix bc") ||
            modelLower.Contains("intel ssd") || modelLower.Contains("micron") ||
            modelLower.Contains("kingston") && (modelLower.Contains("nv") || modelLower.Contains("kc")) ||
            modelLower.Contains("crucial p") || modelLower.Contains("sabrent") ||
            modelLower.Contains("adata") && modelLower.Contains("sx") ||
            modelLower.Contains("kioxia") || modelLower.Contains("liteon") ||
            modelLower.Contains("phison") || modelLower.Contains("silicon motion"))
            return "NVMe";
        
        // 6. SSD từ model (check trước HDD vì "Fixed hard disk media" có thể là SSD)
        if (modelLower.Contains("ssd") || modelLower.Contains("solid state"))
            return "SSD";
        
        // 7. SATA SSD brands
        if (modelLower.Contains("samsung 8") && modelLower.Contains("evo") ||
            modelLower.Contains("crucial mx") || modelLower.Contains("crucial bx") ||
            modelLower.Contains("wd blue") || modelLower.Contains("wd green") ||
            modelLower.Contains("sandisk") || modelLower.Contains("kingston a"))
            return "SATA SSD";
        
        // 8. HDD - chỉ khi model name rõ ràng là HDD
        if (modelLower.Contains("hdd") || 
            modelLower.Contains("seagate") || 
            modelLower.Contains("hitachi") || modelLower.Contains("hgst") ||
            (modelLower.Contains("toshiba") && modelLower.Contains("dt")) ||
            modelLower.Contains("wd10") || modelLower.Contains("wd20") || modelLower.Contains("wd40"))
            return "HDD";
        
        // 9. eMMC
        if (iface.Contains("emmc") || modelLower.Contains("emmc"))
            return "eMMC";
        
        // 10. Interface-based fallback
        if (iface.Contains("sata"))
            return "SATA";
        if (iface.Contains("scsi"))
            return "SSD"; // Modern SCSI thường là NVMe/SSD
        
        // 11. Fallback - không nói HDD nếu không chắc chắn
        return "Disk";
    }

    private void AnalyzeCpuUpgrade()
    {
        if (Report?.Cpu == null) return;

        var cpuName = Report.Cpu.Name?.ToLower() ?? "";
        
        // Most laptop CPUs are soldered — use suffix-based detection to avoid false positives
        // e.g. "i5-1340P" ends with P, "i7-1365U" ends with U
        var isLaptopCpu = cpuName.Contains("mobile") || cpuName.Contains("laptop") ||
            cpuName.Contains("apple") || cpuName.Contains("m1 ") || cpuName.Contains("m2 ") || cpuName.Contains("m3 ") ||
            cpuName.Contains("ryzen") || cpuName.Contains("core") || cpuName.Contains("ultra") ||
            // Check CPU suffix (U/H/P/HX/HS/HK are mobile suffixes)
            System.Text.RegularExpressions.Regex.IsMatch(cpuName, @"\d{3,5}[uhp]\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
            System.Text.RegularExpressions.Regex.IsMatch(cpuName, @"\d{3,5}(hx|hs|hk)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        
        if (isLaptopCpu)
        {
            CpuUpgradeInfo = L("hardware.cpuNotUpgradeable");
        }
        else
        {
            CpuUpgradeInfo = L("hardware.checkCpuSocket");
        }
    }

    private void AnalyzeGpuUpgrade()
    {
        if (Report?.Gpus == null || !Report.Gpus.Any()) return;

        var gpu = Report.Gpus.First();
        var gpuName = gpu.Name?.ToLower() ?? "";

        if (gpuName.Contains("intel") || gpuName.Contains("amd radeon graphics") || 
            gpuName.Contains("vega") || gpuName.Contains("iris"))
        {
            GpuUpgradeInfo = L("hardware.gpuIntegrated");
        }
        else if (gpuName.Contains("nvidia") || gpuName.Contains("geforce") || 
                 gpuName.Contains("rtx") || gpuName.Contains("gtx") ||
                 gpuName.Contains("radeon rx"))
        {
            GpuUpgradeInfo = L("hardware.gpuDiscrete");
        }
        else
        {
            GpuUpgradeInfo = L("hardware.checkGpuType");
        }

        // Check for dual GPU
        if (Report.Gpus.Count > 1)
        {
            GpuUpgradeInfo = string.Format(L("hardware.dualGpu"), Report.Gpus.Count);
        }
    }

    private void GenerateExpertAssessments()
    {
        if (_expertAdvisor == null || Report == null) return;

        try
        {
            // CPU Assessment
            if (Report.Cpu != null)
            {
                CpuAssessment = _expertAdvisor.AnalyzeCpu(
                    Report.Cpu.Name,
                    Report.Cpu.Cores,
                    Report.Cpu.Threads,
                    Report.Cpu.MaxClockSpeed,
                    Report.Cpu.Cores * 1000 // Estimate benchmark score
                );
            }

            // RAM Assessment - pass CPU name for Apple Silicon detection
            if (Report.Ram != null)
            {
                var cpuName = Report.Cpu?.Name ?? "";
                RamAssessment = _expertAdvisor.AnalyzeRam(
                    Report.Ram.TotalCapacity,
                    Report.Ram.Speed,
                    Report.Ram.SlotCount,
                    cpuName
                );
            }

            // GPU Assessment
            var gpu = Report.Gpus?.FirstOrDefault();
            if (gpu != null)
            {
                GpuAssessment = _expertAdvisor.AnalyzeGpu(
                    gpu.Name,
                    gpu.VideoMemory,
                    gpu.DriverVersion
                );
            }

            // Overall Assessment
            OverallAssessment = _expertAdvisor.AnalyzeOverall(
                CpuAssessment, RamAssessment, null, GpuAssessment, null, null
            );
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error generating expert assessments");
        }
    }

    private void GenerateReferenceData()
    {
        if (_refDb == null || Report == null) return;

        try
        {
            var sb = new System.Text.StringBuilder();
            HasReferenceData = false;

            // CPU Reference
            if (Report.Cpu != null)
            {
                var cpuRef = _refDb.GetCpuReference(Report.Cpu.Name);
                if (cpuRef != null)
                {
                    CpuReferenceInfo = $"{cpuRef.Name}\n" +
                        $"Tier: {cpuRef.Tier}\n" +
                        $"Single-Core: {cpuRef.SingleCoreScore:N0} | Multi-Core: {cpuRef.MultiCoreScore:N0}\n" +
                        $"TDP: {cpuRef.TdpW}W | {L("hardware.year")}: {cpuRef.ReleaseYear}\n" +
                        $"{L("hardware.source")}: {cpuRef.Source}";
                    HasReferenceData = true;
                }
                else
                {
                    CpuReferenceInfo = L("hardware.noRefDataCpu");
                }
            }

            // GPU Reference
            var gpu = Report.Gpus?.FirstOrDefault();
            if (gpu != null)
            {
                var gpuRef = _refDb.GetGpuReference(gpu.Name);
                if (gpuRef != null)
                {
                    GpuReferenceInfo = $"{gpuRef.Name}\n" +
                        $"Tier: {gpuRef.Tier}\n" +
                        $"Score: {gpuRef.ExpectedScore:N0}" + (gpuRef.VramGB > 0 ? $" | VRAM: {gpuRef.VramGB}GB" : "") + "\n" +
                        $"{L("hardware.year")}: {gpuRef.ReleaseYear}\n" +
                        $"{L("hardware.source")}: {gpuRef.Source}";
                    HasReferenceData = true;
                }
                else
                {
                    GpuReferenceInfo = L("hardware.noRefDataGpu");
                }
            }

            // RAM Reference
            if (Report.Ram != null)
            {
                var ramType = Report.Ram.Speed >= 4800 ? "DDR5" : "DDR4";
                var ramRef = _refDb.GetRamReference(Report.Ram.Speed, ramType);
                if (ramRef != null)
                {
                    RamReferenceInfo = $"{ramRef.Name}\n" +
                        $"Tier: {ramRef.Tier}\n" +
                        $"{L("hardware.bandwidth")}: {ramRef.BandwidthMBps:N0} MB/s\n" +
                        $"{L("hardware.source")}: {ramRef.Source}";
                    HasReferenceData = true;
                }
            }

            // Set reference source
            ReferenceSource = "Geekbench 6, 3DMark, TechPowerUp, JEDEC, NotebookCheck";
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error generating reference data");
        }
    }

    private void GenerateValuation()
    {
        if (Report == null) return;
        
        if (_unifiedAdvisor == null) return;
        
        var cpuName = Report.Cpu?.Name ?? "";
        var gpuName = Report.Gpus?.FirstOrDefault()?.Name ?? "Integrated";
        var ramGB = (Report.Ram?.TotalCapacity ?? 0) / 1024.0 / 1024.0 / 1024.0;
        var storage = Report.Storages?.FirstOrDefault(s => IsInternalDrive(s));
        var storageActualGB = (storage?.Capacity ?? 0) / 1024.0 / 1024.0 / 1024.0;
        var storageMarketingGB = RoundToMarketingSize(storageActualGB);

        try
        {
            // Use actual battery health if available
            var batteryHealth = Report.Battery?.HealthPercent ?? 90.0; 

            var valuation = _unifiedAdvisor.EstimateSystemValue(cpuName, gpuName, ramGB, storageMarketingGB, batteryHealth);
            
            if (valuation != null)
            {
                ValuationInfo = $"{valuation.FormatPrice()}\n\n{L("hardware.details")}:\n{valuation.Details}";
                HasValuation = true;
            }

            // Smart Upgrades
            var canAddStorage = Report.Storages?.Any(s => s.InterfaceType.Contains("NVMe") || s.InterfaceType.Contains("SATA")) ?? true;
            int freeSlots = RamSlotsTotal - RamSlotsUsed;
            
            var upgrades = _unifiedAdvisor.GetSmartUpgrades(ramGB, storageMarketingGB, freeSlots, canAddStorage);
            UpgradeRecommendations = upgrades;
            HasUpgradeRecommendations = upgrades.Any();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error generating valuation data");
        }
    }

    /// <summary>
    /// CPU-GPU Bottleneck analysis — runs for ALL users regardless of license.
    /// Extracted from GenerateValuation() so free/trial users also see analysis.
    /// </summary>
    private void GenerateBottleneckAnalysis()
    {
        if (Report == null) return;
        
        var cpuName = Report.Cpu?.Name ?? "";
        var gpuName = Report.Gpus?.FirstOrDefault()?.Name ?? "Integrated";
        var ramGB = (Report.Ram?.TotalCapacity ?? 0) / 1024.0 / 1024.0 / 1024.0;
        var storage = Report.Storages?.FirstOrDefault(s => IsInternalDrive(s));
        var storageType = storage?.InterfaceType ?? "";
        
        var cpuLower = cpuName.ToLower();
        var hasNpu = cpuLower.Contains("core ultra") || cpuLower.Contains("snapdragon") || cpuLower.Contains("ryzen ai");

        // Use UnifiedAdvisor if available
        if (_unifiedAdvisor != null)
        {
            try
            {
                var bottleneck = _unifiedAdvisor.AssessBottleneck(cpuName, gpuName, ramGB, storageType, hasNpu);
                HasBottleneck = bottleneck.HasBottleneck;
                BottleneckAnalysis = bottleneck.FullAnalysis;
                
                if (bottleneck.HasBottleneck)
                {
                    var warnings = new List<string>();
                    if (!string.IsNullOrEmpty(bottleneck.Warning)) warnings.Add(bottleneck.Warning);
                    if (bottleneck.HasRamBottleneck) warnings.Add(L("hardware.ramInsufficient"));
                    if (bottleneck.HasStorageBottleneck) warnings.Add(L("hardware.storageSlow"));
                    
                    BottleneckWarning = string.Join(" | ", warnings);
                    if (bottleneck.BottleneckPercentage > 0)
                        BottleneckWarning += $" ({L("hardware.severity")}: {bottleneck.BottleneckPercentage}%)";
                }
                else
                {
                    BottleneckWarning = "";
                }
                return;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error in UnifiedAdvisor bottleneck analysis");
            }
        }

        // Fallback: basic analysis without UnifiedAdvisor
        var analysisLines = new List<string>();
        analysisLines.Add($"○ CPU-GPU: {cpuName} + {gpuName}");
        analysisLines.Add($"✓ RAM: {ramGB:F0}GB");
        if (!string.IsNullOrEmpty(storageType))
            analysisLines.Add($"✓ {L("hardware.storage")}: {storageType}");
        analysisLines.Add(hasNpu ? L("hardware.npuAvailable") : L("hardware.npuNotAvailable"));
        
        BottleneckAnalysis = string.Join("\n", analysisLines);
        HasBottleneck = false;
    }
}
