using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI;
using LaptopTesterPro.UI.Views;

namespace LaptopTesterPro.UI.ViewModels;

public partial class AntiFakeViewModel : ObservableObject
{
    private readonly IHardwareService _hardwareService;
    private readonly IAntiFakeService _antiFakeService;
    private readonly ILocalizationService? _localization;

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoSpoofingSoftware))]
    [NotifyPropertyChangedFor(nameof(HasNoIndicators))]
    private AntiFakeReport? _report;

    [ObservableProperty]
    private string? _statusMessage;

    // VM Detection
    public bool IsVirtualMachine => VmDetectionService.IsVirtualMachine;
    public string VmWarningMessage => VmDetectionService.WarningMessage;

    // Helper properties for UI binding
    public bool HasNoSpoofingSoftware => Report != null && (Report.DetectedSpoofingSoftware == null || Report.DetectedSpoofingSoftware.Count == 0);
    public bool HasNoIndicators => Report != null && (Report.Indicators == null || Report.Indicators.Count == 0);

    public AntiFakeViewModel(IHardwareService hardwareService, IAntiFakeService antiFakeService, 
        ILocalizationService? localization = null)
    {
        _hardwareService = hardwareService;
        _antiFakeService = antiFakeService;
        _localization = localization;
    }

    [RelayCommand]
    private async Task ScanForSpoofingAsync()
    {
        if (IsScanning) return;

        try
        {
            IsScanning = true;
            StatusMessage = L("antifake.scanningHardware");

            var hardwareReport = await _hardwareService.GetFullReportAsync();
            
            StatusMessage = L("antifake.analyzing");
            var rawReport = await _antiFakeService.ScanForSpoofingAsync(hardwareReport);
            Report = LocalizeReport(rawReport);

            StatusMessage = Report.IsSuspicious 
                ? "⚠️ " + L("antifake.suspiciousFound")
                : "✅ " + L("antifake.noSpoofing");
            
            // Update TestResultsStore
            var status = Report.IsSuspicious 
                ? (Report.OverallRisk >= SpoofingRisk.High ? TestStatus.Failed : TestStatus.Warning)
                : TestStatus.Passed;
            var details = Report.IsSuspicious 
                ? string.Format(L("antifake.riskLevel"), GetRiskText(Report.OverallRisk))
                : L("antifake.noSpoofing");
            TestResultsStore.Instance.UpdateResult(TestNames.AntiFake, status, details);
        }
        catch (Exception ex)
        {
            StatusMessage = $"{L("common.error")}: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    /// <summary>
    /// Localizes the raw report from the service layer.
    /// Resolves pipe-delimited localization keys in Issue/ExpectedValue/Software strings.
    /// Format: "locKey|param1|param2" → string.Format(L("locKey"), param1, param2)
    /// </summary>
    private AntiFakeReport LocalizeReport(AntiFakeReport raw)
    {
        var localizedIndicators = raw.Indicators.Select(i => i with
        {
            Issue = ResolveKey(i.Issue),
            ExpectedValue = ResolveKey(i.ExpectedValue)
        }).ToList();

        var localizedSoftware = raw.DetectedSpoofingSoftware
            .Select(ResolveKey).ToList();

        return new AntiFakeReport(
            raw.IsSuspicious,
            raw.OverallRisk,
            localizedIndicators,
            localizedSoftware,
            raw.SourceComparisons,
            raw.ScanTime
        );
    }

    /// <summary>
    /// Resolves a pipe-delimited localization key.
    /// If string contains '|', first part is the key, rest are format params.
    /// If string starts with "antifake.", it's treated as a localization key.
    /// </summary>
    private string ResolveKey(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;

        if (value.Contains('|'))
        {
            var parts = value.Split('|');
            var key = parts[0];
            var localized = L(key);
            if (localized != key && parts.Length > 1)
                return string.Format(localized, parts.Skip(1).Cast<object>().ToArray());
            if (localized != key)
                return localized;
            return value; // Fallback to raw
        }

        if (value.StartsWith("antifake."))
            return L(value);

        return value;
    }

    public string GetRiskText(SpoofingRisk risk) => risk switch
    {
        SpoofingRisk.None => L("antifake.riskNone"),
        SpoofingRisk.Low => L("antifake.riskLow"),
        SpoofingRisk.Medium => L("antifake.riskMedium"),
        SpoofingRisk.High => L("antifake.riskHigh"),
        SpoofingRisk.Critical => L("antifake.riskCritical"),
        _ => L("antifake.riskUnknown")
    };
}
