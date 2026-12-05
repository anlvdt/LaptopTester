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
            var effective = ResolveEffective(mode);
            CurrentEffective = effective;

            var app = Application.Current;
            if (app == null) return;

            // Remove previous theme overlay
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

            // High-contrast: force stronger borders/text when Windows high-contrast is on
            if (SystemParameters.HighContrast)
            {
                ApplyHighContrastBoost(app);
            }

            Log.Information("Theme applied: mode={Mode} effective={Effective} highContrast={Hc}",
                mode, effective, SystemParameters.HighContrast);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Theme apply failed for mode {Mode}", mode);
        }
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

    private static void ApplyHighContrastBoost(Application app)
    {
        // Match ink to the effective theme — white text on Light High Contrast is unreadable.
        var isLight = string.Equals(CurrentEffective, Light, StringComparison.OrdinalIgnoreCase);
        var ink = isLight ? Colors.Black : Colors.White;
        app.Resources["BorderBrush"] = new SolidColorBrush(ink);
        app.Resources["TextPrimary"] = new SolidColorBrush(ink);
        app.Resources["TextSecondary"] = new SolidColorBrush(ink);
        app.Resources["Accent"] = new SolidColorBrush(
            isLight ? Color.FromRgb(0x00, 0x6B, 0x00) : Color.FromRgb(0x00, 0xFF, 0x00));
    }
}
