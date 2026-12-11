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
    private static ServiceProvider CreateServiceProvider(bool showHints = true, AppSettings? settings = null)
    {
        var services = new ServiceCollection();
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        var appSettings = settings ?? new AppSettings
        {
            ShowPageUsageHints = showHints,
            RecentPages = new List<string>()
        };
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(appSettings);

        services.AddSingleton<ILocalizationService>(loc);
        services.AddSingleton<IQuickTestNavigationService>(new QuickTestNavigationService());
        services.AddSingleton(settingsMock.Object);
        services.AddSingleton(new DashboardViewModel(loc));
        services.AddSingleton(new ConnectivityViewModel());
        services.AddSingleton(new BatteryTestViewModel());
        services.AddSingleton(new OnboardingViewModel(settingsMock.Object, loc));
        services.AddSingleton(new SettingsViewModel(settingsMock.Object, loc));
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
    public void StartInitialOnboarding_SwitchesToOnboardingWithoutHistoryOrRecentPages()
    {
        var settings = new AppSettings
        {
            ShowOnboarding = true,
            RecentPages = new List<string>()
        };
        using var sp = CreateServiceProvider(settings: settings);
        using var sut = new MainViewModel(sp);

        sut.StartInitialOnboarding();

        sut.CurrentPage.Should().Be("Onboarding");
        sut.CurrentView.Should().BeOfType<OnboardingViewModel>();
        sut.CanGoBack.Should().BeFalse();
        settings.RecentPages.Should().BeEmpty();
    }

    [Fact]
    public void NavigateTo_OnboardingFromSettings_KeepsCanGoBackTrue()
    {
        using var sp = CreateServiceProvider();
        using var sut = new MainViewModel(sp);

        sut.NavigateToCommand.Execute("Settings");
        sut.CurrentPage.Should().Be("Settings");
        sut.CanGoBack.Should().BeTrue();

        sut.NavigateToCommand.Execute("Onboarding");
        sut.CurrentPage.Should().Be("Onboarding");
        sut.CanGoBack.Should().BeTrue();

        sut.GoBackCommand.Execute(null);
        sut.CurrentPage.Should().Be("Settings");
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

    [Fact]
    public void NavigateTo_PreservesActiveNavStateOnChildPages_AndTogglesIsSettings()
    {
        using var sp = CreateServiceProvider();
        using var sut = new MainViewModel(sp);

        sut.IsSettings.Should().BeFalse();

        sut.NavigateToCommand.Execute("Settings");
        sut.IsSettings.Should().BeTrue();
        sut.IsHardwareHub.Should().BeFalse();
        sut.IsDeviceHub.Should().BeFalse();
        sut.IsWorkflowSelection.Should().BeFalse();

        sut.NavigateToCommand.Execute("Hardware");
        sut.IsSettings.Should().BeFalse();
        sut.IsHardwareHub.Should().BeTrue();

        sut.NavigateToCommand.Execute("Battery");
        sut.IsHardwareHub.Should().BeTrue();
        sut.IsDeviceHub.Should().BeFalse();

        sut.NavigateToCommand.Execute("Connectivity");
        sut.IsDeviceHub.Should().BeTrue();
        sut.IsHardwareHub.Should().BeFalse();

        sut.NavigateToCommand.Execute("WorkflowSelection");
        sut.IsWorkflowSelection.Should().BeTrue();
    }

    [Fact]
    public void NavigateAway_And_GoHome_DisposeLegacyQuickTestWizard()
    {
        var services = new ServiceCollection();
        var loc = new LocalizationService();
        loc.SetLanguageWithoutNotify("en");
        var nav = new QuickTestNavigationService();
        var settingsMock = new Mock<ISettingsService>();
        settingsMock.Setup(s => s.Settings).Returns(new AppSettings
        {
            ShowPageUsageHints = false,
            RecentPages = new List<string>()
        });

        services.AddSingleton<ILocalizationService>(loc);
        services.AddSingleton<IQuickTestNavigationService>(nav);
        services.AddSingleton(settingsMock.Object);
        services.AddSingleton(new DashboardViewModel(loc));
        services.AddSingleton(new BatteryTestViewModel());
        services.AddTransient(_ => new QuickTestWizardViewModel(
            Mock.Of<IHardwareService>(),
            Mock.Of<IBatteryTestService>(),
            Mock.Of<ITemperatureService>(),
            localization: loc,
            quickTestNav: nav));

        using var sp = services.BuildServiceProvider();
        using var sut = new MainViewModel(sp);

        sut.NavigateToCommand.Execute("QuickTest");
        var firstWizard = sut.CurrentView.Should().BeOfType<QuickTestWizardViewModel>().Subject;
        firstWizard.IsDisposed.Should().BeFalse();

        sut.NavigateToCommand.Execute("Battery");
        firstWizard.IsDisposed.Should().BeTrue();

        sut.NavigateToCommand.Execute("QuickTest");
        var secondWizard = sut.CurrentView.Should().BeOfType<QuickTestWizardViewModel>().Subject;
        secondWizard.Should().NotBeSameAs(firstWizard);
        secondWizard.IsDisposed.Should().BeFalse();

        sut.GoHomeCommand.Execute(null);
        secondWizard.IsDisposed.Should().BeTrue();
    }
}
