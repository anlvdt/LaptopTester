using Microsoft.Extensions.DependencyInjection;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.ViewModels;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.Extensions;

/// <summary>
/// Extension methods to split DI registration out of App.xaml.cs into focused modules.
/// Each method registers a cohesive group of services/ViewModels.
/// </summary>
internal static class ServiceCollectionExtensions
{
    // ─── Core Hardware & System ─────────────────────────────────────────────
    internal static IServiceCollection AddHardwareServices(this IServiceCollection services)
    {
        services.AddSingleton<IHardwareMonitorProvider>(_ => HardwareMonitorProvider.Shared);
        services.AddSingleton<IWmiService, WindowsWmiService>();
        services.AddSingleton<IHardwareService, HardwareService>();
        services.AddSingleton<IAntiFakeService, AntiFakeService>();
        services.AddSingleton<ITemperatureService, TemperatureService>();
        services.AddSingleton<IStressTestService, StressTestService>();
        services.AddSingleton<ICpuThrottleCheckService, CpuThrottleCheckService>();
        return services;
    }

    // ─── Input Devices ───────────────────────────────────────────────────────
    internal static IServiceCollection AddInputDeviceServices(this IServiceCollection services)
    {
        services.AddSingleton<IKeyboardTestService, KeyboardTestService>();
        services.AddSingleton<ITouchpadTestService, TouchpadTestService>();
        return services;
    }

    // ─── Audio & Camera ──────────────────────────────────────────────────────
    internal static IServiceCollection AddAudioCameraServices(this IServiceCollection services)
    {
        services.AddSingleton<ISpeakerTestService, SpeakerTestService>();
        services.AddSingleton<IMicrophoneTestService, MicrophoneTestService>();
        services.AddSingleton<ICameraService, CameraTestService>();
        return services;
    }

    // ─── Display ─────────────────────────────────────────────────────────────
    internal static IServiceCollection AddDisplayServices(this IServiceCollection services)
    {
        services.AddSingleton<IDisplayTestService, DisplayTestService>();
        return services;
    }

    // ─── Connectivity ────────────────────────────────────────────────────────
    internal static IServiceCollection AddConnectivityServices(this IServiceCollection services)
    {
        services.AddSingleton<IWiFiTestService, WiFiTestService>();
        services.AddSingleton<IBluetoothTestService, BluetoothTestService>();
        services.AddSingleton<IUSBTestService, USBTestService>();
        return services;
    }

    // ─── Storage & Power ─────────────────────────────────────────────────────
    internal static IServiceCollection AddStoragePowerServices(this IServiceCollection services)
    {
        services.AddSingleton<IStorageTestService>(sp => new StorageTestService(sp.GetService<IWinPeEnvironment>()));
        services.AddSingleton<IBatteryTestService, BatteryTestService>();
        services.AddSingleton<IChargerTestService, ChargerTestService>();
        return services;
    }

    // ─── Benchmark & Report ──────────────────────────────────────────────────
    internal static IServiceCollection AddBenchmarkReportServices(this IServiceCollection services)
    {
        services.AddSingleton<IBenchmarkService, BenchmarkService>();
        services.AddSingleton<IReportService>(sp => new ReportService(
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetService<IHardwareService>()
        ));
        return services;
    }

    // ─── License Check & Evaluation ──────────────────────────────────────────
    internal static IServiceCollection AddLicenseServices(this IServiceCollection services)
    {
        services.AddSingleton<ILicenseCheckService, LicenseCheckService>();
        services.AddSingleton<IEvaluationService, EvaluationService>();
        return services;
    }

