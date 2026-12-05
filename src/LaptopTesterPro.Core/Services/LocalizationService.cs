using System.Globalization;
using System.Threading;

namespace LaptopTesterPro.Core.Services;

public interface ILocalizationService
{
    string CurrentLanguage { get; }
    void SetLanguage(string lang);
    void SetLanguageWithoutNotify(string lang);
    string Get(string key);
    event Action? LanguageChanged;
    event Action<string>? LanguageChangedWithCode;
}

public class LocalizationService : ILocalizationService
{
    private string _currentLanguage = "vi";
    public string CurrentLanguage => _currentLanguage;
    public event Action? LanguageChanged;
    public event Action<string>? LanguageChangedWithCode;

    /// <summary>
    /// Optional host fallback (e.g. WPF Application.Resources for Strings.*.xaml keys
    /// like Report.*, Status.*). Set once at UI startup so ViewModel L() stays unified.
    /// </summary>
    public static Func<string, string?>? ResourceFallback { get; set; }

    private readonly Dictionary<string, Dictionary<string, string>> _translations = new()
    {
        ["vi"] = LocalizationData.Vi,
        ["en"] = LocalizationData.En,
    };


    private static void ApplyThreadCulture(string lang)
    {
        var culture = lang == "en"
            ? new CultureInfo("en-US")
            : new CultureInfo("vi-VN");
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }
    public void SetLanguage(string lang)
    {
        ApplyThreadCulture(lang);
        if (_translations.ContainsKey(lang) && _currentLanguage != lang)
        {
            _currentLanguage = lang;
            ApplyThreadCulture(lang);
            LanguageChangedWithCode?.Invoke(lang);
            LanguageChanged?.Invoke();
        }
    }

    public void SetLanguageWithoutNotify(string lang)
    {
        if (_translations.ContainsKey(lang))
        {
            _currentLanguage = lang;
        }
    }

    public string Get(string key)
    {
        if (string.IsNullOrEmpty(key))
            return key ?? string.Empty;

        if (_translations.TryGetValue(_currentLanguage, out var dict) && dict.TryGetValue(key, out var value)
            && !string.IsNullOrEmpty(value))
            return value;

        if (_translations.TryGetValue("en", out var enDict) && enDict.TryGetValue(key, out var enValue)
            && !string.IsNullOrEmpty(enValue))
            return enValue;

        // Bridge to XAML ResourceDictionary (same keys as DynamicResource)
        try
        {
            var fb = ResourceFallback?.Invoke(key);
            if (!string.IsNullOrEmpty(fb) && fb != key)
                return fb;
        }
        catch
        {
            /* host not ready */
        }

        return key;
    }
}
