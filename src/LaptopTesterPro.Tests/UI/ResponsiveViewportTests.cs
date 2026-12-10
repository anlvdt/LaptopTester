using FluentAssertions;
using LaptopTesterPro.Tests.Helpers;
using LaptopTesterPro.UI.Services;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LaptopTesterPro.Tests.UI;

public class ResponsiveViewportTests
{
    private static readonly string UiRoot =
        Path.Combine(AuditHelper.GetSourceRoot(), "LaptopTesterPro.UI");

    public static IEnumerable<object[]> SupportedViewportMatrix()
    {
        var resolutions = new[]
        {
            (1280d, 720d),
            (1920d, 1080d),
            (2560d, 1440d),
            (3840d, 2160d)
        };
        var dpiScales = new[] { 1.0, 1.25, 1.5, 1.75 };

        foreach (var (physicalWidth, physicalHeight) in resolutions)
        foreach (var dpiScale in dpiScales)
            yield return new object[]
            {
                physicalWidth,
                physicalHeight,
                dpiScale,
                physicalWidth / dpiScale,
                physicalHeight / dpiScale
            };
    }

    [Theory]
    [MemberData(nameof(SupportedViewportMatrix))]
    public void DensityPolicy_HandlesSupportedResolutionAndScaleMatrix(
        double physicalWidth,
        double physicalHeight,
        double dpiScale,
        double viewportWidth,
        double viewportHeight)
    {
        var density = UiLayoutDensity.Resolve(viewportWidth, viewportHeight);
        var fontScale = UiLayoutDensity.ResolveFontScale(viewportWidth, viewportHeight, dpiScale);

        Enum.IsDefined(density).Should().BeTrue();
        fontScale.Should().BeInRange(1.0, 1.12,
            $"{physicalWidth}x{physicalHeight} at {dpiScale:P0} must remain readable");

        if (dpiScale >= 1.5)
            fontScale.Should().BeLessOrEqualTo(1.0, "Windows already enlarges high-DPI content");
    }

    // P2-07: Auto-Fit's transform and the density/font policy must not stack.
    [Theory]
    [InlineData(1352, 718, 1.0)]
    [InlineData(960, 680, 1.25)]
    [InlineData(3840, 2088, 1.0)]
    [InlineData(1366, 728, 1.0)]
    public void AutoFit_DensityAndFontComeFromThePostTransformLayout(double width, double height, double dpi)
    {
        var layout = UiLayoutDensity.ResolveEffectiveLayout(width, height, dpi, autoFitEnabled: true);

        layout.LayoutWidth.Should().BeApproximately(width / layout.AutoScale, 0.01);
        layout.LayoutHeight.Should().BeApproximately(height / layout.AutoScale, 0.01);
        layout.Density.Should().Be(UiLayoutDensity.Resolve(layout.LayoutWidth, layout.LayoutHeight));
        if (layout.IsScaled)
            layout.FontScale.Should().Be(1.0, "the transform already scales text");
        layout.CombinedTextScale.Should().BeLessOrEqualTo(1.20, "never the former ~1.34x stacked zoom");
    }

    [Fact]
    public void AutoFit_FourKAt100Percent_DoesNotStackFontBumpOnTransform()
    {
        var layout = UiLayoutDensity.ResolveEffectiveLayout(3840, 2088, 1.0, autoFitEnabled: true);
        layout.AutoScale.Should().Be(1.20);
        layout.FontScale.Should().Be(1.0);
        layout.CombinedTextScale.Should().Be(1.20);
    }

    [Fact]
    public void AutoFit_Disabled_KeepsRawSizeAndFontPolicy()
    {
        var layout = UiLayoutDensity.ResolveEffectiveLayout(3840, 2160, 1.0, autoFitEnabled: false);
        layout.AutoScale.Should().Be(1.0);
        layout.LayoutWidth.Should().Be(3840);
        layout.FontScale.Should().Be(UiLayoutDensity.ResolveFontScale(3840, 2160, 1.0));
    }

