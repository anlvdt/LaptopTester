using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI;

namespace LaptopTesterPro.UI.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private bool _disposed;

    [ObservableProperty]
    private object? _currentView;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDashboard))]
    [NotifyPropertyChangedFor(nameof(IsWorkflowSelection))]
    [NotifyPropertyChangedFor(nameof(IsCheckupNav))]
    [NotifyPropertyChangedFor(nameof(IsHardwareHub))]
    [NotifyPropertyChangedFor(nameof(IsDeviceHub))]
    [NotifyPropertyChangedFor(nameof(IsToolsNav))]
    [NotifyPropertyChangedFor(nameof(IsReport))]
    [NotifyPropertyChangedFor(nameof(IsHistory))]
    [NotifyPropertyChangedFor(nameof(IsSettings))]
    [NotifyPropertyChangedFor(nameof(CurrentPageTitle))]
    [NotifyPropertyChangedFor(nameof(BreadcrumbText))]
    [NotifyPropertyChangedFor(nameof(PageUsageHint))]
    [NotifyPropertyChangedFor(nameof(HasPageUsageHint))]
    private string _currentPage = "Dashboard";

    [ObservableProperty]
    private bool _canGoBack;

    public bool IsDashboard => CurrentPage == NavigationPages.Dashboard;
    public bool IsWorkflowSelection => CurrentPage is NavigationPages.WorkflowSelection
        or NavigationPages.GuidedCheck or "ShopCheckout" or NavigationPages.QuickTest or "Physical" or "ActiveWorkflow";
    public bool IsCheckupNav => IsDashboard || IsWorkflowSelection || IsReturningToGuidedCheck;
    public bool IsHardwareHub => CurrentPage is NavigationPages.HardwareHub
        or "Hardware" or "AntiFake" or "BIOS" or "Battery" or "Storage" or "Benchmark"
        or "Temperature" or "DriverHealth" or "StartupAudit" or "GameCompatibility"
        or "CpuThrottle" or "ChargerTest";
    public bool IsDeviceHub => CurrentPage is NavigationPages.DeviceHub
        or "Keyboard" or "Touchpad" or "Camera" or "Microphone" or "Speaker"
        or "Display" or "USB" or "Connectivity" or "License";
    public bool IsToolsNav => !IsReturningToGuidedCheck && (IsHardwareHub || IsDeviceHub || CurrentPage == "Physical");
    public bool IsReport => CurrentPage == NavigationPages.Report;
    public bool IsHistory => CurrentPage is NavigationPages.History or "Compare";
    public bool IsSettings => CurrentPage == NavigationPages.Settings;

    /// <summary>Localized title for status bar / orientation (UX-05).</summary>
    public string CurrentPageTitle => ResolvePageTitle(CurrentPage);

    /// <summary>Hub › Page breadcrumb for nested destinations (UX breadcrumb).</summary>
    public string BreadcrumbText => BuildBreadcrumb(CurrentPage);

    /// <summary>Short how-to tip under the content area for the active screen (EN/VI).</summary>
    public string PageUsageHint => ResolvePageUsage(CurrentPage);

    /// <summary>True when hints enabled in settings and the page has a tip string.</summary>
    public bool HasPageUsageHint
    {
        get
        {
            try
            {
                var settings = _serviceProvider?.GetService<ISettingsService>();
                if (settings?.Settings.ShowPageUsageHints == false)
                    return false;
            }
            catch { /* DI early */ }
            return !string.IsNullOrWhiteSpace(PageUsageHint);
        }
    }

    [RelayCommand]
    private void DismissPageUsageHint()
    {
        try
        {
            var settings = _serviceProvider?.GetService<ISettingsService>();
            if (settings == null) return;
            settings.Settings.ShowPageUsageHints = false;
            settings.Save();
            OnPropertyChanged(nameof(HasPageUsageHint));
        }
        catch { /* ignore */ }
    }

    /// <summary>Re-evaluate usage banner after settings change.</summary>
    public void RefreshPageUsageVisibility() => OnPropertyChanged(nameof(HasPageUsageHint));

    [ObservableProperty] private string _tabHome = "";
    [ObservableProperty] private string _tabWorkflow = "";
    [ObservableProperty] private string _tabHardware = "";
    [ObservableProperty] private string _tabDevices = "";
    [ObservableProperty] private string _tabReport = "";
    [ObservableProperty] private string _tabHistory = "";

    /// <summary>Version-only badge (e.g. v3.8.6) — always matches UpdateService.</summary>
    public string AppVersionLabel => $"v{UpdateService.CurrentVersion}";

    /// <summary>Brand + version for window title / logo (e.g. LaptopTester v3.8.6).</summary>
    public string AppDisplayName => $"LaptopTester v{UpdateService.CurrentVersion}";

    // ─── Command palette (Ctrl+K) ───────────────────────────────────────────
    [ObservableProperty] private bool _isCommandPaletteOpen;
    [ObservableProperty] private string _commandPaletteQuery = "";
    [ObservableProperty] private CommandPaletteItem? _selectedCommand;
    public ObservableCollection<CommandPaletteItem> FilteredCommands { get; } = new();
    private List<CommandPaletteItem> _allCommands = new();

    /// <summary>When true, top nav shows icons only (narrow window).</summary>
    [ObservableProperty] private bool _isCompactNav;

    /// <summary>When true, non-essential shell chrome is hidden to preserve navigation space.</summary>
    [ObservableProperty] private bool _isNarrowViewport;

    /// <summary>When true, shell uses Simple (non-technical) mode; when false, Pro mode shows all 22 tools.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProMode))]
    [NotifyPropertyChangedFor(nameof(UiModeToggleText))]
    [NotifyPropertyChangedFor(nameof(UiModeToggleTooltip))]
    [NotifyPropertyChangedFor(nameof(NavWorkflowLabel))]
    private bool _isSimpleMode = true;

    public bool IsProMode => !IsSimpleMode;

    public string UiModeToggleText => IsSimpleMode
        ? L("shell.modeSimple", "Phổ thông")
        : L("shell.modePro", "Kỹ thuật");

    public string UiModeToggleTooltip => IsSimpleMode
        ? L("shell.modeSwitchToProTooltip", "Chuyển sang chế độ Kỹ thuật viên (hiện đủ 22 công cụ)")
        : L("shell.modeSwitchToSimpleTooltip", "Chuyển sang chế độ Phổ thông (gọn nhẹ, có hướng dẫn)");

    public string NavWorkflowLabel => IsSimpleMode
        ? L("nav.guidedCheck", "Kiểm tra nhanh")
        : L("nav.workflow", "Quy trình");

    /// <summary>True when inspecting a peripheral from GuidedCheck Step 3, showing sticky action bar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCheckupNav))]
    [NotifyPropertyChangedFor(nameof(IsToolsNav))]
    [NotifyPropertyChangedFor(nameof(GuidedPeripheralStepLabel))]
    [NotifyPropertyChangedFor(nameof(GuidedPeripheralHint))]
    private bool _isReturningToGuidedCheck;

    // ─── Sidebar Quick Settings (Theme, Language, Auto-Fit, 1-Click GitHub Star) ──
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeQuickLabel))]
    [NotifyPropertyChangedFor(nameof(ThemeQuickTooltip))]
    [NotifyPropertyChangedFor(nameof(ThemeQuickIcon))]
    private bool _isDarkTheme = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LangQuickTooltip))]
    private string _currentLanguageCode = "VI";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoFitTooltip))]
    [NotifyPropertyChangedFor(nameof(AutoFitLabel))]
    private bool _isAutoFitEnabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoFitTooltip))]
    [NotifyPropertyChangedFor(nameof(AutoFitLabel))]
    private double _currentAutoFitScale = 1.0;

    [ObservableProperty] private bool _hasCommunityMetrics;
    [ObservableProperty] private string _communitySidebarText = "";
    [ObservableProperty] private string _communityRailText = "";
    [ObservableProperty] private string _communitySidebarTooltip = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StarQuickLabel))]
    [NotifyPropertyChangedFor(nameof(StarQuickTooltip))]
    private bool _isRepoStarred;

    [ObservableProperty]
    private string _starStatusMessage = "";

    public string ThemeQuickLabel => IsDarkTheme ? L("sidebar.themeDark", "Tối") : L("sidebar.themeLight", "Sáng");
    public string ThemeQuickIcon => IsDarkTheme ? "\uE708" : "\uE706";
    public string ThemeQuickTooltip => IsDarkTheme
        ? L("sidebar.switchToLight", "Chuyển nhanh sang giao diện Sáng")
        : L("sidebar.switchToDark", "Chuyển nhanh sang giao diện Tối");
    public string LangQuickTooltip => L("sidebar.switchLanguage", "Đổi ngôn ngữ Tiếng Việt / English");
    public string AutoFitLabel => IsAutoFitEnabled && CurrentAutoFitScale > 0
        ? $"{Math.Round(CurrentAutoFitScale * 100):0}%"
        : "100%";
    public string AutoFitTooltip => IsAutoFitEnabled
        ? string.Format(
            L("sidebar.autoFitOnPct", "Tự động vừa cửa sổ: BẬT ({0}%) — bấm để về 100%"),
            Math.Round(Math.Max(0.5, CurrentAutoFitScale) * 100))
        : L("sidebar.autoFitOffPct", "Tỷ lệ gốc: 100% (Tắt tự động vừa) — bấm để co giãn vừa cửa sổ");
    public string StarQuickLabel => IsRepoStarred
        ? L("sidebar.starred", "Đã tặng sao ★")
        : L("sidebar.starGitHub", "Tặng sao GitHub");
    public string StarQuickTooltip => L("sidebar.starTooltip", "Ủng hộ LaptopTester bằng 1 ngôi sao trên GitHub");

    public string GuidedPeripheralStepLabel => _activeGuidedCheck?.ActivePeripheralLabel ?? "";
    public string GuidedPeripheralHint => _activeGuidedCheck?.ActivePeripheralHint ?? "";

    private void NotifyGuidedPeripheralBarChanged()
    {
        OnPropertyChanged(nameof(GuidedPeripheralStepLabel));
        OnPropertyChanged(nameof(GuidedPeripheralHint));
    }

    private readonly IServiceProvider? _serviceProvider;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
    private readonly ISettingsService? _settingsService;
    private readonly Stack<string> _navigationHistory = new();
    
    // Save QuickTestWizardViewModel when in quick test mode
    private QuickTestWizardViewModel? _activeQuickTestWizard;
    private GuidedCheckViewModel? _activeGuidedCheck;

    [ActivatorUtilitiesConstructor]
    public MainViewModel() : this(null) { }

    public MainViewModel(IServiceProvider? serviceProvider)
    {
        _serviceProvider = serviceProvider ?? App.Services;
        _localization = _serviceProvider?.GetService<ILocalizationService>();
        _quickTestNav = _serviceProvider?.GetService<IQuickTestNavigationService>();
        
        if (_localization != null)
        {
            _localization.LanguageChanged += UpdateTabLabels;
            UpdateTabLabels();
        }
        
        // Subscribe to QuickTestNavigationService events
        if (_quickTestNav != null)
        {
            _quickTestNav.NavigateToTestRequested += OnNavigateToTestRequested;
            _quickTestNav.NavigateBackToWizardRequested += OnNavigateBackToWizardRequested;
        }
        
        var settings = _serviceProvider?.GetService<ISettingsService>();
        _settingsService = settings;
        if (_settingsService != null)
            _settingsService.SettingsChanged += OnSettingsChanged;
        var winPe = _serviceProvider?.GetService<IWinPeEnvironment>() ?? WinPeEnvironment.Current;
        _isSimpleMode = AppSettings.ResolveIsSimpleMode(settings?.Settings.UiMode, winPe.IsWinPe);
        SyncQuickSettingsState();

        CurrentPage = NavigationPages.Dashboard;
        CurrentView = _serviceProvider?.GetService<DashboardViewModel>();
        CanGoBack = false;
        RebuildCommandCatalog();
        FilterCommands();
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.HasShutdownStarted && !dispatcher.HasShutdownFinished && !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(() => { if (!_disposed) SyncQuickSettingsState(); });
        else
            SyncQuickSettingsState();
    }

    public void SetAutoFitScale(double scale)
    {
        if (_disposed || double.IsNaN(scale) || scale <= 0) return;
        if (Math.Abs(CurrentAutoFitScale - scale) > 0.001)
            CurrentAutoFitScale = scale;
    }

    private void SyncQuickSettingsState()
    {
        var s = _settingsService?.Settings;
        if (s != null)
        {
            var theme = s.Theme ?? ThemeManager.Dark;
            IsDarkTheme = !string.Equals(theme, ThemeManager.Light, StringComparison.OrdinalIgnoreCase);
            IsAutoFitEnabled = s.AutoFitWindow;
            IsRepoStarred = s.HasStarredRepo;
            CurrentLanguageCode = string.Equals(s.Language, "en", StringComparison.OrdinalIgnoreCase) ? "EN" : "VI";

            ApplyCommunityMetrics(s.CachedCommunityTests, s.CachedCommunityMachines);
        }
        else if (_localization != null)
        {
            CurrentLanguageCode = string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase) ? "EN" : "VI";
            ApplyCommunityMetrics(0, 0);
        }
    }

    public void ApplyCommunityMetrics(long totalTests, long totalMachines)
    {
        if (_disposed) return;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.HasShutdownStarted && !dispatcher.HasShutdownFinished && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => ApplyCommunityMetricsCore(totalTests, totalMachines));
            return;
        }
        ApplyCommunityMetricsCore(totalTests, totalMachines);
    }

    private void ApplyCommunityMetricsCore(long totalTests, long totalMachines)
    {
        if (_disposed) return;
        if (totalTests > 0 || totalMachines > 0)
        {
            var tests = totalTests.ToString("N0");
            var machines = totalMachines.ToString("N0");
            HasCommunityMetrics = true;
            CommunitySidebarText = string.Format(
                L("sidebar.communityFormat", "{0} lượt · {1} máy"), tests, machines);
            CommunityRailText = tests;
            CommunitySidebarTooltip = string.Format(
                L("sidebar.communityTooltipFormat", "Thống kê thực từ cộng đồng LaptopTester: {0} lượt kiểm tra trên {1} máy"),
                tests, machines);
        }
        else
        {
            HasCommunityMetrics = false;
            CommunitySidebarText = "";
            CommunityRailText = "";
            CommunitySidebarTooltip = "";
        }
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        if (_disposed) return;
        var next = IsDarkTheme ? ThemeManager.Light : ThemeManager.Dark;
        if (_settingsService != null)
        {
            _settingsService.Settings.Theme = next;
            _settingsService.Save();
        }
        ThemeManager.Apply(next);
        IsDarkTheme = next == ThemeManager.Dark;
    }

    [RelayCommand]
    private void ToggleLanguage()
    {
        if (_disposed || _localization == null) return;
        var isEn = string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);
        var next = isEn ? "vi" : "en";
        if (_settingsService != null)
        {
            _settingsService.Settings.Language = next;
            _settingsService.Save();
        }
        _localization.SetLanguage(next);
        CurrentLanguageCode = next == "en" ? "EN" : "VI";
    }

    [RelayCommand]
    private void ToggleAutoFit()
    {
        if (_disposed || _settingsService == null) return;
        _settingsService.Settings.AutoFitWindow = !_settingsService.Settings.AutoFitWindow;
        _settingsService.Save();
        IsAutoFitEnabled = _settingsService.Settings.AutoFitWindow;
    }

    [RelayCommand]
    private async Task StarOnGitHubAsync()
    {
        if (_disposed) return;
        try
        {
            var starService = _serviceProvider?.GetService<IGitHubStarService>() ?? new GitHubStarService(_settingsService);
            var res = await starService.StarRepositoryAsync();
            if (_disposed) return;
            if (res.StarredDirectly) // opening the page is not a star (P3-15)
                IsRepoStarred = true;

            StarStatusMessage = L(res.MessageKey, res.StarredDirectly
                ? "Starred on GitHub!"
                : res.OpenedBrowser
                    ? "Opened GitHub!"
                    : "Could not open GitHub.");

            _ = ClearStarToastAfterDelayAsync();
        }
        catch
        {
            StarStatusMessage = L("star.failed", "Could not open GitHub.");
        }
    }

    private async Task ClearStarToastAfterDelayAsync()
    {
        try
        {
            await Task.Delay(4000);
            if (!_disposed)
                StarStatusMessage = "";
        }
        catch { }
    }

    [RelayCommand]
    private void ToggleUiMode() => SetUiMode(!IsSimpleMode);

    public void SetUiMode(bool simple)
    {
        if (IsSimpleMode != simple)
            IsSimpleMode = simple;
        try
        {
            var settings = _serviceProvider?.GetService<ISettingsService>();
            if (settings != null)
            {
                var target = simple ? "Simple" : "Pro";
                if (!string.Equals(settings.Settings.UiMode, target, StringComparison.OrdinalIgnoreCase))
                {
                    settings.Settings.UiMode = target;
                    settings.Save();
                }
            }
        }
        catch { /* non-critical */ }
        if (simple && (IsHardwareHub || IsDeviceHub) &&
            CurrentPage is not NavigationPages.HardwareHub and not NavigationPages.DeviceHub)
        {
            // Keep current page open if user is already viewing it; switching only cleans top tabs
        }
    }

    public void OpenGuidedCheck(GuidedCheckPreset? preset = null)
    {
        if (_disposed) return;
        IsReturningToGuidedCheck = false;
        if (CurrentPage != NavigationPages.GuidedCheck)
        {
            CleanupCurrentView();
            if (CurrentPage != NavigationPages.Onboarding)
                _navigationHistory.Push(CurrentPage);
            CanGoBack = _navigationHistory.Count > 0;
            CurrentPage = NavigationPages.GuidedCheck;
        }
        var vm = _activeGuidedCheck ?? _serviceProvider?.GetService<GuidedCheckViewModel>();
        if (vm != null)
        {
            _activeGuidedCheck = vm;
            vm.Activate();
            if (preset is { } p)
                vm.SelectPreset(p);
        }
        CurrentView = vm;
        NotifyGuidedPeripheralBarChanged();
        RememberRecentPage(NavigationPages.GuidedCheck);
    }

    public void OpenPeripheralTestFromGuidedCheck(GuidedCheckViewModel owner, string targetPage)
    {
        if (_disposed || string.IsNullOrWhiteSpace(targetPage)) return;
        _activeGuidedCheck = owner;
        CleanupCurrentView(isQuickTestSubNavigation: true);
        IsReturningToGuidedCheck = true;
        if (_navigationHistory.Count == 0 || _navigationHistory.Peek() != NavigationPages.GuidedCheck)
            _navigationHistory.Push(NavigationPages.GuidedCheck);
        CanGoBack = _navigationHistory.Count > 0;
        CurrentPage = targetPage;
        CurrentView = GetViewModelForPage(targetPage);
        NotifyGuidedPeripheralBarChanged();
    }

    [RelayCommand]
    private void GuidedPeripheralPassAndNext() =>
        CompleteGuidedPeripheralAndAdvance(GuidedPeripheralStatus.Passed);

    [RelayCommand]
    private void GuidedPeripheralFailAndNext() =>
        CompleteGuidedPeripheralAndAdvance(GuidedPeripheralStatus.Failed);

    [RelayCommand]
    private void GuidedPeripheralSkipAndNext() =>
        CompleteGuidedPeripheralAndAdvance(GuidedPeripheralStatus.Skipped);

    private void CompleteGuidedPeripheralAndAdvance(GuidedPeripheralStatus status)
    {
        if (_disposed) return;
        if (_activeGuidedCheck == null)
        {
            ReturnToGuidedCheck();
            return;
        }

        var nextPage = _activeGuidedCheck.CompleteActivePeripheralAndAdvance(status);
        if (string.IsNullOrWhiteSpace(nextPage))
        {
            ReturnToGuidedCheck();
            return;
        }

        CleanupCurrentView(isQuickTestSubNavigation: true);
        IsReturningToGuidedCheck = true;
        CurrentPage = nextPage;
        CurrentView = GetViewModelForPage(nextPage);
        NotifyGuidedPeripheralBarChanged();
    }

    [RelayCommand]
    private void ReturnToGuidedCheck()
    {
        if (_disposed) return;
        CleanupCurrentView(isQuickTestSubNavigation: true);
        IsReturningToGuidedCheck = false;
        CurrentPage = NavigationPages.GuidedCheck;
        var vm = _activeGuidedCheck ?? _serviceProvider?.GetService<GuidedCheckViewModel>();
        if (vm != null)
        {
            _activeGuidedCheck = vm;
            vm.Activate();
        }
        CurrentView = vm;
        NotifyGuidedPeripheralBarChanged();
    }

    private void OnNavigateToTestRequested(object? sender, QuickTestNavigationEventArgs e)
    {
        // Save current wizard
        if (CurrentView is QuickTestWizardViewModel wizard)
        {
            _activeQuickTestWizard = wizard;
        }
        
        // Navigate to test screen (don't push to history to avoid incorrect back navigation)
        CleanupCurrentView(isQuickTestSubNavigation: true);
        CurrentPage = e.PageName;
        CurrentView = GetViewModelForPage(e.PageName);
    }

    private void OnNavigateBackToWizardRequested(object? sender, EventArgs e)
    {
        // Cleanup current test view without cancelling the parent QuickTest wizard
        CleanupCurrentView(isQuickTestSubNavigation: true);
        
        // Return to QuickTest wizard
        CurrentPage = NavigationPages.QuickTest;
        
        // Reuse saved wizard (to preserve state)
        if (_activeQuickTestWizard != null)
        {
            CurrentView = _activeQuickTestWizard;
        }
        else
        {
            CurrentView = _serviceProvider?.GetService<QuickTestWizardViewModel>();
            if (CurrentView is QuickTestWizardViewModel wizard)
                _activeQuickTestWizard = wizard;
        }
    }

    private void UpdateTabLabels()
    {
        if (_disposed || _localization == null) return;

        void Apply()
        {
            if (_disposed || _localization == null) return;
            TabHome = L("nav.checkup", _localization.Get("nav.home"));
            TabWorkflow = _localization.Get("nav.workflow");
            TabHardware = L("nav.tools", _localization.Get("nav.hardware"));
            TabDevices = _localization.Get("nav.devices");
            TabReport = _localization.Get("nav.report");
            TabHistory = _localization.Get("nav.history");
            OnPropertyChanged(nameof(UiModeToggleText));
            OnPropertyChanged(nameof(UiModeToggleTooltip));
            OnPropertyChanged(nameof(NavWorkflowLabel));
            OnPropertyChanged(nameof(CurrentPageTitle));
            OnPropertyChanged(nameof(BreadcrumbText));
            OnPropertyChanged(nameof(PageUsageHint));
            OnPropertyChanged(nameof(HasPageUsageHint));
            OnPropertyChanged(nameof(ThemeQuickLabel));
            OnPropertyChanged(nameof(ThemeQuickTooltip));
            OnPropertyChanged(nameof(LangQuickTooltip));
            OnPropertyChanged(nameof(AutoFitLabel));
            OnPropertyChanged(nameof(AutoFitTooltip));
            OnPropertyChanged(nameof(StarQuickLabel));
            OnPropertyChanged(nameof(StarQuickTooltip));
            SyncQuickSettingsState();
            NotifyGuidedPeripheralBarChanged();
            RebuildCommandCatalog();
            FilterCommands();
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Apply);
        }
        else
        {
            Apply();
        }
    }

    private string ResolvePageUsage(string page)
    {
        if (_localization == null) return "";
        var key = page switch
        {
            NavigationPages.Dashboard => "pageUsage.dashboard",
            NavigationPages.GuidedCheck => "pageUsage.guidedCheck",
            NavigationPages.WorkflowSelection => "pageUsage.workflow",
            NavigationPages.HardwareHub => "pageUsage.hardwareHub",
            NavigationPages.DeviceHub => "pageUsage.deviceHub",
            NavigationPages.Report => "pageUsage.report",
            NavigationPages.History => "pageUsage.history",
            NavigationPages.Settings => "pageUsage.settings",
            "ShopCheckout" => "pageUsage.shopCheckout",
            NavigationPages.QuickTest => "pageUsage.quickTest",
            "Onboarding" => "pageUsage.onboarding",
            "Hardware" => "pageUsage.hardware",
            "AntiFake" => "pageUsage.antiFake",
            "BIOS" => "pageUsage.bios",
            "Battery" => "pageUsage.battery",
            "Storage" => "pageUsage.storage",
            "Benchmark" => "pageUsage.benchmark",
            "Temperature" => "pageUsage.temperature",
            "Keyboard" => "pageUsage.keyboard",
            "Touchpad" => "pageUsage.touchpad",
            "Camera" => "pageUsage.camera",
            "Microphone" => "pageUsage.microphone",
            "Speaker" => "pageUsage.speaker",
            "Display" => "pageUsage.display",
            "USB" => "pageUsage.usb",
            "Connectivity" => "pageUsage.connectivity",
            "DriverHealth" => "pageUsage.driverHealth",
            "StartupAudit" => "pageUsage.startupAudit",
            "GameCompatibility" => "pageUsage.gameCompat",
            "ChargerTest" => "pageUsage.charger",
            "Physical" => "pageUsage.physical",
            "Compare" => "pageUsage.compare",
            "License" => "pageUsage.windowsLicense",
            "ActiveWorkflow" => "pageUsage.activeWorkflow",
            "CpuThrottle" => "pageUsage.cpuThrottle",
            _ => null
        };
        if (key == null) return "";
        var text = _localization.Get(key);
        return text == key ? "" : text;
    }

    private string L(string key, string fallback)
    {
        if (_localization == null) return fallback;
        var v = _localization.Get(key);
        return v == key ? fallback : v;
    }

    private string ResolvePageTitle(string page)
    {
        if (_localization == null) return page;
        var key = page switch
        {
            NavigationPages.Dashboard => "nav.checkup",
            NavigationPages.GuidedCheck => "nav.guidedCheck",
            NavigationPages.WorkflowSelection => "nav.workflow",
            NavigationPages.HardwareHub => "nav.tools",
            NavigationPages.DeviceHub => "nav.tools",
            NavigationPages.Report => "nav.report",
            NavigationPages.History => "nav.history",
            NavigationPages.Settings => "nav.settings",
            "ShopCheckout" => "nav.shopCheckout",
            NavigationPages.QuickTest => "nav.quickTest",
            "Onboarding" => "nav.onboarding",
            "Hardware" => "page.hardware",
            "AntiFake" => "page.antiFake",
            "BIOS" => "page.bios",
            "Battery" => "page.battery",
            "Storage" => "page.storage",
            "Benchmark" => "page.benchmark",
            "Temperature" => "page.temperature",
            "Keyboard" => "page.keyboard",
            "Touchpad" => "page.touchpad",
            "Camera" => "page.camera",
            "Microphone" => "page.microphone",
            "Speaker" => "page.speaker",
            "Display" => "page.display",
            "USB" => "page.usb",
            "DriverHealth" => "page.driverHealth",
            "StartupAudit" => "page.startupAudit",
            "GameCompatibility" => "page.gameCompat",
            "ChargerTest" => "page.charger",
            "Connectivity" => "page.connectivity",
            "Physical" => "page.physical",
            "Compare" => "page.compare",
            "License" => "nav.windowsLicense",
            "ActiveWorkflow" => "page.activeWorkflow",
            "CpuThrottle" => "page.cpuThrottle",
            _ => null
        };
        if (key == null) return page;
        var title = _localization.Get(key);
        return title == key ? page : title;
    }

    private string BuildBreadcrumb(string page)
    {
        var title = ResolvePageTitle(page);
        var hub = page switch
        {
            "Hardware" or "AntiFake" or "BIOS" or "Battery" or "Storage" or "Benchmark"
                or "Temperature" or "DriverHealth" or "StartupAudit" or "GameCompatibility"
                or "CpuThrottle" or "ChargerTest"
                or "Keyboard" or "Touchpad" or "Camera" or "Microphone" or "Speaker"
                or "Display" or "USB" or "Connectivity" or "License" or "Physical"
                => ResolvePageTitle(NavigationPages.HardwareHub),
            "ShopCheckout" or "QuickTest" or "ActiveWorkflow"
                => ResolvePageTitle(NavigationPages.WorkflowSelection),
            "Compare"
                => ResolvePageTitle(NavigationPages.History),
            "Settings"
                => ResolvePageTitle(NavigationPages.Dashboard),
            _ => null
        };

        // Top-level tabs: no hub prefix
        if (hub == null || page is NavigationPages.Dashboard or NavigationPages.GuidedCheck
            or NavigationPages.WorkflowSelection or NavigationPages.HardwareHub
            or NavigationPages.DeviceHub or NavigationPages.Report or NavigationPages.History or NavigationPages.Onboarding)
            return title;

        return $"{hub}  ›  {title}";
    }

    private void RebuildCommandCatalog()
    {
        string Cat(string key, string fb) => L(key, fb);
        _allCommands = new List<CommandPaletteItem>
        {
            Item("Dashboard", Cat("nav.checkup", "Checkup"), Cat("cmd.cat.nav", "Navigation"), "home dashboard tổng quan kiểm tra máy", "\uE80F"),
            Item("GuidedCheck", Cat("nav.guidedCheck", "Guided Check"), Cat("cmd.cat.jobs", "Jobs"), "guided check mua bán sức khỏe kiểm tra nhanh", "\uE9D5", Cat("guidedCheck.subtitle", "All-in-one guided check")),
            Item("HardwareHub", Cat("nav.tools", "All Tools"), Cat("cmd.cat.nav", "Navigation"), "tools công cụ lẻ hardware phần cứng devices thiết bị", "\uE950"),
            Item("Report", Cat("nav.report", "Report"), Cat("cmd.cat.nav", "Navigation"), "report báo cáo export pdf", "\uE9F9"),
            Item("History", Cat("nav.history", "History"), Cat("cmd.cat.nav", "Navigation"), "history lịch sử", "\uE81C"),
            Item("Settings", Cat("nav.settings", "Settings"), Cat("cmd.cat.nav", "Navigation"), "settings cài đặt", "\uE713"),
            Item("Hardware", Cat("page.hardware", "Hardware scan"), Cat("cmd.cat.hardware", "Hardware"), "scan wmi cpu ram gpu", "\uE950"),
            Item("AntiFake", Cat("page.antiFake", "Anti-Fake"), Cat("cmd.cat.hardware", "Hardware"), "fake antifake giả mạo", "\uE83D"),
            Item("Battery", Cat("page.battery", "Battery"), Cat("cmd.cat.hardware", "Hardware"), "pin battery health", "\uE83F"),
            Item("ChargerTest", Cat("page.charger", "Charger"), Cat("cmd.cat.hardware", "Hardware"), "sạc nguồn adapter charger", "\uEBB1"),
            Item("Storage", Cat("page.storage", "Storage"), Cat("cmd.cat.hardware", "Hardware"), "ssd hdd ổ cứng storage", "\uEDA2"),
            Item("Benchmark", Cat("page.benchmark", "Benchmark"), Cat("cmd.cat.hardware", "Hardware"), "benchmark cpu gpu ram score", "\uE9D9"),
            Item("Temperature", Cat("page.temperature", "Temperature"), Cat("cmd.cat.hardware", "Hardware"), "nhiệt nhiệt độ thermal", "\uE9CA"),
            Item("CpuThrottle", Cat("page.cpuThrottle", "CPU Throttle"), Cat("cmd.cat.hardware", "Hardware"), "cpu throttle giảm xung quá nhiệt", "\uE9D9"),
            Item("DriverHealth", Cat("page.driverHealth", "Driver Health"), Cat("cmd.cat.hardware", "Hardware"), "driver trình điều khiển", "\uE7F4"),
            Item("StartupAudit", Cat("page.startupAudit", "Startup Audit"), Cat("cmd.cat.hardware", "Hardware"), "startup khởi động", "\uE7B5"),
            Item("BIOS", Cat("page.bios", "BIOS"), Cat("cmd.cat.hardware", "Hardware"), "bios uefi", "\uE964"),
            Item("GameCompatibility", Cat("page.gameCompat", "Game Compatibility"), Cat("cmd.cat.hardware", "Hardware"), "game chơi game", "\uE7FC"),
            Item("Display", Cat("page.display", "Display"), Cat("cmd.cat.devices", "Devices"), "màn hình display điểm chết", "\uE7F4"),
            Item("Keyboard", Cat("page.keyboard", "Keyboard"), Cat("cmd.cat.devices", "Devices"), "bàn phím keyboard", "\uE765"),
            Item("Touchpad", Cat("page.touchpad", "Touchpad"), Cat("cmd.cat.devices", "Devices"), "touchpad bàn di chuột", "\uEFA5"),
            Item("Speaker", Cat("page.speaker", "Speaker"), Cat("cmd.cat.devices", "Devices"), "loa speaker audio âm thanh", "\uE767"),
            Item("Microphone", Cat("page.microphone", "Microphone"), Cat("cmd.cat.devices", "Devices"), "mic micro thu âm", "\uE720"),
            Item("Camera", Cat("page.camera", "Camera"), Cat("cmd.cat.devices", "Devices"), "camera webcam", "\uE722"),
            Item("USB", Cat("page.usb", "USB"), Cat("cmd.cat.devices", "Devices"), "usb cổng", "\uE88E"),
            Item("Connectivity", Cat("page.connectivity", "Connectivity"), Cat("cmd.cat.devices", "Devices"), "wifi bluetooth mạng kết nối", "\uE703"),
            Item("License", Cat("nav.windowsLicense", "Windows License"), Cat("cmd.cat.devices", "Devices"), "bản quyền windows license", "\uE8D7"),
            Item("Physical", Cat("page.physical", "Physical Inspection"), Cat("cmd.cat.devices", "Devices"), "ngoại hình vỏ bản lề", "\uE773"),
        };
    }

    private static CommandPaletteItem Item(string page, string title, string category, string keywords, string icon, string? subtitle = null) =>
        new() { Page = page, Title = title, Category = category, Keywords = keywords, IconGlyph = icon, Subtitle = subtitle };

    partial void OnCommandPaletteQueryChanged(string value) => FilterCommands();

    private void FilterCommands()
    {
        var q = (CommandPaletteQuery ?? "").Trim().ToLowerInvariant();
        FilteredCommands.Clear();

        IEnumerable<CommandPaletteItem> src = _allCommands;
        if (!string.IsNullOrEmpty(q))
        {
            src = src.Where(c => c.SearchBlob.Contains(q));
        }
        else
        {
            // Empty query: recent destinations first, then catalog
            var recent = _serviceProvider?.GetService<ISettingsService>()?.Settings.RecentPages
                         ?? new List<string>();
            var recentItems = new List<CommandPaletteItem>();
            foreach (var page in recent)
            {
                var hit = _allCommands.FirstOrDefault(c =>
                    string.Equals(c.Page, page, StringComparison.OrdinalIgnoreCase));
                if (hit != null && recentItems.All(r => r.Page != hit.Page))
                {
                    recentItems.Add(new CommandPaletteItem
                    {
                        Page = hit.Page,
                        Title = hit.Title,
                        Category = L("cmd.cat.recent", "Recent"),
                        Keywords = hit.Keywords,
                        IconGlyph = hit.IconGlyph,
                        Subtitle = hit.Subtitle
                    });
                }
            }
            var rest = _allCommands.Where(c => recentItems.All(r => r.Page != c.Page));
            src = recentItems.Concat(rest);
        }

        foreach (var item in src.Take(12))
            FilteredCommands.Add(item);
        SelectedCommand = FilteredCommands.FirstOrDefault();
    }

    [RelayCommand]
    private void OpenCommandPalette()
    {
        if (_allCommands.Count == 0)
            RebuildCommandCatalog();
        CommandPaletteQuery = "";
        FilterCommands();
        IsCommandPaletteOpen = true;
    }

    [RelayCommand]
    private void CloseCommandPalette()
    {
        IsCommandPaletteOpen = false;
        CommandPaletteQuery = "";
    }

    [RelayCommand]
    private void ExecuteSelectedCommand()
    {
        if (SelectedCommand == null) return;
        var page = SelectedCommand.Page;
        CloseCommandPalette();
        NavigateTo(page);
    }

    [RelayCommand]
    private void ExecuteCommandItem(CommandPaletteItem? item)
    {
        if (item == null) return;
        CloseCommandPalette();
        NavigateTo(item.Page);
    }

    [RelayCommand]
    private void CommandPaletteMoveSelection(string direction)
    {
        if (FilteredCommands.Count == 0) return;
        var idx = SelectedCommand == null ? 0 : FilteredCommands.IndexOf(SelectedCommand);
        if (idx < 0) idx = 0;
        if (string.Equals(direction, "up", StringComparison.OrdinalIgnoreCase))
            idx = Math.Max(0, idx - 1);
        else
            idx = Math.Min(FilteredCommands.Count - 1, idx + 1);
        SelectedCommand = FilteredCommands[idx];
    }

    public void SetCompactNav(bool compact) => IsCompactNav = compact;

    public void SetViewportMode(bool compact, bool narrow)
    {
        IsCompactNav = compact;
        IsNarrowViewport = narrow;
    }

    public void StartInitialOnboarding()
    {
        if (_disposed) return;

        CleanupCurrentView();
        _navigationHistory.Clear();
        CanGoBack = false;
        CurrentPage = NavigationPages.Onboarding;
        CurrentView = GetViewModelForPage(NavigationPages.Onboarding);
    }

    [RelayCommand]
    private void NavigateTo(string page)
    {
        if (_disposed || string.IsNullOrWhiteSpace(page)) return;
        if (string.Equals(page, "WiFi", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(page, "Bluetooth", StringComparison.OrdinalIgnoreCase))
        {
            page = NavigationPages.Connectivity;
        }
        if (CurrentPage == page) return;

        IsReturningToGuidedCheck = false;
        CleanupCurrentView();
        
        if (CurrentPage == NavigationPages.Onboarding)
        {
            _navigationHistory.Clear();
        }
        else
        {
            _navigationHistory.Push(CurrentPage);
        }
        CanGoBack = _navigationHistory.Count > 0;
        CurrentPage = page;
        
        CurrentView = GetViewModelForPage(page);
        NotifyGuidedPeripheralBarChanged();
        RememberRecentPage(page);
        
        // If navigating to QuickTest / GuidedCheck, save reference
        if (page == "QuickTest" && CurrentView is QuickTestWizardViewModel wizard)
        {
            _activeQuickTestWizard = wizard;
        }
        else if (page == NavigationPages.GuidedCheck && CurrentView is GuidedCheckViewModel guided)
        {
            _activeGuidedCheck = guided;
            guided.RefreshFromStore();
        }
    }

    private void RememberRecentPage(string page)
    {
        try
        {
            var settings = _serviceProvider?.GetService<ISettingsService>();
            if (settings == null) return;
            settings.Settings.RecentPages ??= new List<string>();
            settings.Settings.RecentPages.RemoveAll(p =>
                string.Equals(p, page, StringComparison.OrdinalIgnoreCase));
            settings.Settings.RecentPages.Insert(0, page);
            if (settings.Settings.RecentPages.Count > 8)
                settings.Settings.RecentPages = settings.Settings.RecentPages.Take(8).ToList();
            settings.Save();
        }
        catch
        {
            // non-critical
        }
    }

    [RelayCommand]
    private void GoBack()
    {
        if (_navigationHistory.Count > 0)
        {
            var isSubReturn = IsReturningToGuidedCheck;
            CleanupCurrentView(isQuickTestSubNavigation: isSubReturn);
            
            var previousPage = _navigationHistory.Pop();
            if (previousPage == NavigationPages.GuidedCheck)
                IsReturningToGuidedCheck = false;
            CurrentPage = previousPage;
            CurrentView = GetViewModelForPage(previousPage);
            if (previousPage == NavigationPages.QuickTest && CurrentView is QuickTestWizardViewModel wizard)
            {
                _activeQuickTestWizard = wizard;
            }
            else if (previousPage == NavigationPages.GuidedCheck && CurrentView is GuidedCheckViewModel guided)
            {
                _activeGuidedCheck = guided;
                guided.RefreshFromStore();
            }
            CanGoBack = _navigationHistory.Count > 0;
            NotifyGuidedPeripheralBarChanged();
        }
    }

    [RelayCommand]
    private void GoHome()
    {
        IsReturningToGuidedCheck = false;
        CleanupCurrentView();

        _activeQuickTestWizard?.StopTestCommand.Execute(null);
        _quickTestNav?.EndQuickTestMode();
        _activeQuickTestWizard?.Dispose();
        _activeQuickTestWizard = null;
        // Leaving the guided flow for good: unsubscribe from LanguageChanged/store events (P2-03).
        _activeGuidedCheck?.Dispose();
        _activeGuidedCheck = null;

        _navigationHistory.Clear();
        CurrentPage = NavigationPages.Dashboard;
        CurrentView = _serviceProvider?.GetService<DashboardViewModel>();
        CanGoBack = false;
        NotifyGuidedPeripheralBarChanged();
    }

    /// <summary>
    /// Stops hardware preview/playback for the leaving view.
    /// ViewModel.Dispose must NOT dispose DI Singleton services.
    /// </summary>
    private void CleanupCurrentView(bool isQuickTestSubNavigation = false)
    {
        if (CurrentView is CameraTestViewModel cameraVm)
        {
            TaskHelpers.SafeFireAndForget(cameraVm.DeactivateAsync(), "MainViewModel.CameraDeactivate");
        }
        else if (CurrentView is SpeakerTestViewModel speakerVm)
        {
            TaskHelpers.SafeFireAndForget(speakerVm.StopAsync(), "MainViewModel.SpeakerStop");
        }
        else if (CurrentView is MicrophoneTestViewModel micVm)
        {
            micVm.Deactivate();
        }
        else if (CurrentView is KeyboardTestViewModel keyboardVm)
        {
            // WPF may keep the outgoing DataTemplate alive instead of raising
            // Unloaded immediately. End the capture session explicitly so the
            // shared report can never remain in the Running state.
            keyboardVm.StopTestCommand.Execute(null);
        }
        else if (CurrentView is TouchpadTestViewModel touchpadVm)
        {
            if (touchpadVm.IsTesting)
                touchpadVm.StopTestCommand.Execute(null);
        }
        else if (CurrentView is TemperatureViewModel tempVm)
        {
            tempVm.Deactivate();
        }
        else if (CurrentView is ChargerTestViewModel chargerVm)
        {
            chargerVm.Deactivate();
        }
        else if (CurrentView is BenchmarkViewModel benchVm)
        {
            benchVm.Deactivate();
        }
        else if (CurrentView is BatteryTestViewModel batteryVm)
        {
            batteryVm.Deactivate();
        }
        else if (CurrentView is StorageTestViewModel storageVm)
        {
            storageVm.StopTestCommand.Execute(null);
        }
        else if (CurrentView is ConnectivityViewModel connVm)
        {
            connVm.Deactivate();
        }
        else if (CurrentView is DriverHealthViewModel driverVm)
        {
            driverVm.CancelCommand.Execute(null);
        }
        else if (CurrentView is StartupAuditViewModel startupVm)
        {
            startupVm.CancelCommand.Execute(null);
        }
        else if (CurrentView is ShopCheckoutViewModel checkoutVm)
        {
            checkoutVm.Deactivate();
        }
        else if (CurrentView is AntiFakeViewModel antiFakeVm)
        {
            antiFakeVm.Deactivate();
        }
        else if (CurrentView is LicenseCheckViewModel licenseVm)
        {
            licenseVm.Deactivate();
        }
        else if (!isQuickTestSubNavigation && CurrentView is GuidedCheckViewModel guidedVm)
        {
            guidedVm.Deactivate();
        }

        if (!isQuickTestSubNavigation)
        {
            if (CurrentView is QuickTestWizardViewModel wizardVm)
            {
                wizardVm.StopTestCommand.Execute(null);
                _quickTestNav?.EndQuickTestMode();
                wizardVm.Dispose();
                if (_activeQuickTestWizard != null && !ReferenceEquals(_activeQuickTestWizard, wizardVm))
                {
                    _activeQuickTestWizard.StopTestCommand.Execute(null);
                    _activeQuickTestWizard.Dispose();
                }
                _activeQuickTestWizard = null;
            }
            else if (_activeQuickTestWizard != null)
            {
                _activeQuickTestWizard.StopTestCommand.Execute(null);
                _quickTestNav?.EndQuickTestMode();
                _activeQuickTestWizard.Dispose();
                _activeQuickTestWizard = null;
            }

            if (CurrentView is KeyboardTestViewModel kbVm)
                kbVm.NotifyQuickTestModeChanged();
        }
    }

    [RelayCommand]
    private void RunAutoTest()
    {
        NavigateTo("Report");
    }

    [RelayCommand]
    private void OpenUrl(string? url)
    {
        if (!string.IsNullOrWhiteSpace(url))
            UrlHelper.OpenUrl(url);
    }

    private object? GetViewModelForPage(string page)
    {
        return page switch
        {
            "Dashboard" => _serviceProvider?.GetService<DashboardViewModel>(),
            "Hardware" => _serviceProvider?.GetService<HardwareViewModel>(),
            "AntiFake" => _serviceProvider?.GetService<AntiFakeViewModel>(),
            "License" => _serviceProvider?.GetService<LicenseCheckViewModel>(),
            "Physical" => _serviceProvider?.GetService<PhysicalInspectionViewModel>(),
            "BIOS" => _serviceProvider?.GetService<BIOSCheckViewModel>(),
            "Keyboard" => ActivateKeyboard(_serviceProvider?.GetService<KeyboardTestViewModel>()),
            "Temperature" => ActivateTemperature(_serviceProvider?.GetService<TemperatureViewModel>()),
            "Display" => _serviceProvider?.GetService<DisplayTestViewModel>(),
            "Speaker" => _serviceProvider?.GetService<SpeakerTestViewModel>(),
            "Microphone" => _serviceProvider?.GetService<MicrophoneTestViewModel>(),
            "Camera" => _serviceProvider?.GetService<CameraTestViewModel>(),
            "Touchpad" => _serviceProvider?.GetService<TouchpadTestViewModel>(),
            "USB" => _serviceProvider?.GetService<USBTestViewModel>(),
            "Storage" => _serviceProvider?.GetService<StorageTestViewModel>(),
            "Battery" => ActivateBattery(_serviceProvider?.GetService<BatteryTestViewModel>()),
            "ChargerTest" => ActivateCharger(_serviceProvider?.GetService<ChargerTestViewModel>()),
            "Benchmark" => _serviceProvider?.GetService<BenchmarkViewModel>(),
            "Report" => _serviceProvider?.GetService<ReportViewModel>(),
            "Connectivity" or "WiFi" or "Bluetooth" => _serviceProvider?.GetService<ConnectivityViewModel>(),
            "WorkflowSelection" => _serviceProvider?.GetService<WorkflowSelectionViewModel>(),
            "HardwareHub" => _serviceProvider?.GetService<HardwareHubViewModel>(),
            "DeviceHub" => _serviceProvider?.GetService<DeviceHubViewModel>(),
            "ActiveWorkflow" => _serviceProvider?.GetService<ActiveWorkflowViewModel>(),
            "GameCompatibility" => _serviceProvider?.GetService<GameCompatibilityViewModel>(),
            "DriverHealth" => _serviceProvider?.GetService<DriverHealthViewModel>(),
            "StartupAudit" => _serviceProvider?.GetService<StartupAuditViewModel>(),
            "Settings" => _serviceProvider?.GetService<SettingsViewModel>(),
            "History" => _serviceProvider?.GetService<HistoryViewModel>(),
            "Compare" => _serviceProvider?.GetService<CompareViewModel>(),
            "Onboarding" => _serviceProvider?.GetService<OnboardingViewModel>(),
            "QuickTest" => _activeQuickTestWizard ?? _serviceProvider?.GetService<QuickTestWizardViewModel>(),
            "GuidedCheck" => ActivateGuided(_activeGuidedCheck ?? _serviceProvider?.GetService<GuidedCheckViewModel>()),
            "ShopCheckout" => _serviceProvider?.GetService<ShopCheckoutViewModel>(),
            _ => _serviceProvider?.GetService<DashboardViewModel>()
        };
    }

    private GuidedCheckViewModel? ActivateGuided(GuidedCheckViewModel? vm)
    {
        if (vm == null) return null;
        _activeGuidedCheck = vm;
        vm.Activate();
        return vm;
    }

    private static KeyboardTestViewModel? ActivateKeyboard(KeyboardTestViewModel? vm)
    {
        vm?.NotifyQuickTestModeChanged();
        return vm;
    }

    private static TemperatureViewModel? ActivateTemperature(TemperatureViewModel? vm)
    {
        vm?.Activate();
        return vm;
    }

    private static BatteryTestViewModel? ActivateBattery(BatteryTestViewModel? vm)
    {
        vm?.Activate();
        return vm;
    }

    private static ChargerTestViewModel? ActivateCharger(ChargerTestViewModel? vm)
    {
        vm?.Activate();
        return vm;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _activeQuickTestWizard?.Dispose();
        _activeQuickTestWizard = null;
        _activeGuidedCheck?.Dispose();
        _activeGuidedCheck = null;
        if (_settingsService != null)
            _settingsService.SettingsChanged -= OnSettingsChanged;
        if (_localization != null)
            _localization.LanguageChanged -= UpdateTabLabels;
        if (_quickTestNav != null)
        {
            _quickTestNav.NavigateToTestRequested -= OnNavigateToTestRequested;
            _quickTestNav.NavigateBackToWizardRequested -= OnNavigateBackToWizardRequested;
        }
        GC.SuppressFinalize(this);
    }
}
