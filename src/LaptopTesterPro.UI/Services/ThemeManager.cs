using System.Windows;
using System.Windows.Media;
using LaptopTesterPro.Core.Services;
using Microsoft.Win32;
using Serilog;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Applies Dark / Light / System theme by overlaying brush dictionaries on top of Theme.xaml styles.
/// </summary>
public static class ThemeManager
{
    public const string Dark = "Dark";
    public const string Light = "Light";
    public const string System = "System";

    private static ResourceDictionary? _overlay;
    private static ResourceDictionary? _highContrastOverlay;
    private static string _currentMode = Dark;
    private static bool _subscribedToSystemEvents;
    private static readonly string[] HighContrastKeys = ["BorderBrush", "TextPrimary", "TextSecondary", "Accent"];

    /// <summary>Effective visual theme after resolving System.</summary>
    public static string CurrentEffective { get; private set; } = Dark;

    public static void ApplyFromSettings(ISettingsService settings)
    {
        var mode = settings.Settings.Theme ?? Dark;
        Apply(mode);
    }

    public static void Apply(string mode)
    {
        try
        {
            _currentMode = string.IsNullOrWhiteSpace(mode) ? Dark : mode;
            UpdateSystemEventsSubscription(_currentMode);

            var effective = ResolveEffective(_currentMode);
            CurrentEffective = effective;

            var app = Application.Current;
            if (app == null) return;

            // Remove previous overlays cleanly so neither Light nor HighContrast leaks into subsequent modes.
            RemoveHighContrastBoost(app);
            if (_overlay != null)
            {
                app.Resources.MergedDictionaries.Remove(_overlay);
                _overlay = null;
            }

            if (string.Equals(effective, Light, StringComparison.OrdinalIgnoreCase))
            {
                _overlay = new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/Styles/LightTheme.xaml", UriKind.Absolute)
                };
                // Insert after base Theme.xaml so colors override; styles stay from Theme.xaml
                app.Resources.MergedDictionaries.Add(_overlay);
            }

            // High-contrast: overlay stronger borders/text in a removable dictionary when Windows high-contrast is on
            if (SystemParameters.HighContrast)
            {
                ApplyHighContrastBoost(app);
            }

            Log.Information("Theme applied: mode={Mode} effective={Effective} highContrast={Hc}",
                _currentMode, effective, SystemParameters.HighContrast);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Theme apply failed for mode {Mode}", mode);
        }
    }

    public static void DetachSystemEvents()
    {
        if (!_subscribedToSystemEvents) return;
        try
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Failed to unsubscribe SystemEvents.UserPreferenceChanged");
        }
        finally
        {
            _subscribedToSystemEvents = false;
        }
    }

    private static void UpdateSystemEventsSubscription(string mode)
    {
        var shouldSubscribe = string.Equals(mode, System, StringComparison.OrdinalIgnoreCase);
        if (shouldSubscribe && !_subscribedToSystemEvents)
        {
            try
            {
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
                _subscribedToSystemEvents = true;
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Failed to subscribe SystemEvents.UserPreferenceChanged");
            }
        }
        else if (!shouldSubscribe && _subscribedToSystemEvents)
        {
            DetachSystemEvents();
        }
    }

    private static void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (!string.Equals(_currentMode, System, StringComparison.OrdinalIgnoreCase))
            return;

        if (e.Category is not (UserPreferenceCategory.General
            or UserPreferenceCategory.Accessibility
            or UserPreferenceCategory.Color
            or UserPreferenceCategory.VisualStyle))
        {
            return;
        }

        var app = Application.Current;
        if (app?.Dispatcher == null || app.Dispatcher.HasShutdownStarted || app.Dispatcher.HasShutdownFinished)
            return;

        app.Dispatcher.BeginInvoke(() =>
        {
            if (string.Equals(_currentMode, System, StringComparison.OrdinalIgnoreCase))
                Apply(System);
        });
    }

    public static string ResolveEffective(string mode)
    {
        if (string.Equals(mode, System, StringComparison.OrdinalIgnoreCase))
        {
            return IsSystemLightTheme() ? Light : Dark;
        }
        if (string.Equals(mode, Light, StringComparison.OrdinalIgnoreCase))
            return Light;
        return Dark;
    }

    public static bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            if (value is int i) return i != 0;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Could not read AppsUseLightTheme");
        }
        return false;
    }

    internal static void RemoveHighContrastBoost(Application app)
    {
        if (_highContrastOverlay != null)
        {
            app.Resources.MergedDictionaries.Remove(_highContrastOverlay);
            _highContrastOverlay = null;
        }

        // Defensively clear any direct app.Resources overrides if present
        foreach (var key in HighContrastKeys)
        {
            if (app.Resources.Contains(key))
                app.Resources.Remove(key);
        }
    }

    internal static void ApplyHighContrastBoost(Application app)
    {
        RemoveHighContrastBoost(app);

        // Match ink to the effective theme — white text on Light High Contrast is unreadable.
        var isLight = string.Equals(CurrentEffective, Light, StringComparison.OrdinalIgnoreCase);
        var ink = isLight ? Colors.Black : Colors.White;
        var hcDict = new ResourceDictionary
        {
            ["BorderBrush"] = new SolidColorBrush(ink),
            ["TextPrimary"] = new SolidColorBrush(ink),
            ["TextSecondary"] = new SolidColorBrush(ink),
            ["Accent"] = new SolidColorBrush(
                isLight ? Color.FromRgb(0x00, 0x6B, 0x00) : Color.FromRgb(0x00, 0xFF, 0x00))
        };

        _highContrastOverlay = hcDict;
        app.Resources.MergedDictionaries.Add(hcDict);
    }
}
