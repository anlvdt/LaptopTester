using System.Text.RegularExpressions;
using System.Xml.Linq;
using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;

namespace LaptopTesterPro.Tests.UI;

/// <summary>
/// Regression suite for UI, Theme/Contrast, Layout/DPI, Loading Animation,
/// Lifecycle, and Accessibility audit fixes.
/// </summary>
public class UiThemeLayoutAuditFixTests
{
    private static readonly string UiRoot =
        Path.Combine(AuditHelper.GetSourceRoot(), "LaptopTesterPro.UI");

    private static string ReadUi(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { UiRoot }.Concat(parts).ToArray()))
            .Replace("\r\n", "\n");

    [Fact]
    public void TempToColorConverter_HotTemperatures_NeverReturnGreenAccentLight()
    {
        var source = ReadUi("Converters", "Converters.cs");
        var match = Regex.Match(
            source,
            @"public class TempToColorConverter[\s\S]*?public object ConvertBack",
            RegexOptions.Multiline);
        match.Success.Should().BeTrue();
        match.Value.Should().NotContain("AccentLight",
            "temperatures >= 80C must return warning/error tokens, never green AccentLight");
        match.Value.Should().Contain("\"Error\"");
    }

    [Fact]
    public void DarkComboBox_ToggleButtonSpansBothColumns_WithNonHitTestableContent()
    {
        var xaml = ReadUi("Styles", "Theme.Misc.xaml");
        var styleStart = xaml.IndexOf("x:Key=\"DarkComboBox\"", StringComparison.Ordinal);
        styleStart.Should().BeGreaterThanOrEqualTo(0);
        var styleEnd = xaml.IndexOf("x:Key=\"DarkComboBoxItem\"", styleStart, StringComparison.Ordinal);
        var styleBlock = xaml[styleStart..styleEnd];

        styleBlock.Should().Contain("Grid.ColumnSpan=\"2\"");
        styleBlock.Should().Contain("IsHitTestVisible=\"False\"");
    }

    [Fact]
    public void QuickTestWizard_ModalAndResults_UseThemeTokensWorkAreaAndSubtleBadges()
    {
        var cs = ReadUi("Views", "QuickTestWizardView.xaml.cs");
        cs.Should().NotContain("Brushes.White");
        cs.Should().Contain("SetResourceReference(TextBlock.ForegroundProperty, \"TextPrimary\")");
        cs.Should().Contain("SystemParameters.WorkArea");
        cs.Should().Contain("new WrapPanel");
        cs.Should().Contain("if (_viewModel == null || !IsLoaded) return;");
        cs.Should().Contain("finally");
        cs.Should().Contain("StopCommand.Execute");
        cs.Should().Contain("StopTestCommand.Execute");
        cs.Should().Contain("Owner = Window.GetWindow(this)");
        cs.Should().Contain("ToolTip =");
        cs.Should().Contain("AutomationProperties.SetName(closeBtn");

        var xaml = ReadUi("Views", "QuickTestWizardView.xaml");
        xaml.Should().NotContain("StatusToBackgroundConverter");
        xaml.Should().Contain("WizardResultBadgeBorder");
        xaml.Should().Contain("WizardResultBadgeText");
        xaml.Should().Contain("Foreground=\"{DynamicResource TextOnAccent}\"");
        xaml.Should().Contain("SizeChanged=\"OnTimelineGridSizeChanged\"");
        xaml.Should().Contain("<WrapPanel");
    }

    [Fact]
    public void FullScreenTestWindow_InstructionsOverlay_UsesFixedDarkTranslucentBackground()
    {
        var xaml = ReadUi("Views", "FullScreenTestWindow.xaml");
        var overlayIndex = xaml.IndexOf("x:Name=\"InstructionsOverlay\"", StringComparison.Ordinal);
        overlayIndex.Should().BeGreaterThanOrEqualTo(0);
        var overlayBlock = xaml.Substring(overlayIndex, Math.Min(400, xaml.Length - overlayIndex));
        overlayBlock.Should().Contain("Background=\"#CC000000\"");
        overlayBlock.Should().NotContain("{DynamicResource OverlayDark}");
    }

    [Fact]
    public void TouchpadTestView_UsesThemeTokensVmCommandsAndBoundedCanvasWithTimerCleanup()
    {
        var cs = ReadUi("Views", "TouchpadTestView.xaml.cs");
        cs.Should().NotContain("Color.FromRgb(45, 45, 68)");
        cs.Should().NotContain("\"Not tested\"");
        cs.Should().Contain("SetResourceReference(Border.BackgroundProperty, \"Surface\")");
        cs.Should().Contain("SetResourceReference(TextBlock.ForegroundProperty, \"TextMuted\")");
        cs.Should().Contain("RecordLeftClickCommand");
        cs.Should().Contain("RecordRightClickCommand");
        cs.Should().Contain("RecordScrollCommand");
        cs.Should().Contain("StartTestCommand");
        cs.Should().Contain("ResetTestCommand");
        cs.Should().Contain("MaxCanvasSegments = 500");
        cs.Should().Contain("OnUnloaded");
    }

    [Fact]
    public void LoadingIndicators_AnimateSmoothlyInsteadOfStayingFrozen()
    {
        var controlsTheme = ReadUi("Styles", "Theme.Controls.xaml");
        var kiroStart = controlsTheme.IndexOf("x:Key=\"KiroProgressBar\"", StringComparison.Ordinal);
        kiroStart.Should().BeGreaterThanOrEqualTo(0);
        var kiroBlock = controlsTheme.Substring(kiroStart, Math.Min(1800, controlsTheme.Length - kiroStart));
        kiroBlock.Should().Contain("IsIndeterminate");
        kiroBlock.Should().Contain("BeginStoryboard");

        var banner = ReadUi("Controls", "TestStateBanner.xaml");
        banner.Should().Contain("RotateTransform");
        banner.Should().Contain("BeginStoryboard");
    }

    [Fact]
    public void ContrastFixes_AreAppliedAcrossThemesAndViews()
    {
        var misc = ReadUi("Styles", "Theme.Misc.xaml");
        misc.Should().Contain("Content=\"{DynamicResource DatePicker.Placeholder}\"\n                                            Foreground=\"{DynamicResource TextMuted}\"");
        var chipStart = misc.IndexOf("x:Key=\"StatusChipInfo\"", StringComparison.Ordinal);
        misc.Substring(chipStart, Math.Min(250, misc.Length - chipStart))
            .Should().Contain("InfoSubtle");

        var calendar = ReadUi("Styles", "CalendarStyles.xaml");
        calendar.Should().Contain("Property=\"TextElement.Foreground\" Value=\"{DynamicResource AccentLight}\"");
        calendar.Should().NotContain("Property=\"TextElement.Foreground\" Value=\"{DynamicResource Accent}\"");

        var customDialog = ReadUi("Views", "CustomDialog.xaml.cs");
        customDialog.Should().Contain("ThemeBrush(\"ErrorAction\"");

        var keyboardCs = ReadUi("Views", "KeyboardTestView.xaml.cs");
        keyboardCs.Should().NotContain("Colors.White");
        keyboardCs.Should().Contain("TextOnAccent");
        keyboardCs.Should().Contain("ComponentDispatcher.ThreadFilterMessage -= ComponentDispatcher_ThreadFilterMessage;");

        var display = ReadUi("Views", "DisplayTestView.xaml");
        display.Should().Contain("Background=\"White\" CornerRadius=\"6\" Margin=\"4\" BorderBrush=\"{DynamicResource BorderBrush}\"");

        var storage = ReadUi("Views", "StorageTestView.xaml");
        storage.Should().Contain("<Setter Property=\"Foreground\" Value=\"{DynamicResource TextPrimary}\"/>");
        storage.Should().Contain("ConverterParameter=10");
        storage.Should().Contain("ErrorOnSubtle");
    }

    [Fact]
    public void MainWindow_FixesSurfaceBaseMaximizeGlyphBindingsBannerAndCommandPalette()
    {
        var xaml = ReadUi("Views", "MainWindow.xaml");
        var cs = ReadUi("Views", "MainWindow.xaml.cs");

        xaml.Should().NotContain("SurfaceBase");
        xaml.Should().Contain("Background=\"{DynamicResource TitleBar}\"");
        xaml.Should().Contain("MouseLeftButtonUp=\"CommandPaletteList_MouseLeftButtonUp\"");
        xaml.Should().Contain("CommandPaletteSearchHint");
        xaml.Should().Contain("MinWidth=\"32\" MinHeight=\"32\"");

        cs.Should().Contain("UpdateMaximizeGlyph();");
        cs.Should().NotContain("TabDashboard.IsChecked = true");
        cs.Should().Contain("CommandPaletteList_MouseLeftButtonUp");
    }

    [Fact]
    public void BatteryStressWidget_HasForceCloseAndSymmetricLifecycle()
    {
        var widgetCs = ReadUi("Views", "BatteryStressWidget.xaml.cs");
        var widgetXaml = ReadUi("Views", "BatteryStressWidget.xaml");
        var batteryCs = ReadUi("Views", "BatteryTestView.xaml.cs");
        var batteryXaml = ReadUi("Views", "BatteryTestView.xaml");

        widgetCs.Should().Contain("public void ForceClose()");
        widgetCs.Should().Contain("_forceClosing");
        widgetXaml.Should().NotContain("#30E91429");
        widgetXaml.Should().NotContain("#E91429");
        widgetXaml.Should().Contain("Width=\"32\" Height=\"32\"");

        batteryCs.Should().Contain("Loaded += OnLoaded");
        batteryCs.Should().Contain("Unloaded += OnUnloaded");
        batteryCs.Should().Contain("ForceClose()");
        batteryXaml.Should().Contain("<Button Command=\"{Binding InspectBatteryOriginCommand}\"");
    }

    [Fact]
    public void Dialogs_AndControls_HandleScrollingCancelTryCatchAndAeroFlash()
    {
        foreach (var dlg in new[] { "ConfirmDialog.xaml", "CustomDialog.xaml", "InfoDialog.xaml" })
        {
            ReadUi("Views", dlg).Should().Contain("<ScrollViewer");
        }

        ReadUi("Views", "UpdateDialog.xaml").Should().Contain("IsCancel=\"True\"");
        var updateCs = ReadUi("Views", "UpdateDialog.xaml.cs");
        updateCs.Should().Contain("_cts?.Dispose()");
        updateCs.Should().NotContain("Loaded +=");

        var reportCs = ReadUi("Views", "ReportView.xaml.cs");
        reportCs.Should().Contain("catch (Exception ex)");

        ReadUi("Controls", "DarkComboBox.xaml").Should().Contain("<ScrollViewer");
        ReadUi("Controls", "DarkComboBox.xaml.cs").Should().Contain("CreateFlatItemButtonStyle");
        ReadUi("Controls", "DarkDatePicker.xaml").Should().Contain("MouseLeftButtonUp=\"MainBorder_Click\"");
        ReadUi("Controls", "DarkDatePicker.xaml.cs").Should().Contain("CreateFlatDayButtonStyle");
    }

    [Fact]
    public void WhatsNew_Contains3821AndPreserves3820()
    {
        var cs = ReadUi("Views", "WhatsNewDialog.xaml.cs");
        cs.Should().Contain("\"3.8.21\"");
        cs.Should().Contain("\"3.8.20\"");
    }

    [Fact]
    public void Views_HaveNoHorizontalStackPanelWithTextWrapping_AndNoCamelCaseAutomationNames()
    {
        var viewsDir = Path.Combine(UiRoot, "Views");
        foreach (var file in Directory.EnumerateFiles(viewsDir, "*.xaml"))
        {
            var xaml = File.ReadAllText(file).Replace("\r\n", "\n");
            foreach (Match m in Regex.Matches(xaml, @"<StackPanel[^>]*Orientation=""Horizontal""[^>]*>([\s\S]*?)</StackPanel>"))
            {
                if (!m.Groups[1].Value.Contains("<StackPanel", StringComparison.Ordinal))
                {
                    m.Groups[1].Value.Should().NotContain("TextWrapping=\"Wrap\"",
                        $"{Path.GetFileName(file)} should use <Grid> instead of horizontal <StackPanel> for wrapped text");
                }
            }

            foreach (Match m in Regex.Matches(xaml, @"AutomationProperties\.Name=""([^""]+)"""))
            {
                var val = m.Groups[1].Value;
                if (val.StartsWith("{", StringComparison.Ordinal)) continue;
                var isAllowedUrlLabel = val.Contains("github.com/", StringComparison.Ordinal)
                    || val.Contains("fb.com/", StringComparison.Ordinal);
                isAllowedUrlLabel.Should().BeTrue(
                    because: $"AutomationProperties.Name in {Path.GetFileName(file)} must be localized, not hardcoded '{val}'");
            }
        }
    }

    [Fact]
    public void LocalizationResources_MaintainFullEnViParity()
    {
        var enPath = Path.Combine(UiRoot, "Resources", "Strings.en.xaml");
        var viPath = Path.Combine(UiRoot, "Resources", "Strings.vi.xaml");
        XNamespace sys = "clr-namespace:System;assembly=mscorlib";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        var enKeys = XDocument.Load(enPath).Descendants(sys + "String")
            .Select(e => (string?)e.Attribute(x + "Key"))
            .Where(k => !string.IsNullOrEmpty(k))
            .ToHashSet(StringComparer.Ordinal);
        var viKeys = XDocument.Load(viPath).Descendants(sys + "String")
            .Select(e => (string?)e.Attribute(x + "Key"))
            .Where(k => !string.IsNullOrEmpty(k))
            .ToHashSet(StringComparer.Ordinal);

        enKeys.Should().BeEquivalentTo(viKeys);
    }
}