    [Fact]
    public void FourKAt100Percent_GetsOnlyAModestReadabilityBump()
    {
        UiLayoutDensity.ResolveFontScale(3840, 2160, 1.0)
            .Should().BeInRange(1.10, 1.12);
    }

    [Fact]
    public void Shell_SupportsTheSmallestEffective720pViewport()
    {
        var shell = File.ReadAllText(Path.Combine(UiRoot, "Views", "MainWindow.xaml"));
        var shellCode = File.ReadAllText(Path.Combine(UiRoot, "Views", "MainWindow.xaml.cs"));

        shell.Should().Contain("MinHeight=\"360\"");
        shell.Should().Contain("MinWidth=\"640\"");
        shell.Should().Contain("PageContentMaxWidth");
        shell.Should().Contain("ShellSidebar");
        shell.Should().Contain("IsCompactNav");
        shell.Should().Contain("TextOptions.TextFormattingMode=\"Display\"");
        shell.Should().Contain("TextOptions.TextRenderingMode=\"ClearType\"");
        shellCode.Should().Contain("lw > 0 && lw < 1050"); // post-Auto-Fit layout size (P2-07)
        shellCode.Should().Contain("lw < 900 || lh < 520");
        shellCode.Should().Contain("DpiChanged +=");
    }

    [Fact]
    public void EveryRoutedPage_HasAScrollableSurface()
    {
        var routedViews = new[]
        {
            "Dashboard", "Hardware", "AntiFake", "Benchmark", "Report", "LicenseCheck",
            "PhysicalInspection", "BIOSCheck", "KeyboardTest", "TouchpadTest",
            "CameraTest", "MicrophoneTest", "SpeakerTest", "DisplayTest", "USBTest",
            "BatteryTest", "ChargerTest", "Temperature", "StorageTest", "Connectivity",
            "WorkflowSelection", "HardwareHub", "DeviceHub", "ActiveWorkflow",
            "GameCompatibility", "DriverHealth", "StartupAudit", "Settings", "History",
            "Compare", "Onboarding", "QuickTestWizard", "ShopCheckout"
        };

        foreach (var view in routedViews)
        {
            var xaml = File.ReadAllText(Path.Combine(UiRoot, "Views", $"{view}View.xaml"));
            xaml.Should().Contain("<ScrollViewer", $"{view} must remain usable on a short viewport");
        }
    }

    [Fact]
    public void AdaptiveLandingPages_FillWideScreensAndStackOnNarrowScreens()
    {
        File.ReadAllText(Path.Combine(UiRoot, "Views", "DashboardView.xaml"))
            .Should().Contain("x:Name=\"RecommendedGrid\"");
        var deviceHub = File.ReadAllText(Path.Combine(UiRoot, "Views", "DeviceHubView.xaml"));
        deviceHub.Should().Contain("ViewportWidth, ElementName=DeviceHubScrollViewer");
        deviceHub.Should().Contain("<WrapPanel x:Name=\"DeviceHubGrid\"");
        deviceHub.Should().NotContain("<UniformGrid x:Name=\"DeviceHubGrid\"",
            "one-column mode must use natural section heights without equal-cell whitespace");
        var settings = File.ReadAllText(Path.Combine(UiRoot, "Views", "SettingsView.xaml"));
        settings.Should().Contain("x:Name=\"SettingsGrid\"");
        settings.Should().Contain("ViewportWidth, ElementName=SettingsScrollViewer",
            "an adaptive grid inside a horizontal ScrollViewer must be constrained to the viewport");
        var report = File.ReadAllText(Path.Combine(UiRoot, "Views", "ReportView.xaml"));
        report.Should().Contain("x:Name=\"ReportMainGrid\"");
        report.Should().Contain("x:Name=\"ReportStatsGrid\"");
        report.Should().Contain("x:Name=\"ReportActionLayout\"");
        report.Should().Contain("Grid.Row=\"1\" Grid.ColumnSpan=\"2\"",
            "report actions must not stretch the two result cards into a tall sidebar row");
        report.Should().NotContain("HardwareResultsScrollViewer");
        report.Should().NotContain("DeviceResultsScrollViewer",
            "Report must have one page-level vertical scroll surface instead of nested result scrollers");
        File.ReadAllText(Path.Combine(UiRoot, "Views", "SettingsView.xaml.cs"))
            .Should().Contain("BuildBalancedColumnLayout",
                "supporting settings sections must be distributed across independent columns");

        foreach (var codeBehind in new[] { "DashboardView.xaml.cs", "DeviceHubView.xaml.cs", "SettingsView.xaml.cs", "ReportView.xaml.cs" })
            File.ReadAllText(Path.Combine(UiRoot, "Views", codeBehind))
                .Should().Contain("ApplyResponsiveLayout");
    }

