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
    [NotifyPropertyChangedFor(nameof(IsHardwareHub))]
    [NotifyPropertyChangedFor(nameof(IsDeviceHub))]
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
    public bool IsHardwareHub => CurrentPage is NavigationPages.HardwareHub
        or "Hardware" or "AntiFake" or "BIOS" or "Battery" or "Storage" or "Benchmark"
        or "Temperature" or "DriverHealth" or "StartupAudit" or "GameCompatibility"
        or "CpuThrottle" or "ChargerTest";
    public bool IsDeviceHub => CurrentPage is NavigationPages.DeviceHub
        or "Keyboard" or "Touchpad" or "Camera" or "Microphone" or "Speaker"
        or "Display" or "USB" or "Connectivity" or "License";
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

    /// <summary>True when inspecting a peripheral from GuidedCheck Step 3, showing quick return bar.</summary>
    [ObservableProperty]
    private bool _isReturningToGuidedCheck;

    private readonly IServiceProvider? _serviceProvider;
    private readonly ILocalizationService? _localization;
    private readonly IQuickTestNavigationService? _quickTestNav;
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
        var winPe = _serviceProvider?.GetService<IWinPeEnvironment>() ?? WinPeEnvironment.Current;
        _isSimpleMode = AppSettings.ResolveIsSimpleMode(settings?.Settings.UiMode, winPe.IsWinPe);

        CurrentPage = NavigationPages.Dashboard;
        CurrentView = _serviceProvider?.GetService<DashboardViewModel>();
        CanGoBack = false;
        RebuildCommandCatalog();
        FilterCommands();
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
            if (preset is { } p)
                vm.SelectPreset(p);
        }
        CurrentView = vm;
        RememberRecentPage(NavigationPages.GuidedCheck);
    }

    public void OpenPeripheralTestFromGuidedCheck(GuidedCheckViewModel owner, string targetPage)
    {
        if (_disposed || string.IsNullOrWhiteSpace(targetPage)) return;
        _activeGuidedCheck = owner;
        CleanupCurrentView(isQuickTestSubNavigation: true);
        IsReturningToGuidedCheck = true;
        _navigationHistory.Push(NavigationPages.GuidedCheck);
        CanGoBack = _navigationHistory.Count > 0;
        CurrentPage = targetPage;
        CurrentView = GetViewModelForPage(targetPage);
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
            vm.RefreshFromStore();
        }
        CurrentView = vm;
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
            TabHome = _localization.Get("nav.home");
            TabWorkflow = _localization.Get("nav.workflow");
            TabHardware = _localization.Get("nav.hardware");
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
            NavigationPages.Dashboard => "nav.home",
            NavigationPages.GuidedCheck => "nav.guidedCheck",
            NavigationPages.WorkflowSelection => "nav.workflow",
            NavigationPages.HardwareHub => "nav.hardware",
            NavigationPages.DeviceHub => "nav.devices",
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
                => ResolvePageTitle(NavigationPages.HardwareHub),
            "Keyboard" or "Touchpad" or "Camera" or "Microphone" or "Speaker"
                or "Display" or "USB" or "Connectivity" or "License"
                => ResolvePageTitle(NavigationPages.DeviceHub),
            "ShopCheckout" or "QuickTest" or "Physical" or "ActiveWorkflow"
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
            Item("Dashboard", Cat("nav.home", "Home"), Cat("cmd.cat.nav", "Navigation"), "home dashboard tổng quan", "\uE80F"),
            Item("GuidedCheck", Cat("nav.guidedCheck", "Guided Check"), Cat("cmd.cat.jobs", "Jobs"), "guided check mua bán sức khỏe kiểm tra nhanh", "\uE9D5", Cat("guidedCheck.subtitle", "All-in-one guided check")),
            Item("WorkflowSelection", Cat("nav.workflow", "Workflow"), Cat("cmd.cat.nav", "Navigation"), "workflow quy trình", "\uE9D5"),
            Item("HardwareHub", Cat("nav.hardware", "Hardware"), Cat("cmd.cat.nav", "Navigation"), "hardware phần cứng hub", "\uE950"),
            Item("DeviceHub", Cat("nav.devices", "Devices"), Cat("cmd.cat.nav", "Navigation"), "devices thiết bị", "\uE772"),
            Item("Report", Cat("nav.report", "Report"), Cat("cmd.cat.nav", "Navigation"), "report báo cáo export pdf", "\uE9F9"),
            Item("History", Cat("nav.history", "History"), Cat("cmd.cat.nav", "Navigation"), "history lịch sử", "\uE81C"),
            Item("Settings", Cat("nav.settings", "Settings"), Cat("cmd.cat.nav", "Navigation"), "settings cài đặt", "\uE713"),
            Item("ShopCheckout", Cat("nav.shopCheckout", "Shop Checkout"), Cat("cmd.cat.jobs", "Jobs"), "checkout shop máy bán mua", "\uE7BF", Cat("dashboard.recommendCheckoutDesc", "4-step suite")),
            Item("QuickTest", Cat("nav.quickTest", "Quick Test"), Cat("cmd.cat.jobs", "Jobs"), "quick test kiểm tra nhanh", "\uE768"),
            Item("Hardware", Cat("page.hardware", "Hardware scan"), Cat("cmd.cat.hardware", "Hardware"), "scan wmi cpu ram gpu", "\uE950"),
            Item("AntiFake", Cat("page.antiFake", "Anti-Fake"), Cat("cmd.cat.hardware", "Hardware"), "fake antifake giả mạo", "\uE83D"),
            Item("Battery", Cat("page.battery", "Battery"), Cat("cmd.cat.hardware", "Hardware"), "pin battery health", "\uE83F"),
            Item("Storage", Cat("page.storage", "Storage"), Cat("cmd.cat.hardware", "Hardware"), "ssd hdd smart storage", "\uEDA2"),
            Item("Benchmark", Cat("page.benchmark", "Benchmark"), Cat("cmd.cat.hardware", "Hardware"), "benchmark cpu score", "\uE9D9"),
            Item("Temperature", Cat("page.temperature", "Temperature"), Cat("cmd.cat.hardware", "Hardware"), "nhiệt nhiệt độ thermal", "\uE9CA"),
            Item("DriverHealth", Cat("page.driverHealth", "Driver Health"), Cat("cmd.cat.hardware", "Hardware"), "driver pnp", "\uE7F4"),
            Item("StartupAudit", Cat("page.startupAudit", "Startup Audit"), Cat("cmd.cat.hardware", "Hardware"), "startup khởi động", "\uE7B5"),
            Item("BIOS", Cat("page.bios", "BIOS"), Cat("cmd.cat.hardware", "Hardware"), "bios uefi", "\uE964"),
            Item("Keyboard", Cat("page.keyboard", "Keyboard"), Cat("cmd.cat.devices", "Devices"), "bàn phím keyboard", "\uE765"),
            Item("Touchpad", Cat("page.touchpad", "Touchpad"), Cat("cmd.cat.devices", "Devices"), "touchpad", "\uEFA5"),
            Item("Camera", Cat("page.camera", "Camera"), Cat("cmd.cat.devices", "Devices"), "camera webcam", "\uE722"),
            Item("Microphone", Cat("page.microphone", "Microphone"), Cat("cmd.cat.devices", "Devices"), "mic micro", "\uE720"),
            Item("Speaker", Cat("page.speaker", "Speaker"), Cat("cmd.cat.devices", "Devices"), "loa speaker audio", "\uE767"),
            Item("Display", Cat("page.display", "Display"), Cat("cmd.cat.devices", "Devices"), "màn hình display", "\uE7F4"),
            Item("USB", Cat("page.usb", "USB"), Cat("cmd.cat.devices", "Devices"), "usb", "\uE88E"),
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
        }
    }

    [RelayCommand]
    private void GoHome()
    {
        IsReturningToGuidedCheck = false;
        CleanupCurrentView();

        _activeQuickTestWizard?.StopTestCommand.Execute(null);
        _quickTestNav?.EndQuickTestMode();
        _activeQuickTestWizard = null;
        _activeGuidedCheck?.Deactivate();
        _activeGuidedCheck = null;

        _navigationHistory.Clear();
        CurrentPage = NavigationPages.Dashboard;
        CurrentView = _serviceProvider?.GetService<DashboardViewModel>();
        CanGoBack = false;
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
                _activeQuickTestWizard = null;
            }
            else if (_activeQuickTestWizard != null)
            {
                _activeQuickTestWizard.StopTestCommand.Execute(null);
                _quickTestNav?.EndQuickTestMode();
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
            "Battery" => _serviceProvider?.GetService<BatteryTestViewModel>(),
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
            "GuidedCheck" => _activeGuidedCheck ?? _serviceProvider?.GetService<GuidedCheckViewModel>(),
            "ShopCheckout" => _serviceProvider?.GetService<ShopCheckoutViewModel>(),
            _ => _serviceProvider?.GetService<DashboardViewModel>()
        };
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

    private static ChargerTestViewModel? ActivateCharger(ChargerTestViewModel? vm)
    {
        vm?.Activate();
        return vm;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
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
