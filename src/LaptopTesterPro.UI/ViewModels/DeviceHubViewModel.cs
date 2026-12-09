using CommunityToolkit.Mvvm.ComponentModel;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;

namespace LaptopTesterPro.UI.ViewModels;

public partial class DeviceHubViewModel : ObservableObject, IDisposable
{
    private readonly ILocalizationService _localization;
    private readonly TestResultsStore _resultsStore;
    private bool _disposed;

    // Localized labels - Page header
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _subtitle = "";

    // Overall completion summary
    [ObservableProperty] private int _testedCount;
    [ObservableProperty] private int _totalCount = 10;
    [ObservableProperty] private string _completionSummary = "";
    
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

    // Live tile statuses
    public HubTileStatus KeyboardStatus { get; } = new();
    public HubTileStatus TouchpadStatus { get; } = new();
    public HubTileStatus CameraStatus { get; } = new();
    public HubTileStatus MicrophoneStatus { get; } = new();
    public HubTileStatus DisplayStatus { get; } = new();
    public HubTileStatus SpeakerStatus { get; } = new();
    public HubTileStatus ConnectivityStatus { get; } = new();
    public HubTileStatus UsbStatus { get; } = new();
    public HubTileStatus LicenseStatus { get; } = new();
    public HubTileStatus PhysicalStatus { get; } = new();

    public DeviceHubViewModel(ILocalizationService localization)
        : this(localization, null)
    {
    }

    public DeviceHubViewModel(ILocalizationService localization, TestResultsStore? resultsStore)
    {
        _localization = localization;
        _resultsStore = resultsStore ?? TestResultsStore.Instance;

        _localization.LanguageChanged += OnLanguageChanged;
        _resultsStore.ResultsChanged += OnResultsChanged;

        UpdateLabels();
    }

    private void OnLanguageChanged()
    {
        if (_disposed) return;
        RunOnUi(UpdateLabels);
    }

    private void OnResultsChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        RunOnUi(RefreshStatuses);
    }

    private void RunOnUi(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => { if (!_disposed) action(); });
        }
        else
        {
            action();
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

        RefreshStatuses();
    }

    public void RefreshStatuses()
    {
        if (_disposed) return;

        UpdateTile(KeyboardStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.Keyboard));
        UpdateTile(TouchpadStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.Touchpad));
        UpdateTile(CameraStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.Camera));
        UpdateTile(MicrophoneStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.Microphone));
        UpdateTile(DisplayStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.Display));
        UpdateTile(SpeakerStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.Speaker));
        UpdateTile(ConnectivityStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.WiFi, TestNames.Bluetooth));
        UpdateTile(UsbStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.USB));
        UpdateTile(LicenseStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.License));
        UpdateTile(PhysicalStatus, HardwareHubViewModel.AggregateStatuses(_resultsStore, TestNames.Physical));

        var tracked = new[]
        {
            KeyboardStatus, TouchpadStatus, CameraStatus, MicrophoneStatus,
            DisplayStatus, SpeakerStatus, ConnectivityStatus, UsbStatus,
            LicenseStatus, PhysicalStatus
        };
        TotalCount = tracked.Length;
        TestedCount = tracked.Count(HardwareHubViewModel.IsTestedStatus);
        CompletionSummary = HardwareHubViewModel.FormatTestedSummary(_localization, TestedCount, TotalCount);
    }

    private void UpdateTile(HubTileStatus tile, TestStatus status) =>
        tile.Update(status, HardwareHubViewModel.ResolveStatusLabel(_localization, status));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _localization.LanguageChanged -= OnLanguageChanged;
        _resultsStore.ResultsChanged -= OnResultsChanged;
        GC.SuppressFinalize(this);
    }
}