    [Fact]
    public void Xaml_DoesNotUseStarSizingOnFrameworkElementDimensions()
    {
        var invalidStarDimension = new Regex(
            @"<(?:Border|Button|TextBlock|StackPanel|Grid|ScrollViewer|UserControl|Image|ItemsControl|ComboBox|Canvas|Viewbox)[^>]*\b(?:Width|Height)=\""\*\""",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        var invalid = Directory.EnumerateFiles(UiRoot, "*.xaml", SearchOption.AllDirectories)
            .Select(path => new { Path = path, Match = invalidStarDimension.Match(File.ReadAllText(path)) })
            .Where(result => result.Match.Success)
            .Select(result => $"{Path.GetRelativePath(UiRoot, result.Path)}: {result.Match.Value}")
            .ToArray();

        invalid.Should().BeEmpty("'*' is a GridLength, not a FrameworkElement Width/Height");
    }

    [Fact]
    public void App_IsPerMonitorDpiAware_AndDialogsAreClamped()
    {
        File.ReadAllText(Path.Combine(UiRoot, "app.manifest"))
            .Should().Contain("PerMonitorV2");
        File.ReadAllText(Path.Combine(UiRoot, "App.xaml.cs"))
            .Should().Contain("WindowViewportGuard.Register()");
        File.ReadAllText(Path.Combine(UiRoot, "Views", "ExportDialog.xaml"))
            .Should().Contain("VerticalScrollBarVisibility=\"Auto\"");
    }

    [Fact]
    public void Typography_UsesResponsiveTokens_InsteadOfFixedPixelSizes()
    {
        var fixedFontSize = new Regex(@"\bFontSize=""[0-9.]+""", RegexOptions.IgnoreCase);
        var roots = new[] { "Views", "Controls" };

        var violations = roots
            .SelectMany(root => Directory.EnumerateFiles(Path.Combine(UiRoot, root), "*.xaml", SearchOption.AllDirectories))
            .Where(path => fixedFontSize.IsMatch(File.ReadAllText(path)))
            .Select(path => Path.GetRelativePath(UiRoot, path))
            .ToArray();

        violations.Should().BeEmpty("all view text and icons must respond to density and DPI tokens");

        var density = File.ReadAllText(Path.Combine(UiRoot, "Services", "UiLayoutDensity.cs"));
        density.Should().Contain("title = 20; subtitle = 14; body = 14; small = 12.5",
            "even the shortest supported viewport must remain easy to read");
    }

    [Fact]
    public void PrimaryFeatureIcons_UseTheSharedVectorBrandLanguage()
    {
        var logo = File.ReadAllText(Path.Combine(UiRoot, "Controls", "AppLogoMark.xaml"));
        logo.Should().Contain("<Path Data=");
        logo.Should().NotContain("<Image ", "the title mark must stay sharp at every scale");

        var typography = File.ReadAllText(Path.Combine(UiRoot, "Styles", "Theme.Typography.xaml"));
        typography.Should().Contain("x:Key=\"BrandIconTile\"");
        typography.Should().Contain("x:Key=\"BrandIconGlyph\"");

        foreach (var view in new[] { "DashboardView.xaml", "HardwareHubView.xaml", "DeviceHubView.xaml" })
        {
            var xaml = File.ReadAllText(Path.Combine(UiRoot, "Views", view));
            xaml.Should().Contain("BrandIconTile", $"{view} is a primary feature surface");
            xaml.Should().Contain("BrandIconGlyph", $"{view} must use crisp vector glyphs");
        }
    }

