using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Services;
using System.Collections.ObjectModel;

namespace LaptopTesterPro.UI.ViewModels;

public partial class USBTestViewModel : ObservableObject, IDisposable
{
    private readonly IUSBTestService? _usbService;
    private readonly ILocalizationService? _localization;
    private bool _disposed;
    internal Func<UsbDiagnosticsSnapshot?>? DiagnosticsLookup { get; set; }

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private int _totalPorts;

    [ObservableProperty]
    private int _workingPorts;

    public bool IsVirtualMachine => VmDetectionService.IsVirtualMachine;
    public string VmWarningTitle => L("connectivity.vmTitle");
    public string VmWarningMessage => IsVirtualMachine
        ? string.Format(L("usb.vmPhysicalUnavailable"), VmDetectionService.VmType)
        : string.Empty;
    public string EmptyPortsMessage => L("usb.noObservedConnections");
    public string PortListTitle => L("usb.observedConnections");
    public string TotalPortsLabel => L("usb.observedTotal");
    public string WorkingPortsLabel => L("usb.detectedWorking");

    public ObservableCollection<USBPortDisplay> UsbPorts { get; } = new();
    public ObservableCollection<USBDeviceDisplay> ConnectedDevices { get; } = new();
    public ObservableCollection<USBControllerDisplay> Controllers { get; } = new();

    public USBTestViewModel() : this(null, null) { }

    public USBTestViewModel(IUSBTestService? usbService, ILocalizationService? localization = null)
    {
        _usbService = usbService;
        _localization = localization;
        StatusMessage = L("usb.clickScan");

        if (_usbService != null)
        {
            _usbService.DeviceConnected += OnDeviceConnected;
            _usbService.DeviceDisconnected += OnDeviceDisconnected;
        }

        // Initialize ports synchronously (no WMI)
        InitializePorts();
        // Don't auto-load controllers - let user click button
    }

    private void InitializePorts()
    {
        UsbPorts.Clear();
        TotalPorts = 0;
        WorkingPorts = 0;
    }

