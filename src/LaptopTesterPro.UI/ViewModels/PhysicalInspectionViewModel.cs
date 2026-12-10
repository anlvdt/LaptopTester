using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;

namespace LaptopTesterPro.UI.ViewModels;

public partial class PhysicalInspectionViewModel : ObservableObject
{
    private readonly ILocalizationService? _localization;
    private readonly IHardwareService? _hardwareService;
    private readonly Func<bool> _isVirtualMachineProvider;

    [ObservableProperty]
    private bool _isThinkPad;

    [ObservableProperty]
    private string _overallStatus = "";

    [ObservableProperty]
    private string _statusColor = "TextMuted";

    [ObservableProperty]
    private int _passedCount;

    [ObservableProperty]
    private int _failedCount;

    [ObservableProperty]
    private int _totalItems;

    [ObservableProperty]
    private string _recommendation = "";

    [ObservableProperty]
    private bool _hasRecommendation;

    [ObservableProperty]
    private List<string> _warnings = new();

    public ObservableCollection<InspectionItem> CaseItems { get; } = new();
    public ObservableCollection<InspectionItem> PortItems { get; } = new();
    public ObservableCollection<InspectionItem> ScrewItems { get; } = new();
    public ObservableCollection<InspectionItem> InspectionItems { get; } = new();

    private string L(string key) => _localization?.Get(key) ?? key;

    public PhysicalInspectionViewModel() : this(null, null, null) { }

    public PhysicalInspectionViewModel(
        ILocalizationService? localization,
        IHardwareService? hardwareService = null,
        Func<bool>? isVirtualMachineProvider = null)
    {
        _localization = localization;
        _hardwareService = hardwareService;
        _isVirtualMachineProvider = isVirtualMachineProvider ?? (() => VmDetectionService.IsVirtualMachine);
        OverallStatus = L("physical.notChecked");
        InitializeInspectionItems();
        _ = DetectDeviceFamilyAsync();
    }

