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
            
            var reportTask = _hardwareService.GetFullReportAsync();
            var lidTask = ExpertAdvisorService.DetectLidSensorAsync();
            var vmTask = VmDetectionService.DetectVmAsync();
            await Task.WhenAll(reportTask, vmTask);

            Report = await reportTask;
            OnPropertyChanged(nameof(IsVirtualMachine));
            OnPropertyChanged(nameof(VmWarningMessage));

            if (Report != null)
            {
                RamSpecificationSummary = BuildRamSpecificationSummary(Report.Ram);
                RamModuleSummary = BuildRamModuleSummary(Report.Ram);
                // Update GPU info (prefer primary discrete GPU on hybrid Optimus laptops)
                var gpu = HardwareService.SelectPrimaryGpu(Report.Gpus);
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
                TestResultsStore.Instance.UpdateContext(ctx => ctx.Hardware = Report);
                TestResultsStore.Instance.UpdateResult(TestNames.Hardware, TestStatus.Passed,
                    $"{Report.Cpu?.Name ?? "Unknown CPU"} | {ramCapacityGb:F0}GB RAM");
                
                // Get AI Advice (async, don't block)
                _ = GetAiAdviceAsync();
                
                // Detect lid sensor (off-thread)
                var lidInfo = await lidTask;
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
    internal static bool IsInternalDrive(StorageInfo storage)
    {
        // USB BusType (7) catches UASP/SCSI external enclosures cleanly even when InterfaceType reports SCSI
        if (storage.BusType == 7)
            return false;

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


}
