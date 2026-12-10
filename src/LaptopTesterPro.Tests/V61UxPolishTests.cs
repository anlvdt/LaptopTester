using System.Xml.Linq;
using FluentAssertions;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests;

[Collection("TestResultsStore")]
public class V61UxPolishTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VERSION")) &&
                Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root.");
    }

    [Theory]
    [InlineData(960, 680, true, 0.828)]
    [InlineData(900, 540, true, 0.776)]
    [InlineData(1160, 640, true, 1.0)]
    [InlineData(1352, 718, true, 1.122)]
    [InlineData(1536, 816, true, 1.20)]
    [InlineData(2560, 1440, true, 1.20)]
    [InlineData(960, 680, false, 1.0)]
    [InlineData(1536, 816, false, 1.0)]
    public void UiLayoutDensity_ResolveAutoFitScale_ScalesCleanlyAndRespectsToggle(
        double width, double height, bool enabled, double expectedApprox)
    {
        var actual = UiLayoutDensity.ResolveAutoFitScale(width, height, enabled);
        actual.Should().BeApproximately(expectedApprox, 0.01);
    }

    [Fact]
    public void DisplayTestViewModel_UnknownPanelWithEdidVendor_ResolvesShortVendorInsteadOfUnknown()
    {
        var boePanel = new PanelInfo(
            ManufacturerCode: "BOE",
            ManufacturerName: "BOE Technology",
            ProductCode: "0691",
            ModelName: "BOE0691",
            SerialNumber: "",
            ManufactureYear: 2020,
            ManufactureWeek: 10,
            NativeWidth: 1920,
            NativeHeight: 1080,
            DiagonalInches: 14.0,
            PanelType: "Unknown");

        DisplayTestViewModel.ResolveDisplayPanelLabel(boePanel, "Chưa rõ")
            .Should().Be("Panel (BOE)"); // vendor known, technology unknown: no "LCD" guess (P3-16)
        DisplayTestViewModel.ResolveDisplayPanelLabel(boePanel, "Chưa rõ", "Tấm nền ({0})")
            .Should().Be("Tấm nền (BOE)");

        var ipsPanel = boePanel with { PanelType = "IPS" };
        DisplayTestViewModel.ResolveDisplayPanelLabel(ipsPanel, "Chưa rõ")
            .Should().Be("IPS");

        var anonymousPanel = boePanel with { ManufacturerName = "", PanelType = "Unknown" };
        DisplayTestViewModel.ResolveDisplayPanelLabel(anonymousPanel, "Chưa rõ")
            .Should().Be("Chưa rõ");
    }

    [Theory]
    [InlineData(398.0, true, "SATA", false, false, null, "Good")]
    [InlineData(480.0, true, "SATA SSD", false, false, null, "Fast")]
    [InlineData(200.0, true, "SATA", false, false, null, "Slow")]
    [InlineData(398.0, true, "NVMe", true, false, null, "Slow")]
    [InlineData(2400.0, true, "PCIe NVMe", true, false, null, "Fast")]
    [InlineData(110.0, true, "SATA HDD", false, true, null, "Good")]
    public void StorageTestViewModel_EvaluateSpeedVerdictLevel_IsInterfaceAware(
        double speed, bool isRead, string iface, bool isNvme, bool isHdd, string? driveType, string expected)
    {
        StorageTestViewModel.EvaluateSpeedVerdictLevel(speed, isRead, iface, isNvme, isHdd, driveType)
            .Should().Be(expected);
    }

    [Fact]
    public async Task ShopCheckoutService_HealthyHardwareWithDeadBatteryAndTwoMissingDrivers_ReturnsFairNotCritical()
    {
        var hwReport = new HardwareReport(
            System: new SystemInfo("HP", "HP EliteBook 840 G6", "SN123", "1.0", "Windows 11"),
            Cpu: new CpuInfo("Core i5-8365U", "Intel", 4, 8, 4100, "x64"),
            Ram: new RamInfo(16L * 1024 * 1024 * 1024, 2400, "SK Hynix", 2, "DDR4"),
            Gpus: new List<GpuInfo> { new("Intel UHD 620", "Intel", 1024L * 1024 * 1024, "31.0") },
            Storages: new List<StorageInfo>(),
            Battery: new BatteryInfo(50000, 49000, 0, 13, 98.0, "OK")
            {
                VoltageV = 6.7,
                IsOnAcPower = true,
                IsAbnormal = true
            },
            ScanTime: DateTime.UtcNow);

        var hw = new Mock<IHardwareService>();
        hw.Setup(h => h.GetFullReportAsync()).ReturnsAsync(hwReport);

        var af = new Mock<IAntiFakeService>();
        af.Setup(a => a.ScanForSpoofingAsync(It.IsAny<HardwareReport>()))
            .ReturnsAsync(new AntiFakeReport(false, SpoofingRisk.None, new(), new(), new(), DateTime.UtcNow));

        var drv = new Mock<IDriverHealthService>();
        drv.Setup(d => d.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverHealthReport(150, 2, 72, "Fair", Array.Empty<DriverDeviceIssue>(), DateTime.UtcNow, null));

        var st = new Mock<IStartupAuditService>();
        st.Setup(s => s.AnalyzeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StartupAuditReport(4, 0, 2, 2, 100, "Healthy", Array.Empty<StartupAuditItem>(), DateTime.UtcNow, null));

        var sto = new Mock<IStorageTestService>();
        sto.Setup(s => s.GetDrivesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<StorageDriveInfo> { new("C:", "Micron 1300 SATA SSD", "SATA SSD", 256_000_000_000, 100_000_000_000, "NTFS") });
        sto.Setup(s => s.GetHealthInfoAsync("C:", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageHealthInfo("C:", 100, 34, 500, "Healthy"));

        var svc = new ShopCheckoutService(hw.Object, af.Object, drv.Object, st.Object, sto.Object);
        var session = await svc.RunAsync(new ShopCheckoutRequest());

        session.VerdictBand.Should().Be("Fair");
        session.OverallScore.Should().BeInRange(60, 74);
        session.RiskBullets.Should().Contain(b => b.Contains("replaceable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MainViewModel_SequentialPeripheralFromGuidedCheck_KeepsCheckupHighlightedOnSidebar()
    {
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.SetupGet(s => s.Settings).Returns(new AppSettings());

        var sc = new ServiceCollection();
        sc.AddSingleton<ILocalizationService>(loc);
        sc.AddSingleton<ISettingsService>(settingsMock.Object);
        sc.AddSingleton<IWinPeEnvironment>(_ => WinPeEnvironment.Current);
        sc.AddTransient<GuidedCheckViewModel>(_ => new GuidedCheckViewModel(
            new Mock<IShopCheckoutService>().Object, localization: loc));
        sc.AddTransient<DisplayTestViewModel>();
        sc.AddSingleton<DashboardViewModel>(_ => new DashboardViewModel(loc, null, null, null, WinPeEnvironment.Current));
        var sp = sc.BuildServiceProvider();

        using var mainVm = new MainViewModel(sp);
        mainVm.OpenGuidedCheck(GuidedCheckPreset.BuyUsed);
        var guided = mainVm.CurrentView.Should().BeOfType<GuidedCheckViewModel>().Subject;

        mainVm.OpenPeripheralTestFromGuidedCheck(guided, NavigationPages.Display);
        mainVm.IsReturningToGuidedCheck.Should().BeTrue();
        mainVm.IsCheckupNav.Should().BeTrue();
        mainVm.IsToolsNav.Should().BeFalse();

        mainVm.ReturnToGuidedCheckCommand.Execute(null);
        mainVm.IsReturningToGuidedCheck.Should().BeFalse();
        mainVm.IsCheckupNav.Should().BeTrue();
    }

    [Fact]
    public void MainWindowAndSettingsXaml_ContainV61QuickControlsAndStarAutomationIds()
    {
        var repo = FindRepoRoot();
        var mainDoc = XDocument.Load(Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "MainWindow.xaml"));
        var mainIds = mainDoc.Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(a => a.Value)
            .ToHashSet(StringComparer.Ordinal);

        mainIds.Should().Contain(new[]
        {
            "SidebarThemeButton",
            "SidebarLangButton",
            "SidebarAutoFitButton",
            "SidebarStarButton",
            "SidebarCommunityCounter",
            "ShellCommandPalette",
            "ShellMaximize"
        });

        var settingsDoc = XDocument.Load(Path.Combine(repo, "src", "LaptopTesterPro.UI", "Views", "SettingsView.xaml"));
        var settingsIds = settingsDoc.Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(a => a.Value)
            .ToHashSet(StringComparer.Ordinal);

        settingsIds.Should().Contain(new[] { "SettingsAutoFitToggle", "SettingsStarGitHubButton" });
        settingsIds.Should().NotContain("SettingsPageHintsToggle");
    }
}
