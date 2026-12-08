using FluentAssertions;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using LaptopTesterPro.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace LaptopTesterPro.Tests.ViewModels;

public class MainViewModelTests
{
    private static ServiceProvider CreateServiceProvider(bool showHints = true)
    {
        var services = new ServiceCollection();
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new AppSettings
        {
            ShowPageUsageHints = showHints,
            RecentPages = new List<string>()
        });

        services.AddSingleton<ILocalizationService>(loc);
        services.AddSingleton<IQuickTestNavigationService>(new QuickTestNavigationService());
        services.AddSingleton(settingsMock.Object);
        services.AddSingleton(new DashboardViewModel(loc));
        services.AddSingleton(new ConnectivityViewModel());
        services.AddSingleton(new BatteryTestViewModel());
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Type_ShouldBeDefined()
    {
        typeof(MainViewModel).Should().NotBeNull();
        typeof(MainViewModel).IsSubclassOf(typeof(CommunityToolkit.Mvvm.ComponentModel.ObservableObject))
            .Should().BeTrue();
    }

    [Fact]
    public void NavigateTo_MapsLegacyWifiAndBluetoothToConnectivity_AndTracksBackStack()
    {
        using var sp = CreateServiceProvider();
        using var sut = new MainViewModel(sp);

        sut.CurrentPage.Should().Be("Dashboard");
        sut.CanGoBack.Should().BeFalse();

        sut.NavigateToCommand.Execute("WiFi");
        sut.CurrentPage.Should().Be("Connectivity");
        sut.CurrentView.Should().BeOfType<ConnectivityViewModel>();
        sut.CanGoBack.Should().BeTrue();

        sut.NavigateToCommand.Execute("Battery");
        sut.CurrentPage.Should().Be("Battery");
        sut.CurrentView.Should().BeOfType<BatteryTestViewModel>();

        sut.NavigateToCommand.Execute("Bluetooth");
        sut.CurrentPage.Should().Be("Connectivity");
        sut.CurrentView.Should().BeOfType<ConnectivityViewModel>();

        sut.GoBackCommand.Execute(null);
        sut.CurrentPage.Should().Be("Battery");

        sut.GoHomeCommand.Execute(null);
        sut.CurrentPage.Should().Be("Dashboard");
        sut.CanGoBack.Should().BeFalse();
    }

    [Fact]
    public void NavigateTo_NullOrEmptyOrDisposed_IsSafeNoOp()
    {
        using var sp = CreateServiceProvider();
        var sut = new MainViewModel(sp);

        sut.NavigateToCommand.Execute("");
        sut.NavigateToCommand.Execute(null);
        sut.CurrentPage.Should().Be("Dashboard");

        sut.Dispose();
        sut.Dispose(); // idempotent

        sut.NavigateToCommand.Execute("Battery");
        sut.CurrentPage.Should().Be("Dashboard");
    }

    [Fact]
    public void DismissPageUsageHint_SavesSettingAndHidesBanner()
    {
        using var sp = CreateServiceProvider(showHints: true);
        using var sut = new MainViewModel(sp);

        sut.HasPageUsageHint.Should().BeTrue();

        sut.DismissPageUsageHintCommand.Execute(null);

        sut.HasPageUsageHint.Should().BeFalse();
    }

    [Fact]
    public void NavigateTo_FromOnboarding_ClearsBackStackForAnyDestination()
    {
        using var sp = CreateServiceProvider();
        using var sut = new MainViewModel(sp);

        sut.NavigateToCommand.Execute("Onboarding");
        sut.CanGoBack.Should().BeTrue();

        sut.NavigateToCommand.Execute("ShopCheckout");
        sut.CurrentPage.Should().Be("ShopCheckout");
        sut.CanGoBack.Should().BeFalse("leaving Onboarding should not keep Dashboard/Onboarding on back stack");
    }
}
