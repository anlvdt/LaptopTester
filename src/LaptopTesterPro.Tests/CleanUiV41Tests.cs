using System.Xml.Linq;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Views;

namespace LaptopTesterPro.Tests;

[Collection("TestResultsStore")]
public class CleanUiV41Tests
{
    private static readonly XNamespace WpfNs = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VERSION")) &&
                Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repository root from " + AppContext.BaseDirectory);
    }

    private static HashSet<string> LoadXamlStringKeys(string path)
    {
        var doc = XDocument.Load(path);
        XNamespace sysNs = "clr-namespace:System;assembly=mscorlib";
        return doc.Descendants(sysNs + "String")
            .Select(e => (string?)e.Attribute(XamlNs + "Key"))
            .Where(k => !string.IsNullOrEmpty(k))
            .Select(k => k!)
            .ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void V410_LocalizationKeys_ExistInBothCSharpDictionariesAndBothXamlFiles()
    {
        var requiredCSharpKeys = new[]
        {
            "testName.driverHealth",
            "testName.startupAudit",
            "testName.license",
            "testName.physical",
            "testName.charger",
            "report.saveToHistory",
            "report.savedToHistory",
            "history.compareLatest",
            "compare.improved",
            "compare.regressed",
            "compare.changed",
            "compare.unchanged",
            "hub.testedSummary",
            "workflow.continueNext",
            "workflow.autoSynced",
            "shopCheckout.testPeripherals",
            "shopCheckout.openFullReport",
            "quickTest.smartRetest",
            "quickTest.smartRetestSkipped",
            "dashboard.liveSummaryTitle",
            "dashboard.liveSummaryFormat",
            "dashboard.liveSummaryEmpty",
            "dashboard.scanHardwareAction",
            "dashboard.workflows",
            "whatsnew.v410.1",
            "whatsnew.v410.2",
            "whatsnew.v410.3"
        };

        var loc = new LocalizationService();
        foreach (var lang in new[] { "en", "vi" })
        {
            loc.SetLanguageWithoutNotify(lang);
            foreach (var key in requiredCSharpKeys)
            {
                var value = loc.Get(key);
                value.Should().NotBeNullOrWhiteSpace($"key '{key}' must exist for language '{lang}'");
                value.Should().NotBe(key, $"key '{key}' must not fall back to raw key in '{lang}'");
            }
        }

        var requiredXamlKeys = new[]
        {
            "TestName.DriverHealth",
            "TestName.StartupAudit",
            "TestName.License",
            "TestName.Physical",
            "TestName.Charger",
            "Report.SaveToHistory",
            "Report.SavedToHistory",
            "History.CompareLatest",
            "Compare.Improved",
            "Compare.Regressed",
            "Compare.Changed",
            "Compare.Unchanged",
            "Hub.TestedSummary",
            "Workflow.ContinueNext",
            "Workflow.AutoSynced",
            "ShopCheckout.TestPeripherals",
            "ShopCheckout.OpenFullReport",
            "QuickTest.SmartRetest",
            "QuickTest.SmartRetestSkipped",
            "Dashboard.LiveSummaryTitle",
            "Dashboard.LiveSummaryEmpty",
            "Dashboard.ScanHardwareAction",
            "Dashboard.Workflows"
        };

        var repo = FindRepoRoot();
        var enKeys = LoadXamlStringKeys(Path.Combine(repo, "src", "LaptopTesterPro.UI", "Resources", "Strings.en.xaml"));
        var viKeys = LoadXamlStringKeys(Path.Combine(repo, "src", "LaptopTesterPro.UI", "Resources", "Strings.vi.xaml"));

        enKeys.Should().Contain(requiredXamlKeys);
        viKeys.Should().Contain(requiredXamlKeys);
    }

    [Fact]
    public void V410_VersionBump_IsConsistentAcrossRepoFilesAndServices()
    {
        var repo = FindRepoRoot();
        File.ReadAllText(Path.Combine(repo, "VERSION")).Trim().Should().Be("5.0.0");

        var csproj = File.ReadAllText(Path.Combine(repo, "src", "LaptopTesterPro.UI", "LaptopTesterPro.UI.csproj"));
        csproj.Should().Contain("<Version>5.0.0</Version>");
        csproj.Should().Contain("<AssemblyVersion>5.0.0.0</AssemblyVersion>");
        csproj.Should().Contain("<FileVersion>5.0.0.0</FileVersion>");
        csproj.Should().Contain("<InformationalVersion>5.0.0</InformationalVersion>");
        csproj.Should().Contain("<AssemblyName>LaptopTester-v$(Version)</AssemblyName>");

        UpdateService.CurrentVersion.Should().Be("5.0.0");
        UpdateService.CurrentVersionCode.Should().Be(5_000_000);

        var changelog = File.ReadAllText(Path.Combine(repo, "CHANGELOG.md"));
        changelog.Should().Contain("## v4.1.0").And.Contain("## v5.0.0");

        var highlights410 = WhatsNewDialog.GetHighlightsForVersion("4.1.0");
        highlights410.Should().HaveCount(3);
        highlights410.Should().OnlyContain(item =>
            !string.IsNullOrWhiteSpace(item) &&
            !item.StartsWith("whatsnew.", StringComparison.Ordinal));

        var highlights500 = WhatsNewDialog.GetHighlightsForVersion("5.0.0");
        highlights500.Should().HaveCount(3);
        highlights500.Should().OnlyContain(item =>
            !string.IsNullOrWhiteSpace(item) &&
            !item.StartsWith("whatsnew.", StringComparison.Ordinal));
    }

    [Fact]
    public void DashboardViewModel_TracksLiveTestSummaryAndClearsCleanly()
    {
        TestResultsStore.Instance.ClearAll();
        try
        {
            var loc = new LocalizationService();
            loc.SetLanguageWithoutNotify("en");
            using var vm = new DashboardViewModel(loc);

            vm.TestedCount.Should().Be(0);
            vm.HasTestSummary.Should().BeFalse();
            vm.TestSummaryText.Should().Be(loc.Get("dashboard.liveSummaryEmpty"));

            TestResultsStore.Instance.UpdateResult(TestNames.Display, TestStatus.Passed, "OK");
            TestResultsStore.Instance.UpdateResult(TestNames.Battery, TestStatus.Warning, "Wear 32%");

            vm.TestedCount.Should().Be(2);
            vm.PassedCount.Should().Be(1);
            vm.AttentionCount.Should().Be(1);
            vm.HasTestSummary.Should().BeTrue();
            vm.TestSummaryText.Should().Contain("2").And.Contain("1");

            TestResultsStore.Instance.ClearAll();
            vm.TestedCount.Should().Be(0);
            vm.HasTestSummary.Should().BeFalse();
        }
        finally
        {
            TestResultsStore.Instance.ClearAll();
        }
    }

    [Fact]
    public void DashboardView_RemovesDuplicateCtasAndMarketingClutter_WhilePreservingAutomationIds()
    {
        var repo = FindRepoRoot();
        var xamlPath = Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "DashboardView.xaml");
        var raw = File.ReadAllText(xamlPath);
        var doc = XDocument.Load(xamlPath);

        var ids = doc.Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(a => a.Value)
            .ToHashSet(StringComparer.Ordinal);

        ids.Should().Contain(new[]
        {
            "DashboardView",
            "DashboardWinPeBadge",
            "DashboardStartGuidedCheckButton",
            "DashboardIntentBuyUsedButton",
            "DashboardIntentHealthButton",
            "DashboardIntentFullButton"
        });

        var buttons = doc.Descendants(WpfNs + "Button").ToList();
        buttons.Count(b => ((string?)b.Attribute("Command") ?? "").Contains("NavigateToGuidedCheckCommand"))
            .Should().Be(1, "Hero GuidedCheck CTA must not be duplicated on Dashboard");

        raw.Should().NotContain("Dashboard.ForWho");
        raw.Should().NotContain("Dashboard.Advantages");
        raw.Should().NotContain("Dashboard.AppDesc");
        raw.Should().NotContain("Dashboard.Tip");
        raw.Should().NotContain("DashboardIntentProToolsButton");
        raw.Should().NotContain("DashboardLiveSummaryButton");
        raw.Should().NotContain("DashboardRecommendWorkflowButton");
    }

    [Fact]
    public void WorkflowSelectionView_Uses2x2UniformGrid_AndPreservesAllAutomationIds()
    {
        var repo = FindRepoRoot();
        var xamlPath = Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "WorkflowSelectionView.xaml");
        var doc = XDocument.Load(xamlPath);

        var grid = doc.Descendants(WpfNs + "UniformGrid")
            .FirstOrDefault(e => (string?)e.Attribute(XamlNs + "Name") == "WorkflowCardsGrid");
        grid.Should().NotBeNull();
        ((string?)grid!.Attribute("Columns")).Should().Be("2");

        var ids = doc.Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(a => a.Value)
            .ToHashSet(StringComparer.Ordinal);

        ids.Should().Contain(new[]
        {
            "WorkflowSelectionView",
            "WorkflowContinueButton",
            "WorkflowCancelActiveButton",
            "WorkflowStartBuyUsedButton",
            "WorkflowStartPeriodicButton",
            "WorkflowStartFullButton",
            "WorkflowStartShopCheckoutButton"
        });
    }

    [Fact]
    public void MainWindow_TrimsRedundantShortcutHint_WhilePreservingShellAutomationIds()
    {
        var repo = FindRepoRoot();
        var xamlPath = Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml");
        var raw = File.ReadAllText(xamlPath);
        var doc = XDocument.Load(xamlPath);

        raw.Should().NotContain("MainWindow.ShortcutsHint");

        var ids = doc.Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(a => a.Value)
            .ToHashSet(StringComparer.Ordinal);

        ids.Should().Contain(new[]
        {
            "MainWindow",
            "ShellBackButton",
            "ShellSidebar",
            "MainNavHome",
            "MainNavHardware",
            "MainNavReport",
            "MainNavHistory",
            "ShellCommandPalette",
            "ShellSettings",
            "ShellMinimize",
            "ShellMaximize",
            "ShellClose",
            "StatusAttributionChip",
            "StatusGitHubLink",
            "StatusFacebookLink",
            "GuidedCheckReturnBar",
            "GuidedCheckReturnButton",
            "GuidedPeripheralSkipButton",
            "GuidedPeripheralFailButton",
            "GuidedPeripheralPassButton",
            "CommandPaletteOverlay",
            "CommandPaletteSearchBox",
            "CommandPaletteCloseButton",
            "CommandPaletteList"
        });
    }
}
