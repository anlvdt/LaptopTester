using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.Controls;

/// <summary>
/// Runtime GPL-safe fallback for Windows "Segoe MDL2 Assets" glyphs in WinPE or
/// stripped Windows environments where segmdl2.ttf is not installed.
/// Translates PUA codepoints (\uE000–\uF8FF) into crisp universal Unicode
/// equivalents and switches FontFamily to "Segoe UI Symbol, Segoe UI, Arial".
/// </summary>
public static class SegoeMdl2Fallback
{
    internal static readonly FontFamily FallbackFontFamily = new("Segoe UI Symbol, Segoe UI, Arial");

    private static readonly ConditionalWeakTable<Style, Style> ClonedStyles = new();
    private static readonly ConditionalWeakTable<Style, object?> ClonedStyleMarkers = new();

    private static readonly Dictionary<char, string> GlyphMap = new()
    {
        ['\uE701'] = "📶", // WiFi
        ['\uE702'] = "📡", // Bluetooth
        ['\uE703'] = "🌐", // Network
        ['\uE70D'] = "▾",  // ChevronDown
        ['\uE711'] = "✕",  // Cancel / Close
        ['\uE713'] = "⚙",  // Settings
        ['\uE716'] = "👥", // People
        ['\uE71A'] = "■",  // Stop
        ['\uE71C'] = "⧖",  // Filter
        ['\uE720'] = "🎤", // Microphone
        ['\uE721'] = "🔍", // Search
        ['\uE722'] = "📷", // Camera
        ['\uE72B'] = "←",  // Back
        ['\uE72C'] = "↻",  // Refresh
        ['\uE72E'] = "🛡", // Lock / AntiFake
        ['\uE734'] = "★",  // Star
        ['\uE73E'] = "✓",  // CheckMark
        ['\uE749'] = "🖨", // Print
        ['\uE74C'] = "⌨",  // Keyboard
        ['\uE74D'] = "🗑", // Delete
        ['\uE765'] = "⌨",  // Keyboard
        ['\uE767'] = "🔊", // Volume / Speaker
        ['\uE768'] = "▶",  // Play
        ['\uE76B'] = "◂",  // ChevronLeft
        ['\uE76C'] = "▸",  // ChevronRight
        ['\uE771'] = "🎨", // Color
        ['\uE772'] = "🖥", // Devices
        ['\uE773'] = "🖱", // Mouse / Touchpad
        ['\uE774'] = "🌐", // Globe
        ['\uE77B'] = "👤", // User
        ['\uE783'] = "✕",  // ErrorBadge
        ['\uE787'] = "📅", // Calendar
        ['\uE789'] = "📣", // Feedback
        ['\uE7B5'] = "☀",  // Brightness
        ['\uE7BA'] = "⚠",  // Warning
        ['\uE7BF'] = "🛒", // Shop / Checkout
        ['\uE7C1'] = "✎",  // Edit
        ['\uE7F4'] = "🖥", // Monitor / Display
        ['\uE7F8'] = "▭",  // Touchpad
        ['\uE7FC'] = "🎮", // Game
        ['\uE80F'] = "⌂",  // Home
        ['\uE81C'] = "🕒", // History
        ['\uE82D'] = "📖", // Book / Guide
        ['\uE839'] = "🔌", // Plug / Adapter
        ['\uE83D'] = "📁", // FolderOpen
        ['\uE83E'] = "🔋", // Battery
        ['\uE83F'] = "⚡", // BatteryCharging
        ['\uE88E'] = "🔌", // USB
        ['\uE894'] = "🌐", // World / Language
        ['\uE895'] = "↻",  // Sync / Loading
        ['\uE896'] = "⬇",  // Download
        ['\uE897'] = "?",  // Help / Question
        ['\uE898'] = "⬆",  // Upload / Export
        ['\uE8A5'] = "📄", // Document / Report
        ['\uE8BB'] = "✕",  // ChromeClose
        ['\uE8D7'] = "🔑", // License / Key
        ['\uE8EA'] = "📁", // Folder
        ['\uE90F'] = "🔧", // Repair / Maintenance
        ['\uE916'] = "⏱",  // Timer / Stopwatch
        ['\uE921'] = "—",  // Minimize
        ['\uE92E'] = "⌨",  // KeyboardClassic
        ['\uE943'] = "⚙",  // Code / Tools
        ['\uE945'] = "⚡", // Lightning / Speed
        ['\uE946'] = "ℹ",  // Info
        ['\uE950'] = "🖥", // Component / Hardware
        ['\uE962'] = "▭",  // Touchpad
        ['\uE964'] = "💾", // RAM / Memory
        ['\uE995'] = "🔊", // Speakers
        ['\uE99A'] = "⚡", // Diagnostic
        ['\uE9CA'] = "🌡", // Thermometer
        ['\uE9CE'] = "?",  // Unknown
        ['\uE9D5'] = "☑",  // Checklist / Workflow
        ['\uE9D9'] = "⚡", // SpeedHigh / Benchmark
        ['\uE9F5'] = "⚙",  // Processing
        ['\uE9F9'] = "📄", // ReportDocument
        ['\uEA39'] = "🛡", // Shield
        ['\uEA80'] = "💡", // Lightbulb
        ['\uEA93'] = "☀",  // Brightness
        ['\uEBB1'] = "🔋", // BatteryCheck
        ['\uECF0'] = "💻", // Laptop
        ['\uEDA2'] = "💾", // Storage / HardDrive
        ['\uEDE1'] = "📁", // Folder
        ['\uEFA5'] = "⚙",  // System
    };

