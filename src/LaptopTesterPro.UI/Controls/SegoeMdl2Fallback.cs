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

    private static readonly DependencyProperty IsSymbolSanitizedProperty =
        DependencyProperty.RegisterAttached(
            "IsSymbolSanitized",
            typeof(bool),
            typeof(SegoeMdl2Fallback),
            new PropertyMetadata(false));

    private static readonly DependencyProperty SkipSymbolSanitizeOnTranslateProperty =
        DependencyProperty.RegisterAttached(
            "SkipSymbolSanitizeOnTranslate",
            typeof(bool),
            typeof(SegoeMdl2Fallback),
            new PropertyMetadata(false));

    private static readonly DependencyProperty WatchForSvgSymbolsProperty =
        DependencyProperty.RegisterAttached(
            "WatchForSvgSymbols",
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

    public static bool GetIsSymbolSanitized(DependencyObject obj) => (bool)obj.GetValue(IsSymbolSanitizedProperty);
    public static void SetIsSymbolSanitized(DependencyObject obj, bool value) => obj.SetValue(IsSymbolSanitizedProperty, value);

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

        if (!WinPeEnvironment.Current.IsIconFontInstalled)
            ApplyFallbackIfNeeded(tb, forceFallback: false);

        // Upgrade any emoji / symbol-prefixed TextBlock to crisp SVG vector Inlines
        var isMdl2 = GetIsMdl2Source(tb) || IsSegoeMdl2Font(tb.FontFamily) || HasSegoeMdl2FontInStyle(tb.Style);
        if (!isMdl2)
        {
            if (SvgText.TryAttachToTextBlock(tb))
                return;

            // Watch initially plain data-bound TextBlocks (e.g. StatusMessage) so later updates containing ⚠/✓/📸 upgrade to SVG.
            if (BindingOperations.IsDataBound(tb, TextBlock.TextProperty)
                && BindingOperations.GetBindingBase(tb, TextBlock.TextProperty) is not Binding { Mode: BindingMode.TwoWay or BindingMode.OneWayToSource })
            {
                tb.SetValue(WatchForSvgSymbolsProperty, true);
                EnsureTextHooked(tb);
            }

            if (WinPeEnvironment.Current.IsWinPe
                || !WinPeEnvironment.Current.IsSymbolFontInstalled
                || !WinPeEnvironment.Current.IsEmojiFontInstalled)
            {
                ApplySymbolFallbackIfNeeded(tb, forceFallback: false);
            }
        }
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
        if (forceFallback == true)
            tb.SetValue(SkipSymbolSanitizeOnTranslateProperty, true);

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

        var valueSource = DependencyPropertyHelper.GetValueSource(tb, TextBlock.TextProperty);
        var isDataBound = BindingOperations.IsDataBound(tb, TextBlock.TextProperty);
        var textSource = valueSource.BaseValueSource;

        if (isDataBound || valueSource.IsExpression)
        {
            TranslateTextPreservingBindingOrLocal(tb, useSetCurrentValue: true);
            EnsureTextHooked(tb);
        }
        else if (textSource == BaseValueSource.Local)
        {
            TranslateTextPreservingBindingOrLocal(tb, useSetCurrentValue: false);
            EnsureTextHooked(tb);
        }
        // When textSource is Style / StyleTrigger / Default (not locally set and not data-bound),
        // the cloned Style above handles initial and triggered Text values cleanly.

        return true;
    }

    public static bool ApplySymbolFallbackIfNeeded(TextBlock tb, bool? forceFallback = null)
    {
        if (tb == null || SvgText.GetIsSvgBound(tb))
            return false;

        var env = WinPeEnvironment.Current;
        var shouldApply = forceFallback ?? (env.IsWinPe || !env.IsSymbolFontInstalled || !env.IsEmojiFontInstalled);
        if (!shouldApply)
            return false;

        // Leave pure Segoe MDL2 Assets TextBlocks untouched when segmdl2.ttf is installed.
        var isMdl2 = GetIsMdl2Source(tb)
                     || IsSegoeMdl2Font(tb.FontFamily)
                     || HasSegoeMdl2FontInStyle(tb.Style);
        if (isMdl2)
            return false;

        SetIsSymbolSanitized(tb, true);

        if (tb.Style != null && HasTextSettersOrTriggers(tb.Style))
        {
            tb.Style = CloneStyleWithFallback(tb.Style, translateMdl2: false, sanitizeSymbols: true);
        }

        var valueSource = DependencyPropertyHelper.GetValueSource(tb, TextBlock.TextProperty);
        var isDataBound = BindingOperations.IsDataBound(tb, TextBlock.TextProperty);
        var textSource = valueSource.BaseValueSource;

        if (isDataBound || valueSource.IsExpression)
        {
            SanitizeTextPreservingBindingOrLocal(tb, useSetCurrentValue: true);
            EnsureTextHooked(tb);
        }
        else if (textSource == BaseValueSource.Local)
        {
            SanitizeTextPreservingBindingOrLocal(tb, useSetCurrentValue: false);
            EnsureTextHooked(tb);
        }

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
        if (sender is not TextBlock tb || GetIsTranslating(tb))
            return;

        if (!SvgText.GetIsSvgBound(tb) && (bool)tb.GetValue(WatchForSvgSymbolsProperty) && SvgText.TryAttachToTextBlock(tb))
            return;

        var isMdl2 = GetIsMdl2Source(tb);
        var isSymbol = GetIsSymbolSanitized(tb);
        if (!isMdl2 && !isSymbol)
            return;

        var valueSource = DependencyPropertyHelper.GetValueSource(tb, TextBlock.TextProperty);
        var isDataBound = BindingOperations.IsDataBound(tb, TextBlock.TextProperty);
        var textSource = valueSource.BaseValueSource;
        if (!isDataBound && !valueSource.IsExpression && textSource != BaseValueSource.Local)
            return;

        if (isMdl2)
            TranslateTextPreservingBindingOrLocal(tb, useSetCurrentValue: isDataBound || valueSource.IsExpression);
        else
            SanitizeTextPreservingBindingOrLocal(tb, useSetCurrentValue: isDataBound || valueSource.IsExpression);
    }

    private static void TranslateTextPreservingBindingOrLocal(TextBlock tb, bool useSetCurrentValue)
    {
        if (GetIsTranslating(tb))
            return;

        var current = tb.Text;
        var translated = TranslateGlyph(current);
        var env = WinPeEnvironment.Current;
        if (!(bool)tb.GetValue(SkipSymbolSanitizeOnTranslateProperty)
            && (env.IsWinPe || !env.IsSymbolFontInstalled || !env.IsEmojiFontInstalled))
        {
            translated = SanitizeMissingSymbolFontText(translated);
        }

        if (string.Equals(current, translated, StringComparison.Ordinal))
            return;

        ApplyTranslatedText(tb, translated, useSetCurrentValue);
    }

    private static void SanitizeTextPreservingBindingOrLocal(TextBlock tb, bool useSetCurrentValue)
    {
        if (GetIsTranslating(tb))
            return;

        var current = tb.Text;
        var sanitized = SanitizeMissingSymbolFontText(current);
        if (string.Equals(current, sanitized, StringComparison.Ordinal))
            return;

        ApplyTranslatedText(tb, sanitized, useSetCurrentValue);
    }

    private static void ApplyTranslatedText(TextBlock tb, string text, bool useSetCurrentValue)
    {
        SetIsTranslating(tb, true);
        try
        {
            if (useSetCurrentValue)
            {
                // SetCurrentValue updates effective value without detaching OneWay BindingExpressions
                tb.SetCurrentValue(TextBlock.TextProperty, text);
            }
            else
            {
                tb.Text = text;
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

    internal static bool HasSegoeMdl2FontInStyle(Style? style)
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

    private static Style CloneStyleWithFallback(Style original, bool translateMdl2 = true, bool sanitizeSymbols = false)
    {
        if (ClonedStyleMarkers.TryGetValue(original, out _))
            return original;

        if (translateMdl2 && !sanitizeSymbols && ClonedStyles.TryGetValue(original, out var cached))
            return cached;

        var clone = new Style(original.TargetType ?? typeof(TextBlock));
        if (original.BasedOn != null)
            clone.BasedOn = CloneStyleWithFallback(original.BasedOn, translateMdl2, sanitizeSymbols);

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
                clone.Setters.Add(CloneSetterWithFallback(setter, translateMdl2, sanitizeSymbols));
            }
            else
            {
                clone.Setters.Add(sb);
            }
        }

        if (translateMdl2 && !hasFontSetter && (clone.TargetType == null || typeof(TextBlock).IsAssignableFrom(clone.TargetType)))
        {
            clone.Setters.Add(new Setter(TextBlock.FontFamilyProperty, FallbackFontFamily));
        }

        foreach (var trigger in original.Triggers)
        {
            clone.Triggers.Add(CloneTriggerWithFallback(trigger, translateMdl2, sanitizeSymbols));
        }

        if (translateMdl2 && !sanitizeSymbols)
            ClonedStyles.AddOrUpdate(original, clone);
        ClonedStyleMarkers.AddOrUpdate(clone, null);
        return clone;
    }

    private static Setter CloneSetterWithFallback(Setter setter, bool translateMdl2, bool sanitizeSymbols)
    {
        if (setter.Property == TextBlock.TextProperty && setter.Value is string rawText)
        {
            var text = translateMdl2 ? TranslateGlyph(rawText) : rawText;
            if (sanitizeSymbols)
                text = SanitizeMissingSymbolFontText(text);
            return new Setter(setter.Property, text, setter.TargetName);
        }

        if (translateMdl2 && setter.Property == TextBlock.FontFamilyProperty && setter.Value is FontFamily ff && IsSegoeMdl2Font(ff))
            return new Setter(setter.Property, FallbackFontFamily, setter.TargetName);

        return new Setter(setter.Property, setter.Value, setter.TargetName);
    }

    private static TriggerBase CloneTriggerWithFallback(TriggerBase trigger, bool translateMdl2, bool sanitizeSymbols)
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
                CopyTriggerSettersAndActions(t.Setters, copy.Setters, t.EnterActions, copy.EnterActions, t.ExitActions, copy.ExitActions, translateMdl2, sanitizeSymbols);
                return copy;
            }
            case DataTrigger dt:
            {
                var copy = new DataTrigger
                {
                    Binding = dt.Binding,
                    Value = dt.Value
                };
                CopyTriggerSettersAndActions(dt.Setters, copy.Setters, dt.EnterActions, copy.EnterActions, dt.ExitActions, copy.ExitActions, translateMdl2, sanitizeSymbols);
                return copy;
            }
            case MultiTrigger mt:
            {
                var copy = new MultiTrigger();
                foreach (var cond in mt.Conditions)
                    copy.Conditions.Add(cond);
                CopyTriggerSettersAndActions(mt.Setters, copy.Setters, mt.EnterActions, copy.EnterActions, mt.ExitActions, copy.ExitActions, translateMdl2, sanitizeSymbols);
                return copy;
            }
            case MultiDataTrigger mdt:
            {
                var copy = new MultiDataTrigger();
                foreach (var cond in mdt.Conditions)
                    copy.Conditions.Add(cond);
                CopyTriggerSettersAndActions(mdt.Setters, copy.Setters, mdt.EnterActions, copy.EnterActions, mdt.ExitActions, copy.ExitActions, translateMdl2, sanitizeSymbols);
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
        TriggerActionCollection targetExit,
        bool translateMdl2,
        bool sanitizeSymbols)
    {
        foreach (var sb in sourceSetters)
        {
            targetSetters.Add(sb is Setter s ? CloneSetterWithFallback(s, translateMdl2, sanitizeSymbols) : sb);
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

    /// <summary>
    /// Replaces symbols/emoji stripped from minimal WinPE images (missing seguisym.ttf / seguiemj.ttf)
    /// with characters guaranteed to exist in base Segoe UI so buttons and status labels never render tofu boxes.
    /// </summary>
    public static string SanitizeMissingSymbolFontText(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? string.Empty;

        var needsSanitize = false;
        foreach (var ch in text)
        {
            if (IsTofuProneChar(ch))
            {
                needsSanitize = true;
                break;
            }
        }

        if (!needsSanitize)
            return text;

        var trimmed = text.Trim().Replace("\uFE0E", string.Empty).Replace("\uFE0F", string.Empty);
        switch (trimmed)
        {
            case "✓" or "✔" or "✅":
                return "OK";
            case "✕" or "✗" or "✖" or "❌":
                return "X";
            case "⚠":
                return "[!]";
            case "ℹ":
                return "i";
            case "▶" or "►":
                return ">";
            case "■" or "⏹":
                return "[]";
            case "↻" or "⟳":
                return "R";
        }

        var sb = new StringBuilder(text.Length);
        var skipFollowingSpace = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch is '\uFE0E' or '\uFE0F' or '\u20E3')
                continue;

            if (skipFollowingSpace)
            {
                skipFollowingSpace = false;
                if (ch == ' ')
                    continue;
            }

            if (char.IsSurrogate(ch))
            {
                if (char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    var cp = char.ConvertToUtf32(ch, text[i + 1]);
                    i++;
                    if (cp == 0x2705)
                    {
                        AppendBadgeToken(sb, text, i, "[OK]", "OK");
                        continue;
                    }
                }

                // Pictographic/emoji surrogate pair -> drop and trim redundant single separator space
                skipFollowingSpace = sb.Length == 0 || sb[^1] == ' ';
                continue;
            }

            if (!IsTofuProneChar(ch))
            {
                sb.Append(ch);
                continue;
            }

            switch (ch)
            {
                case '✓' or '✔' or '✅':
                    AppendBadgeToken(sb, text, i, "[OK]", "OK");
                    break;
                case '✕' or '✗' or '✖' or '❌':
                    AppendBadgeToken(sb, text, i, "[X]", "X");
                    break;
                case '⚠':
                    sb.Append("[!]");
                    break;
                case 'ℹ':
                    AppendBadgeToken(sb, text, i, "[i]", "i");
                    break;
                case '▶' or '►' or '■' or '⏹' or '↻' or '⟳':
                    skipFollowingSpace = sb.Length == 0 || sb[^1] == ' ';
                    break;
                case '★':
                    sb.Append('*');
                    break;
                case '☆':
                    sb.Append('o');
                    break;
                case '●':
                    sb.Append('•');
                    break;
                case '○':
                    sb.Append('o');
                    break;
                case '☐':
                    sb.Append("[ ]");
                    break;
                case '☑':
                    sb.Append("[x]");
                    break;
                case '▾' or '▼' or '↓' or '⬇':
                    sb.Append('v');
                    break;
                case '▴' or '▲' or '↑' or '⬆':
                    sb.Append('^');
                    break;
                case '◂' or '◀':
                    sb.Append('<');
                    break;
                case '▸':
                    sb.Append('>');
                    break;
                case '←':
                    sb.Append("<-");
                    break;
                case '→':
                    sb.Append("->");
                    break;
                default:
                    // Other stripped WinPE pictographs (e.g. ⚡ ⚙ ⌨ ⏱ ☀)
                    skipFollowingSpace = sb.Length == 0 || sb[^1] == ' ';
                    break;
            }
        }

        var result = sb.ToString();
        if (string.IsNullOrWhiteSpace(result) && !string.IsNullOrWhiteSpace(text))
            return "•";
        return result;
    }

    private static void AppendBadgeToken(StringBuilder sb, string source, int index, string prefixToken, string standaloneToken)
    {
        var hasTrailingSpace = index + 1 < source.Length && char.IsWhiteSpace(source[index + 1]);
        sb.Append(hasTrailingSpace ? prefixToken : standaloneToken);
    }

    private static bool IsTofuProneChar(char ch)
    {
        if (ch <= '\u024F')
            return false; // Basic Latin + Latin Extended-A/B
        if (ch is >= '\u1E00' and <= '\u1EFF')
            return false; // Vietnamese Latin Extended Additional
        if (ch is >= '\u2000' and <= '\u206F')
            return false; // General Punctuation (• – — …)
        if (ch == '\u20AB')
            return false; // Vietnamese Dong sign ₫

        return ch is '\uFE0E' or '\uFE0F' or '\u20E3'
               || char.IsSurrogate(ch)
               || ch is >= '\u2100' and <= '\u2BFF'
               || ch is >= '\uE000' and <= '\uF8FF';
    }
}
