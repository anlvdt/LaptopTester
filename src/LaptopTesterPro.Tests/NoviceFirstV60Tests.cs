using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Xml.Linq;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests;

/// <summary>
/// Regression tests for the v6.0 Novice-First Fluent Left Sidebar shell,
/// responsive KPI typography/layout tokens, and unified GuidedCheck flow.
/// </summary>
public class NoviceFirstV60Tests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "LaptopTesterPro.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root.");
    }

    private static string ReadUi(params string[] parts)
    {
        var root = FindRepoRoot();
        var full = Path.Combine(new[] { root, "src", "LaptopTesterPro.UI" }.Concat(parts).ToArray());
        return File.ReadAllText(full);
    }

    [Fact]
    public void LeftSidebar_CollapsesTo64pxIconRail_Below1050px()
    {
        var mainXaml = ReadUi("Views", "MainWindow.xaml");
        var mainCs = ReadUi("Views", "MainWindow.xaml.cs");
        var doc = XDocument.Parse(mainXaml);

        mainCs.Should().Contain("lw > 0 && lw < 1050"); // post-Auto-Fit layout width (P2-07)

        var sidebar = doc.Descendants()
            .FirstOrDefault(e => e.Attributes().Any(a =>
                a.Name.LocalName == "AutomationProperties.AutomationId" && a.Value == "ShellSidebar"));
        sidebar.Should().NotBeNull("MainWindow must expose the Left Sidebar ShellSidebar");

        var setters = sidebar!.Descendants()
            .Where(e => e.Name.LocalName == "Setter" && (string?)e.Attribute("Property") == "Width")
            .Select(e => (string?)e.Attribute("Value"))
            .ToList();
        setters.Should().Contain("220");
        setters.Should().Contain("64");

        var trigger = sidebar.Descendants()
            .FirstOrDefault(e => e.Name.LocalName == "DataTrigger"
                && ((string?)e.Attribute("Binding"))?.Contains("IsCompactNav", StringComparison.Ordinal) == true
                && (string?)e.Attribute("Value") == "True");
        trigger.Should().NotBeNull("ShellSidebar must collapse when IsCompactNav is true");

        var loc = new LocalizationService();
        var sp = new Mock<IServiceProvider>();
        sp.Setup(s => s.GetService(typeof(ILocalizationService))).Returns(loc);
        var vm = new MainViewModel(sp.Object);

        vm.SetViewportMode(compact: false, narrow: false);
        vm.IsCompactNav.Should().BeFalse();

        vm.SetViewportMode(compact: true, narrow: false);
        vm.IsCompactNav.Should().BeTrue();
    }

    [Fact]
    public void PageContentMaxWidth_Is1240_InTokensShellAndDensityService()
    {
        var typography = ReadUi("Styles", "Theme.Typography.xaml");
        var doc = XDocument.Parse(typography);
        var maxWidthToken = doc.Descendants()
            .FirstOrDefault(e => e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == "PageContentMaxWidth"));
        maxWidthToken.Should().NotBeNull();
        maxWidthToken!.Value.Trim().Should().Be("1240");

        var mainXaml = ReadUi("Views", "MainWindow.xaml");
        mainXaml.Should().Contain("x:Name=\"MainContentHost\"");
        mainXaml.Should().Contain("MaxWidth=\"{DynamicResource PageContentMaxWidth}\"");

        var densityCs = ReadUi("Services", "UiLayoutDensity.cs");
        densityCs.Should().Contain("SetIfMissing(app, \"PageContentMaxWidth\", 1240.0)");

        // Verify UiLayoutDensity.Resolve covers all 4 density bands cleanly
        UiLayoutDensity.Resolve(800, 600).Should().Be(UiLayoutDensity.DensityLevel.Dense);
        UiLayoutDensity.Resolve(1100, 800).Should().Be(UiLayoutDensity.DensityLevel.Compact);
        UiLayoutDensity.Resolve(1360, 900).Should().Be(UiLayoutDensity.DensityLevel.Normal);
        UiLayoutDensity.Resolve(1920, 1200).Should().Be(UiLayoutDensity.DensityLevel.Comfortable);
    }

    [Fact]
    public void DesignTokens_KpiHeroFontSizeAndSharedStyles_ExistInTypographyControlsAndNavigation()
    {
        var typography = ReadUi("Styles", "Theme.Typography.xaml");
        var controls = ReadUi("Styles", "Theme.Controls.xaml");
        var navigation = ReadUi("Styles", "Theme.Navigation.xaml");
        var densityCs = ReadUi("Services", "UiLayoutDensity.cs");

        typography.Should().Contain("x:Key=\"KpiHeroFontSize\"");
        typography.Should().Contain("x:Key=\"KpiValueFontSize\"");
        typography.Should().Contain("x:Key=\"KpiLabelFontSize\"");

        densityCs.Should().Contain("\"KpiHeroFontSize\"");
        densityCs.Should().Contain("\"KpiValueFontSize\"");
        densityCs.Should().Contain("\"KpiLabelFontSize\"");

        controls.Should().Contain("x:Key=\"KpiCard\"");
        controls.Should().Contain("x:Key=\"KpiHeroValue\"");
        controls.Should().Contain("x:Key=\"KpiValueText\"");
        controls.Should().Contain("x:Key=\"KpiLabelText\"");
        controls.Should().Contain("x:Key=\"StickyActionBar\"");

        navigation.Should().Contain("x:Key=\"SidebarNavButton\"");
    }

    [Fact]
    public void UnifiedGuidedCheck_SequentialPeripheralRunner_AdvancesAndCompletesToVerdict()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("vi");
            using var guided = new GuidedCheckViewModel(new Mock<IShopCheckoutService>().Object, localization: loc);

            guided.PeripheralItems.Should().HaveCount(6);

            // Simulate starting sequential peripherals at index 0 (Display)
            var first = guided.PeripheralItems[0];
            first.PageName.Should().Be("Display");

            // Advance through all 6 peripherals sequentially via CompleteActivePeripheralAndAdvance
            var expectedPages = new[] { "Keyboard", "Touchpad", "Speaker", "Microphone", "Camera" };
            foreach (var expectedNext in expectedPages)
            {
                var next = guided.CompleteActivePeripheralAndAdvance(GuidedPeripheralStatus.Passed);
                next.Should().Be(expectedNext);
                guided.ActivePeripheralLabel.Should().NotBeNullOrWhiteSpace();
            }

            // Completing the 6th peripheral finishes the sequence and routes to Step 4 (Verdict)
            var finalNext = guided.CompleteActivePeripheralAndAdvance(GuidedPeripheralStatus.Passed);
            finalNext.Should().BeNull();
            guided.CurrentStep.Should().Be(4);
            guided.ActivePeripheralLabel.Should().BeEmpty();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void UnifiedGuidedCheck_CommandPalette_HidesDuplicateFlows()
    {
        var loc = new LocalizationService();
        var sp = new Mock<IServiceProvider>();
        sp.Setup(s => s.GetService(typeof(ILocalizationService))).Returns(loc);
        var vm = new MainViewModel(sp.Object);

        vm.OpenCommandPaletteCommand.Execute(null);
        var pages = vm.FilteredCommands.Select(c => c.Page).ToList();

        pages.Should().Contain("Dashboard");
        pages.Should().Contain("GuidedCheck");
        pages.Should().Contain("HardwareHub");
        pages.Should().NotContain("ShopCheckout");
        pages.Should().NotContain("WorkflowSelection");
        pages.Should().NotContain("QuickTest");
        pages.Should().NotContain("DeviceHub");
    }
}