    private static int _registered;

    public static readonly DependencyProperty IsMdl2SourceProperty =
        DependencyProperty.RegisterAttached(
            "IsMdl2Source",
            typeof(bool),
            typeof(SegoeMdl2Fallback),
            new PropertyMetadata(false));

    private static readonly DependencyProperty IsTextHookedProperty =
        DependencyProperty.RegisterAttached(
            "IsTextHooked",
            typeof(bool),
            typeof(SegoeMdl2Fallback),
            new PropertyMetadata(false));

    private static readonly DependencyProperty IsTranslatingProperty =
        DependencyProperty.RegisterAttached(
            "IsTranslating",
            typeof(bool),
            typeof(SegoeMdl2Fallback),
            new PropertyMetadata(false));

    public static bool GetIsMdl2Source(DependencyObject obj) => (bool)obj.GetValue(IsMdl2SourceProperty);
    public static void SetIsMdl2Source(DependencyObject obj, bool value) => obj.SetValue(IsMdl2SourceProperty, value);

    private static bool GetIsTranslating(DependencyObject obj) => (bool)obj.GetValue(IsTranslatingProperty);
    private static void SetIsTranslating(DependencyObject obj, bool value) => obj.SetValue(IsTranslatingProperty, value);

    public static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
            return;

        EventManager.RegisterClassHandler(
            typeof(TextBlock),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnTextBlockLoaded));

        EventManager.RegisterClassHandler(
            typeof(TextBlock),
            FrameworkElement.UnloadedEvent,
            new RoutedEventHandler(OnTextBlockUnloaded));
    }

    private static void OnTextBlockLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock tb)
            return;

        if (WinPeEnvironment.Current.IsIconFontInstalled)
            return;

        ApplyFallbackIfNeeded(tb, forceFallback: false);
    }

    private static void OnTextBlockUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock tb)
            return;

        if ((bool)tb.GetValue(IsTextHookedProperty))
        {
            var dpd = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
            dpd?.RemoveValueChanged(tb, OnTextBlockTextChanged);
            tb.SetValue(IsTextHookedProperty, false);
        }
    }

    public static bool ApplyFallbackIfNeeded(TextBlock tb, bool? forceFallback = null)
    {
        if (tb == null)
            return false;

        var shouldApply = forceFallback ?? !WinPeEnvironment.Current.IsIconFontInstalled;
        if (!shouldApply)
            return false;

        var isMdl2 = GetIsMdl2Source(tb)
                     || IsSegoeMdl2Font(tb.FontFamily)
                     || HasSegoeMdl2FontInStyle(tb.Style);
        if (!isMdl2)
            return false;

        SetIsMdl2Source(tb, true);

        // Clone Style when it contains TextProperty Setters/Triggers or Segoe MDL2 FontFamily,
        // so DataTriggers and Style Setters keep working natively without local Text overrides.
        var hasStyleTextRules = HasTextSettersOrTriggers(tb.Style);
        if (tb.Style != null && (hasStyleTextRules || HasSegoeMdl2FontInStyle(tb.Style)))
        {
            tb.Style = CloneStyleWithFallback(tb.Style);
        }

        // Only update FontFamily on the TextBlock itself when it isn't already coming from the cloned style
        if (DependencyPropertyHelper.GetValueSource(tb, TextBlock.FontFamilyProperty).BaseValueSource == BaseValueSource.Local
            || IsSegoeMdl2Font(tb.FontFamily))
        {
            tb.FontFamily = FallbackFontFamily;
        }

        var isDataBound = BindingOperations.IsDataBound(tb, TextBlock.TextProperty);
        var textSource = DependencyPropertyHelper.GetValueSource(tb, TextBlock.TextProperty).BaseValueSource;

        if (isDataBound)
        {
            TranslateTextPreservingBindingOrLocal(tb, isDataBound: true);
            EnsureTextHooked(tb);
        }
        else if (textSource == BaseValueSource.Local)
        {
            TranslateTextPreservingBindingOrLocal(tb, isDataBound: false);
            EnsureTextHooked(tb);
        }
        // When textSource is Style / StyleTrigger / Default (not locally set and not data-bound),
        // the cloned Style above handles initial and triggered Text values cleanly.

        return true;
    }

    private static void EnsureTextHooked(TextBlock tb)
    {
        if (!(bool)tb.GetValue(IsTextHookedProperty))
        {
            var dpd = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
            if (dpd != null)
            {
                dpd.AddValueChanged(tb, OnTextBlockTextChanged);
                tb.SetValue(IsTextHookedProperty, true);
            }
        }
    }

    private static void OnTextBlockTextChanged(object? sender, EventArgs e)
    {
        if (sender is not TextBlock tb || !GetIsMdl2Source(tb) || GetIsTranslating(tb))
            return;

        var isDataBound = BindingOperations.IsDataBound(tb, TextBlock.TextProperty);
        var textSource = DependencyPropertyHelper.GetValueSource(tb, TextBlock.TextProperty).BaseValueSource;
        if (!isDataBound && textSource != BaseValueSource.Local)
            return;

        TranslateTextPreservingBindingOrLocal(tb, isDataBound);
    }

    private static void TranslateTextPreservingBindingOrLocal(TextBlock tb, bool isDataBound)
    {
        if (GetIsTranslating(tb))
            return;

        var current = tb.Text;
        var translated = TranslateGlyph(current);
        if (string.Equals(current, translated, StringComparison.Ordinal))
            return;

        SetIsTranslating(tb, true);
        try
        {
            if (isDataBound)
            {
                // SetCurrentValue updates effective value without detaching OneWay BindingExpressions
                tb.SetCurrentValue(TextBlock.TextProperty, translated);
            }
            else
            {
                tb.Text = translated;
            }
        }
        finally
        {
            SetIsTranslating(tb, false);
        }
    }

    private static bool HasTextSettersOrTriggers(Style? style)
    {
        while (style != null)
        {
            foreach (var sb in style.Setters)
            {
                if (sb is Setter setter && setter.Property == TextBlock.TextProperty)
                    return true;
            }

            foreach (var trigger in style.Triggers)
            {
                var setters = GetTriggerSetters(trigger);
                if (setters != null)
                {
                    foreach (var sb in setters)
                    {
                        if (sb is Setter setter && setter.Property == TextBlock.TextProperty)
                            return true;
                    }
                }
            }

            style = style.BasedOn;
        }

        return false;
    }

    private static bool HasSegoeMdl2FontInStyle(Style? style)
    {
        while (style != null)
        {
            foreach (var sb in style.Setters)
            {
                if (sb is Setter setter
                    && setter.Property == TextBlock.FontFamilyProperty
                    && setter.Value is FontFamily ff
                    && IsSegoeMdl2Font(ff))
                {
                    return true;
                }
            }

            foreach (var trigger in style.Triggers)
            {
                var setters = GetTriggerSetters(trigger);
                if (setters != null)
                {
                    foreach (var sb in setters)
                    {
                        if (sb is Setter setter
                            && setter.Property == TextBlock.FontFamilyProperty
                            && setter.Value is FontFamily ff
                            && IsSegoeMdl2Font(ff))
                        {
                            return true;
                        }
                    }
                }
            }

            style = style.BasedOn;
        }

        return false;
    }

    private static SetterBaseCollection? GetTriggerSetters(TriggerBase trigger) => trigger switch
    {
        Trigger t => t.Setters,
        DataTrigger dt => dt.Setters,
        MultiTrigger mt => mt.Setters,
        MultiDataTrigger mdt => mdt.Setters,
        _ => null
    };

    private static Style CloneStyleWithFallback(Style original)
    {
        if (ClonedStyleMarkers.TryGetValue(original, out _))
            return original;

        if (ClonedStyles.TryGetValue(original, out var cached))
            return cached;

        var clone = new Style(original.TargetType ?? typeof(TextBlock));
        if (original.BasedOn != null)
            clone.BasedOn = CloneStyleWithFallback(original.BasedOn);

        if (original.Resources is { Count: > 0 })
        {
            foreach (var key in original.Resources.Keys)
                clone.Resources[key] = original.Resources[key];
        }

        var hasFontSetter = false;
        foreach (var sb in original.Setters)
        {
            if (sb is Setter setter)
            {
                if (setter.Property == TextBlock.FontFamilyProperty)
                    hasFontSetter = true;
                clone.Setters.Add(CloneSetterWithFallback(setter));
            }
            else
            {
                clone.Setters.Add(sb);
            }
        }

        if (!hasFontSetter && (clone.TargetType == null || typeof(TextBlock).IsAssignableFrom(clone.TargetType)))
        {
            clone.Setters.Add(new Setter(TextBlock.FontFamilyProperty, FallbackFontFamily));
        }

        foreach (var trigger in original.Triggers)
        {
            clone.Triggers.Add(CloneTriggerWithFallback(trigger));
        }

        ClonedStyles.AddOrUpdate(original, clone);
        ClonedStyleMarkers.AddOrUpdate(clone, null);
        return clone;
    }

    private static Setter CloneSetterWithFallback(Setter setter)
    {
        if (setter.Property == TextBlock.TextProperty && setter.Value is string rawText)
            return new Setter(setter.Property, TranslateGlyph(rawText), setter.TargetName);

        if (setter.Property == TextBlock.FontFamilyProperty && setter.Value is FontFamily ff && IsSegoeMdl2Font(ff))
            return new Setter(setter.Property, FallbackFontFamily, setter.TargetName);

        return new Setter(setter.Property, setter.Value, setter.TargetName);
    }

    private static TriggerBase CloneTriggerWithFallback(TriggerBase trigger)
    {
        switch (trigger)
        {
            case Trigger t:
            {
                var copy = new Trigger
                {
                    Property = t.Property,
                    Value = t.Value,
                    SourceName = t.SourceName
                };
                CopyTriggerSettersAndActions(t.Setters, copy.Setters, t.EnterActions, copy.EnterActions, t.ExitActions, copy.ExitActions);
                return copy;
            }
            case DataTrigger dt:
            {
                var copy = new DataTrigger
                {
                    Binding = dt.Binding,
                    Value = dt.Value
                };
                CopyTriggerSettersAndActions(dt.Setters, copy.Setters, dt.EnterActions, copy.EnterActions, dt.ExitActions, copy.ExitActions);
                return copy;
            }
            case MultiTrigger mt:
            {
                var copy = new MultiTrigger();
                foreach (var cond in mt.Conditions)
                    copy.Conditions.Add(cond);
                CopyTriggerSettersAndActions(mt.Setters, copy.Setters, mt.EnterActions, copy.EnterActions, mt.ExitActions, copy.ExitActions);
                return copy;
            }
            case MultiDataTrigger mdt:
            {
                var copy = new MultiDataTrigger();
                foreach (var cond in mdt.Conditions)
                    copy.Conditions.Add(cond);
                CopyTriggerSettersAndActions(mdt.Setters, copy.Setters, mdt.EnterActions, copy.EnterActions, mdt.ExitActions, copy.ExitActions);
                return copy;
            }
            default:
                return trigger;
        }
    }

    private static void CopyTriggerSettersAndActions(
        SetterBaseCollection sourceSetters,
        SetterBaseCollection targetSetters,
        TriggerActionCollection sourceEnter,
        TriggerActionCollection targetEnter,
        TriggerActionCollection sourceExit,
        TriggerActionCollection targetExit)
    {
        foreach (var sb in sourceSetters)
        {
            targetSetters.Add(sb is Setter s ? CloneSetterWithFallback(s) : sb);
        }

        foreach (var a in sourceEnter)
            targetEnter.Add(a);
        foreach (var a in sourceExit)
            targetExit.Add(a);
    }

    internal static bool IsSegoeMdl2Font(FontFamily? fontFamily)
    {
        var source = fontFamily?.Source;
        return !string.IsNullOrWhiteSpace(source)
               && source.Contains("Segoe MDL2 Assets", StringComparison.OrdinalIgnoreCase);
    }

    public static string TranslateGlyph(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? string.Empty;

        var hasPua = false;
        foreach (var ch in text)
        {
            if (ch is >= '\uE000' and <= '\uF8FF')
            {
                hasPua = true;
                break;
            }
        }

        if (!hasPua)
            return text;

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (GlyphMap.TryGetValue(ch, out var replacement))
                sb.Append(replacement);
            else if (ch is >= '\uE000' and <= '\uF8FF')
                sb.Append('•');
            else
                sb.Append(ch);
        }

        return sb.ToString();
    }
}
