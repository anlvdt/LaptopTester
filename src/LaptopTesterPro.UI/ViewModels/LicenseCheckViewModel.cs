using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class LicenseCheckViewModel : ObservableObject
{
    private readonly ILicenseCheckService? _licenseService;
    private readonly ILocalizationService? _localization;

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isChecking;

    [ObservableProperty]
    private bool _hasResult;

    [ObservableProperty]
    private string _status = "";

    [ObservableProperty]
    private string _statusColor = "TextMuted";

    [ObservableProperty]
    private string _licenseType = "N/A";

    [ObservableProperty]
    private string _expirationDate = "N/A";

    [ObservableProperty]
    private string _productKey = "N/A";

    [ObservableProperty]
    private string _edition = "N/A";

    [ObservableProperty]
    private bool _isActivated;

    [ObservableProperty]
    private bool _isPermanent;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private string _statusIcon = "🔒";

    public LicenseCheckViewModel() : this(null, null) { }

    public LicenseCheckViewModel(ILicenseCheckService? licenseService, ILocalizationService? localization = null)
    {
        _licenseService = licenseService;
        _localization = localization;
        
        // Initialize with localized strings
        Status = L("license.notChecked");
        StatusMessage = L("license.checkPrompt");
    }

    private CancellationTokenSource? _checkCts;

    /// <summary>Stop waiting for slmgr when the user leaves the page; the late result is discarded (P3-13).</summary>
    public void Deactivate()
    {
        try { Interlocked.Exchange(ref _checkCts, null)?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    [RelayCommand]
    private async Task CheckLicenseAsync()
    {
        if (IsChecking) return;

        using var cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _checkCts, cts);
        var ct = cts.Token;
        IsChecking = true;
        StatusMessage = L("license.checking");
        StatusIcon = "⏳";

        try
        {
            if (_licenseService == null)
            {
                Status = L("license.error");
                StatusColor = "Error";
                StatusIcon = "✗";
                StatusMessage = string.Format(L("common.serviceUnavailable"), "License");
                IsChecking = false;
                return;
            }

            var info = await _licenseService.CheckWindowsLicenseAsync().WaitAsync(ct);
            
            Status = info.Status;
            LicenseType = info.LicenseType;
            ExpirationDate = info.ExpirationDate;
            ProductKey = info.ProductKey;
            Edition = info.Edition;
            IsActivated = info.IsActivated;
            IsPermanent = info.IsPermanent;

            TestStatus storeStatus;
            if (info.IsActivated && info.IsPermanent)
            {
                StatusColor = "Success";
                StatusIcon = "✓";
                StatusMessage = L("license.permanentMessage");
                storeStatus = TestStatus.Passed;
            }
            else if (info.IsActivated)
            {
                StatusColor = "Warning";
                StatusIcon = "⚠";
                StatusMessage = L("license.limitedMessage");
                storeStatus = TestStatus.Warning;
            }
            else
            {
                StatusColor = "Error";
                StatusIcon = "✗";
                StatusMessage = L("license.notActivatedMessage");
                storeStatus = TestStatus.Failed;
            }

            HasResult = true;
            var summary = !string.IsNullOrWhiteSpace(info.Edition) && !string.Equals(info.Edition, "N/A", StringComparison.OrdinalIgnoreCase)
                ? $"{info.Status} — {info.Edition}"
                : StatusMessage;
            TestResultsStore.Instance.UpdateResult(TestNames.License, storeStatus, summary, TestSource.Manual);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            StatusMessage = L("license.checkPrompt");
            StatusIcon = "🔒";
        }
        catch (Exception ex)
        {
            Status = L("license.checkError");
            StatusColor = "Error";
            StatusIcon = "✗";
            StatusMessage = $"Error: {ex.Message}";
            TestResultsStore.Instance.UpdateResult(TestNames.License, TestStatus.Failed, StatusMessage, TestSource.Manual);
        }
        finally
        {
            Interlocked.CompareExchange(ref _checkCts, null, cts);
            IsChecking = false;
        }
    }
}