    internal async Task DetectDeviceFamilyAsync()
    {
        IsThinkPad = false;
        if (_hardwareService == null || _isVirtualMachineProvider())
            return;

        try
        {
            var system = await _hardwareService.GetSystemInfoAsync();
            IsThinkPad = system.Manufacturer.Contains("Lenovo", StringComparison.OrdinalIgnoreCase)
                         || system.Model.Contains("ThinkPad", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[PhysicalInspection] Device family detection failed");
        }
    }

    private void InitializeInspectionItems()
    {
        var passLabel = _localization?.Get("physical.markPass") ?? "Pass";
        var warnLabel = _localization?.Get("physical.markWarn") ?? "Warning";
        var failLabel = _localization?.Get("physical.markFail") ?? "Fail";

        // Case & Hinge
        CaseItems.Add(new InspectionItem("case", L("physical.case"), L("physical.case.desc")));
        CaseItems.Add(new InspectionItem("hinge", L("physical.hinge"), L("physical.hinge.desc")));
        CaseItems.Add(new InspectionItem("hingeHold", L("physical.hingeHold"), L("physical.hingeHold.desc")));
        CaseItems.Add(new InspectionItem("crack", L("physical.crack"), L("physical.crack.desc")));
        CaseItems.Add(new InspectionItem("screen", L("physical.screen"), L("physical.screen.desc")));
        CaseItems.Add(new InspectionItem("keyboard", L("physical.keyboard"), L("physical.keyboard.desc")));
        CaseItems.Add(new InspectionItem("touchpad", L("physical.touchpad"), L("physical.touchpad.desc")));

        // Ports
        PortItems.Add(new InspectionItem("chargingPort", L("physical.chargingPort"), L("physical.chargingPort.desc")));
        PortItems.Add(new InspectionItem("usbPort", L("physical.usbPort"), L("physical.usbPort.desc")));
        PortItems.Add(new InspectionItem("hdmiPort", L("physical.hdmiPort"), L("physical.hdmiPort.desc")));
        PortItems.Add(new InspectionItem("audioJack", L("physical.audioJack"), L("physical.audioJack.desc")));
        PortItems.Add(new InspectionItem("sdCard", L("physical.sdCard"), L("physical.sdCard.desc")));
        PortItems.Add(new InspectionItem("ethernet", L("physical.ethernet"), L("physical.ethernet.desc")));

        // Screws & Warranty
        ScrewItems.Add(new InspectionItem("screws", L("physical.screws"), L("physical.screws.desc")));
        ScrewItems.Add(new InspectionItem("warranty", L("physical.warranty"), L("physical.warranty.desc")));
        ScrewItems.Add(new InspectionItem("serial", L("physical.serial"), L("physical.serial.desc")));
        ScrewItems.Add(new InspectionItem("vent", L("physical.vent"), L("physical.vent.desc")));
        ScrewItems.Add(new InspectionItem("speaker", L("physical.speaker"), L("physical.speaker.desc")));
        ScrewItems.Add(new InspectionItem("led", L("physical.led"), L("physical.led.desc")));

        foreach (var item in CaseItems) { item.UpdateActionNames(passLabel, warnLabel, failLabel); InspectionItems.Add(item); }
        foreach (var item in PortItems) { item.UpdateActionNames(passLabel, warnLabel, failLabel); InspectionItems.Add(item); }
        foreach (var item in ScrewItems) { item.UpdateActionNames(passLabel, warnLabel, failLabel); InspectionItems.Add(item); }

        TotalItems = InspectionItems.Count;
        UpdateStatus();
    }

    [RelayCommand]
    private void MarkAsPassed(InspectionItem item)
    {
        item.Status = InspectionStatus.Passed;
        UpdateStatus();
    }

    [RelayCommand]
    private void MarkAsFailed(InspectionItem item)
    {
        item.Status = InspectionStatus.Failed;
        UpdateStatus();
    }

    [RelayCommand]
    private void MarkAsWarning(InspectionItem item)
    {
        item.Status = InspectionStatus.Warning;
        UpdateStatus();
    }

    [RelayCommand]
    private void ResetAll()
    {
        foreach (var item in InspectionItems)
            item.Status = InspectionStatus.NotChecked;
        UpdateStatus();
    }

    [RelayCommand]
    private void MarkAllPassed()
    {
        foreach (var item in InspectionItems)
            item.Status = InspectionStatus.Passed;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        PassedCount = InspectionItems.Count(i => i.Status == InspectionStatus.Passed);
        FailedCount = InspectionItems.Count(i => i.Status == InspectionStatus.Failed);
        var warningCount = InspectionItems.Count(i => i.Status == InspectionStatus.Warning);

        if (FailedCount > 0)
        {
            OverallStatus = string.Format(L("physical.status.failed"), FailedCount);
            StatusColor = "Error";
        }
        else if (warningCount > 0)
        {
            OverallStatus = string.Format(L("physical.status.warning"), warningCount);
            StatusColor = "Warning";
        }
        else if (PassedCount == TotalItems)
        {
            OverallStatus = L("physical.status.allGood");
            StatusColor = "Success";
        }
        else
        {
            OverallStatus = string.Format(L("physical.status.checked"), PassedCount, TotalItems);
            StatusColor = "TextMuted";
        }

        UpdateRecommendation();

        var checkedCount = InspectionItems.Count(i => i.Status != InspectionStatus.NotChecked);
        if (checkedCount == 0)
            return;

        TestStatus? storeStatus = FailedCount > 0
            ? TestStatus.Failed
            : warningCount > 0
                ? TestStatus.Warning
                : PassedCount == TotalItems && TotalItems > 0
                    ? TestStatus.Passed
                    : null;

        if (storeStatus.HasValue)
        {
            TestResultsStore.Instance.UpdateResult(TestNames.Physical, storeStatus.Value, OverallStatus, TestSource.Manual);
        }
    }

    private void UpdateRecommendation()
    {
        var warnings = new List<string>();
        var checkedCount = InspectionItems.Count(i => i.Status != InspectionStatus.NotChecked);

        if (checkedCount == 0)
        {
            Recommendation = "";
            HasRecommendation = false;
            Warnings = warnings;
            return;
        }

        var hingeIssue = CaseItems.Any(i => i.Key == "hinge" && i.Status == InspectionStatus.Failed);
        var crackIssue = CaseItems.Any(i => i.Key == "crack" && i.Status == InspectionStatus.Failed);
        var chargingPortIssue = PortItems.Any(i => i.Key == "chargingPort" && i.Status == InspectionStatus.Failed);
        var screwIssue = ScrewItems.Any(i => i.Key == "screws" && i.Status == InspectionStatus.Failed);
        var sealIssue = ScrewItems.Any(i => i.Key == "warranty" && i.Status == InspectionStatus.Failed);

        if (hingeIssue)
            warnings.Add(L("physical.warn.hinge"));
        if (crackIssue)
            warnings.Add(L("physical.warn.crack"));
        if (chargingPortIssue)
            warnings.Add(L("physical.warn.chargingPort"));
        if (screwIssue)
            warnings.Add(L("physical.warn.screws"));
        if (sealIssue)
            warnings.Add(L("physical.warn.warranty"));

        if (FailedCount >= 3)
            Recommendation = L("physical.rec.severe");
        else if (FailedCount >= 1 || hingeIssue || crackIssue || chargingPortIssue)
            Recommendation = L("physical.rec.issues");
        else if (InspectionItems.Count(i => i.Status == InspectionStatus.Warning) >= 2)
            Recommendation = L("physical.rec.minor");
        else if (PassedCount == TotalItems)
            Recommendation = L("physical.rec.excellent");
        else if (PassedCount > TotalItems / 2)
            Recommendation = L("physical.rec.ok");
        else
            Recommendation = "";

        HasRecommendation = !string.IsNullOrEmpty(Recommendation) || warnings.Count > 0;
        Warnings = warnings;
    }
}

public enum InspectionStatus
{
    NotChecked,
    Passed,
    Failed,
    Warning
}

public partial class InspectionItem : ObservableObject
{
    public string Key { get; }
    public string Name { get; }
    public string Description { get; }

    [ObservableProperty]
    private InspectionStatus _status = InspectionStatus.NotChecked;

    [ObservableProperty]
    private string _passActionName = "";

    [ObservableProperty]
    private string _warnActionName = "";

    [ObservableProperty]
    private string _failActionName = "";

    public InspectionItem(string name, string description)
        : this(name, name, description)
    {
    }

    public InspectionItem(string key, string name, string description)
    {
        Key = key;
        Name = name;
        Description = description;
        UpdateActionNames("Pass", "Warning", "Fail");
    }

    public void UpdateActionNames(string passLabel, string warnLabel, string failLabel)
    {
        PassActionName = $"{Name} — {passLabel}";
        WarnActionName = $"{Name} — {warnLabel}";
        FailActionName = $"{Name} — {failLabel}";
    }

    public override string ToString() => $"{Name} — {Description}";
}
