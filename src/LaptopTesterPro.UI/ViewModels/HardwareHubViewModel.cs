using CommunityToolkit.Mvvm.ComponentModel;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class HardwareHubViewModel : ObservableObject, IDisposable
{
    private readonly ILocalizationService _localization;
    private bool _disposed;

    // Localized labels - Page header
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _subtitle = "";
    
    // Section headers
    [ObservableProperty] private string _systemInfoSection = "";
    [ObservableProperty] private string _perfAndTempSection = "";
    [ObservableProperty] private string _storageAndPowerSection = "";
    
    // Card titles
    [ObservableProperty] private string _hardwareTitle = "";
    [ObservableProperty] private string _hardwareDesc = "";
    [ObservableProperty] private string _antiFakeTitle = "";
    [ObservableProperty] private string _antiFakeDesc = "";
    [ObservableProperty] private string _biosTitle = "";
    [ObservableProperty] private string _biosDesc = "";
    [ObservableProperty] private string _benchmarkTitle = "";
    [ObservableProperty] private string _benchmarkDesc = "";
    [ObservableProperty] private string _tempTitle = "";
    [ObservableProperty] private string _tempDesc = "";
    [ObservableProperty] private string _gamingTitle = "";
    [ObservableProperty] private string _gamingDesc = "";
    [ObservableProperty] private string _storageTitle = "";
    [ObservableProperty] private string _storageDesc = "";
    [ObservableProperty] private string _batteryDesc = "";
    [ObservableProperty] private string _chargerTitle = "";
    [ObservableProperty] private string _chargerDesc = "";

    public HardwareHubViewModel(ILocalizationService localization)
    {
        _localization = localization;
        
        _localization.LanguageChanged += OnLanguageChanged;
        
        UpdateLabels();
    }

    private void OnLanguageChanged()
    {
        if (_disposed) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(UpdateLabels);
        }
        else
        {
            UpdateLabels();
        }
    }
    
    private void UpdateLabels()
    {
        if (_disposed) return;
        // Page header
        Title = _localization.Get("hardware.title");
        Subtitle = _localization.Get("hardware.subtitle");
        
        // Section headers
        SystemInfoSection = _localization.Get("hardwareHub.systemInfo");
        PerfAndTempSection = _localization.Get("hardwareHub.perfAndTemp");
        StorageAndPowerSection = _localization.Get("hardwareHub.storageAndPower");
        
        // Card titles and descriptions
        HardwareTitle = _localization.Get("hardwareHub.hardware");
        HardwareDesc = _localization.Get("hardwareHub.hardwareDesc");
        AntiFakeTitle = _localization.Get("hardwareHub.antiFake");
        AntiFakeDesc = _localization.Get("hardwareHub.antiFakeDesc");
        BiosTitle = _localization.Get("hardwareHub.bios");
        BiosDesc = _localization.Get("hardwareHub.biosDesc");
        BenchmarkTitle = _localization.Get("hardwareHub.benchmark");
        BenchmarkDesc = _localization.Get("hardwareHub.benchmarkDesc");
        TempTitle = _localization.Get("hardwareHub.temp");
        TempDesc = _localization.Get("hardwareHub.tempDesc");
        GamingTitle = _localization.Get("hardwareHub.gaming");
        GamingDesc = _localization.Get("hardwareHub.gamingDesc");
        StorageTitle = _localization.Get("hardwareHub.storage");
        StorageDesc = _localization.Get("hardwareHub.storageDesc");
        BatteryDesc = _localization.Get("hardwareHub.batteryDesc");
        ChargerTitle = _localization.Get("hardwareHub.charger");
        ChargerDesc = _localization.Get("hardwareHub.chargerDesc");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        GC.SuppressFinalize(this);
    }
}
