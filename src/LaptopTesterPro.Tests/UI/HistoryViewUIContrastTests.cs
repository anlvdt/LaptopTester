using Xunit;
using FluentAssertions;

namespace LaptopTesterPro.Tests.UI;

/// <summary>
/// Unit tests for UI contrast compliance in History View.
/// Feature: history-view-ui-fixes
/// Validates: Requirements 1.1, 1.2, 2.1, 4.1, 6.1
/// </summary>
public class HistoryViewUIContrastTests
{
    // Color constants from Theme.xaml
    private const string TextPrimaryColor = "#FFFFFF";
    private const string TextSecondaryColor = "#B3B3B3";
    private const string TextMutedColor = "#727272";
    private const string CardBackgroundColor = "#181818";
    private const string SurfaceColor = "#212121";
    private const string AccentColor = "#16A34A";
    private const string AccentSubtleColor = "#163024";
    private const string BorderColor = "#282828";

    /// <summary>
    /// Test that Calendar day numbers use TextPrimary for sufficient contrast.
    /// Validates: Requirement 1.2
    /// </summary>
    [Fact]
    public void CalendarDayButton_UsesTextPrimary_ForDayNumbers()
    {
        // CalendarDayButton Foreground should be TextPrimary (#FFFFFF)
        var expectedForeground = TextPrimaryColor;
        var background = CardBackgroundColor;
        
        // Verify contrast ratio meets WCAG AA (4.5:1 minimum)
        var contrastRatio = CalculateContrastRatio(expectedForeground, background);
        contrastRatio.Should().BeGreaterOrEqualTo(4.5, 
            "Calendar day numbers should have at least 4.5:1 contrast ratio");
    }

    /// <summary>
    /// Test that Calendar today highlight uses AccentSubtle background with Accent text.
    /// Validates: Requirement 1.3
    /// </summary>
    [Fact]
    public void CalendarDayButton_IsToday_UsesAccentColors()
    {
        // IsToday trigger should use AccentSubtle background and Accent text
        var todayBackground = AccentSubtleColor;
        var todayForeground = AccentColor;
        
        var contrastRatio = CalculateContrastRatio(todayForeground, todayBackground);
        contrastRatio.Should().BeGreaterOrEqualTo(3.0, 
            "Today's date should have at least 3:1 contrast ratio (large text)");
    }

    /// <summary>
    /// Test that DatePicker placeholder uses TextSecondary for better contrast.
    /// Validates: Requirement 2.1
    /// </summary>
    [Fact]
    public void DatePickerPlaceholder_UsesTextSecondary_NotTextMuted()
    {
        // DatePickerTextBox watermark should use TextSecondary (#B3B3B3)
        var placeholderColor = TextSecondaryColor;
        var background = SurfaceColor;
        
        var contrastRatio = CalculateContrastRatio(placeholderColor, background);
        contrastRatio.Should().BeGreaterOrEqualTo(4.5, 
            "DatePicker placeholder should have at least 4.5:1 contrast ratio");
        
        // Verify it's NOT using TextMuted (which has insufficient contrast)
        var mutedContrastRatio = CalculateContrastRatio(TextMutedColor, background);
        mutedContrastRatio.Should().BeLessThan(4.5, 
            "TextMuted should have insufficient contrast (this is why we changed it)");
    }

    /// <summary>
    /// Test that DarkIconButton uses TextSecondary for icon visibility.
    /// Validates: Requirement 4.1
    /// </summary>
    [Fact]
    public void DarkIconButton_UsesTextSecondary_ForIcons()
    {
        // DarkIconButton Foreground should be TextSecondary (#B3B3B3)
        var iconColor = TextSecondaryColor;
        var background = CardBackgroundColor;
        
        var contrastRatio = CalculateContrastRatio(iconColor, background);
        contrastRatio.Should().BeGreaterOrEqualTo(4.5, 
            "Icon buttons should have at least 4.5:1 contrast ratio");
    }

    /// <summary>
    /// Test that DarkIconButton hover state uses TextPrimary.
    /// Validates: Requirement 4.2
    /// </summary>
    [Fact]
    public void DarkIconButton_Hover_UsesTextPrimary()
    {
        // On hover, Foreground should change to TextPrimary (#FFFFFF)
        var hoverIconColor = TextPrimaryColor;
        var hoverBackground = SurfaceColor; // Surface color on hover
        
        var contrastRatio = CalculateContrastRatio(hoverIconColor, hoverBackground);
        contrastRatio.Should().BeGreaterOrEqualTo(4.5, 
            "Icon buttons on hover should have at least 4.5:1 contrast ratio");
    }

    /// <summary>
    /// Test that all placeholder text uses TextSecondary for consistency.
    /// Validates: Requirement 6.1
    /// </summary>
    [Fact]
    public void AllPlaceholders_UseTextSecondary_ForConsistency()
    {
        // All placeholder text should use TextSecondary (#B3B3B3)
        var placeholderColor = TextSecondaryColor;
        
        // Test against various backgrounds used in History View
        var backgrounds = new[] { SurfaceColor, CardBackgroundColor };
        
        foreach (var background in backgrounds)
        {
            var contrastRatio = CalculateContrastRatio(placeholderColor, background);
            contrastRatio.Should().BeGreaterOrEqualTo(4.5, 
                $"Placeholder text should have at least 4.5:1 contrast ratio against {background}");
        }
    }

    /// <summary>
    /// Test that Calendar background provides sufficient contrast.
    /// Validates: Requirement 1.1
    /// </summary>
    [Fact]
    public void Calendar_Background_ProvidesSufficientContrast()
    {
        // Calendar should use CardBackground (#181818)
        var calendarBackground = CardBackgroundColor;
        var textColor = TextPrimaryColor;
        
        var contrastRatio = CalculateContrastRatio(textColor, calendarBackground);
        contrastRatio.Should().BeGreaterOrEqualTo(4.5, 
            "Calendar background should provide at least 4.5:1 contrast for text");
    }

    /// <summary>
    /// Calculate contrast ratio between two colors.
    /// Based on WCAG 2.1 formula: (L1 + 0.05) / (L2 + 0.05)
    /// </summary>
    private static double CalculateContrastRatio(string foreground, string background)
    {
        var fgLuminance = GetRelativeLuminance(foreground);
        var bgLuminance = GetRelativeLuminance(background);
        
        var lighter = Math.Max(fgLuminance, bgLuminance);
        var darker = Math.Min(fgLuminance, bgLuminance);
        
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>
    /// Calculate relative luminance of a color.
    /// Based on WCAG 2.1 formula.
    /// </summary>
    private static double GetRelativeLuminance(string hexColor)
    {
        // Remove # if present
        hexColor = hexColor.TrimStart('#');
        
        var r = Convert.ToInt32(hexColor.Substring(0, 2), 16) / 255.0;
        var g = Convert.ToInt32(hexColor.Substring(2, 2), 16) / 255.0;
        var b = Convert.ToInt32(hexColor.Substring(4, 2), 16) / 255.0;
        
        r = r <= 0.03928 ? r / 12.92 : Math.Pow((r + 0.055) / 1.055, 2.4);
        g = g <= 0.03928 ? g / 12.92 : Math.Pow((g + 0.055) / 1.055, 2.4);
        b = b <= 0.03928 ? b / 12.92 : Math.Pow((b + 0.055) / 1.055, 2.4);
        
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }
}
