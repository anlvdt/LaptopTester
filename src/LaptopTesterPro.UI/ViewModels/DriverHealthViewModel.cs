using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class DriverHealthViewModel : ObservableObject, IDisposable
{
    private readonly IDriverHealthService _driverHealthService;
    private readonly ILocalizationService _loc;
    private CancellationTokenSource? _cts;
    private bool _disposed;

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

    private static void CancelSafe(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        if (_disposed || IsBusy) return;

        IsBusy = true;
        HasResult = false;
        HasProblems = false;
        ProblemDevices.Clear();
        HealthScore = 0;
        Verdict = "---";
        TotalDevices = 0;
        ProblemCount = 0;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        StatusMessage = L("driverHealth.scanning");

        try
        {
            var report = await _driverHealthService.AnalyzeAsync(cts.Token).ConfigureAwait(true);
            if (_disposed || cts.IsCancellationRequested) return;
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
            TestResultsStore.Instance.UpdateResult(TestNames.DriverHealth, TestStatus.Failed, StatusMessage, TestSource.Manual);
        }
        finally
        {
            var cleared = Interlocked.CompareExchange(ref _cts, null, cts) == cts;
            cts.Dispose();
            if (cleared)
                IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        CancelSafe(Volatile.Read(ref _cts));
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

        var storeStatus = !string.IsNullOrEmpty(report.Error) || report.Verdict is "Critical" or "Error"
            ? TestStatus.Failed
            : ProblemCount > 0 || report.Verdict is "Fair" or "Poor"
                ? TestStatus.Warning
                : TestStatus.Passed;
        TestResultsStore.Instance.UpdateContext(ctx => ctx.Drivers = report);
        TestResultsStore.Instance.UpdateResult(TestNames.DriverHealth, storeStatus, StatusMessage, TestSource.Manual);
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
        if (_disposed) return;
        _disposed = true;
        var cts = Interlocked.Exchange(ref _cts, null);
        CancelSafe(cts);
        GC.SuppressFinalize(this);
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

    public override string ToString() => $"{Name} (#{ConfigManagerErrorCode}) — {ErrorDescription}";
}
