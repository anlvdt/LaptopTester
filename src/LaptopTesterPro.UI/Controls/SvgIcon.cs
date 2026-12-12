using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.Controls;

public enum SvgIconKind
{
    Check,
    Cross,
    Warning,
    Info,
    Play,
    Stop,
    Camera,
    Lock,
    Lightbulb,
    Sparkles,
    Bot,
    Target,
    Message,
    Refresh,
    Star,
    Bolt,
    Settings,
    Clipboard,
    Battery,
    ThumbUp,
    Gamepad,
    Wifi,
    Briefcase,
    Gift,
    Clock,
    Wrench,
    Search,
    Heart,
    Laptop,
    Music,
    Rocket,
    Palette,
    Snowflake,
    Shield,
    DotFilled,
    DotOutline,
    Users
}

public sealed record SvgTextSegment(string? Text, SvgIconKind? IconKind, string? FixedHexColor);

/// <summary>
/// Pure WPF vector SVG icon element rendered via frozen 24x24 Lucide-style Geometries.
/// Requires zero OS icon/emoji fonts (renders crisply on stripped WinPE builds and Windows 10/11).
/// </summary>
public sealed class SvgIcon : FrameworkElement
{
    private readonly record struct IconSpec(Geometry Geometry, bool IsFilled);

    private static readonly ConcurrentDictionary<SvgIconKind, IconSpec> GeometryCache = new();
    private static readonly ConcurrentDictionary<string, Brush> BrushCache = new(StringComparer.OrdinalIgnoreCase);