    // ─── Advisor & AI ────────────────────────────────────────────────────────
    internal static IServiceCollection AddAdvisorServices(this IServiceCollection services)
    {
        services.AddSingleton<IExpertAdvisorService, ExpertAdvisorService>();
        services.AddSingleton<IHardwareReferenceDatabase, HardwareReferenceDatabase>();
        services.AddSingleton<IBenchmarkReferenceService, BenchmarkReferenceService>();
        services.AddSingleton<IValuationService, ValuationService>();
        services.AddSingleton<IUnifiedAdvisorService, UnifiedAdvisorService>();

        // Cloudflare Workers AI (free tier, no installation required)
        services.AddSingleton<IAIAdvisorService>(sp => new AIAdvisorService(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetRequiredService<IHardwareReferenceDatabase>()
        ));
        return services;
    }

    // ─── Workflow & Game Compatibility ───────────────────────────────────────
    internal static IServiceCollection AddWorkflowServices(this IServiceCollection services)
    {
        services.AddSingleton<IWorkflowService>(sp => new WorkflowService(sp.GetService<IAppDataPathResolver>()));
        services.AddSingleton<IGameCompatibilityService, GameCompatibilityService>();
        return services;
    }

    // ─── Settings, History & Localization ────────────────────────────────────
    internal static IServiceCollection AddAppServices(this IServiceCollection services)
    {
        services.AddSingleton<IWinPeEnvironment>(_ => WinPeEnvironment.Current);
        services.AddSingleton<IAppDataPathResolver>(_ => AppDataPathResolver.Current);
        services.AddSingleton<ISettingsService>(sp => new SettingsService(sp.GetService<IAppDataPathResolver>()));
        services.AddSingleton<IUsageMetricsService>(sp => new UsageMetricsService(
            sp.GetService<ISettingsService>(),
            sp.GetService<IAppDataPathResolver>(),
            sp.GetService<IWinPeEnvironment>()));
        services.AddSingleton<IFeedbackService, FeedbackService>();
        services.AddSingleton<IGitHubStarService>(sp => new GitHubStarService(sp.GetService<ISettingsService>()));
        services.AddSingleton<ITestHistoryService>(sp => new TestHistoryService(
            sp.GetService<IUsageMetricsService>(),
            sp.GetService<IAppDataPathResolver>()));
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<IQuickTestNavigationService, QuickTestNavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IQuickTestScoreEngine, QuickTestScoreEngine>();
        services.AddSingleton<ISystemStabilityService, SystemStabilityService>();
        services.AddSingleton<IDriverHealthService, DriverHealthService>();
        services.AddSingleton<IStartupAuditService>(sp => new StartupAuditService(sp.GetService<IWmiService>()));
        services.AddSingleton<IShopCheckoutService>(sp => new ShopCheckoutService(
            sp.GetRequiredService<IHardwareService>(),
            sp.GetRequiredService<IAntiFakeService>(),
            sp.GetRequiredService<IDriverHealthService>(),
            sp.GetRequiredService<IStartupAuditService>(),
            sp.GetService<IStorageTestService>(),
            sp.GetService<IWinPeEnvironment>()));
        return services;
    }

    // ─── ViewModels ──────────────────────────────────────────────────────────
    internal static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        services.AddSingleton<MainViewModel>();

