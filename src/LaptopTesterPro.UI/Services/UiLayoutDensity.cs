using System.Windows;
using Serilog;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Adapts spacing and typography to <b>fit the viewport</b> (zoom-to-fit),
/// not to enlarge content until pages scroll (zoom-to-scroll).
/// OS DPI already maps DIPs → physical pixels; we only tighten on short
/// shop screens and apply a very mild bump when vertical space is abundant.
/// </summary>
public static class UiLayoutDensity
{
    public enum DensityLevel
    {
        Comfortable,
        Normal,
        Compact,
        Dense
    }

    public static DensityLevel Current { get; private set; } = DensityLevel.Normal;

    /// <summary>Extra multiplier on base type (readability-first; typically 1.0–1.12).</summary>
    public static double FontScale { get; private set; } = 1.0;

    private static bool _hasAppliedOnce;
    private static DensityLevel _lastAppliedLevel;
    private static double _lastAppliedFontScale;
    private static double _lastAppliedDpiScale;

    /// <summary>Call once after Application resources load (defaults for styles).</summary>
    public static void EnsureDefaults()
    {
        var app = Application.Current;
        if (app == null) return;

        SetIfMissing(app, "PageRootMargin", new Thickness(0));
        SetIfMissing(app, "PageContentMargin", new Thickness(14, 11, 14, 7));
        SetIfMissing(app, "CardPadding", new Thickness(14, 10, 14, 10));
        SetIfMissing(app, "CardCompactPadding", new Thickness(12, 8, 12, 8));
        SetIfMissing(app, "PageTitleFontSize", 22.0);
        SetIfMissing(app, "PageSubtitleFontSize", 14.0);
        SetIfMissing(app, "BodyFontSize", 14.0);
        SetIfMissing(app, "SmallFontSize", 13.0);
        SetIfMissing(app, "KpiHeroFontSize", 32.0);
        SetIfMissing(app, "KpiValueFontSize", 24.0);
        SetIfMissing(app, "KpiLabelFontSize", 11.5);
        SetIfMissing(app, "IconFontSize", 17.0);
        SetIfMissing(app, "IconFontSizeLarge", 20.0);
        SetIfMissing(app, "FeatureIconFontSize", 28.0);
        SetIfMissing(app, "HeroIconFontSize", 38.0);
        SetIfMissing(app, "EmptyStateIconFontSize", 52.0);
        SetIfMissing(app, "IconBoxSize", 44.0);
        SetIfMissing(app, "QuickActionIconSize", 28.0);
        SetIfMissing(app, "ShellBrandFontSize", 20.0);
        SetIfMissing(app, "ShellNavFontSize", 15.0);
        SetIfMissing(app, "ShellIconFontSize", 18.0);
        SetIfMissing(app, "ShellLogoSize", 36.0);
        SetIfMissing(app, "ShellControlSize", 42.0);
        SetIfMissing(app, "ShellTabPadding", new Thickness(14, 8, 14, 8));
        SetIfMissing(app, "ShellTabMinHeight", 40.0);
        SetIfMissing(app, "ShellBrandMargin", new Thickness(0, 0, 20, 0));
        SetIfMissing(app, "UiFontScale", 1.0);
        SetIfMissing(app, "SectionGap", new Thickness(0, 0, 0, 12));
        SetIfMissing(app, "TitleBarPadding", new Thickness(14, 8, 14, 8));
        SetIfMissing(app, "StatusBarPadding", new Thickness(12, 4, 12, 4));
        SetIfMissing(app, "PageContentMaxWidth", 1240.0);
        SetIfMissing(app, "HelpLegendExpandedDefault", false);
    }

    /// <summary>
    /// Apply density from the main window client size (DIPs) and optional DPI scale
    /// (1.0 = 96 DPI, 1.25 = 120 DPI, 1.5 = 144 DPI, …).
    /// </summary>
    public static void Apply(double width, double height, double dpiScale = 1.0) =>
        Apply(width, height, dpiScale, fontScaleOverride: null);

    /// <summary>Apply density for an Auto-Fit layout: sizes are the post-transform layout size (P2-07).</summary>
    public static void Apply(EffectiveLayout layout, double dpiScale) =>
        Apply(layout.LayoutWidth, layout.LayoutHeight, dpiScale, layout.FontScale);

