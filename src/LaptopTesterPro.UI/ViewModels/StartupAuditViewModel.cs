using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class StartupAuditViewModel : ObservableObject, IDisposable
{
    private readonly IStartupAuditService _auditService;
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
    [ObservableProperty] private int _totalItems;
    [ObservableProperty] private int _mediumRiskCount;
    [ObservableProperty] private int _lowRiskCount;
    [ObservableProperty] private int _unknownRiskCount;
    [ObservableProperty] private bool _hasItems;

    public ObservableCollection<StartupItemDisplay> Items { get; } = new();

    public StartupAuditViewModel(
        IStartupAuditService auditService,
        ILocalizationService localizationService)
    {
        _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
        _loc = localizationService ?? throw new ArgumentNullException(nameof(localizationService));
        StatusMessage = L("startupAudit.prompt");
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
        HasItems = false;
        Items.Clear();
        HealthScore = 0;
        Verdict = "---";
        TotalItems = 0;
        MediumRiskCount = 0;
        LowRiskCount = 0;
        UnknownRiskCount = 0;
        var cts = new CancellationTokenSource();
        var oldCts = Interlocked.Exchange(ref _cts, cts);
        CancelSafe(oldCts);

        StatusMessage = L("startupAudit.scanning");

        try
        {
            var report = await _auditService.AnalyzeAsync(cts.Token).ConfigureAwait(true);
            if (_disposed || cts.IsCancellationRequested) return;
            ApplyReport(report);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = L("startupAudit.cancelled");
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format(L("startupAudit.error"), ex.Message);
            Verdict = "Error";
            VerdictColor = "Error";
            HasResult = true;
            TestResultsStore.Instance.UpdateResult(TestNames.StartupAudit, TestStatus.Failed, StatusMessage, TestSource.Manual);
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

    private void ApplyReport(StartupAuditReport report)
    {
        HasResult = true;
        TotalItems = report.TotalItems;
        MediumRiskCount = report.MediumRiskCount;
        LowRiskCount = report.LowRiskCount;
        UnknownRiskCount = report.UnknownRiskCount;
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

        foreach (var item in report.Items)
        {
            Items.Add(new StartupItemDisplay
            {
                Name = item.Name,
                Command = item.Command,
                LocationLabel = item.LocationLabel,
                RiskLevel = item.RiskHint.ToString(),
                RiskHint = LocalizeRiskHint(item.RiskHint),
                RiskReason = LocalizeRiskReason(item.RiskReason),
                RiskColor = item.RiskHint switch
                {
                    StartupRiskHint.Medium => "Warning",
                    StartupRiskHint.Low => "Success",
                    _ => "TextSecondary"
                }
            });
        }

        HasItems = Items.Count > 0;

        if (!string.IsNullOrEmpty(report.Error))
        {
            StatusMessage = string.Format(L("startupAudit.error"), report.Error);
        }
        else if (MediumRiskCount == 0)
        {
            StatusMessage = string.Format(L("startupAudit.healthySummary"), TotalItems);
        }
        else
        {
            StatusMessage = string.Format(L("startupAudit.problemSummary"), MediumRiskCount, TotalItems);
        }

        var storeStatus = !string.IsNullOrEmpty(report.Error) || report.Verdict is "Critical" or "Error"
            ? TestStatus.Failed
            : MediumRiskCount > 0 || report.Verdict is "Fair" or "Poor"
                ? TestStatus.Warning
                : TestStatus.Passed;
        TestResultsStore.Instance.UpdateContext(ctx => ctx.Startup = report);
        TestResultsStore.Instance.UpdateResult(TestNames.StartupAudit, storeStatus, StatusMessage, TestSource.Manual);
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

    private string LocalizeRiskHint(StartupRiskHint risk) => risk switch
    {
        StartupRiskHint.Low => L("startupAudit.risk.low"),
        StartupRiskHint.Medium => L("startupAudit.risk.medium"),
        _ => L("startupAudit.risk.unknown")
    };

    private string LocalizeRiskReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return L("startupAudit.reason.unknown");

        // Match English reasons from StartupAuditService.EvaluateRisk
        if (reason.Contains("temporary", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("download", StringComparison.OrdinalIgnoreCase))
            return L("startupAudit.reason.tempPath");
        if (reason.Contains("Script", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("script-host", StringComparison.OrdinalIgnoreCase))
            return L("startupAudit.reason.script");
        if (reason.Contains("Double-extension", StringComparison.OrdinalIgnoreCase))
            return L("startupAudit.reason.doubleExt");
        if (reason.Contains("Known Microsoft", StringComparison.OrdinalIgnoreCase))
            return L("startupAudit.reason.knownSafe");
        if (reason.Contains("Program Files", StringComparison.OrdinalIgnoreCase))
            return L("startupAudit.reason.programFiles");
        if (reason.Contains("Unrecognized", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("review manually", StringComparison.OrdinalIgnoreCase))
            return L("startupAudit.reason.unknown");

        return reason;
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

public class StartupItemDisplay
{
    public string Name { get; set; } = "";
    public string Command { get; set; } = "";
    public string LocationLabel { get; set; } = "";
    /// <summary>Raw level: Low | Medium | Unknown (for DataTriggers).</summary>
    public string RiskLevel { get; set; } = "Unknown";
    /// <summary>Localized badge label.</summary>
    public string RiskHint { get; set; } = "";
    public string RiskReason { get; set; } = "";
    public string RiskColor { get; set; } = "TextSecondary";

    public override string ToString() => $"{Name} ({RiskHint}) — {RiskReason}";
}