        // HardwareViewModel phải đăng ký trước DashboardViewModel
        services.AddSingleton<HardwareViewModel>(sp => new HardwareViewModel(
            sp.GetRequiredService<IHardwareService>(),
            sp.GetService<IExpertAdvisorService>(),
            sp.GetService<IAIAdvisorService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IHardwareReferenceDatabase>(),
            sp.GetService<IUnifiedAdvisorService>()
        ));
        services.AddSingleton<DashboardViewModel>(sp => new DashboardViewModel(
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetService<HardwareViewModel>(),
            sp,
            sp.GetService<IUsageMetricsService>(),
            sp.GetService<IWinPeEnvironment>()
        ));
        services.AddSingleton<AntiFakeViewModel>(sp => new AntiFakeViewModel(
            sp.GetRequiredService<IHardwareService>(),
            sp.GetRequiredService<IAntiFakeService>(),
            sp.GetService<ILocalizationService>()
        ));
        services.AddSingleton<BenchmarkViewModel>(sp => new BenchmarkViewModel(
            sp.GetService<IBenchmarkService>(),
            sp.GetService<IHardwareService>(),
            sp.GetService<IExpertAdvisorService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IBenchmarkReferenceService>(),
            sp.GetService<IAIAdvisorService>(),
            sp.GetService<ITemperatureService>()
        ));
        services.AddSingleton<ReportViewModel>(sp => new ReportViewModel(
            sp.GetService<IReportService>(),
            sp.GetService<IHardwareService>(),
            sp.GetService<IWorkflowService>(),
            sp.GetService<ISettingsService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IAppDataPathResolver>(),
            sp.GetService<IWinPeEnvironment>()
        ));
        services.AddSingleton<LicenseCheckViewModel>(sp => new LicenseCheckViewModel(
            sp.GetService<ILicenseCheckService>(),
            sp.GetService<ILocalizationService>()
        ));
        services.AddSingleton<PhysicalInspectionViewModel>(sp => new PhysicalInspectionViewModel(
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetService<IHardwareService>()
        ));
        services.AddSingleton<BIOSCheckViewModel>(sp => new BIOSCheckViewModel(
            sp.GetService<ILocalizationService>()
        ));
        services.AddSingleton<KeyboardTestViewModel>(sp => new KeyboardTestViewModel(
            sp.GetRequiredService<IKeyboardTestService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IQuickTestNavigationService>()
        ));
        services.AddSingleton<TouchpadTestViewModel>(sp => new TouchpadTestViewModel(
            sp.GetService<ITouchpadTestService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IQuickTestNavigationService>()
        ));
        services.AddSingleton<CameraTestViewModel>(sp => new CameraTestViewModel(
            sp.GetService<ICameraService>(),
            sp.GetService<ISpeakerTestService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IQuickTestNavigationService>()
        ));
        services.AddSingleton<MicrophoneTestViewModel>(sp => new MicrophoneTestViewModel(
            sp.GetService<IMicrophoneTestService>(),
            sp.GetService<ILocalizationService>()
        ));
        services.AddSingleton<SpeakerTestViewModel>(sp => new SpeakerTestViewModel(
            sp.GetService<ISpeakerTestService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IQuickTestNavigationService>()
        ));
        services.AddSingleton<DisplayTestViewModel>(sp => new DisplayTestViewModel(
            sp.GetService<IDisplayTestService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IQuickTestNavigationService>()
        ));
        services.AddSingleton<USBTestViewModel>(sp => new USBTestViewModel(
            sp.GetService<IUSBTestService>(),
            sp.GetService<ILocalizationService>()
        ));
        services.AddSingleton<StorageTestViewModel>(sp => new StorageTestViewModel(
            sp.GetService<IStorageTestService>(),
            sp.GetService<IExpertAdvisorService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IAIAdvisorService>()
        ));
        services.AddSingleton<BatteryTestViewModel>(sp => new BatteryTestViewModel(
            sp.GetService<IBatteryTestService>(),
            sp.GetService<IExpertAdvisorService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IAIAdvisorService>(),
            sp.GetService<IReportService>(),
            sp.GetRequiredService<IDialogService>(),
            sp.GetService<ISettingsService>()
        ));
        services.AddSingleton<ChargerTestViewModel>(sp => new ChargerTestViewModel(
            sp.GetRequiredService<IChargerTestService>(),
            sp.GetRequiredService<ILocalizationService>()
        ));
        services.AddSingleton<DriverHealthViewModel>(sp => new DriverHealthViewModel(
            sp.GetRequiredService<IDriverHealthService>(),
            sp.GetRequiredService<ILocalizationService>()
        ));
        services.AddSingleton<StartupAuditViewModel>(sp => new StartupAuditViewModel(
            sp.GetRequiredService<IStartupAuditService>(),
            sp.GetRequiredService<ILocalizationService>()
        ));
        services.AddSingleton<TemperatureViewModel>(sp => new TemperatureViewModel(
            sp.GetRequiredService<ITemperatureService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IAIAdvisorService>()
        ));
        services.AddSingleton<ConnectivityViewModel>(sp => new ConnectivityViewModel(
            sp.GetService<IWiFiTestService>(),
            sp.GetService<IBluetoothTestService>(),
            sp.GetService<ILocalizationService>()
        ));
        // Hub ViewModels
        services.AddSingleton<WorkflowSelectionViewModel>(sp => new WorkflowSelectionViewModel(
            sp.GetRequiredService<IWorkflowService>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetRequiredService<MainViewModel>()
        ));
        services.AddSingleton<HardwareHubViewModel>(sp => new HardwareHubViewModel(
            sp.GetRequiredService<ILocalizationService>()
        ));
        services.AddSingleton<DeviceHubViewModel>(sp => new DeviceHubViewModel(
            sp.GetRequiredService<ILocalizationService>()
        ));
        services.AddSingleton<ActiveWorkflowViewModel>();
        services.AddSingleton<GameCompatibilityViewModel>(sp => new GameCompatibilityViewModel(
            sp.GetRequiredService<IGameCompatibilityService>(),
            sp.GetService<IHardwareService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IAIAdvisorService>()
        ));