    private static void Apply(double width, double height, double dpiScale, double? fontScaleOverride)
    {
        if (width <= 0 || height <= 0) return;
        if (dpiScale <= 0) dpiScale = 1.0;

        var level = Resolve(width, height);
        var fontScale = fontScaleOverride ?? ResolveFontScale(width, height, dpiScale);

        var app = Application.Current;
        if (app == null) return;

        if (_hasAppliedOnce
            && level == _lastAppliedLevel
            && Math.Abs(fontScale - _lastAppliedFontScale) < 0.001
            && Math.Abs(dpiScale - _lastAppliedDpiScale) < 0.001
            && app.Resources.Contains("PageContentMargin"))
        {
            return;
        }

        _hasAppliedOnce = true;
        _lastAppliedLevel = level;
        _lastAppliedFontScale = fontScale;
        _lastAppliedDpiScale = dpiScale;

        ApplyLevel(level, width, height, fontScale, dpiScale);
    }

    /// <summary>
    /// Prefer denser bands so home + hubs fit without vertical scroll.
    /// Comfortable only on very tall workspaces.
    /// </summary>
    public static DensityLevel Resolve(double width, double height)
    {
        // After title bar / status / taskbar, maximized 1080p is often ~900–1000 DIPs tall
        if (height < 680 || width < 1000)
            return DensityLevel.Dense;
        if (height < 880 || width < 1200)
            return DensityLevel.Compact;
        // Tall workspace only — avoid Comfortable on typical 1080p/2K maximized
        if (height >= 1100 && width >= 1600)
            return DensityLevel.Comfortable;
        return DensityLevel.Normal;
    }

    /// <summary>
    /// Fit-first scale. OS DPI already enlarges UI on high-res panels; we must not
    /// multiply fonts/padding until every page needs a scrollbar.
    /// </summary>
    public static double ResolveFontScale(double width, double height, double dpiScale)
    {
        if (dpiScale <= 0) dpiScale = 1.0;

        // Never shrink type below the design size. Short screens should scroll
        // vertically instead of making labels hard to read.
        var scale = 1.0;

        // Abundant height only: tiny readability bump (never the old 1.3–1.6 zoom)
        if (height >= 1050 && width >= 1500)
            scale = Math.Max(scale, 1.03);
        if (height >= 1200 && width >= 1700)
            scale = Math.Max(scale, 1.06);

        // At 4K/100%, 13 DIP text is physically very small. A modest bump is
        // safe because content width is capped and avoids the former 1.3–1.6x
        // zoom that forced every page to scroll.
        var physicalWidth = width * dpiScale;
        var physicalHeight = height * dpiScale;
        if (dpiScale <= 1.1 && physicalWidth >= 3800 && physicalHeight >= 2100)
            scale = Math.Max(scale, 1.12);

        // High OS DPI already scales everything — stay flat or slightly under
        if (dpiScale >= 1.25)
            scale = Math.Min(scale, 1.02);
        if (dpiScale >= 1.5)
            scale = Math.Min(scale, 1.0);

        // Hard cap: only 4K/100% reaches 1.12; every scaled viewport stays at
        // or below 1.0 so Windows DPI remains the single source of enlargement.
        return Math.Clamp(scale, 1.0, 1.12);
    }

    /// <summary>
    /// Computes proportional LayoutTransform scale factor so the workspace fits
    /// small windows cleanly (down to 0.72x) and expands smoothly on standard/large screens (up to 1.20x).
    /// </summary>
    /// <summary>
    /// What the workspace actually lays out at once Auto-Fit's LayoutTransform is applied (P2-07):
    /// density and viewport mode come from the post-transform size, and the font bump is dropped
    /// whenever the transform already scales, so the two never stack (4K@100 % was ≈1.34×).
    /// </summary>
    public readonly record struct EffectiveLayout(
        double AutoScale, double LayoutWidth, double LayoutHeight, double FontScale, DensityLevel Density)
    {
        public bool IsScaled => Math.Abs(AutoScale - 1.0) > 0.01;
        /// <summary>Total text enlargement relative to design size (transform × font scale).</summary>
        public double CombinedTextScale => AutoScale * FontScale;
    }

    public static EffectiveLayout ResolveEffectiveLayout(double windowWidth, double windowHeight, double dpiScale, bool autoFitEnabled)
    {
        var autoScale = ResolveAutoFitScale(windowWidth, windowHeight, autoFitEnabled);
        var layoutWidth = windowWidth / autoScale;
        var layoutHeight = windowHeight / autoScale;
        var fontScale = Math.Abs(autoScale - 1.0) > 0.01
            ? 1.0
            : ResolveFontScale(windowWidth, windowHeight, dpiScale);
        return new EffectiveLayout(autoScale, layoutWidth, layoutHeight, fontScale, Resolve(layoutWidth, layoutHeight));
    }

