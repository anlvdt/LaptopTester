using System.Text.RegularExpressions;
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
    // Rebuilds code-built text when the language changes (P2-04).
    private LocalizedTextTracker? _texts;
    private LocalizedTextTracker Texts => _texts ??= new LocalizedTextTracker(_localization,
        afterRelocalize: () => { if (_rawReport != null) Report = LocalizeReport(_rawReport); });
    private AntiFakeReport? _rawReport;

    private string LOr(string key, string fallback)
    {
        var value = _localization?.Get(key);
        return !string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal)
            ? value
            : fallback;
    }

    private static readonly Regex YearsOldRegex = new(
        @"^(\d+(?:[.,]\d+)?)\s+years old$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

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
        _ = Texts; // subscribe to language changes from the start
    }

    private CancellationTokenSource? _scanCts;

    /// <summary>
    /// Stop waiting for a running scan when the user leaves the page (P3-13). The services take no
    /// token, so the WMI work finishes in the background, but its result is discarded.
    /// </summary>
    public void Deactivate()
    {
        try { Interlocked.Exchange(ref _scanCts, null)?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    [RelayCommand]
    private async Task ScanForSpoofingAsync()
    {
        if (IsScanning) return;

        using var cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _scanCts, cts);
        var ct = cts.Token;
        try
        {
            IsScanning = true;
            Texts.Set(nameof(StatusMessage), () => L("antifake.scanningHardware"), v => StatusMessage = v);

            var hardwareReport = await _hardwareService.GetFullReportAsync().WaitAsync(ct);
            
            Texts.Set(nameof(StatusMessage), () => L("antifake.analyzing"), v => StatusMessage = v);
            var rawReport = await _antiFakeService.ScanForSpoofingAsync(hardwareReport).WaitAsync(ct);
            _rawReport = rawReport; // kept so indicators can be re-localized on language change
            Report = LocalizeReport(rawReport);

            Texts.Set(nameof(StatusMessage), () => Report.IsSuspicious 
                ? "⚠️ " + L("antifake.suspiciousFound")
                : Report.IsVirtualMachine
                    ? "ℹ️ " + L("antifake.vmNotPhysical")
                    : "✅ " + L("antifake.noSpoofing"), v => StatusMessage = v);
            
            // Update TestResultsStore. A VM is "can't judge a physical purchase" (Warning), not fraud (P3-14).
            var status = Report.IsSuspicious 
                ? (Report.OverallRisk >= SpoofingRisk.High ? TestStatus.Failed : TestStatus.Warning)
                : Report.IsVirtualMachine ? TestStatus.Warning : TestStatus.Passed;
            var details = Report.IsSuspicious 
                ? string.Format(L("antifake.riskLevel"), GetRiskText(Report.OverallRisk))
                : Report.IsVirtualMachine ? L("antifake.vmNotPhysical") : L("antifake.noSpoofing");
            TestResultsStore.Instance.UpdateContext(ctx =>
            {
                ctx.Hardware = hardwareReport;
                ctx.AntiFake = rawReport;
            });
            var crossVerification = BuildCrossVerification(rawReport, Report, details);
            TestResultsStore.Instance.UpdateResult(TestNames.AntiFake, status, details, TestSource.Manual, crossVerification);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Left the page mid-scan: nothing to publish.
        }
        catch (Exception ex)
        {
            Texts.Set(nameof(StatusMessage), () => $"{L("common.error")}: {ex.Message}", v => StatusMessage = v);
        }
        finally
        {
            Interlocked.CompareExchange(ref _scanCts, null, cts);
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

        var localizedComparisons = raw.SourceComparisons.Select(LocalizeComparison).ToList();

        return new AntiFakeReport(
            raw.IsSuspicious,
            raw.OverallRisk,
            localizedIndicators,
            localizedSoftware,
            localizedComparisons,
            raw.ScanTime
        )
        {
            IsVirtualMachine = raw.IsVirtualMachine
        };
    }

    private SourceComparison LocalizeComparison(SourceComparison c)
    {
        var comp = c.Component switch
        {
            "BIOS Date" => LOr("antifake.comp.biosDate", "BIOS Date"),
            "Display Panel" => LOr("antifake.comp.displayPanel", "Display Panel"),
            _ => c.Component
        };

        var reg = c.RegistryValue;
        if (!string.IsNullOrEmpty(reg))
        {
            var mYears = YearsOldRegex.Match(reg);
            if (mYears.Success)
            {
                reg = string.Format(LOr("antifake.yearsOld", "{0} years old"), mYears.Groups[1].Value);
            }
        }

        return c with { Component = comp, RegistryValue = reg };
    }

    /// <summary>
    /// Resolves a pipe-delimited localization key.
    /// If string contains '|', first part is the key, rest are format params.
    /// If string starts with "antifake.", it's treated as a localization key.
    /// </summary>
    private string ResolveKey(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;

        // Several keyed issues joined with "; " (e.g. CPU cross-check) — resolve each one.
        if (value.Contains("; ") && value.Contains('|'))
            return string.Join("; ", value.Split("; ").Select(ResolveSingleKey));

        return ResolveSingleKey(value);
    }

    private string ResolveSingleKey(string value)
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

    private static CrossVerificationResult BuildCrossVerification(
        AntiFakeReport rawReport,
        AntiFakeReport localizedReport,
        string details)
    {
        var sources = rawReport.SourceComparisons.Select(c => new VerificationSourceReading(
            SourceName: c.Component,
            Status: c.IsMatched ? "Matched" : "Mismatch",
            ValueSummary: $"{c.WmiValue} | {c.RegistryValue}",
            Priority: c.TrustLevel switch
            {
                TrustLevel.Hardware => 100,
                TrustLevel.High => 85,
                TrustLevel.Medium => 65,
                _ => 45
            },
            IsDetailed: c.TrustLevel is TrustLevel.Hardware or TrustLevel.High,
            AnomalyNote: c.IsMatched ? null : c.TrustNote)).ToList();

        int agreeing = rawReport.SourceComparisons.Count(c => c.IsMatched);
        int total = sources.Count;

        var confidence = rawReport.IsVirtualMachine
            ? VerificationConfidence.Low
            : rawReport.IsSuspicious
                ? (rawReport.OverallRisk >= SpoofingRisk.High || sources.Any(s => s.IsDetailed)
                    ? VerificationConfidence.High
                    : VerificationConfidence.Medium)
                : total == 0
                    ? VerificationConfidence.Low
                    : rawReport.SourceComparisons.Any(c => c.TrustLevel == TrustLevel.Hardware && c.IsMatched)
                        ? VerificationConfidence.High
                        : agreeing >= 2
                            ? VerificationConfidence.Medium
                            : VerificationConfidence.Low;

        var conflictWarning = rawReport.IsSuspicious
            ? string.Join("; ", localizedReport.Indicators
                .Where(i => !string.Equals(i.Component, "Environment", StringComparison.OrdinalIgnoreCase))
                .Select(i => $"{i.Component}: {i.Issue}"))
            : null;
        if (string.IsNullOrWhiteSpace(conflictWarning))
            conflictWarning = null;

        return new CrossVerificationResult(
            TestKey: TestNames.AntiFake,
            Confidence: confidence,
            AgreeingSourceCount: agreeing,
            TotalSourceCount: total,
            Summary: details,
            ConflictWarning: conflictWarning,
            DowngradedToNeedsVerification: false,
            Sources: sources);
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
