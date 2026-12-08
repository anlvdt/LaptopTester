using FluentAssertions;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

/// <summary>
/// Headless smoke tests for command palette catalog filtering.
/// MainViewModel ctor pulls App.Services — only test CommandPaletteItem pure logic when DI is unavailable.
/// </summary>
public class MainViewModelCommandPaletteTests
{
    [Fact]
    public void CommandPaletteItem_SearchBlob_IncludesTitleAndKeywords()
    {
        var item = new CommandPaletteItem
        {
            Page = "Battery",
            Title = "Pin",
            Category = "Hardware",
            Keywords = "battery health pin",
            IconGlyph = "\uE83F"
        };

        item.SearchBlob.Should().Contain("pin");
        item.SearchBlob.Should().Contain("battery");
        item.SearchBlob.Should().Contain("hardware");
    }

    [Theory]
    [InlineData("EmptyStatePanel")]
    [InlineData("CommandPalettePanel")]
    [InlineData("ClickableCardButton")]
    public void ThemeDefinesUxKeys(string key)
    {
        var root = FindSolutionRoot();
        var theme = string.Join("\n",
            System.IO.Directory.EnumerateFiles(
                System.IO.Path.Combine(root, "src", "LaptopTesterPro.UI", "Styles"), "Theme.*.xaml")
            .Select(System.IO.File.ReadAllText));
        theme.Should().Contain($"x:Key=\"{key}\"");
    }

    [Fact]
    public void CommandPalette_OpensFiltersAndExecutesSelection_Headless()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        var loc = new LaptopTesterPro.Core.Services.LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        var settingsMock = new Moq.Mock<LaptopTesterPro.Core.Services.ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new LaptopTesterPro.Core.Services.AppSettings());

        services.AddSingleton<LaptopTesterPro.Core.Services.ILocalizationService>(loc);
        services.AddSingleton<LaptopTesterPro.UI.Services.IQuickTestNavigationService>(
            new LaptopTesterPro.UI.Services.QuickTestNavigationService());
        services.AddSingleton(settingsMock.Object);
        services.AddSingleton(new DashboardViewModel(loc));
        services.AddSingleton(new BatteryTestViewModel());

        using var sp = services.BuildServiceProvider();
        using var sut = new MainViewModel(sp);

        sut.OpenCommandPaletteCommand.Execute(null);
        sut.IsCommandPaletteOpen.Should().BeTrue();

        sut.CommandPaletteQuery = "battery";
        sut.FilteredCommands.Should().Contain(c => c.Page == "Battery");
        var batteryItem = sut.FilteredCommands.First(c => c.Page == "Battery");

        sut.ExecuteCommandItemCommand.Execute(batteryItem);

        sut.IsCommandPaletteOpen.Should().BeFalse();
        sut.CurrentPage.Should().Be("Battery");
    }

    private static string FindSolutionRoot()
    {
        var directory = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "src", "LaptopTesterPro.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new System.IO.DirectoryNotFoundException("solution root");
    }
}
