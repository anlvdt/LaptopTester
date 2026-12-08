using CommunityToolkit.Mvvm.ComponentModel;
using LaptopTesterPro.Core.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class DeviceHubViewModel : ObservableObject, IDisposable
{
    private readonly ILocalizationService _localization;
    private bool _disposed;

    // Localized labels - Page header
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _subtitle = "";
    
    // Section headers
    [ObservableProperty] private string _inputSection = "";
    [ObservableProperty] private string _displayAudioSection = "";
    [ObservableProperty] private string _connectivitySection = "";
    [ObservableProperty] private string _securitySection = "";
    
    // Input devices
    [ObservableProperty] private string _keyboardTitle = "";
    [ObservableProperty] private string _keyboardDesc = "";
    [ObservableProperty] private string _touchpadTitle = "";
    [ObservableProperty] private string _touchpadDesc = "";
    [ObservableProperty] private string _webcamTitle = "";
    [ObservableProperty] private string _webcamDesc = "";
    [ObservableProperty] private string _microphoneTitle = "";
    [ObservableProperty] private string _microphoneDesc = "";
    
    // Display & Audio
    [ObservableProperty] private string _screenTitle = "";
    [ObservableProperty] private string _screenDesc = "";
    [ObservableProperty] private string _speakerTitle = "";
    [ObservableProperty] private string _speakerDesc = "";
    
    // Connectivity
    [ObservableProperty] private string _wifiTitle = "";
    [ObservableProperty] private string _wifiDesc = "";
    [ObservableProperty] private string _bluetoothTitle = "";
    [ObservableProperty] private string _bluetoothDesc = "";
    [ObservableProperty] private string _usbTitle = "";
    [ObservableProperty] private string _usbDesc = "";
    
    // Security
    [ObservableProperty] private string _antiFakeTitle = "";
    [ObservableProperty] private string _antiFakeDesc = "";
    [ObservableProperty] private string _licenseTitle = "";
    [ObservableProperty] private string _licenseDesc = "";
    [ObservableProperty] private string _biosDesc = "";
    [ObservableProperty] private string _physicalTitle = "";
    [ObservableProperty] private string _physicalDesc = "";

    public DeviceHubViewModel(ILocalizationService localization)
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
        Title = _localization.Get("device.title");
        Subtitle = _localization.Get("device.subtitle");
        
        // Section headers
        InputSection = _localization.Get("deviceHub.inputSection");
        DisplayAudioSection = _localization.Get("deviceHub.displayAudio");
        ConnectivitySection = _localization.Get("deviceHub.connectivity");
        SecuritySection = _localization.Get("deviceHub.security");
        
        // Input devices
        KeyboardTitle = _localization.Get("deviceHub.keyboard");
        KeyboardDesc = _localization.Get("deviceHub.keyboardDescFull");
        TouchpadTitle = _localization.Get("deviceHub.touchpad");
        TouchpadDesc = _localization.Get("deviceHub.touchpadDescFull");
        WebcamTitle = _localization.Get("deviceHub.webcam");
        WebcamDesc = _localization.Get("deviceHub.webcamDesc");
        MicrophoneTitle = _localization.Get("deviceHub.microphone");
        MicrophoneDesc = _localization.Get("deviceHub.micDesc");
        
        // Display & Audio
        ScreenTitle = _localization.Get("deviceHub.screen");
        ScreenDesc = _localization.Get("deviceHub.screenDescFull");
        SpeakerTitle = _localization.Get("deviceHub.speaker");
        SpeakerDesc = _localization.Get("deviceHub.speakerDescFull");
        
        // Connectivity
        WifiTitle = _localization.Get("deviceHub.wifi");
        WifiDesc = _localization.Get("deviceHub.wifiDescFull");
        BluetoothTitle = _localization.Get("deviceHub.bluetooth");
        BluetoothDesc = _localization.Get("deviceHub.bluetoothDescFull");
        UsbTitle = _localization.Get("deviceHub.usb");
        UsbDesc = _localization.Get("deviceHub.usbDescFull");
        
        // Security
        AntiFakeTitle = _localization.Get("deviceHub.antiFakeTitle");
        AntiFakeDesc = _localization.Get("deviceHub.antiFakeDescFull");
        LicenseTitle = _localization.Get("deviceHub.license");
        LicenseDesc = _localization.Get("deviceHub.licenseDescFull");
        BiosDesc = _localization.Get("deviceHub.biosDescFull");
        PhysicalTitle = _localization.Get("deviceHub.physical");
        PhysicalDesc = _localization.Get("deviceHub.physicalDesc");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        GC.SuppressFinalize(this);
    }
}