    private async Task LoadControllersAsync()
    {
        if (_usbService == null) return;

        try
        {
            var controllers = await _usbService.GetControllersAsync();
            foreach (var controller in controllers)
            {
                Controllers.Add(new USBControllerDisplay(controller.Name, controller.Type, controller.PortCount));
            }
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "[USB] Controller loading failed"); }
    }

    [RelayCommand]
    private async Task ScanPortsAsync()
    {
        if (IsScanning) return;

        if (_usbService == null)
        {
            StatusMessage = L("usb.serviceError");
            return;
        }

        IsScanning = true;
        StatusMessage = L("usb.scanning");
        ConnectedDevices.Clear();
        UsbPorts.Clear();

        try
        {
            UsbDiagnosticsSnapshot? diag = DiagnosticsLookup?.Invoke();
            List<USBDeviceInfo> devices;
            if (diag != null)
            {
                devices = diag.Devices.Select(d => d.Device).ToList();
            }
            else if (_usbService is USBTestService concreteUsb)
            {
                diag = await concreteUsb.GetUsbDiagnosticsAsync();
                devices = diag.Devices.Select(d => d.Device).ToList();
            }
            else
            {
                devices = await _usbService.GetConnectedDevicesAsync();
            }

            if (diag != null && diag.Controllers.Count > 0)
            {
                Controllers.Clear();
                foreach (var c in diag.Controllers)
                {
                    Controllers.Add(new USBControllerDisplay(c.Controller.Name, c.Controller.Type, c.Controller.PortCount));
                }
            }

            var index = 0;
            foreach (var device in devices)
            {
                index++;
                var diagEntry = diag?.Devices.FirstOrDefault(d =>
                    string.Equals(d.Device.DeviceId, device.DeviceId, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(d.Device.Name, device.Name, StringComparison.OrdinalIgnoreCase));
                var isWorking = diagEntry?.IsWorking ?? true;
                var displayDeviceName = !isWorking && diagEntry != null && diagEntry.ConfigManagerErrorCode != 0
                    ? $"{device.Name} (Code {diagEntry.ConfigManagerErrorCode})"
                    : device.Name;

                ConnectedDevices.Add(new USBDeviceDisplay(
                    device.Name,
                    device.PortName,
                    device.Speed,
                    device.Manufacturer
                ));
                UsbPorts.Add(new USBPortDisplay(
                    string.Format(L("usb.observedDevice"), index),
                    L("usb.observedConnection"),
                    string.IsNullOrWhiteSpace(device.PortName) ? L("usb.portUnknown") : device.PortName,
                    string.IsNullOrWhiteSpace(device.Speed) ? L("usb.speedUnknown") : device.Speed)
                {
                    IsWorking = isWorking,
                    DeviceName = displayDeviceName
                });
            }

            TotalPorts = UsbPorts.Count;
            WorkingPorts = UsbPorts.Count(p => p.IsWorking);
            int brokenDevices = UsbPorts.Count(p => !p.IsWorking);
            int brokenControllers = diag?.BrokenControllerCount ?? 0;
            bool hasUsbErrors = brokenDevices > 0 || brokenControllers > 0;
            string? errSummary = brokenControllers > 0
                ? $"USB controller error ({brokenControllers})"
                : brokenDevices > 0
                    ? $"USB device error ({brokenDevices})"
                    : null;

            StatusMessage = errSummary != null
                ? $"⚠ {errSummary} — {string.Format(L("usb.detected"), ConnectedDevices.Count, WorkingPorts)}"
                : string.Format(L("usb.detected"), ConnectedDevices.Count, WorkingPorts);

            var usbVer = PerTestCrossVerifier.VerifyGenericDevice(
                TestNames.USB,
                "USB Enumeration",
                primaryPassed: !hasUsbErrors && WorkingPorts > 0,
                pnpHasDriverError: hasUsbErrors,
                driverErrorSummary: errSummary);

            // Update TestResultsStore
            var status = IsVirtualMachine
                ? TestStatus.Skipped
                : brokenControllers > 0 || (brokenDevices > 0 && WorkingPorts == 0)
                    ? TestStatus.Failed
                    : brokenDevices > 0
                        ? TestStatus.Warning
                        : WorkingPorts > 0 ? TestStatus.Passed : TestStatus.Warning;
            var details = IsVirtualMachine
                ? string.Format(L("usb.vmResult"), ConnectedDevices.Count)
                : errSummary != null
                    ? $"{errSummary} | {string.Format(L("usb.resultObserved"), ConnectedDevices.Count)}"
                    : string.Format(L("usb.resultObserved"), ConnectedDevices.Count);
            TestResultsStore.Instance.UpdateResult(TestNames.USB, status, details, TestSource.Manual, usbVer);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    [RelayCommand]
    private void MarkPortWorking(USBPortDisplay port)
    {
        port.IsWorking = true;
        port.DeviceName = L("usb.confirmedWorking");
        WorkingPorts = UsbPorts.Count(p => p.IsWorking);
        StatusMessage = string.Format(L("usb.portsWorking"), WorkingPorts, TotalPorts);
    }

    [RelayCommand]
    private void ResetTest()
    {
        UsbPorts.Clear();
        ConnectedDevices.Clear();
        TotalPorts = 0;
        WorkingPorts = 0;
        StatusMessage = L("usb.clickScan");
    }

    private void OnDeviceConnected(object? sender, USBDeviceInfo device)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            ConnectedDevices.Add(new USBDeviceDisplay(device.Name, device.PortName, device.Speed, device.Manufacturer));
            StatusMessage = string.Format(L("usb.newDevice"), device.Name);
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Apply);
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            Apply();
        }
    }

    private void OnDeviceDisconnected(object? sender, USBDeviceInfo device)
    {
        if (_disposed) return;

        void Apply()
        {
            if (_disposed) return;
            var existing = ConnectedDevices.FirstOrDefault(d => d.Name == device.Name);
            if (existing != null)
            {
                ConnectedDevices.Remove(existing);
            }
            StatusMessage = string.Format(L("usb.disconnected"), device.Name);
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null &&
            !dispatcher.HasShutdownStarted &&
            !dispatcher.HasShutdownFinished &&
            !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Apply);
        }
        else if (dispatcher == null || dispatcher.CheckAccess())
        {
            Apply();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_usbService != null)
        {
            _usbService.DeviceConnected -= OnDeviceConnected;
            _usbService.DeviceDisconnected -= OnDeviceDisconnected;
        }
        // Do NOT dispose DI-owned Singleton _usbService
        GC.SuppressFinalize(this);
    }
}

public partial class USBPortDisplay : ObservableObject
{
    public string Name { get; }
    public string Type { get; }
    public string Position { get; }
    public string SpeedLabel { get; }
    public string PowerDelivery { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusColor))]
    [NotifyPropertyChangedFor(nameof(StatusIcon))]
    private bool _isWorking;

    [ObservableProperty]
    private string _deviceName = "";

    public string StatusColor => IsWorking ? "Success" : "TextMuted";
    public string StatusIcon => IsWorking ? "✓" : "○";

    public USBPortDisplay(string name, string type, string position, string? speedLabel = null)
    {
        Name = name;
        Type = type;
        Position = position;
        SpeedLabel = speedLabel ?? "---";
        PowerDelivery = "";
    }

    public override string ToString() =>
        string.IsNullOrWhiteSpace(DeviceName)
            ? $"{Name} ({Type}, {SpeedLabel})"
            : $"{Name} ({Type}) — {DeviceName}";
}

public class USBDeviceDisplay
{
    public string Name { get; }
    public string Port { get; }
    public string Speed { get; }
    public string Manufacturer { get; }

    public USBDeviceDisplay(string name, string port, string speed, string manufacturer)
    {
        Name = name;
        Port = port;
        Speed = speed;
        Manufacturer = manufacturer;
    }

    public override string ToString() => $"{Name} ({Port}, {Speed})";
}

public class USBControllerDisplay
{
    public string Name { get; }
    public string Type { get; }
    public int PortCount { get; }

    public USBControllerDisplay(string name, string type, int portCount)
    {
        Name = name;
        Type = type;
        PortCount = portCount;
    }

    public override string ToString() => $"{Name} ({Type})";
}
