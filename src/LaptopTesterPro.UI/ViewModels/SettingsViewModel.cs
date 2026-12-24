using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LaptopTesterPro.UI.ViewModels;

public partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsService _settingsService;
    private readonly ILocalizationService _localization;
    private readonly ITestHistoryService? _historyService;
    private readonly IFeedbackService? _feedbackService;
    private readonly IAppDataPathResolver _pathResolver;
    private readonly IWinPeEnvironment _winPe;

    private bool _isLoadingSettings;
    private bool _disposed;

    /// <summary>Brand + version for About card.</summary>
    public string AppDisplayName => $"LaptopTester v{UpdateService.CurrentVersion}";

    public bool IsWinPe => _winPe.IsWinPe;
    public bool HasUnreadableDpapiTokens => _settingsService.HasUnreadableDpapiTokens;
    public string DpapiWarningText => _localization.Get("Settings.DpapiMachineBoundWarning");
    public string PortableStorageText
    {
        get
        {
            var dir = _pathResolver.GetWritableDataDirectory();
            if (string.IsNullOrEmpty(dir))
                return string.Format(_localization.Get("Settings.PortableModeDesc"), "Read-Only");
            return string.Format(_localization.Get("Settings.PortableModeDesc"), dir);
        }
    }

    [ObservableProperty] private bool _isVietnamese = true;
    [ObservableProperty] private bool _isEnglish = false;
    [ObservableProperty] private bool _isSimpleMode = true;
    [ObservableProperty] private bool _isProMode = false;
    [ObservableProperty] private bool _isThemeDark = true;
    [ObservableProperty] private bool _isThemeLight = false;
    [ObservableProperty] private bool _isThemeSystem = false;
    [ObservableProperty] private bool _enableKeyboardShortcuts = true;
    [ObservableProperty] private int _totalTestsRun = 0;
    [ObservableProperty] private string _lastTestDate = "";
    
    // Localized labels
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _subtitle = "";
    [ObservableProperty] private string _lblInterface = "";
    [ObservableProperty] private string _lblDarkMode = "";
    [ObservableProperty] private string _lblDarkModeDesc = "";
    [ObservableProperty] private string _lblLanguage = "";
    [ObservableProperty] private string _lblLanguageDesc = "";
    [ObservableProperty] private string _lblShortcuts = "";
    [ObservableProperty] private string _lblEnableShortcuts = "";
    [ObservableProperty] private string _lblEnableShortcutsDesc = "";
    [ObservableProperty] private string _lblShortcutsList = "";
    [ObservableProperty] private string _lblGuide = "";
    [ObservableProperty] private string _lblShowGuide = "";
    [ObservableProperty] private string _lblShowGuideDesc = "";
    [ObservableProperty] private string _lblViewGuide = "";
    [ObservableProperty] private string _lblData = "";
    [ObservableProperty] private string _lblTotalTests = "";
    [ObservableProperty] private string _lblOpenFolder = "";
    [ObservableProperty] private string _lblClearHistory = "";
    [ObservableProperty] private string _lblAbout = "";
    [ObservableProperty] private string _lblDeveloper = "";
    [ObservableProperty] private string _lblCredits = "";
    [ObservableProperty] private string _lblCreditsDesc = "";
    [ObservableProperty] private string _totalTestsDisplay = "";
    [ObservableProperty] private string _lastTestDisplay = "";
    [ObservableProperty] private string _versionDisplay = "";
    
    // Shortcut labels
    [ObservableProperty] private string _lblHome = "";
    [ObservableProperty] private string _lblWorkflow = "";
    [ObservableProperty] private string _lblHardware = "";
    [ObservableProperty] private string _lblDevices = "";
    [ObservableProperty] private string _lblReport = "";
    [ObservableProperty] private string _lblSettings = "";
    [ObservableProperty] private string _lblHistory = "";
    [ObservableProperty] private string _lblBack = "";
    
    // AI Settings
    [ObservableProperty] private string _cloudflareAccountId = "";
    [ObservableProperty] private string _cloudflareApiToken = "";
    [ObservableProperty] private bool _enableAiAdvice = false; // Default OFF - user must configure API
    [ObservableProperty] private string _aiConfigStatus = "";
    [ObservableProperty] private string _aiProvider = LlmProviderCatalog.Cloudflare;
    [ObservableProperty] private string _aiModel = "";
    [ObservableProperty] private string _aiBaseUrl = "";
    [ObservableProperty] private bool _showAiAccountId = true;
    [ObservableProperty] private bool _showAiBaseUrl = false;
    [ObservableProperty] private string _aiProviderDocsUrl = "";
    [ObservableProperty] private string _aiProviderHint = "";

    /// <summary>Provider list for Settings ComboBox (Id + DisplayName).</summary>
    public IReadOnlyList<LlmProviderCatalog.ProviderDef> AiProviders => LlmProviderCatalog.All;

    /// <summary>Free/public-friendly presets shown as one-click suggestions.</summary>
    public IReadOnlyList<LlmProviderCatalog.ProviderDef> FreeAiPresets => LlmProviderCatalog.FreeTierSuggestions;

    /// <summary>When true, report exports mask serial/MAC for buyer sharing.</summary>
    [ObservableProperty] private bool _maskSensitiveData = false;

    /// <summary>When true, show short usage tip banner above each page.</summary>
    [ObservableProperty] private bool _showPageUsageHints = true;

    /// <summary>When true, sends anonymous hashed installation/session counts.</summary>
    [ObservableProperty] private bool _enableAnonymousUsageMetrics = true;

    /// <summary>When true, proportionally scales workspace UI to fit any window size.</summary>
    [ObservableProperty] private bool _autoFitWindow = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StarButtonText))]
    private bool _hasStarredRepo;

    [ObservableProperty] private string _starStatusText = "";
    [ObservableProperty] private bool _hasCommunityStats;
    [ObservableProperty] private string _communityStatsDisplay = "";

    public string StarButtonText => HasStarredRepo
        ? (_localization.Get("sidebar.starred") is var s && s != "sidebar.starred" ? s : "Starred ★")
        : (_localization.Get("sidebar.starGitHub") is var g && g != "sidebar.starGitHub" ? g : "Star on GitHub");

    // Manual update check
    [ObservableProperty] private bool _isCheckingUpdate;
    [ObservableProperty] private string _updateCheckStatus = "";

    // Feedback is sent by the backend through Gmail SMTP. No SMTP credential is
    // stored in or delivered to the desktop application.
    [ObservableProperty] private string _feedbackCategory = "bug";
    [ObservableProperty] private string _feedbackSubject = "";
    [ObservableProperty] private string _feedbackMessage = "";
    [ObservableProperty] private string _feedbackReplyToEmail = "";
    [ObservableProperty] private bool _isSendingFeedback;
    [ObservableProperty] private string _feedbackStatus = "";

    public ObservableCollection<FeedbackCategoryOption> FeedbackCategories { get; } = new();

    public SettingsViewModel(
        ISettingsService settingsService,
        ILocalizationService localization,
        ITestHistoryService? historyService = null,
        IFeedbackService? feedbackService = null,
        IAppDataPathResolver? pathResolver = null,
        IWinPeEnvironment? winPe = null)
    {
        _settingsService = settingsService;
        _localization = localization;
        _historyService = historyService;
        _feedbackService = feedbackService;
        _pathResolver = pathResolver ?? AppDataPathResolver.Current;
        _winPe = winPe ?? WinPeEnvironment.Current;
        _localization.LanguageChanged += OnLanguageChanged;
        _settingsService.SettingsChanged += OnExternalSettingsChanged;
        if (_historyService != null)
            _historyService.HistoryChanged += OnHistoryChanged;
        LoadSettings();
        UpdateLabels();
    }

    private void OnExternalSettingsChanged(object? sender, EventArgs e)
    {
        if (_disposed || _isLoadingSettings) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() =>
            {
                if (!_disposed && !_isLoadingSettings) LoadSettings();
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            LoadSettings();
        }
    }

    private void OnLanguageChanged()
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
                if (!_disposed) UpdateLabels();
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            UpdateLabels();
        }
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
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
                if (!_disposed) RefreshHistory();
            });
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            RefreshHistory();
        }
    }

    [RelayCommand]
    private async Task SendFeedbackAsync()
    {
        if (IsSendingFeedback || _feedbackService is null) return;

        var subject = FeedbackSubject.Trim();
        var message = FeedbackMessage.Trim();
        if (subject.Length < 3 || message.Length < 10)
        {
            FeedbackStatus = _localization.Get("settings.feedbackInvalid");
            return;
        }

        IsSendingFeedback = true;
        FeedbackStatus = _localization.Get("settings.feedbackSending");
        try
        {
            var result = await _feedbackService.SendAsync(new FeedbackSubmission(
                FeedbackCategory,
                subject,
                message,
                FeedbackReplyToEmail,
                UpdateService.CurrentVersion,
                IsEnglish ? "en" : "vi",
                $"{Environment.OSVersion.VersionString}; {Environment.Is64BitOperatingSystem}; {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}"));

            FeedbackStatus = result.Success
                ? _localization.Get("settings.feedbackSent")
                : result.ErrorCode switch
                {
                    "RATE_LIMITED" => _localization.Get("settings.feedbackRateLimited"),
                    "NETWORK_ERROR" or "TIMEOUT" => _localization.Get("settings.feedbackNetworkError"),
                    "INVALID_INPUT" => _localization.Get("settings.feedbackInvalid"),
                    _ => _localization.Get("settings.feedbackError")
                };

            if (result.Success)
            {
                FeedbackSubject = "";
                FeedbackMessage = "";
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[Settings] Feedback submission failed");
            FeedbackStatus = _localization.Get("settings.feedbackError");
        }
        finally
        {
            IsSendingFeedback = false;
        }
    }

    private void LoadSettings()
    {
        _isLoadingSettings = true;
        try
        {
            var settings = _settingsService.Settings;
            IsVietnamese = settings.Language == "vi";
            IsEnglish = settings.Language == "en";
            var simple = AppSettings.ResolveIsSimpleMode(settings.UiMode, _winPe.IsWinPe);
            IsSimpleMode = simple;
            IsProMode = !simple;
            var theme = settings.Theme ?? ThemeManager.Dark;
            IsThemeDark = string.Equals(theme, ThemeManager.Dark, StringComparison.OrdinalIgnoreCase);
            IsThemeLight = string.Equals(theme, ThemeManager.Light, StringComparison.OrdinalIgnoreCase);
            IsThemeSystem = string.Equals(theme, ThemeManager.System, StringComparison.OrdinalIgnoreCase);
            if (!IsThemeDark && !IsThemeLight && !IsThemeSystem)
                IsThemeDark = true;
            EnableKeyboardShortcuts = settings.EnableKeyboardShortcuts;
            RefreshHistory();

            // AI Settings - Default OFF
            CloudflareAccountId = settings.CloudflareAccountId ?? "";
            CloudflareApiToken = settings.CloudflareApiToken ?? "";
            AiProvider = string.IsNullOrWhiteSpace(settings.AiProvider) ? LlmProviderCatalog.Cloudflare : settings.AiProvider;
            AiModel = settings.AiModel ?? "";
            AiBaseUrl = settings.AiBaseUrl ?? "";
            ApplyProviderUi();
            var def = LlmProviderCatalog.Get(AiProvider);
            EnableAiAdvice = LlmProviderCatalog.IsConfigured(
                def, settings.EnableAiAdvice, CloudflareApiToken, CloudflareAccountId, AiBaseUrl, AiModel)
                && settings.EnableAiAdvice;
            MaskSensitiveData = settings.MaskSensitiveData;
            ShowPageUsageHints = settings.ShowPageUsageHints;
            EnableAnonymousUsageMetrics = settings.EnableAnonymousUsageMetrics;
            AutoFitWindow = settings.AutoFitWindow;
            HasStarredRepo = settings.HasStarredRepo;
            UpdateCommunityStatsDisplay();
            UpdateAiConfigStatus();
        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    private void UpdateLabels()
    {
        RefreshFeedbackCategories();
        Title = _localization.Get("settings.title");
        Subtitle = _localization.Get("settings.subtitle");
        LblInterface = _localization.Get("settings.interface");
        LblDarkMode = _localization.Get("settings.darkMode");
        LblDarkModeDesc = _localization.Get("settings.darkModeDesc");
        LblLanguage = _localization.Get("settings.language");
        LblLanguageDesc = _localization.Get("settings.languageDesc");
        LblShortcuts = _localization.Get("settings.shortcuts");
        LblEnableShortcuts = _localization.Get("settings.enableShortcuts");
        LblEnableShortcutsDesc = _localization.Get("settings.enableShortcutsDesc");
        LblShortcutsList = _localization.Get("settings.shortcutsList");
        LblGuide = _localization.Get("settings.guide");
        LblShowGuide = _localization.Get("settings.showGuide");
        LblShowGuideDesc = _localization.Get("settings.showGuideDesc");
        LblViewGuide = _localization.Get("settings.viewGuide");
        LblData = _localization.Get("settings.data");
        LblTotalTests = _localization.Get("settings.totalTests");
        LblOpenFolder = _localization.Get("settings.openFolder");
        LblClearHistory = _localization.Get("settings.clearHistory");
        LblAbout = _localization.Get("settings.about");
        LblDeveloper = _localization.Get("settings.developer");
        LblCredits = _localization.Get("settings.credits");
        LblCreditsDesc = _localization.Get("settings.creditsDesc");
        
        // Shortcuts
        LblHome = _localization.Get("shortcut.home");
        LblWorkflow = _localization.Get("shortcut.workflow");
        LblHardware = _localization.Get("shortcut.hardware");
        LblDevices = _localization.Get("shortcut.devices");
        LblReport = _localization.Get("shortcut.report");
        LblSettings = _localization.Get("shortcut.settings");
        LblHistory = _localization.Get("shortcut.history");
        LblBack = _localization.Get("shortcut.back");
        
        // Dynamic
        TotalTestsDisplay = string.Format(_localization.Get("common.times"), TotalTestsRun);
        LastTestDisplay = string.IsNullOrEmpty(LastTestDate) 
            ? string.Format(_localization.Get("settings.lastTest"), _localization.Get("common.noData"))
            : string.Format(_localization.Get("settings.lastTest"), LastTestDate);
        VersionDisplay = string.Format(_localization.Get("settings.version"), UpdateService.CurrentVersion);
        OnPropertyChanged(nameof(AppDisplayName));
        OnPropertyChanged(nameof(StarButtonText));
        OnPropertyChanged(nameof(HasUnreadableDpapiTokens));
        OnPropertyChanged(nameof(DpapiWarningText));
        OnPropertyChanged(nameof(PortableStorageText));
        UpdateAiConfigStatus();
        UpdateCommunityStatsDisplay();
    }

    private void RefreshFeedbackCategories()
    {
        var selected = FeedbackCategory;
        FeedbackCategories.Clear();
        FeedbackCategories.Add(new("bug", _localization.Get("settings.feedbackCategoryBug")));
        FeedbackCategories.Add(new("feature", _localization.Get("settings.feedbackCategoryFeature")));
        FeedbackCategories.Add(new("report", _localization.Get("settings.feedbackCategoryReport")));
        FeedbackCategories.Add(new("hardware", _localization.Get("settings.feedbackCategoryHardware")));
        FeedbackCategories.Add(new("other", _localization.Get("settings.feedbackCategoryOther")));
        FeedbackCategory = FeedbackCategories.Any(option => option.Id == selected) ? selected : "bug";
    }

    public void RefreshHistory()
    {
        var loadedFromHistory = false;
        try
        {
            var sessions = _historyService?.GetAllSessions() ?? new List<TestSession>();
            if (sessions.Count > 0)
            {
                TotalTestsRun = sessions.Count;
                LastTestDate = sessions.Max(s => s.Date).ToString("dd/MM/yyyy HH:mm");
                loadedFromHistory = true;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Settings] History summary unavailable");
        }

        if (!loadedFromHistory)
        {
            TotalTestsRun = _settingsService.Settings.TotalTestsRun;
            LastTestDate = _settingsService.Settings.LastTestDate ?? "";
        }

        TotalTestsDisplay = string.Format(_localization.Get("common.times"), TotalTestsRun);
        LastTestDisplay = string.IsNullOrEmpty(LastTestDate)
            ? string.Format(_localization.Get("settings.lastTest"), _localization.Get("common.noData"))
            : string.Format(_localization.Get("settings.lastTest"), LastTestDate);
        UpdateCommunityStatsDisplay();
        OnPropertyChanged(nameof(StarButtonText));
    }

    private void UpdateCommunityStatsDisplay()
    {
        var s = _settingsService.Settings;
        if (s.CachedCommunityTests <= 0 && s.CachedCommunityMachines <= 0)
        {
            HasCommunityStats = false;
            CommunityStatsDisplay = "";
            return;
        }
        HasCommunityStats = true;
        var fmt = _localization.Get("settings.communityStatsFormat");
        if (string.IsNullOrEmpty(fmt) || fmt == "settings.communityStatsFormat")
            fmt = "{0} tests · {1} laptops inspected";
        CommunityStatsDisplay = string.Format(fmt, s.CachedCommunityTests.ToString("N0"), s.CachedCommunityMachines.ToString("N0"));
    }

    partial void OnIsVietnameseChanged(bool value)
    {
        if (_isLoadingSettings) return;
        if (value)
        {
            IsEnglish = false;
            _settingsService.Settings.Language = "vi";
            _settingsService.Save();
            _localization.SetLanguage("vi");
        }
    }

    partial void OnIsEnglishChanged(bool value)
    {
        if (_isLoadingSettings) return;
        if (value)
        {
            IsVietnamese = false;
            _settingsService.Settings.Language = "en";
            _settingsService.Save();
            _localization.SetLanguage("en");
        }
    }

    partial void OnEnableKeyboardShortcutsChanged(bool value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.EnableKeyboardShortcuts = value;
        _settingsService.Save();
    }

    partial void OnIsThemeDarkChanged(bool value)
    {
        if (_isLoadingSettings || !value) return;
        IsThemeLight = false;
        IsThemeSystem = false;
        ApplyThemeMode(ThemeManager.Dark);
    }

    partial void OnIsThemeLightChanged(bool value)
    {
        if (_isLoadingSettings || !value) return;
        IsThemeDark = false;
        IsThemeSystem = false;
        ApplyThemeMode(ThemeManager.Light);
    }

    partial void OnIsThemeSystemChanged(bool value)
    {
        if (_isLoadingSettings || !value) return;
        IsThemeDark = false;
        IsThemeLight = false;
        ApplyThemeMode(ThemeManager.System);
    }

    [RelayCommand]
    private void SetTheme(string? mode)
    {
        if (_disposed || string.IsNullOrWhiteSpace(mode)) return;
        if (string.Equals(mode, ThemeManager.Light, StringComparison.OrdinalIgnoreCase))
            IsThemeLight = true;
        else if (string.Equals(mode, ThemeManager.System, StringComparison.OrdinalIgnoreCase))
            IsThemeSystem = true;
        else if (string.Equals(mode, ThemeManager.Dark, StringComparison.OrdinalIgnoreCase))
            IsThemeDark = true;
    }

    [RelayCommand]
    private void SetLanguage(string? lang)
    {
        if (_disposed || string.IsNullOrWhiteSpace(lang)) return;
        if (string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase))
            IsEnglish = true;
        else if (string.Equals(lang, "vi", StringComparison.OrdinalIgnoreCase))
            IsVietnamese = true;
    }

    [RelayCommand]
    private void SetUiMode(string? mode)
    {
        if (_disposed || string.IsNullOrWhiteSpace(mode)) return;
        var simple = string.Equals(mode, "Simple", StringComparison.OrdinalIgnoreCase);
        IsSimpleMode = simple;
        IsProMode = !simple;
        _settingsService.Settings.UiMode = simple ? "Simple" : "Pro";
        _settingsService.Save();
        try
        {
            if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
                mainVm.SetUiMode(simple);
        }
        catch { /* ignore */ }
    }

    private void ApplyThemeMode(string mode)
    {
        _settingsService.Settings.Theme = mode;
        _settingsService.Save();
        ThemeManager.Apply(mode);
    }

    partial void OnCloudflareAccountIdChanged(string value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.CloudflareAccountId = value;
        _settingsService.SaveDebounced();
        UpdateAiConfigStatus();
    }

    partial void OnCloudflareApiTokenChanged(string value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.CloudflareApiToken = value;
        _settingsService.SaveDebounced();
        OnPropertyChanged(nameof(HasUnreadableDpapiTokens));
        UpdateAiConfigStatus();
    }

    partial void OnAiProviderChanged(string value)
    {
        if (_isLoadingSettings || string.IsNullOrWhiteSpace(value)) return;
        _settingsService.Settings.AiProvider = value;
        // Prefill defaults when switching provider (don't wipe custom model if already set for same provider)
        var def = LlmProviderCatalog.Get(value);
        if (string.IsNullOrWhiteSpace(AiModel))
            AiModel = def.DefaultModel;
        if (string.IsNullOrWhiteSpace(AiBaseUrl) && !def.NeedsBaseUrl)
            AiBaseUrl = def.DefaultBaseUrl;
        else if (def.NeedsBaseUrl && string.IsNullOrWhiteSpace(AiBaseUrl))
            AiBaseUrl = "";
        _settingsService.Settings.AiModel = AiModel;
        _settingsService.Settings.AiBaseUrl = AiBaseUrl;
        _settingsService.Save();
        ApplyProviderUi();
        UpdateAiConfigStatus();
    }

    partial void OnAiModelChanged(string value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.AiModel = value ?? "";
        _settingsService.SaveDebounced();
        UpdateAiConfigStatus();
    }

    partial void OnAiBaseUrlChanged(string value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.AiBaseUrl = value ?? "";
        _settingsService.SaveDebounced();
        UpdateAiConfigStatus();
    }

    partial void OnEnableAiAdviceChanged(bool value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.EnableAiAdvice = value;
        _settingsService.Save();
        UpdateAiConfigStatus();
    }

    partial void OnMaskSensitiveDataChanged(bool value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.MaskSensitiveData = value;
        _settingsService.Save();
    }

    partial void OnShowPageUsageHintsChanged(bool value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.ShowPageUsageHints = value;
        _settingsService.Save();
        try
        {
            if (System.Windows.Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
                mainVm.RefreshPageUsageVisibility();
        }
        catch { /* ignore */ }
    }

    partial void OnEnableAnonymousUsageMetricsChanged(bool value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.EnableAnonymousUsageMetrics = value;
        _settingsService.Save();
    }

    partial void OnAutoFitWindowChanged(bool value)
    {
        if (_isLoadingSettings) return;
        _settingsService.Settings.AutoFitWindow = value;
        _settingsService.Save();
    }

    [RelayCommand]
    private async Task StarOnGitHubAsync()
    {
        if (_disposed) return;
        try
        {
            var svc = System.Windows.Application.Current != null
                ? App.Services?.GetService<IGitHubStarService>()
                : null;
            svc ??= new GitHubStarService(_settingsService);
            var res = await svc.StarRepositoryAsync();
            if (_disposed) return;
            if (res.StarredDirectly) // opening the page is not a star (P3-15)
                HasStarredRepo = true;
            var msg = _localization.Get(res.MessageKey);
            StarStatusText = (!string.IsNullOrEmpty(msg) && msg != res.MessageKey)
                ? msg
                : (res.StarredDirectly ? "Starred on GitHub!" : "Opened GitHub!");
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "[Settings] StarOnGitHub failed");
            StarStatusText = _localization.Get("star.failed");
        }
    }

    private void ApplyProviderUi()
    {
        var def = LlmProviderCatalog.Get(AiProvider);
        ShowAiAccountId = def.NeedsAccountId;
        ShowAiBaseUrl = def.NeedsBaseUrl || def.Id == LlmProviderCatalog.Custom;
        AiProviderDocsUrl = def.DocsUrl;
        AiProviderHint = def.Description;
        if (string.IsNullOrWhiteSpace(AiModel) && !string.IsNullOrWhiteSpace(def.DefaultModel))
            AiModel = def.DefaultModel;
    }

    private void UpdateAiConfigStatus()
    {
        if (!EnableAiAdvice)
        {
            AiConfigStatus = _localization.Get("settings.aiDisabled");
            return;
        }

        var def = LlmProviderCatalog.Get(AiProvider);
        var ok = LlmProviderCatalog.IsConfigured(
            def, true, CloudflareApiToken, CloudflareAccountId, AiBaseUrl, AiModel);

        if (!ok)
        {
            AiConfigStatus = _localization.Get("settings.aiNotConfigured");
            return;
        }

        var model = LlmProviderCatalog.ResolveModel(def, AiModel);
        AiConfigStatus = string.Format(
            _localization.Get("settings.aiConfiguredFmt") ?? "Configured — {0} / {1}",
            def.DisplayName,
            model);
    }

    [RelayCommand]
    private void OpenAiProviderDocs()
    {
        var url = string.IsNullOrWhiteSpace(AiProviderDocsUrl)
            ? LlmProviderCatalog.Get(AiProvider).DocsUrl
            : AiProviderDocsUrl;
        UrlHelper.OpenUrl(url);
    }

    /// <summary>Manual update check from Settings (same pipeline as startup auto-check).</summary>
    [RelayCommand]
    private async Task CheckForUpdateAsync()
    {
        if (IsCheckingUpdate) return;
        IsCheckingUpdate = true;
        UpdateCheckStatus = _localization.Get("settings.updateChecking");
        try
        {
            var updateService = new UpdateService();
            var result = await updateService.CheckForUpdateAsync();

            if (!string.IsNullOrWhiteSpace(result.ErrorMessage) && !result.HasUpdate)
            {
                UpdateCheckStatus = string.Format(
                    _localization.Get("settings.updateError"),
                    result.ErrorMessage);
                return;
            }

            if (!result.HasUpdate || result.LatestVersion == null)
            {
                UpdateCheckStatus = string.Format(
                    _localization.Get("settings.updateLatest"),
                    UpdateService.CurrentVersion);
                return;
            }

            UpdateCheckStatus = string.Format(
                _localization.Get("settings.updateAvailable"),
                result.LatestVersion.Version);

            var app = System.Windows.Application.Current;
            var dispatcher = app?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished || _disposed) return;
            await dispatcher.InvokeAsync(() =>
            {
                if (_disposed || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
                    return;
                var owner = app?.MainWindow is { IsLoaded: true } mw ? mw : null;
                var dialog = new UpdateDialog(result.LatestVersion, forceUpdate: result.ForceUpdate)
                {
                    Owner = owner,
                    Topmost = true
                };
                dialog.ShowDialog();
            });
        }
        catch (Exception ex)
        {
            UpdateCheckStatus = string.Format(_localization.Get("settings.updateError"), ex.Message);
            Serilog.Log.Warning(ex, "[Settings] Manual update check failed");
        }
        finally
        {
            IsCheckingUpdate = false;
        }
    }

    /// <summary>One-click apply free provider defaults (user still pastes their own key).</summary>
    [RelayCommand]
    private void ApplyAiPreset(string? providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId)) return;
        var def = LlmProviderCatalog.Get(providerId);
        AiProvider = def.Id;
        AiModel = def.DefaultModel;
        AiBaseUrl = def.DefaultBaseUrl;
        _settingsService.Settings.AiProvider = def.Id;
        _settingsService.Settings.AiModel = def.DefaultModel;
        _settingsService.Settings.AiBaseUrl = def.DefaultBaseUrl;
        _settingsService.Save();
        ApplyProviderUi();
        UpdateAiConfigStatus();
    }

    [RelayCommand]
    private void ResetOnboarding()
    {
        _settingsService.Settings.ShowOnboarding = true;
        _settingsService.Save();
        CustomDialog.Show(
            _localization.Get("dialog.guideResetTitle"),
            _localization.Get("dialog.guideReset"),
            DialogType.Success);
    }

    [RelayCommand]
    private void OpenOnboarding()
    {
        // Navigate to Onboarding view
        var mainWindow = System.Windows.Application.Current?.MainWindow;
        if (mainWindow?.DataContext is MainViewModel mainVm)
        {
            mainVm.NavigateToCommand.Execute("Onboarding");
        }
    }

    [RelayCommand]
    private void ClearHistory()
    {
        var confirmed = CustomDialog.Confirm(
            _localization.Get("dialog.clearHistoryTitle"),
            _localization.Get("dialog.clearHistoryConfirm"));

        if (confirmed)
        {
            try
            {
                if (_historyService != null)
                {
                    _historyService.ClearAllSessions();
                }
                else
                {
                    var historyFolder = _pathResolver.GetHistoryDirectory();
                    if (!string.IsNullOrEmpty(historyFolder) && Directory.Exists(historyFolder))
                    {
                        Directory.Delete(historyFolder, true);
                        AppDataPathResolver.TryCreateDirectory(historyFolder);
                    }
                }
                TotalTestsRun = 0;
                LastTestDate = "";
                _settingsService.Settings.TotalTestsRun = 0;
                _settingsService.Settings.LastTestDate = "";
                _settingsService.Save();
                UpdateLabels();
                CustomDialog.Show(
                    _localization.Get("dialog.success"),
                    _localization.Get("dialog.clearHistorySuccess"),
                    DialogType.Success);
            }
            catch (Exception ex)
            {
                CustomDialog.Show(
                    _localization.Get("dialog.error"),
                    string.Format(_localization.Get("dialog.clearHistoryError"), ex.Message),
                    DialogType.Error);
            }
        }
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            var appFolder = _pathResolver.GetWritableDataDirectory();
            if (string.IsNullOrEmpty(appFolder) || _pathResolver.IsReadOnlyMode)
            {
                CustomDialog.Show(
                    _localization.Get("Common.Info"),
                    PortableStorageText,
                    DialogType.Info);
                return;
            }

            AppDataPathResolver.TryCreateDirectory(appFolder);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{appFolder}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "[Settings] Failed to open data folder");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        _settingsService.SettingsChanged -= OnExternalSettingsChanged;
        if (_historyService != null)
            _historyService.HistoryChanged -= OnHistoryChanged;
        GC.SuppressFinalize(this);
    }
}

public sealed record FeedbackCategoryOption(string Id, string DisplayName)
{
    public override string ToString() => DisplayName;
}