    public static readonly DependencyProperty KindProperty =
        DependencyProperty.Register(
            nameof(Kind),
            typeof(SvgIconKind),
            typeof(SvgIcon),
            new FrameworkPropertyMetadata(SvgIconKind.Check, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SizeProperty =
        DependencyProperty.Register(
            nameof(Size),
            typeof(double),
            typeof(SvgIcon),
            new FrameworkPropertyMetadata(15.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(
            nameof(StrokeThickness),
            typeof(double),
            typeof(SvgIcon),
            new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner(
            typeof(SvgIcon),
            new FrameworkPropertyMetadata(
                Brushes.White,
                FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

    public SvgIconKind Kind
    {
        get => (SvgIconKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public SvgIcon()
    {
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Center;
        IsHitTestVisible = false;
        SnapsToDevicePixels = false;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var s = Size > 0 ? Size : 15.0;
        var w = double.IsInfinity(availableSize.Width) ? s : Math.Min(s, availableSize.Width);
        var h = double.IsInfinity(availableSize.Height) ? s : Math.Min(s, availableSize.Height);
        return new Size(w, h);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var spec = GetIconSpec(Kind);
        var brush = Foreground ?? Brushes.White;
        var w = RenderSize.Width > 0 ? RenderSize.Width : (Size > 0 ? Size : 15.0);
        var h = RenderSize.Height > 0 ? RenderSize.Height : (Size > 0 ? Size : 15.0);

        dc.PushTransform(new ScaleTransform(w / 24.0, h / 24.0));
        try
        {
            if (spec.IsFilled)
            {
                dc.DrawGeometry(brush, null, spec.Geometry);
            }
            else
            {
                var pen = new Pen(brush, StrokeThickness > 0 ? StrokeThickness : 2.0)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                if (pen.CanFreeze)
                    pen.Freeze();
                dc.DrawGeometry(null, pen, spec.Geometry);
            }
        }
        finally
        {
            dc.Pop();
        }
    }

    internal static Geometry GetGeometryForTest(SvgIconKind kind) => GetIconSpec(kind).Geometry;

    internal static Brush ResolveCachedHexBrush(string hex)
    {
        return BrushCache.GetOrAdd(hex, static key =>
        {
            var color = (Color)ColorConverter.ConvertFromString(key);
            var b = new SolidColorBrush(color);
            b.Freeze();
            return b;
        });
    }

    private static IconSpec GetIconSpec(SvgIconKind kind)
    {
        return GeometryCache.GetOrAdd(kind, static k =>
        {
            var (data, filled) = k switch
            {
                SvgIconKind.Check => ("M 4,12.5 L 9.5,18 L 20,6.5", false),
                SvgIconKind.Cross => ("M 18,6 L 6,18 M 6,6 L 18,18", false),
                SvgIconKind.Warning => ("M 12,3 L 21.5,20 H 2.5 Z M 12,9.5 V 13.8 M 12,17.2 V 17.5", false),
                SvgIconKind.Info => ("M 12,2 A 10,10 0 1 1 11.99,2 Z M 12,16 V 11.5 M 12,8.2 V 8.5", false),
                SvgIconKind.Play => ("M 6,4 L 20,12 L 6,20 Z", true),
                SvgIconKind.Stop => ("M 5,5 H 19 V 19 H 5 Z", true),
                SvgIconKind.Camera => ("M 23,19 A 2,2 0 0 1 21,21 H 3 A 2,2 0 0 1 1,19 V 8 A 2,2 0 0 1 3,6 H 7 L 9,3 H 15 L 17,6 H 21 A 2,2 0 0 1 23,8 Z M 12,17 A 4,4 0 1 1 12,9 A 4,4 0 1 1 12,17 Z", false),
                SvgIconKind.Lock => ("M 5,11 H 19 A 2,2 0 0 1 21,13 V 20 A 2,2 0 0 1 19,22 H 5 A 2,2 0 0 1 3,20 V 13 A 2,2 0 0 1 5,11 Z M 7,11 V 7 A 5,5 0 0 1 17,7 V 11", false),
                SvgIconKind.Lightbulb => ("M 9,18 H 15 M 10,21 H 14 M 15.5,14.5 C 17,13.2 18,11.3 18,9 A 6,6 0 1 0 6,9 C 6,11.3 7,13.2 8.5,14.5 C 9.2,15.1 9.5,15.9 9.5,17 H 14.5 C 14.5,15.9 14.8,15.1 15.5,14.5 Z", false),
                SvgIconKind.Sparkles => ("M 12,2 L 14.2,8.8 L 21,11 L 14.2,13.2 L 12,20 L 9.8,13.2 L 3,11 L 9.8,8.8 Z M 19,3 L 19.8,5.2 L 22,6 L 19.8,6.8 L 19,9 L 18.2,6.8 L 16,6 L 18.2,5.2 Z", false),
                SvgIconKind.Bot => ("M 12,3 V 7 M 8,3 H 16 M 4,9 A 2,2 0 0 1 6,7 H 18 A 2,2 0 0 1 20,9 V 18 A 2,2 0 0 1 18,20 H 6 A 2,2 0 0 1 4,18 Z M 9,13 V 13.5 M 15,13 V 13.5 M 9,16.5 H 15", false),
                SvgIconKind.Target => ("M 12,2 A 10,10 0 1 1 11.99,2 Z M 12,6 A 6,6 0 1 1 11.99,6 Z M 12,10 A 2,2 0 1 1 11.99,10 Z", false),
                SvgIconKind.Message => ("M 21,15 A 2,2 0 0 1 19,17 H 7 L 3,21 V 5 A 2,2 0 0 1 5,3 H 19 A 2,2 0 0 1 21,5 Z", false),
                SvgIconKind.Refresh => ("M 21,4 V 10 H 15 M 3,12 A 9,9 0 0 1 18.4,5.6 L 21,10 M 3,20 V 14 H 9 M 21,12 A 9,9 0 0 1 5.6,18.4 L 3,14", false),
                SvgIconKind.Star => ("M 12,2 L 15.1,8.3 L 22,9.3 L 17,14.1 L 18.2,21 L 12,17.7 L 5.8,21 L 7,14.1 L 2,9.3 L 8.9,8.3 Z", true),
                SvgIconKind.Bolt => ("M 13,2 L 4,14 H 12 L 11,22 L 20,10 H 12 Z", true),
                SvgIconKind.Settings => ("M 12,8 A 4,4 0 1 1 11.99,8 Z M 12,2 V 4.5 M 12,19.5 V 22 M 4.9,4.9 L 6.7,6.7 M 17.3,17.3 L 19.1,19.1 M 2,12 H 4.5 M 19.5,12 H 22 M 4.9,19.1 L 6.7,17.3 M 17.3,6.7 L 19.1,4.9", false),
                SvgIconKind.Clipboard => ("M 9,3 H 15 V 6 H 9 Z M 7,4.5 H 5 A 2,2 0 0 0 3,6.5 V 20 A 2,2 0 0 0 5,22 H 19 A 2,2 0 0 0 21,20 V 6.5 A 2,2 0 0 0 19,4.5 H 17 M 8,12 H 16 M 8,16 H 13", false),
                SvgIconKind.Battery => ("M 3,7 H 19 A 2,2 0 0 1 21,9 V 15 A 2,2 0 0 1 19,17 H 3 A 2,2 0 0 1 1,15 V 9 A 2,2 0 0 1 3,7 Z M 23,11 V 13 M 5,10.5 H 15 V 13.5 H 5 Z", false),
                SvgIconKind.ThumbUp => ("M 7,10 V 21 H 3 V 10 Z M 7,10 L 11,3 A 2,2 0 0 1 14,5 V 9 H 19 A 2,2 0 0 1 21,11 L 19.5,19 A 2,2 0 0 1 17.5,21 H 7", false),
                SvgIconKind.Gamepad => ("M 6,7 H 18 A 4,4 0 0 1 22,11 L 21,17 A 2.5,2.5 0 0 1 16.5,18 L 14,15 H 10 L 7.5,18 A 2.5,2.5 0 0 1 3,17 L 2,11 A 4,4 0 0 1 6,7 Z M 6,11 H 10 M 8,9 V 13 M 15.5,10.5 V 11 M 18,12 V 12.5", false),
                SvgIconKind.Wifi => ("M 2,8.5 C 7.5,3.5 16.5,3.5 22,8.5 M 5.5,12.5 C 9.2,9 14.8,9 18.5,12.5 M 9,16.5 C 10.7,15 13.3,15 15,16.5 M 12,20 V 20.5", false),
                SvgIconKind.Briefcase => ("M 4,7 H 20 A 2,2 0 0 1 22,9 V 19 A 2,2 0 0 1 20,21 H 4 A 2,2 0 0 1 2,19 V 9 A 2,2 0 0 1 4,7 Z M 9,7 V 5 A 2,2 0 0 1 11,3 H 13 A 2,2 0 0 1 15,5 V 7", false),
                SvgIconKind.Gift => ("M 3,8 H 21 V 12 H 3 Z M 5,12 V 21 H 19 V 12 M 12,8 V 21 M 12,8 C 12,5 9.5,3 7.5,4.5 C 6,5.8 7.5,8 12,8 Z M 12,8 C 12,5 14.5,3 16.5,4.5 C 18,5.8 16.5,8 12,8 Z", false),
                SvgIconKind.Clock => ("M 12,2 A 10,10 0 1 1 11.99,2 Z M 12,6 V 12 L 16,14", false),
                SvgIconKind.Wrench => ("M 14.7,6.3 A 4.5,4.5 0 0 0 9.5,12.5 L 4,18 L 6,20 L 11.5,14.5 A 4.5,4.5 0 0 0 17.7,9.3 L 15,12 L 12,9 Z", false),
                SvgIconKind.Search => ("M 11,3 A 8,8 0 1 1 10.99,3 Z M 21,21 L 16.65,16.65", false),
                SvgIconKind.Heart => ("M 12,21 C 12,21 3,14.5 3,8.5 A 4.8,4.8 0 0 1 12,5.8 A 4.8,4.8 0 0 1 21,8.5 C 21,14.5 12,21 12,21 Z", true),
                SvgIconKind.Laptop => ("M 4,5 H 20 A 1.5,1.5 0 0 1 21.5,6.5 V 16 H 2.5 V 6.5 A 1.5,1.5 0 0 1 4,5 Z M 1,18 H 23", false),
                SvgIconKind.Music => ("M 9,18 V 5 L 21,3 V 16 M 6,20 A 2.5,2.5 0 1 1 6,15 A 2.5,2.5 0 1 1 6,20 Z M 18,18 A 2.5,2.5 0 1 1 18,13 A 2.5,2.5 0 1 1 18,18 Z", false),
                SvgIconKind.Rocket => ("M 12,2 C 16.5,5.5 18,10.5 16,16 H 8 C 6,10.5 7.5,5.5 12,2 Z M 8,13 L 4,16 L 7,17 M 16,13 L 20,16 L 17,17 M 10,19 L 12,22 L 14,19", false),
                SvgIconKind.Palette => ("M 12,2 A 10,10 0 1 0 22,12 C 22,10 20.5,9 19,9 H 17 A 2,2 0 0 0 15,11 C 15,12 15.8,12.8 15.8,14 A 2,2 0 0 1 13.8,16 H 12 M 7.5,10.5 V 11 M 10.5,7.5 V 8 M 14.5,7.5 V 8 M 7.5,14.5 V 15", false),
                SvgIconKind.Snowflake => ("M 12,2 V 22 M 2,12 H 22 M 5,5 L 19,19 M 19,5 L 5,19", false),
                SvgIconKind.Shield => ("M 12,2 L 20,5.5 V 11.5 C 20,16.5 16.5,20.5 12,22 C 7.5,20.5 4,16.5 4,11.5 V 5.5 Z", false),
                SvgIconKind.DotFilled => ("M 12,5 A 7,7 0 1 1 11.99,5 Z", true),
                SvgIconKind.DotOutline => ("M 12,5 A 7,7 0 1 1 11.99,5 Z", false),
                SvgIconKind.Users => ("M 16,21 V 19 A 4,4 0 0 0 12,15 H 5 A 4,4 0 0 0 1,19 V 21 M 4.5,7 A 4,4 0 1 1 12.5,7 A 4,4 0 1 1 4.5,7 Z M 23,21 V 19 A 4,4 0 0 0 20,15.13 M 16,3.13 A 4,4 0 0 1 16,10.87", false),
                _ => ("M 4,12.5 L 9.5,18 L 20,6.5", false)
            };
            var geo = Geometry.Parse(data);
            if (geo.CanFreeze)
                geo.Freeze();
            return new IconSpec(geo, filled);
        });
    }
}

/// <summary>
/// Attached inline formatter that parses ViewModel/localized strings containing emojis or
/// symbol glyphs and renders them using crisp SVG vector icons inside TextBlock.Inlines.
/// </summary>
public static class SvgText
{
    public static readonly DependencyProperty SourceTextProperty =
        DependencyProperty.RegisterAttached(
            "SourceText",
            typeof(string),
            typeof(SvgText),
            new PropertyMetadata(null, OnSourceTextChanged));

    public static readonly DependencyProperty IsSvgBoundProperty =
        DependencyProperty.RegisterAttached(
            "IsSvgBound",
            typeof(bool),
            typeof(SvgText),
            new PropertyMetadata(false));

    public static string? GetSourceText(DependencyObject obj) => (string?)obj.GetValue(SourceTextProperty);
    public static void SetSourceText(DependencyObject obj, string? value) => obj.SetValue(SourceTextProperty, value);

    public static bool GetIsSvgBound(DependencyObject obj) => (bool)obj.GetValue(IsSvgBoundProperty);
    public static void SetIsSvgBound(DependencyObject obj, bool value) => obj.SetValue(IsSvgBoundProperty, value);

    private static void OnSourceTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBlock tb)
            PopulateInlines(tb, e.NewValue as string);
    }

    public static bool ContainsEmojiOrSymbol(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                var cp = char.ConvertToUtf32(ch, text[i + 1]);
                if (TryMapUtf32(cp, out _, out _))
                    return true;
                i++;
                continue;
            }

            if (TryMapBmpChar(ch, out _, out _))
                return true;
        }

        return false;
    }

    public static bool TryAttachToTextBlock(TextBlock tb)
    {
        if (tb == null || GetIsSvgBound(tb))
            return false;

        if (SegoeMdl2Fallback.GetIsMdl2Source(tb)
            || SegoeMdl2Fallback.IsSegoeMdl2Font(tb.FontFamily)
            || SegoeMdl2Fallback.HasSegoeMdl2FontInStyle(tb.Style))
            return false;

        if (!ContainsEmojiOrSymbol(tb.Text))
            return false;

        var valueSource = DependencyPropertyHelper.GetValueSource(tb, TextBlock.TextProperty);
        if (BindingOperations.IsDataBound(tb, TextBlock.TextProperty))
        {
            var bindingBase = BindingOperations.GetBindingBase(tb, TextBlock.TextProperty);
            if (bindingBase == null)
                return false;

            if (bindingBase is Binding b && b.Mode is BindingMode.TwoWay or BindingMode.OneWayToSource)
                return false;

            SetIsSvgBound(tb, true);
            BindingOperations.ClearBinding(tb, TextBlock.TextProperty);
            BindingOperations.SetBinding(tb, SourceTextProperty, bindingBase);
            return true;
        }

        if (valueSource.BaseValueSource == BaseValueSource.Local && !valueSource.IsExpression)
        {
            var raw = tb.Text;
            SetIsSvgBound(tb, true);
            tb.ClearValue(TextBlock.TextProperty);
            SetSourceText(tb, raw);
            return true;
        }

        return false;
    }

    public static void PopulateInlines(TextBlock tb, string? text)
    {
        if (tb == null)
            return;

        tb.Inlines.Clear();
        if (string.IsNullOrEmpty(text))
            return;

        var segments = Tokenize(text);
        var fontSize = tb.FontSize > 0 && !double.IsNaN(tb.FontSize) ? tb.FontSize : 14.0;
        var iconSize = Math.Max(12.0, Math.Round(fontSize * 0.95, 1));

        for (var i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];
            if (seg.IconKind is { } kind)
            {
                var hasPrevText = i > 0 && !string.IsNullOrEmpty(segments[i - 1].Text) && !char.IsWhiteSpace(segments[i - 1].Text![^1]);
                var hasNextText = i + 1 < segments.Count && !string.IsNullOrEmpty(segments[i + 1].Text);
                var icon = new SvgIcon
                {
                    Kind = kind,
                    Size = iconSize,
                    Margin = new Thickness(hasPrevText ? 3 : 0, 0, hasNextText ? 5 : 0, 0)
                };
                if (!string.IsNullOrEmpty(seg.FixedHexColor))
                    icon.Foreground = SvgIcon.ResolveCachedHexBrush(seg.FixedHexColor);

                tb.Inlines.Add(new InlineUIContainer(icon)
                {
                    BaselineAlignment = BaselineAlignment.Center
                });
            }
            else if (!string.IsNullOrEmpty(seg.Text))
            {
                tb.Inlines.Add(new Run(seg.Text));
            }
        }
    }

    public static IReadOnlyList<SvgTextSegment> Tokenize(string? text)
    {
        var result = new List<SvgTextSegment>();
        if (string.IsNullOrEmpty(text))
            return result;

        var sb = new StringBuilder(text.Length);
        var trimLeadingSpaceAfterIcon = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];

            if (ch is '\uFE0E' or '\uFE0F' or '\u20E3')
                continue;

            if (trimLeadingSpaceAfterIcon)
            {
                trimLeadingSpaceAfterIcon = false;
                if (ch == ' ')
                    continue;
            }

            if (char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                var cp = char.ConvertToUtf32(ch, text[i + 1]);
                i++;
                if (TryMapUtf32(cp, out var sKind, out var sHex))
                {
                    FlushText(sb, result);
                    result.Add(new SvgTextSegment(null, sKind, sHex));
                    trimLeadingSpaceAfterIcon = true;
                }
                continue;
            }

            if (TryMapBmpChar(ch, out var kind, out var hex))
            {
                FlushText(sb, result);
                result.Add(new SvgTextSegment(null, kind, hex));
                trimLeadingSpaceAfterIcon = true;
                continue;
            }

            sb.Append(ch);
        }

        FlushText(sb, result);
        return result;
    }

    private static void FlushText(StringBuilder sb, List<SvgTextSegment> list)
    {
        if (sb.Length == 0)
            return;

        list.Add(new SvgTextSegment(sb.ToString(), null, null));
        sb.Clear();
    }

    private static bool TryMapBmpChar(char ch, out SvgIconKind kind, out string? hexColor)
    {
        hexColor = null;
        switch (ch)
        {
            case '✓' or '✔' or '✅':
                kind = SvgIconKind.Check;
                return true;
            case '✗' or '✕' or '✖' or '❌' or '⛔':
                kind = SvgIconKind.Cross;
                return true;
            case '⚠':
                kind = SvgIconKind.Warning;
                return true;
            case 'ℹ':
                kind = SvgIconKind.Info;
                return true;
            case '▶' or '►':
                kind = SvgIconKind.Play;
                return true;
            case '■' or '⏹':
                kind = SvgIconKind.Stop;
                return true;
            case '↻' or '⟳':
                kind = SvgIconKind.Refresh;
                return true;
            case '★':
                kind = SvgIconKind.Star;
                return true;
            case '⚡':
                kind = SvgIconKind.Bolt;
                return true;
            case '⚙':
                kind = SvgIconKind.Settings;
                return true;
            case '⏳' or '⏰':
                kind = SvgIconKind.Clock;
                return true;
            case '♥':
                kind = SvgIconKind.Heart;
                return true;
            case '❄':
                kind = SvgIconKind.Snowflake;
                return true;
            case '✨':
                kind = SvgIconKind.Sparkles;
                return true;
            case '●':
                kind = SvgIconKind.DotFilled;
                return true;
            case '○':
                kind = SvgIconKind.DotOutline;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    private static bool TryMapUtf32(int cp, out SvgIconKind kind, out string? hexColor)
    {
        hexColor = null;
        switch (cp)
        {
            case 0x1F4F8: // 📸
            case 0x1F4F7: // 📷
                kind = SvgIconKind.Camera;
                return true;
            case 0x1F512: // 🔒
                kind = SvgIconKind.Lock;
                return true;
            case 0x1F4A1: // 💡
                kind = SvgIconKind.Lightbulb;
                return true;
            case 0x1F31F: // 🌟
                kind = SvgIconKind.Sparkles;
                return true;
            case 0x1F916: // 🤖
                kind = SvgIconKind.Bot;
                return true;
            case 0x1F3AF: // 🎯
                kind = SvgIconKind.Target;
                return true;
            case 0x1F4AC: // 💬
                kind = SvgIconKind.Message;
                return true;
            case 0x1F504: // 🔄
                kind = SvgIconKind.Refresh;
                return true;
            case 0x1F534: // 🔴
                kind = SvgIconKind.DotFilled;
                hexColor = "#EF4444";
                return true;
            case 0x1F7E1: // 🟡
                kind = SvgIconKind.DotFilled;
                hexColor = "#F59E0B";
                return true;
            case 0x1F7E0: // 🟠
                kind = SvgIconKind.DotFilled;
                hexColor = "#F97316";
                return true;
            case 0x1F7E2: // 🟢
                kind = SvgIconKind.DotFilled;
                hexColor = "#22C55E";
                return true;
            case 0x1F44D: // 👍
            case 0x1F4AA: // 💪
                kind = SvgIconKind.ThumbUp;
                return true;
            case 0x1F4CB: // 📋
            case 0x1F4DD: // 📝
                kind = SvgIconKind.Clipboard;
                return true;
            case 0x1F50B: // 🔋
                kind = SvgIconKind.Battery;
                return true;
            case 0x1F3AE: // 🎮
                kind = SvgIconKind.Gamepad;
                return true;
            case 0x1F4F6: // 📶
                kind = SvgIconKind.Wifi;
                return true;
            case 0x1F4BC: // 💼
                kind = SvgIconKind.Briefcase;
                return true;
            case 0x1F381: // 🎁
                kind = SvgIconKind.Gift;
                return true;
            case 0x1F527: // 🔧
                kind = SvgIconKind.Wrench;
                return true;
            case 0x1F50D: // 🔍
                kind = SvgIconKind.Search;
                return true;
            case 0x1F4BB: // 💻
                kind = SvgIconKind.Laptop;
                return true;
            case 0x1F3B6: // 🎶
                kind = SvgIconKind.Music;
                return true;
            case 0x1F680: // 🚀
                kind = SvgIconKind.Rocket;
                return true;
            case 0x1F3A8: // 🎨
                kind = SvgIconKind.Palette;
                return true;
            case 0x1F6E1: // 🛡
                kind = SvgIconKind.Shield;
                return true;
            default:
                // Unknown surrogate-pair emoji still renders cleanly instead of throwing tofu
                if (cp >= 0x1F000)
                {
                    kind = SvgIconKind.Info;
                    return true;
                }
                kind = default;
                return false;
        }
    }
}
