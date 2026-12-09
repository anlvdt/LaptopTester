namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Clean, Professional Report Colors
/// </summary>
public static class ReportColors
{
    public const string Text = "#1a1a1a";
    public const string TextSecondary = "#4a4a4a";
    public const string TextMuted = "#6b7280";
    public const string Border = "#e5e7eb";
    public const string BorderDark = "#d1d5db";
    public const string Background = "#f9fafb";
    public const string Success = "#059669";
    public const string Warning = "#d97706";
    public const string Error = "#dc2626";
    public const string Neutral = "#6b7280";
}

/// <summary>
/// Immutable color palette supporting both standard Color and high-contrast Black &amp; White print themes.
/// </summary>
public sealed record ReportPalette(
    string Text,
    string TextSecondary,
    string TextMuted,
    string Border,
    string BorderDark,
    string Background,
    string Surface,
    string Success,
    string Warning,
    string Error,
    string Neutral,
    string Accent,
    string TipBackground,
    string WarnBackground,
    bool IsBlackAndWhite)
{
    public static ReportPalette Color { get; } = new(
        Text: ReportColors.Text,
        TextSecondary: ReportColors.TextSecondary,
        TextMuted: ReportColors.TextMuted,
        Border: ReportColors.Border,
        BorderDark: ReportColors.BorderDark,
        Background: ReportColors.Background,
        Surface: "#ffffff",
        Success: ReportColors.Success,
        Warning: ReportColors.Warning,
        Error: ReportColors.Error,
        Neutral: ReportColors.Neutral,
        Accent: "#2563eb",
        TipBackground: "#f0fdf4",
        WarnBackground: "#fefce8",
        IsBlackAndWhite: false);

    public static ReportPalette BlackAndWhite { get; } = new(
        Text: "#000000",
        TextSecondary: "#333333",
        TextMuted: "#666666",
        Border: "#d4d4d4",
        BorderDark: "#000000",
        Background: "#e5e5e5",
        Surface: "#ffffff",
        Success: "#000000",
        Warning: "#333333",
        Error: "#000000",
        Neutral: "#666666",
        Accent: "#000000",
        TipBackground: "#f5f5f5",
        WarnBackground: "#e5e5e5",
        IsBlackAndWhite: true);

    public static ReportPalette Get(bool blackAndWhite) => blackAndWhite ? BlackAndWhite : Color;
}