    public static double ResolveAutoFitScale(double windowWidth, double windowHeight, bool autoFitEnabled)
    {
        if (!autoFitEnabled || double.IsNaN(windowWidth) || double.IsNaN(windowHeight)
            || windowWidth <= 0 || windowHeight <= 0)
            return 1.0;

        var ratio = Math.Min(windowWidth / 1160.0, windowHeight / 640.0);
        return Math.Round(Math.Clamp(ratio, 0.72, 1.20), 3);
    }

    private static void ApplyLevel(
        DensityLevel level,
        double width,
        double height,
        double fontScale,
        double dpiScale)
    {
        var app = Application.Current;
        if (app == null) return;

        Current = level;
        FontScale = fontScale;

        double title, subtitle, body, small, kpiHero, kpiValue;
        const double kpiLabel = 11.5;
        double heroBase, featureBase, iconBoxBase, shellBrand, shellNav, shellIcon, shellLogo, shellControl, shellTabMinH;
        Thickness content, card, cardCompact, section, titleBar, statusBar, shellTabPad, shellBrandMargin;
        bool legendExpanded;

        switch (level)
        {
            case DensityLevel.Comfortable:
                // Still modest — Comfortable used to force scroll on home
                content = new Thickness(16, 12, 16, 8);
                card = new Thickness(14, 10, 14, 10);
                cardCompact = new Thickness(12, 8, 12, 8);
                title = 26; subtitle = 16; body = 16; small = 14;
                kpiHero = 34.0; kpiValue = 26.0;
                heroBase = 38; featureBase = 28; iconBoxBase = 44;
                shellBrand = 22; shellNav = 16; shellIcon = 19; shellLogo = 40; shellControl = 44; shellTabMinH = 44;
                shellTabPad = new Thickness(18, 10, 18, 10);
                shellBrandMargin = new Thickness(0, 0, 28, 0);
                section = new Thickness(0, 0, 0, 16);
                titleBar = new Thickness(16, 10, 16, 10);
                statusBar = new Thickness(14, 5, 14, 5);
                legendExpanded = false;
                break;

            case DensityLevel.Compact:
                content = new Thickness(10, 10, 10, 6);
                card = new Thickness(12, 8, 12, 8);
                cardCompact = new Thickness(10, 6, 10, 6);
                title = 20.5; subtitle = 14; body = 14; small = 12.5;
                kpiHero = 28.0; kpiValue = 22.0;
                heroBase = 32; featureBase = 24; iconBoxBase = 38;
                shellBrand = 17.5; shellNav = 14; shellIcon = 16.5; shellLogo = 32; shellControl = 38; shellTabMinH = 36;
                shellTabPad = new Thickness(11, 6, 11, 6);
                shellBrandMargin = new Thickness(0, 0, 12, 0);
                section = new Thickness(0, 0, 0, 8);
                titleBar = new Thickness(10, 4, 10, 4);
                statusBar = new Thickness(10, 3, 10, 3);
                legendExpanded = false;
                break;

            case DensityLevel.Dense:
                content = new Thickness(7, 7, 7, 4);
                card = new Thickness(12, 8, 12, 8);
                cardCompact = new Thickness(8, 6, 8, 6);
                title = 20; subtitle = 14; body = 14; small = 12.5;
                kpiHero = 26.0; kpiValue = 20.0;
                heroBase = 28; featureBase = 22; iconBoxBase = 34;
                shellBrand = 16; shellNav = 13; shellIcon = 15.5; shellLogo = 28; shellControl = 36; shellTabMinH = 34;
                shellTabPad = new Thickness(9, 5, 9, 5);
                shellBrandMargin = new Thickness(0, 0, 8, 0);
                section = new Thickness(0, 0, 0, 6);
                titleBar = new Thickness(8, 3, 8, 3);
                statusBar = new Thickness(8, 2, 8, 2);
                legendExpanded = false;
                break;

            default: // Normal — shop default (maximized 1080p / 2K)
                content = new Thickness(14, 11, 14, 7);
                card = new Thickness(14, 10, 14, 10);
                cardCompact = new Thickness(12, 8, 12, 8);
                title = 23; subtitle = 15; body = 15; small = 13.5;
                kpiHero = 32.0; kpiValue = 24.0;
                heroBase = 36; featureBase = 26; iconBoxBase = 42;
                shellBrand = 20; shellNav = 15; shellIcon = 18; shellLogo = 36; shellControl = 42; shellTabMinH = 40;
                shellTabPad = new Thickness(15, 8, 15, 8);
                shellBrandMargin = new Thickness(0, 0, 20, 0);
                section = new Thickness(0, 0, 0, 12);
                titleBar = new Thickness(12, 6, 12, 6);
                statusBar = new Thickness(12, 4, 12, 4);
                legendExpanded = false;
                break;
        }

        // Spacing tracks fontScale gently (down when scale&lt;1, slight up when scale&gt;1)
        var spaceScale = fontScale < 1.0
            ? fontScale
            : 1.0 + (fontScale - 1.0) * 0.2;
        content = ScaleThickness(content, spaceScale);
        card = ScaleThickness(card, spaceScale);
        cardCompact = ScaleThickness(cardCompact, spaceScale);
        section = ScaleThickness(section, spaceScale);
        titleBar = ScaleThickness(titleBar, Math.Min(spaceScale, 1.08));
        statusBar = ScaleThickness(statusBar, Math.Min(spaceScale, 1.05));

        title = Math.Round(title * fontScale, 1);
        subtitle = Math.Round(subtitle * fontScale, 1);
        body = Math.Round(body * fontScale, 1);
        small = Math.Round(small * fontScale, 1);
        var icon = Math.Round(17 * fontScale, 1);
        var iconLg = Math.Round(20 * fontScale, 1);
        var featureIcon = Math.Round(featureBase * fontScale, 1);
        var heroIcon = Math.Round(heroBase * fontScale, 1);
        var emptyStateIcon = Math.Round(52 * fontScale, 1);
        var iconBox = Math.Round(iconBoxBase * fontScale, 0);
        var quickIcon = Math.Round(28 * fontScale, 0);

        Set(app, "PageRootMargin", new Thickness(0));
        Set(app, "PageContentMargin", content);
        Set(app, "CardPadding", card);
        Set(app, "CardCompactPadding", cardCompact);
        Set(app, "PageTitleFontSize", title);
        Set(app, "PageSubtitleFontSize", subtitle);
        Set(app, "BodyFontSize", body);
        Set(app, "SmallFontSize", small);
        Set(app, "KpiHeroFontSize", kpiHero);
        Set(app, "KpiValueFontSize", kpiValue);
        Set(app, "KpiLabelFontSize", kpiLabel);
        Set(app, "IconFontSize", icon);
        Set(app, "IconFontSizeLarge", iconLg);
        Set(app, "FeatureIconFontSize", featureIcon);
        Set(app, "HeroIconFontSize", heroIcon);
        Set(app, "EmptyStateIconFontSize", emptyStateIcon);
        Set(app, "IconBoxSize", iconBox);
        Set(app, "QuickActionIconSize", quickIcon);
        Set(app, "ShellBrandFontSize", Math.Round(shellBrand * fontScale, 1));
        Set(app, "ShellNavFontSize", Math.Round(shellNav * fontScale, 1));
        Set(app, "ShellIconFontSize", Math.Round(shellIcon * fontScale, 1));
        Set(app, "ShellLogoSize", Math.Round(shellLogo * fontScale, 0));
        Set(app, "ShellControlSize", Math.Round(shellControl * fontScale, 0));
        Set(app, "ShellTabPadding", shellTabPad);
        Set(app, "ShellTabMinHeight", Math.Round(shellTabMinH * fontScale, 0));
        Set(app, "ShellBrandMargin", shellBrandMargin);
        Set(app, "UiFontScale", fontScale);
        Set(app, "SectionGap", section);
        Set(app, "TitleBarPadding", titleBar);
        Set(app, "StatusBarPadding", statusBar);
        Set(app, "PageContentMaxWidth", 1240.0);
        Set(app, "HelpLegendExpandedDefault", legendExpanded);

        if (app.MainWindow != null)
            app.MainWindow.FontSize = body;

        Log.Information(
            "UI density={Level} fontScale={Scale:0.00} dpi={Dpi:0.00} body={Body} for {W:0}×{H:0} (phys≈{Pw:0}×{Ph:0}) mode=fit",
            level, fontScale, dpiScale, body, width, height, width * dpiScale, height * dpiScale);
    }

    private static Thickness ScaleThickness(Thickness t, double s) =>
        new(
            Math.Round(t.Left * s, 1),
            Math.Round(t.Top * s, 1),
            Math.Round(t.Right * s, 1),
            Math.Round(t.Bottom * s, 1));

    private static void Set(Application app, string key, object value) =>
        app.Resources[key] = value;

    private static void SetIfMissing(Application app, string key, object value)
    {
        if (!app.Resources.Contains(key))
            app.Resources[key] = value;
    }
}
