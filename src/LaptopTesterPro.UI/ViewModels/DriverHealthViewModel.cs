using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class DriverHealthViewModel : ObservableObject, IDisposable
{
    private readonly IDriverHealthService _driverHealthService;
    private readonly ILocalizationService _loc;
    private CancellationTokenSource? _cts;

    private string L(string key) => _loc.Get(key) ?? key;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasResult;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private int _healthScore;
    [ObservableProperty] private string _verdict = "---";
    [ObservableProperty] private string _verdictColor = "TextPrimary";
    [ObservableProperty] private int _totalDevices;
    [ObservableProperty] private int _problemCount;
    [ObservableProperty] private bool _hasProblems;

    public ObservableCollection<DriverDeviceIssueDisplay> ProblemDevices { get; } = new();

    public DriverHealthViewModel(
        IDriverHealthService driverHealthService,
        ILocalizationService localizationService)
    {
        _driverHealthService = driverHealthService ?? throw new ArgumentNullException(nameof(driverHealthService));
        _loc = localizationService ?? throw new ArgumentNullException(nameof(localizationService));
        StatusMessage = L("driverHealth.prompt");
    }

    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        HasResult = false;
        HasProblems = false;
        ProblemDevices.Clear();
        HealthScore = 0;
        Verdict = "---";
        TotalDevices = 0;
        ProblemCount = 0;
        _cts = new CancellationTokenSource();

        StatusMessage = L("driverHealth.scanning");

        try
        {
            var report = await _driverHealthService.AnalyzeAsync(_cts.Token).ConfigureAwait(true);
            ApplyReport(report);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("driverHealth.cancelled");
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format(L("driverHealth.error"), ex.Message);
            Verdict = "Error";
            VerdictColor = "Error";
            HasResult = true;
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _cts?.Cancel();
    }

    private void ApplyReport(DriverHealthReport report)
    {
        HasResult = true;
        TotalDevices = report.TotalDevicesScanned;
        ProblemCount = report.ProblemDeviceCount;
        HealthScore = report.HealthScore;
        Verdict = LocalizeVerdict(report.Verdict);
        VerdictColor = report.Verdict switch
        {
            "Healthy" or "Good" => "Success",
            "Fair" => "WarningLight",
            "Poor" => "Warning",
            "Critical" or "Error" => "Error",
            _ => "TextPrimary"
        };

        foreach (var d in report.ProblemDevices)
        {
            ProblemDevices.Add(new DriverDeviceIssueDisplay
            {
                Name = d.Name,
                ErrorDescription = LocalizeCmError(d.ConfigManagerErrorCode, d.ErrorDescription),
                ConfigManagerErrorCode = d.ConfigManagerErrorCode,
                PnpClass = d.PnpClass,
                Manufacturer = d.Manufacturer,
                Status = d.Status
            });
        }

        HasProblems = ProblemDevices.Count > 0;

        if (!string.IsNullOrEmpty(report.Error))
        {
            StatusMessage = string.Format(L("driverHealth.error"), report.Error);
        }
        else if (ProblemCount == 0)
        {
            StatusMessage = string.Format(L("driverHealth.healthySummary"), TotalDevices);
        }
        else
        {
            StatusMessage = string.Format(L("driverHealth.problemSummary"), ProblemCount, TotalDevices);
        }
    }

    private string LocalizeVerdict(string verdict) => (verdict ?? "").Trim() switch
    {
        "Healthy" => L("health.verdict.healthy"),
        "Good" => L("health.verdict.good"),
        "Fair" => L("health.verdict.fair"),
        "Poor" => L("health.verdict.poor"),
        "Critical" => L("health.verdict.critical"),
        "Error" => L("health.verdict.error"),
        "Unknown" => L("health.verdict.unknown"),
        _ => string.IsNullOrWhiteSpace(verdict) ? "---" : verdict
    };

    private string LocalizeCmError(uint code, string fallback)
    {
        var key = $"driverHealth.cm.{code}";
        var localized = L(key);
        // LocalizationService returns the key itself when missing
        if (!string.IsNullOrEmpty(localized) &&
            !string.Equals(localized, key, StringComparison.OrdinalIgnoreCase))
            return localized;
        return string.IsNullOrWhiteSpace(fallback)
            ? string.Format(L("driverHealth.cm.unknown"), code)
            : fallback;
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}

public class DriverDeviceIssueDisplay
{
    public string Name { get; set; } = "";
    public string ErrorDescription { get; set; } = "";
    public uint ConfigManagerErrorCode { get; set; }
    public string PnpClass { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Status { get; set; } = "";
}
