using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Services;
using System.Collections.ObjectModel;
using System.Windows;

namespace LaptopTesterPro.UI.ViewModels;

public partial class OnboardingViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsService _settingsService;
    private readonly ILocalizationService _localization;
    private bool _disposed;

    [ObservableProperty]
    private int _currentStep = 0;

    /// <summary>0 welcome · 1 persona · 2 workflows · 3 tips · 4 ready</summary>
    [ObservableProperty]
    private int _totalSteps = 5;

    [ObservableProperty]
    private bool _canGoBack;

    [ObservableProperty]
    private bool _isLastStep;

    [ObservableProperty]
    private string _nextButtonText = "";

    /// <summary>shop | buyer — chosen on persona step.</summary>
    [ObservableProperty]
    private string _selectedPersona = "";

    [ObservableProperty]
    private bool _isShopPersona;

    [ObservableProperty]
    private bool _isBuyerPersona;

    [ObservableProperty]
    private bool _hasCommunityMetrics;

    [ObservableProperty]
    private string _communityTrustText = "";

    public OnboardingViewModel(ISettingsService settingsService, ILocalizationService localization)
    {
        _settingsService = settingsService;
        _localization = localization;
        _localization.LanguageChanged += OnLanguageChanged;
        SelectedPersona = settingsService.Settings.OnboardingPersona ?? "";
        IsShopPersona = SelectedPersona == "shop";
        IsBuyerPersona = SelectedPersona == "buyer";
        UpdateCommunityTrustText();
        UpdateNavigation();
    }

    private void OnLanguageChanged()
    {
        if (_disposed) return;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(UpdateLabels);
        }
        else
        {
            UpdateLabels();
        }
    }

    private void UpdateLabels()
    {
        if (_disposed) return;
        UpdateCommunityTrustText();
        UpdateNavigation();
    }

    private void UpdateCommunityTrustText()
    {
        var s = _settingsService.Settings;
        if (s.CachedCommunityTests <= 0 && s.CachedCommunityMachines <= 0)
        {
            HasCommunityMetrics = false;
            CommunityTrustText = "";
            return;
        }
        HasCommunityMetrics = true;
        var fmt = _localization.Get("dashboard.communityTrustBadge");
        if (string.IsNullOrEmpty(fmt) || fmt == "dashboard.communityTrustBadge")
            fmt = "Community: {0} tests on {1} laptops";
        CommunityTrustText = string.Format(fmt, s.CachedCommunityTests.ToString("N0"), s.CachedCommunityMachines.ToString("N0"));
    }

    private string GetLocalizedString(string key)
    {
        // Primary: exact key, then camelCase (e.g. Onboarding.GetStarted -> onboarding.getStarted), then lowercase
        var candidates = new List<string> { key };
        var dotIdx = key.IndexOf('.');
        if (dotIdx > 0 && dotIdx + 1 < key.Length)
        {
            var prefix = key[..dotIdx].ToLowerInvariant();
            var suffix = key[(dotIdx + 1)..];
            var camelSuffix = char.ToLowerInvariant(suffix[0]) + suffix[1..];
            candidates.Add($"{prefix}.{camelSuffix}");
        }
        candidates.Add(key.ToLowerInvariant());

        foreach (var candidate in candidates)
        {
            var locValue = _localization.Get(candidate);
            if (!string.IsNullOrEmpty(locValue) && !string.Equals(locValue, candidate, StringComparison.Ordinal))
                return locValue;
        }
        // Fallback: XAML resources
        if (Application.Current?.Resources[key] is string value)
            return value;
        return key;
    }

    private void UpdateNavigation()
    {
        CanGoBack = CurrentStep > 0;
        IsLastStep = CurrentStep == TotalSteps - 1;
        NextButtonText = IsLastStep ? GetLocalizedString("Onboarding.GetStarted") : GetLocalizedString("Onboarding.Next");
    }

    [RelayCommand]
    private void Next()
    {
        if (IsLastStep)
        {
            Complete();
        }
        else
        {
            CurrentStep++;
            UpdateNavigation();
        }
    }

    [RelayCommand]
    private void Back()
    {
        if (CurrentStep > 0)
        {
            CurrentStep--;
            UpdateNavigation();
        }
    }

    [RelayCommand]
    private void Skip()
    {
        Complete();
    }

    [RelayCommand]
    private void SelectPersona(string? persona)
    {
        if (string.IsNullOrWhiteSpace(persona)) return;
        SelectedPersona = persona;
        IsShopPersona = persona == "shop";
        IsBuyerPersona = persona == "buyer";
        _settingsService.Settings.OnboardingPersona = persona;
        var simple = !IsShopPersona;
        _settingsService.Settings.UiMode = simple ? "Simple" : "Pro";
        _settingsService.Save();
        try
        {
            if (Application.Current?.MainWindow?.DataContext is MainViewModel mainVm)
                mainVm.SetUiMode(simple);
        }
        catch { /* ignore */ }
    }

    private void Complete()
    {
        _settingsService.Settings.ShowOnboarding = false;
        if (!string.IsNullOrWhiteSpace(SelectedPersona))
            _settingsService.Settings.OnboardingPersona = SelectedPersona;
        // Shop floor: hide tips by default to free vertical space on 1366×768
        if (string.Equals(SelectedPersona, "shop", StringComparison.OrdinalIgnoreCase))
            _settingsService.Settings.ShowPageUsageHints = false;
        // Mark current version seen so first-run doesn't also show What's New immediately
        _settingsService.Settings.LastSeenVersion = Services.UpdateService.CurrentVersion;
        _settingsService.Save();

        CurrentStep = 0;
        UpdateNavigation();

        var mainWindow = Application.Current is { Dispatcher: var d } app && d.CheckAccess()
            ? app.MainWindow
            : null;
        if (mainWindow?.DataContext is MainViewModel mainVm)
        {
            // Persona-based landing
            var land = SelectedPersona switch
            {
                "shop" => "ShopCheckout",
                "buyer" => "GuidedCheck",
                _ => "Dashboard"
            };
            mainVm.NavigateToCommand.Execute(land);
        }
    }

    [RelayCommand]
    private void GoToStep(int step)
    {
        if (step >= 0 && step < TotalSteps)
        {
            CurrentStep = step;
            UpdateNavigation();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        GC.SuppressFinalize(this);
    }
}