    [Fact]
    public void Scrollbars_AreFallbackOnly_NotPermanentlyVisible()
    {
        var violations = Directory.EnumerateFiles(Path.Combine(UiRoot, "Views"), "*.xaml")
            .Where(path => File.ReadAllText(path).Contains("ScrollBarVisibility=\"Visible\"", StringComparison.Ordinal))
            .Select(path => Path.GetFileName(path))
            .ToArray();

        violations.Should().BeEmpty("content should fit first and expose a scrollbar only on actual overflow");
    }

    [Fact]
    public void Views_DoNotNestPageLevelScrollViewers()
    {
        var violations = Directory.EnumerateFiles(Path.Combine(UiRoot, "Views"), "*.xaml")
            .SelectMany(path => XDocument.Load(path).Descendants()
                .Where(element => element.Name.LocalName == "ScrollViewer" &&
                                  element.Ancestors().Any(ancestor => ancestor.Name.LocalName == "ScrollViewer"))
                .Select(_ => Path.GetFileName(path)))
            .Distinct()
            .ToArray();

        violations.Should().BeEmpty("a page must have one owner for each scroll axis");

        File.ReadAllText(Path.Combine(UiRoot, "Views", "StorageTestView.xaml"))
            .Should().Contain("ScrollViewer.VerticalScrollBarVisibility=\"Disabled\"",
                "the drive ListBox expands inside the page scroller and must not create a second vertical scrollbar");
    }

    [Fact]
    public void GameCompatibilityAdvice_WrapsWithoutEllipsis()
    {
        var path = Path.Combine(UiRoot, "Views", "GameCompatibilityView.xaml");
        var document = XDocument.Load(path);
        var textBlocks = document.Descendants()
            .Where(element => element.Name.LocalName == "TextBlock")
            .ToArray();

        var notes = textBlocks.Single(element => element.Descendants()
            .Any(child => child.Name.LocalName == "Run" &&
                          ((string?)child.Attribute("Text"))?.Contains("{Binding Notes", StringComparison.Ordinal) == true));
        notes.Attribute("TextWrapping")?.Value.Should().Be("Wrap");
        notes.Attribute("TextTrimming").Should().BeNull();
        notes.Attribute("MaxWidth").Should().BeNull();

        var settings = textBlocks.Single(element => element.Descendants()
            .Any(child => child.Name.LocalName == "Run" &&
                          string.Equals((string?)child.Attribute("Text"), "{Binding RecommendedSettings}", StringComparison.Ordinal)));
        settings.Attribute("TextWrapping")?.Value.Should().Be("Wrap");
        settings.Attribute("TextTrimming").Should().BeNull();

        var xaml = File.ReadAllText(path);
        xaml.Should().Contain("HorizontalScrollBarVisibility=\"Disabled\"",
            "the game list must be measured at its viewport width so advice can wrap");

        var adviceColumn = document.Descendants().Single(element =>
            element.Name.LocalName == "ColumnDefinition" &&
            element.Attributes().Any(attribute =>
                attribute.Name.LocalName == "Name" && attribute.Value == "GameAdviceColumn"));
        adviceColumn.Attribute("Width")?.Value.Should().Be("Auto",
            "a collapsed AI panel must release its width back to the game list");

        var advicePanel = document.Descendants().Single(element =>
            element.Name.LocalName == "Border" &&
            element.Attributes().Any(attribute =>
                attribute.Name.LocalName == "Name" && attribute.Value == "GameAdvicePanel"));
        advicePanel.Attribute("Width")?.Value.Should().Be("360");
    }
}
