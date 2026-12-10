using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace LaptopTesterPro.UI.ViewModels;

public partial class DashboardViewModel : ObservableObject, IDisposable
{
    // Navigation page constants
    private const string PageQuickTest = "QuickTest";
    private const string PageShopCheckout = "ShopCheckout";
    private const string PageHardware = "Hardware";
    private const string PageBattery = "Battery";
    private const string PageAntiFake = "AntiFake";
    private const string PageBenchmark = "Benchmark";
    private const string PageReport = "Report";
    private const string PageDriverHealth = "DriverHealth";
    private const string PageStartupAudit = "StartupAudit";
    private const string PageWorkflowSelection = "WorkflowSelection";

    private readonly ILocalizationService _localization;
    private readonly HardwareViewModel? _hardwareViewModel;
    private readonly IServiceProvider? _services;
    private readonly IUsageMetricsService? _usageMetrics;
    private readonly IWinPeEnvironment _winPe;
    private readonly ISettingsService? _settingsService;
    private string _cachedDisplayInfo = "";
    private bool _deferredScanScheduled;
    private bool _subscribedHardware;
    private bool _disposed;

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    private const int ENUM_CURRENT_SETTINGS = -1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern bool EnumDisplaySettings(string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    public bool IsWinPe => _winPe.IsWinPe;

    [ObservableProperty] private string _winPeBadgeText = "";
    [ObservableProperty] private string _winPeTooltipText = "";

    [ObservableProperty]
    private string _systemModel = "";

    public string AppVersion => $"LaptopTester v{Services.UpdateService.CurrentVersion}";

    [ObservableProperty]
    private string _cpuName = "";

    [ObservableProperty]
    private string _ramInfo = "";

    [ObservableProperty]
    private string _gpuName = "";

    [ObservableProperty]
    private string _storageInfo = "";

    [ObservableProperty]
    private string _displayInfo = "";

    [ObservableProperty]
    private string _batteryInfo = "";

    [ObservableProperty]
    private string _osInfo = "";

    /// <summary>True while first hardware strip is still loading (skeleton / muted status).</summary>
    [ObservableProperty]
    private bool _isLoading = true;

    /// <summary>True after a full hardware report is available.</summary>
    [ObservableProperty]
    private bool _hasHardwareScan;

    [ObservableProperty] private string _communityUsersText = "—";
    [ObservableProperty] private string _communityMachinesText = "—";
    [ObservableProperty] private string _communityTestsText = "—";

    // Localized labels
    [ObservableProperty] private string _loadingText = "";
    [ObservableProperty] private string _chargingText = "";
    [ObservableProperty] private string _batteryText = "";
    [ObservableProperty] private string _noBatteryText = "";
    [ObservableProperty] private string _unknownText = "";
    [ObservableProperty] private string _wearText = "";
    [ObservableProperty] private string _scanStatusText = "";

    // Live test summary from TestResultsStore
    [ObservableProperty] private int _testedCount;
    [ObservableProperty] private int _passedCount;
    [ObservableProperty] private int _attentionCount;
    [ObservableProperty] private bool _hasTestSummary;
    [ObservableProperty] private string _testSummaryText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProMode))]
    private bool _isSimpleMode = true;

    public bool IsProMode => !IsSimpleMode;

    public DashboardViewModel(
        ILocalizationService localization,
        HardwareViewModel? hardwareViewModel = null,
        IServiceProvider? services = null,
        IUsageMetricsService? usageMetrics = null,
        IWinPeEnvironment? winPe = null)
    {
        _localization = localization;
        _hardwareViewModel = hardwareViewModel;
        _services = services;
        _usageMetrics = usageMetrics;
        _winPe = winPe ?? WinPeEnvironment.Current;
        _settingsService = _services?.GetService<ISettingsService>();
        _isSimpleMode = AppSettings.ResolveIsSimpleMode(_settingsService?.Settings.UiMode, _winPe.IsWinPe);
        if (_settingsService != null)
            _settingsService.SettingsChanged += OnSettingsChangedForDashboard;
        
        _localization.LanguageChanged += OnLanguageChanged;
        TestResultsStore.Instance.ResultUpdated += OnTestResultUpdated;
        TestResultsStore.Instance.ResultsCleared += OnTestResultsCleared;
        
        UpdateLabels();
        
        TaskHelpers.SafeFireAndForget(LoadDataAsync(), "Dashboard.LoadDataAsync");
        if (!_winPe.IsWinPe)
            TaskHelpers.SafeFireAndForget(LoadCommunityUsageAsync(), "Dashboard.LoadCommunityUsageAsync");
    }

    private void OnLanguageChanged() => RunOnUi(UpdateLabels);

    private void OnSettingsChangedForDashboard(object? sender, EventArgs e)
    {
        RunOnUi(() =>
        {
            IsSimpleMode = AppSettings.ResolveIsSimpleMode(_settingsService?.Settings.UiMode, _winPe.IsWinPe);
        });
    }

    private void OnTestResultUpdated(object? sender, TestResultEntry e) => RunOnUi(RefreshTestSummary);

    private void OnTestResultsCleared(object? sender, EventArgs e) => RunOnUi(RefreshTestSummary);

    private void RunOnUi(Action action)
    {
        if (_disposed) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() =>
            {
                if (!_disposed) action();
            });
        }
        else
        {
            action();
        }
    }

    private async Task LoadCommunityUsageAsync()
    {
        if (_usageMetrics == null || _disposed) return;
        try
        {
            var sessionIds = await Task.Run(() => _services?.GetService<ITestHistoryService>()
                ?.GetAllSessions().Select(session => session.Id).ToArray() ?? Array.Empty<string>());
            var metrics = await _usageMetrics.SyncAsync("free", sessionIds);
            if (metrics == null || _disposed) return;
            RunOnUi(() =>
            {
                CommunityUsersText = metrics.TotalUsers.ToString("N0");
                CommunityMachinesText = metrics.TotalMachinesTested.ToString("N0");
                CommunityTestsText = metrics.TotalTests.ToString("N0");
            });
        }
        catch (Exception ex) { Log.Debug(ex, "[DashboardViewModel] Community usage metrics unavailable"); }
    }

    private void UpdateLabels()
    {
        if (_disposed) return;
        LoadingText = _localization.Get("dashboard.loading");
        ChargingText = _localization.Get("dashboard.charging");
        BatteryText = _localization.Get("dashboard.battery");
        NoBatteryText = _localization.Get("dashboard.noBattery");
        UnknownText = _localization.Get("dashboard.unknown");
        WearText = _localization.Get("dashboard.wear");
        WinPeBadgeText = _localization.Get("Common.WinPeBadge");
        WinPeTooltipText = _localization.Get("Common.WinPeTooltip");
        RefreshScanStatusText();
        RefreshTestSummary();
    }

    private void RefreshTestSummary()
    {
        if (_disposed) return;
        var results = TestResultsStore.Instance.GetAllResults();
        TestedCount = results.Count;
        PassedCount = results.Values.Count(r => r.Status == TestStatus.Passed);
        AttentionCount = results.Values.Count(r => r.Status is TestStatus.Warning or TestStatus.Failed);
        HasTestSummary = TestedCount > 0;
        TestSummaryText = TestedCount > 0
            ? string.Format(_localization.Get("dashboard.liveSummaryFormat"), TestedCount, PassedCount, AttentionCount)
            : _localization.Get("dashboard.liveSummaryEmpty");
    }

    private void RefreshScanStatusText()
    {
        if (IsLoading)
            ScanStatusText = _localization.Get("dashboard.scanStatusLoading");
        else if (HasHardwareScan)
            ScanStatusText = _localization.Get("dashboard.scanStatusReady");
        else
            ScanStatusText = _localization.Get("dashboard.scanStatusPending");
    }

    private async Task LoadDataAsync()
    {
        IsLoading = true;
        HasHardwareScan = false;
        RefreshScanStatusText();

        // Set initial loading text
        CpuName = LoadingText;
        RamInfo = LoadingText;
        GpuName = LoadingText;
        StorageInfo = LoadingText;
        DisplayInfo = LoadingText;
        BatteryInfo = LoadingText;
        
        // If HardwareViewModel already has data, use it
        if (_hardwareViewModel?.Report != null)
        {
            await Task.Run(() => LoadFromHardwareViewModel());
            return;
        }

        // Lightweight strip first (no full WMI hardware scan)
        await Task.Run(LoadBasicSystemInfo);

        // Defer full scan until UI is idle — keeps Home responsive on shop PCs
        if (_hardwareViewModel != null && !_deferredScanScheduled && !_disposed)
        {
            _deferredScanScheduled = true;
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.HasShutdownStarted && !dispatcher.HasShutdownFinished)
            {
                _ = dispatcher.BeginInvoke(async () =>
                {
                    if (_disposed) return;
                    try
                    {
                        await ScheduleDeferredHardwareScanAsync();
                    }
                    catch (Exception ex)
                    {
                        Log.Warning(ex, "[DashboardViewModel] Deferred hardware scan failed");
                    }
                }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
        }
    }

    private async Task ScheduleDeferredHardwareScanAsync()
    {
        if (_hardwareViewModel == null || _disposed) return;
        if (_hardwareViewModel.Report != null)
        {
            await Task.Run(() => LoadFromHardwareViewModel());
            return;
        }

        if (!_subscribedHardware)
        {
            _subscribedHardware = true;
            _hardwareViewModel.PropertyChanged += OnHardwarePropertyChangedForDashboard;
        }

        if (!_hardwareViewModel.IsLoading && _hardwareViewModel.Report == null)
        {
            await _hardwareViewModel.ScanHardwareCommand.ExecuteAsync(null);
        }
    }

    private void OnHardwarePropertyChangedForDashboard(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_disposed || _hardwareViewModel == null) return;
        if (e.PropertyName == nameof(HardwareViewModel.IsLoading) &&
            !_hardwareViewModel.IsLoading &&
            _hardwareViewModel.Report != null)
        {
            TaskHelpers.SafeFireAndForget(
                Task.Run(() => LoadFromHardwareViewModel()),
                "Dashboard.LoadFromHardwareViewModel");
        }
    }
    
    /// <summary>
    /// Load data from HardwareViewModel (already scanned).
    /// Runs on background thread to avoid blocking UI with WMI queries.
    /// </summary>
    private void LoadFromHardwareViewModel()
    {
        if (_disposed || _hardwareViewModel?.Report == null) return;
        
        var report = _hardwareViewModel.Report;
        
        // System - use HardwareService's already-resolved model (handles OEM codes, generic values, etc.)
        var manufacturer = report.System?.Manufacturer ?? "";
        var model = report.System?.Model ?? "";
        
        // Avoid duplicating manufacturer in display (e.g., "HP HP ProBook 430 G8")
        string systemModel;
        if (!string.IsNullOrWhiteSpace(model) && model.StartsWith(manufacturer, StringComparison.OrdinalIgnoreCase))
            systemModel = model;
        else
            systemModel = $"{manufacturer} {model}".Trim();
        
        if (string.IsNullOrWhiteSpace(systemModel)) systemModel = _localization.Get("dashboard.windowsPc");
        
        // CPU - from HardwareViewModel
        var cpuName = report.Cpu?.Name ?? UnknownText;
        
        // RAM - from HardwareViewModel
        var ramGB = (report.Ram?.TotalCapacity ?? 0) / (1024.0 * 1024 * 1024);
        var ramSpeed = report.Ram?.Speed ?? 0;
        var ramType = report.Ram?.MemoryType?.Trim();
        var hasRamType = !string.IsNullOrWhiteSpace(ramType) &&
                         !string.Equals(ramType, "Unknown", StringComparison.OrdinalIgnoreCase);
        var ramSpecification = (hasRamType, ramSpeed > 0) switch
        {
            (true, true) => $"{ramType}-{ramSpeed}",
            (true, false) => ramType,
            (false, true) => $"{ramSpeed} MT/s",
            _ => null
        };
        var ramInfo = string.IsNullOrEmpty(ramSpecification)
            ? $"{ramGB:F0} GB"
            : $"{ramGB:F0} GB {ramSpecification}";
        
        // GPU - from HardwareViewModel
        var gpuName = _hardwareViewModel.GpuName;
        if (string.IsNullOrWhiteSpace(gpuName) || gpuName == _localization.Get("hardware.notScanned"))
        {
            gpuName = HardwareService.SelectPrimaryGpu(report.Gpus)?.Name ?? UnknownText;
        }
        
        // Storage - from HardwareViewModel (internal drives only)
        var storageCount = _hardwareViewModel.StorageCount;
        var totalGB = _hardwareViewModel.TotalStorageGB;
        var storageTypes = _hardwareViewModel.StorageTypes;
        var storageInfo = string.Format(_localization.Get("dashboard.driveFormat"), totalGB, storageCount, storageTypes);
        
        // Display - reuse initial WMI display scan if already captured
        string displayInfo = _cachedDisplayInfo;
        if (string.IsNullOrEmpty(displayInfo))
        {
            displayInfo = QueryPrimaryDisplayResolution();
            _cachedDisplayInfo = displayInfo;
        }
        
        // Battery - reuse HardwareReport battery health + lightweight Win32 power status (no duplicate WMI)
        string batteryInfo = FormatBatterySummaryFromReport(report.Battery);

        // OS Info - prefer friendly Windows edition/product name over raw "Windows NT ..." string
        var rawOs = report.System?.OsVersion?.Replace("Microsoft ", "").Trim() ?? "";
        string osInfo = !string.IsNullOrWhiteSpace(rawOs) &&
                        !rawOs.StartsWith("Windows NT ", StringComparison.OrdinalIgnoreCase)
            ? rawOs
            : HardwareService.GetFriendlyOsName();
        if (string.IsNullOrWhiteSpace(osInfo) ||
            osInfo.StartsWith("Windows NT ", StringComparison.OrdinalIgnoreCase))
        {
            var wmiCaption = QueryOsCaptionFallback();
            if (!string.IsNullOrWhiteSpace(wmiCaption))
                osInfo = wmiCaption;
        }
        
        // Update UI on dispatcher thread
        RunOnUi(() =>
        {
            SystemModel = systemModel;
            CpuName = cpuName;
            RamInfo = ramInfo;
            GpuName = gpuName;
            StorageInfo = storageInfo;
            DisplayInfo = displayInfo;
            BatteryInfo = batteryInfo;
            OsInfo = osInfo;
            HasHardwareScan = true;
            IsLoading = false;
            RefreshScanStatusText();
        });
    }
    
    /// <summary>
    /// Load basic info when HardwareViewModel is not available
    /// </summary>
    private void LoadBasicSystemInfo()
    {
        if (_disposed) return;
        try
        {
            string displayInfo = QueryPrimaryDisplayResolution();
            _cachedDisplayInfo = displayInfo;
            
            // Battery WMI/Win32 query — use shared method
            string batteryInfo = QueryBatteryInfo();
            
            // Update UI on dispatcher thread
            RunOnUi(() =>
            {
                SystemModel = _localization.Get("dashboard.windowsPc");
                CpuName = _localization.Get("hardware.notScanned");
                RamInfo = _localization.Get("hardware.notScanned");
                GpuName = _localization.Get("hardware.notScanned");
                StorageInfo = _localization.Get("hardware.notScanned");
                DisplayInfo = displayInfo;
                BatteryInfo = batteryInfo;
                IsLoading = false;
                HasHardwareScan = false;
                RefreshScanStatusText();
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DashboardViewModel] LoadBasicSystemInfo failed");
            RunOnUi(() =>
            {
                SystemModel = _localization.Get("dashboard.windowsPc");
                IsLoading = false;
                HasHardwareScan = false;
                RefreshScanStatusText();
            });
        }
    }

    private void NavigateTo(string page)
    {
        var mainWindow = System.Windows.Application.Current?.MainWindow;
        if (mainWindow?.DataContext is MainViewModel mainVm)
        {
            mainVm.NavigateToCommand.Execute(page);
        }
    }

    [RelayCommand]
    private void NavigateToGuidedCheck()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.OpenGuidedCheck();
        else
            NavigateTo(NavigationPages.GuidedCheck);
    }

    [RelayCommand]
    private void StartGuidedBuyUsed()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.OpenGuidedCheck(GuidedCheckPreset.BuyUsed);
        else
            NavigateTo(NavigationPages.GuidedCheck);
    }

    [RelayCommand]
    private void StartGuidedHealthCheck()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
            mainVm.OpenGuidedCheck(GuidedCheckPreset.HealthCheck);
        else
            NavigateTo(NavigationPages.GuidedCheck);
    }

    [RelayCommand]
    private void OpenProTools()
    {
        if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
        {
            mainVm.SetUiMode(false);
            mainVm.NavigateToCommand.Execute(NavigationPages.HardwareHub);
        }
        else
        {
            NavigateTo(NavigationPages.HardwareHub);
        }
    }

    [RelayCommand]
    private void NavigateToQuickTest() => NavigateTo(PageQuickTest);

    [RelayCommand]
    private void NavigateToShopCheckout() => NavigateTo(PageShopCheckout);

    [RelayCommand]
    private void NavigateToWorkflow() => NavigateTo(PageWorkflowSelection);

    [RelayCommand]
    private void NavigateToHardware() => NavigateTo(PageHardware);

    [RelayCommand]
    private void NavigateToBattery() => NavigateTo(PageBattery);

    [RelayCommand]
    private void NavigateToAntiFake() => NavigateTo(PageAntiFake);

    [RelayCommand]
    private void NavigateToBenchmark() => NavigateTo(PageBenchmark);

    [RelayCommand]
    private void NavigateToReport() => NavigateTo(PageReport);

    [RelayCommand]
    private void NavigateToDriverHealth() => NavigateTo(PageDriverHealth);

    [RelayCommand]
    private void NavigateToStartupAudit() => NavigateTo(PageStartupAudit);

    /// <summary>Shop shortcut: open Report for buyer-facing export (mask + buyer template).</summary>
    [RelayCommand]
    private void NavigateToBuyerExport() => NavigateTo(PageReport);

    [RelayCommand]
    private void OpenUrl(string url)
    {
        UrlHelper.OpenUrl(url);
    }

    private string QueryPrimaryDisplayResolution()
    {
        try
        {
            foreach (var obj in NativeWmiClient.Query(
                "SELECT CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController"))
            {
                var width = obj.GetValueOrDefault("CurrentHorizontalResolution")?.ToString() ?? "0";
                var height = obj.GetValueOrDefault("CurrentVerticalResolution")?.ToString() ?? "0";
                if (width != "0" && height != "0")
                    return $"{width} x {height}";
            }
        }
        catch (Exception ex) { Log.Warning(ex, "[DashboardViewModel] Display query error"); }

        // Win32 fallback when WinPE lacks WMI video controller resolution
        return TryGetDisplayResolutionWin32();
    }

    public static string TryGetDisplayResolutionWin32()
    {
        try
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm) &&
                dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0)
            {
                return $"{dm.dmPelsWidth} x {dm.dmPelsHeight}";
            }
        }
        catch { /* best-effort Win32 display query */ }
        return "";
    }

    private static string QueryOsCaptionFallback()
    {
        try
        {
            foreach (var obj in NativeWmiClient.Query("SELECT Caption FROM Win32_OperatingSystem"))
            {
                var caption = obj.GetValueOrDefault("Caption")?.ToString() ?? "";
                var cleaned = caption.Replace("Microsoft ", "").Trim();
                if (!string.IsNullOrEmpty(cleaned))
                    return cleaned;
            }
        }
        catch (Exception ex) { Log.Warning(ex, "[DashboardViewModel] OS query error"); }

        // Registry fallback when WMI Win32_OperatingSystem is unavailable (e.g., minimal WinPE)
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var productName = key?.GetValue("ProductName")?.ToString()?.Replace("Microsoft ", "").Trim();
            if (!string.IsNullOrEmpty(productName))
                return productName;
        }
        catch { /* ignore registry error */ }

        return "";
    }

    internal string FormatBatterySummaryFromReport(LaptopTesterPro.Core.Models.BatteryInfo? battery)
    {
        if (battery == null)
        {
            if (GetSystemPowerStatus(out var powerStatus) && (powerStatus.BatteryFlag & 128) != 0)
                return NoBatteryText;
            return QueryBatteryInfo();
        }

        var charge = battery.CurrentCharge;
        var isOnAc = battery.IsOnAcPower;
        var statusText = battery.Status?.Contains("Charging", StringComparison.OrdinalIgnoreCase) == true
            ? ChargingText
            : BatteryText;
        if (GetSystemPowerStatus(out var status))
        {
            if (status.BatteryLifePercent <= 100)
                charge = status.BatteryLifePercent;
            isOnAc = status.ACLineStatus == 1;
            statusText = isOnAc ? ChargingText : BatteryText;
        }

        if (battery.IsAbnormal || BatteryTestService.IsAbnormalBatteryState(charge, isOnAc, battery.VoltageV))
        {
            return $"{charge}% ({_localization.Get("dashboard.batteryFault")})";
        }

        if (battery.HealthPercent > 0)
        {
            var wearPercent = 100 - battery.HealthPercent;
            return $"{charge}% ({statusText}) · {WearText}: {wearPercent:F0}%";
        }
        return $"{charge}% ({statusText})";
    }

    /// <summary>
    /// Shared WMI query for battery info. Avoids duplication between LoadFromHardwareViewModel and LoadBasicSystemInfo.
    /// </summary>
    private string QueryBatteryInfo(double? healthPercent = null)
    {
        try
        {
            foreach (var obj in NativeWmiClient.Query(
                "SELECT EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery"))
            {
                var charge = obj.GetValueOrDefault("EstimatedChargeRemaining")?.ToString() ?? "0";
                var status = Convert.ToInt32(obj.GetValueOrDefault("BatteryStatus") ?? 0);
                var isOnAc = status is 2 or 6 or 7 or 8 or 9;
                if (isOnAc && charge == "0")
                    return $"0% ({_localization.Get("dashboard.batteryFault")})";

                var statusText = isOnAc ? ChargingText : BatteryText;

                if (healthPercent.HasValue && healthPercent.Value > 0)
                {
                    var wearPercent = 100 - healthPercent.Value;
                    return $"{charge}% ({statusText}) · {WearText}: {wearPercent:F0}%";
                }
                return $"{charge}% ({statusText})";
            }
        }
        catch (Exception ex) { Log.Warning(ex, "[DashboardViewModel] Battery query error"); }

        // Win32 fallback via GetSystemPowerStatus (works on WinPE even if Win32_Battery is absent)
        if (GetSystemPowerStatus(out var powerStatus))
        {
            if ((powerStatus.BatteryFlag & 128) != 0)
                return NoBatteryText;

            if (powerStatus.BatteryLifePercent <= 100)
            {
                if (powerStatus.ACLineStatus == 1 && powerStatus.BatteryLifePercent == 0)
                    return $"0% ({_localization.Get("dashboard.batteryFault")})";

                var statusText = powerStatus.ACLineStatus == 1 ? ChargingText : BatteryText;
                if (healthPercent.HasValue && healthPercent.Value > 0)
                {
                    var wearPercent = 100 - healthPercent.Value;
                    return $"{powerStatus.BatteryLifePercent}% ({statusText}) · {WearText}: {wearPercent:F0}%";
                }
                return $"{powerStatus.BatteryLifePercent}% ({statusText})";
            }
        }

        return NoBatteryText;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        if (_settingsService != null)
            _settingsService.SettingsChanged -= OnSettingsChangedForDashboard;
        TestResultsStore.Instance.ResultUpdated -= OnTestResultUpdated;
        TestResultsStore.Instance.ResultsCleared -= OnTestResultsCleared;
        if (_subscribedHardware && _hardwareViewModel != null)
        {
            _hardwareViewModel.PropertyChanged -= OnHardwarePropertyChangedForDashboard;
            _subscribedHardware = false;
        }
        GC.SuppressFinalize(this);
    }
}