        // Feature ViewModels
        services.AddSingleton<SettingsViewModel>(sp => new SettingsViewModel(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetService<ITestHistoryService>(),
            sp.GetRequiredService<IFeedbackService>(),
            sp.GetService<IAppDataPathResolver>(),
            sp.GetService<IWinPeEnvironment>()
        ));
        services.AddSingleton<HistoryViewModel>(sp => new HistoryViewModel(
            sp.GetRequiredService<ITestHistoryService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IReportService>(),
            sp.GetService<ISettingsService>()
        ));
        services.AddTransient<CompareViewModel>();
        services.AddSingleton<OnboardingViewModel>(sp => new OnboardingViewModel(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<ILocalizationService>()
        ));

        // GuidedCheckViewModel: Transient — unified guided inspection wizard (v5.0)
        services.AddTransient<GuidedCheckViewModel>(sp => new GuidedCheckViewModel(
            sp.GetRequiredService<IShopCheckoutService>(),
            sp.GetService<IReportService>(),
            sp.GetService<ITestHistoryService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IAppDataPathResolver>(),
            sp.GetService<IWinPeEnvironment>(),
            sp
        ));

        // ShopCheckoutViewModel: Transient — each checkout session starts clean
        services.AddTransient<ShopCheckoutViewModel>(sp => new ShopCheckoutViewModel(
            sp.GetRequiredService<IShopCheckoutService>(),
            sp.GetService<IReportService>(),
            sp.GetService<ITestHistoryService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IAppDataPathResolver>(),
            sp.GetService<IWinPeEnvironment>()
        ));

        // QuickTestWizardViewModel: Transient — each session needs fresh state
        services.AddTransient<QuickTestWizardViewModel>(sp => new QuickTestWizardViewModel(
            sp.GetRequiredService<IHardwareService>(),
            sp.GetRequiredService<IBatteryTestService>(),
            sp.GetRequiredService<ITemperatureService>(),
            sp.GetService<IStressTestService>(),
            sp.GetService<ISpeakerTestService>(),
            sp.GetService<IMicrophoneTestService>(),
            sp.GetService<ICameraService>(),
            sp.GetService<IAIAdvisorService>(),
            sp.GetService<ILocalizationService>(),
            sp.GetService<IQuickTestNavigationService>(),
            sp.GetService<IStorageTestService>(),
            sp.GetService<ITestHistoryService>(),
            sp.GetService<IReportService>(),
            sp.GetService<IKeyboardTestService>(),
            sp.GetRequiredService<IQuickTestScoreEngine>(),
            sp.GetService<ISettingsService>(),
            sp.GetService<IAppDataPathResolver>(),
            sp.GetService<IWinPeEnvironment>()
        ));

        return services;
    }
}
