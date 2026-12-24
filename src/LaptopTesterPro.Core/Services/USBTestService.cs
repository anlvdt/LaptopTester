using System.Globalization;
using System.Management;

namespace LaptopTesterPro.Core.Services;

public record UsbDeviceDiagnostic(
    USBDeviceInfo Device,
    uint ConfigManagerErrorCode,
    string Status,
    bool IsWorking);

public record UsbControllerDiagnostic(
    USBControllerInfo Controller,
    uint ConfigManagerErrorCode,
    string Status,
    bool IsWorking);

public record UsbDiagnosticsSnapshot(
    IReadOnlyList<UsbDeviceDiagnostic> Devices,
    IReadOnlyList<UsbControllerDiagnostic> Controllers)
{
    public int BrokenDeviceCount => Devices.Count(d => !d.IsWorking);
    public int BrokenControllerCount => Controllers.Count(c => !c.IsWorking);
    public bool HasErrors => BrokenDeviceCount > 0 || BrokenControllerCount > 0;
}

public class USBTestService : IUSBTestService, IDisposable
{
    private readonly object _watcherLock = new();
    private ManagementEventWatcher? _insertWatcher;
    private ManagementEventWatcher? _removeWatcher;
    private EventHandler<USBDeviceInfo>? _deviceConnected;
    private EventHandler<USBDeviceInfo>? _deviceDisconnected;
    private bool _disposed;
    public UsbDiagnosticsSnapshot? LastDiagnostics { get; private set; }

    public event EventHandler<USBDeviceInfo>? DeviceConnected
    {
        add
        {
            lock (_watcherLock)
            {
                if (_disposed) return;
                _deviceConnected += value;
                EnsureWatchersStartedLocked();
            }
        }
        remove
        {
            lock (_watcherLock)
            {
                _deviceConnected -= value;
                StopWatchersIfUnusedLocked();
            }
        }
    }

    public event EventHandler<USBDeviceInfo>? DeviceDisconnected
    {
        add
        {
            lock (_watcherLock)
            {
                if (_disposed) return;
                _deviceDisconnected += value;
                EnsureWatchersStartedLocked();
            }
        }
        remove
        {
            lock (_watcherLock)
            {
                _deviceDisconnected -= value;
                StopWatchersIfUnusedLocked();
            }
        }
    }

    public USBTestService()
    {
    }

    internal static bool ClassifyPnpWorking(uint errorCode, string? status)
    {
        if (errorCode != 0)
            return false;
        if (string.IsNullOrWhiteSpace(status))
            return true;
        return string.Equals(status.Trim(), "OK", StringComparison.OrdinalIgnoreCase);
    }

    private static uint ParseErrorCode(object? raw)
    {
        if (raw == null) return 0;
        try { return Convert.ToUInt32(raw, CultureInfo.InvariantCulture); }
        catch { return 0; }
    }

    public async Task<List<USBControllerInfo>> GetControllersAsync()
    {
        return await Task.Run(() => GetControllerDiagnosticsSync().Select(c => c.Controller).ToList());
    }

    private List<UsbControllerDiagnostic> GetControllerDiagnosticsSync()
    {
        var controllers = new List<UsbControllerDiagnostic>();

        try
        {
            foreach (var controller in NativeWmiClient.Query(
                "SELECT Name, Status, ConfigManagerErrorCode FROM Win32_USBController"))
            {
                var name = controller.GetValueOrDefault("Name")?.ToString() ?? "Unknown";
                var status = controller.GetValueOrDefault("Status")?.ToString() ?? "";
                var errorCode = ParseErrorCode(controller.GetValueOrDefault("ConfigManagerErrorCode"));
                var type = DetectUSBType(name);
                var portCount = EstimatePortCount(name);

                controllers.Add(new UsbControllerDiagnostic(
                    new USBControllerInfo(name, type, portCount),
                    errorCode,
                    status,
                    ClassifyPnpWorking(errorCode, status)));
            }

            // Also surface USB host controllers in PnP error state that may be absent from Win32_USBController
            foreach (var pnp in NativeWmiClient.Query(
                "SELECT Name, Status, ConfigManagerErrorCode FROM Win32_PnPEntity " +
                "WHERE PNPClass = 'USB' AND ConfigManagerErrorCode <> 0 AND " +
                "(Name LIKE '%Host Controller%' OR Name LIKE '%xHCI%' OR Name LIKE '%EHCI%' OR Name LIKE '%OHCI%')"))
            {
                var name = pnp.GetValueOrDefault("Name")?.ToString() ?? "Unknown USB Controller";
                if (controllers.Any(c => string.Equals(c.Controller.Name, name, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var status = pnp.GetValueOrDefault("Status")?.ToString() ?? "";
                var errorCode = ParseErrorCode(pnp.GetValueOrDefault("ConfigManagerErrorCode"));
                controllers.Add(new UsbControllerDiagnostic(
                    new USBControllerInfo(name, DetectUSBType(name), EstimatePortCount(name)),
                    errorCode,
                    status,
                    ClassifyPnpWorking(errorCode, status)));
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[USBTestService] GetControllers error: {ex.Message}");
        }

        return controllers;
    }

    public async Task<List<USBDeviceInfo>> GetConnectedDevicesAsync()
    {
        var diag = await GetUsbDiagnosticsAsync().ConfigureAwait(false);
        return diag.Devices.Select(d => d.Device).ToList();
    }

    public async Task<UsbDiagnosticsSnapshot> GetUsbDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var deviceDiagnostics = new List<UsbDeviceDiagnostic>();
            var controllerDiagnostics = GetControllerDiagnosticsSync();

            try
            {
                // Bulk snapshot of Win32_USBHub once (avoids N+1 WMI queries per USB device)
                var hubVersions = LoadUsbHubVersions();

                // Get USB devices
                var deviceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in NativeWmiClient.Query("SELECT Dependent FROM Win32_USBControllerDevice"))
                {
                    var dependent = item.GetValueOrDefault("Dependent")?.ToString() ?? "";
                    var match = System.Text.RegularExpressions.Regex.Match(dependent, @"DeviceID=""(.+?)""");
                    if (match.Success)
                    {
                        deviceIds.Add(match.Groups[1].Value.Replace("\\\\", "\\"));
                    }
                }

                // Projected columns + USB filter (full PnP scan is heavy on shop PCs)
                foreach (var device in NativeWmiClient.Query(
                    "SELECT DeviceID, Name, Manufacturer, Status, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE PNPClass = 'USB' OR DeviceID LIKE 'USB%'"))
                {
                    var deviceId = device.GetValueOrDefault("DeviceID")?.ToString() ?? "";
                    var status = device.GetValueOrDefault("Status")?.ToString() ?? "";
                    var errorCode = ParseErrorCode(device.GetValueOrDefault("ConfigManagerErrorCode"));
                    var isWorking = ClassifyPnpWorking(errorCode, status);

                    if (!deviceIds.Contains(deviceId) && isWorking)
                        continue;

                    var name = device.GetValueOrDefault("Name")?.ToString() ?? "Unknown Device";
                    var manufacturer = device.GetValueOrDefault("Manufacturer")?.ToString() ?? "Unknown";
                    var speed = DetectUSBSpeedWithHubs(deviceId, name, hubVersions);
                    var port = DetectPortName(deviceId);

                    // Skip hubs, root hubs, and host controllers (controllers tracked separately)
                    if (name.Contains("Hub", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Root", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Host Controller", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var info = new USBDeviceInfo(name, deviceId, port, speed, manufacturer);
                    deviceDiagnostics.Add(new UsbDeviceDiagnostic(info, errorCode, status, isWorking));
                }

                // Also get USB storage devices
                foreach (var disk in NativeWmiClient.Query(
                    "SELECT Model, DeviceID, Manufacturer, Status FROM Win32_DiskDrive WHERE InterfaceType = 'USB'"))
                {
                    var name = disk.GetValueOrDefault("Model")?.ToString() ?? "USB Storage";
                    var deviceId = disk.GetValueOrDefault("DeviceID")?.ToString() ?? "";
                    var manufacturer = disk.GetValueOrDefault("Manufacturer")?.ToString() ?? "Unknown";
                    var status = disk.GetValueOrDefault("Status")?.ToString() ?? "";
                    var isWorking = string.IsNullOrWhiteSpace(status) || string.Equals(status.Trim(), "OK", StringComparison.OrdinalIgnoreCase);

                    if (!deviceDiagnostics.Any(d => d.Device.Name == name))
                    {
                        var speed = DetectUSBSpeedWithHubs(deviceId, name, hubVersions);
                        var info = new USBDeviceInfo(name, deviceId, "USB", speed, manufacturer);
                        deviceDiagnostics.Add(new UsbDeviceDiagnostic(info, isWorking ? 0u : 31u, status, isWorking));
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[USBTestService] GetUsbDiagnostics error: {ex.Message}");
            }

            var snapshot = new UsbDiagnosticsSnapshot(deviceDiagnostics, controllerDiagnostics);
            LastDiagnostics = snapshot;
            return snapshot;
        }, cancellationToken);
    }

    private void EnsureWatchersStartedLocked()
    {
        if (_disposed || (_insertWatcher != null && _removeWatcher != null))
            return;
        if (_deviceConnected == null && _deviceDisconnected == null)
            return;

        SetupDeviceWatchersLocked();
    }

    private void StopWatchersIfUnusedLocked()
    {
        if (_deviceConnected == null && _deviceDisconnected == null)
        {
            DisposeWatchersLocked();
        }
    }

    private void SetupDeviceWatchersLocked()
    {
        try
        {
            if (_insertWatcher == null)
            {
                var insertQuery = new WqlEventQuery(
                    "SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_USBControllerDevice'");
                _insertWatcher = new ManagementEventWatcher(insertQuery);
                _insertWatcher.EventArrived += OnDeviceInserted;
                _insertWatcher.Start();
            }

            if (_removeWatcher == null)
            {
                var removeQuery = new WqlEventQuery(
                    "SELECT * FROM __InstanceDeletionEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_USBControllerDevice'");
                _removeWatcher = new ManagementEventWatcher(removeQuery);
                _removeWatcher.EventArrived += OnDeviceRemoved;
                _removeWatcher.Start();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[USBTestService] SetupDeviceWatchers error: {ex.Message}");
            DisposeWatchersLocked();
        }
    }

    private void DisposeWatchersLocked()
    {
        if (_insertWatcher != null)
        {
            try
            {
                _insertWatcher.EventArrived -= OnDeviceInserted;
                _insertWatcher.Stop();
            }
            catch { /* ignore */ }
            try { _insertWatcher.Dispose(); } catch { /* ignore */ }
            _insertWatcher = null;
        }

        if (_removeWatcher != null)
        {
            try
            {
                _removeWatcher.EventArrived -= OnDeviceRemoved;
                _removeWatcher.Stop();
            }
            catch { /* ignore */ }
            try { _removeWatcher.Dispose(); } catch { /* ignore */ }
            _removeWatcher = null;
        }
    }

    private void OnDeviceInserted(object sender, EventArrivedEventArgs e)
    {
        try
        {
            using var targetInstance = e.NewEvent["TargetInstance"] as ManagementBaseObject;
            var dependent = targetInstance?["Dependent"]?.ToString() ?? "";
            var match = System.Text.RegularExpressions.Regex.Match(dependent, @"DeviceID=""(.+?)""");
            
            if (match.Success)
            {
                var deviceId = match.Groups[1].Value.Replace("\\\\", "\\");
                var device = new USBDeviceInfo("New Device", deviceId, "USB", "Unknown", "Unknown");
                _deviceConnected?.Invoke(this, device);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[USBTestService] OnDeviceInserted error: {ex.Message}");
        }
    }

    private void OnDeviceRemoved(object sender, EventArrivedEventArgs e)
    {
        try
        {
            using var targetInstance = e.NewEvent["TargetInstance"] as ManagementBaseObject;
            var dependent = targetInstance?["Dependent"]?.ToString() ?? "";
            var match = System.Text.RegularExpressions.Regex.Match(dependent, @"DeviceID=""(.+?)""");
            
            if (match.Success)
            {
                var deviceId = match.Groups[1].Value.Replace("\\\\", "\\");
                var device = new USBDeviceInfo("Removed Device", deviceId, "USB", "Unknown", "Unknown");
                _deviceDisconnected?.Invoke(this, device);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[USBTestService] OnDeviceRemoved error: {ex.Message}");
        }
    }

    private static string DetectUSBType(string controllerName)
    {
        var name = controllerName.ToUpperInvariant();
        if (name.Contains("USB4") || name.Contains("THUNDERBOLT 4")) return "USB4/Thunderbolt 4";
        if (name.Contains("THUNDERBOLT 3")) return "Thunderbolt 3";
        if (name.Contains("USB 3.2") || name.Contains("USB3.2")) return "USB 3.2";
        if (name.Contains("USB 3.1") || name.Contains("USB3.1")) return "USB 3.1";
        if (name.Contains("USB 3.0") || name.Contains("USB3.0") || name.Contains("XHCI")) return "USB 3.0";
        if (name.Contains("USB 2.0") || name.Contains("USB2.0") || name.Contains("EHCI")) return "USB 2.0";
        if (name.Contains("USB 1.1") || name.Contains("UHCI") || name.Contains("OHCI")) return "USB 1.1";
        return "USB";
    }

    private static string DetectUSBSpeed(string deviceId, string name) =>
        DetectUSBSpeedWithHubs(deviceId, name, hubVersions: null);

    private static string DetectUSBSpeedWithHubs(
        string deviceId,
        string name,
        IReadOnlyDictionary<string, string>? hubVersions)
    {
        var combined = (deviceId + name).ToUpperInvariant();
        
        // === Layer 1: Try to get actual connection speed from USB hub snapshot ===
        try
        {
            var speed = hubVersions != null
                ? LookupHubSpeedFromSnapshot(deviceId, hubVersions)
                : GetActualUsbSpeedFromRegistry(deviceId);
            if (!string.IsNullOrEmpty(speed)) return speed;
        }
        catch { /* Registry lookup failed, fall back to name parsing */ }
        
        // === Layer 2: Name-based detection (fallback) ===
        if (combined.Contains("USB4") || combined.Contains("THUNDERBOLT")) 
            return "USB4 (40 Gbps)";
        
        // USB 3.2 Gen 2x2 = 20 Gbps
        if (combined.Contains("GEN 2X2") || combined.Contains("GEN2X2") || 
            combined.Contains("20G") || combined.Contains("20GBPS"))
            return "USB 3.2 Gen 2x2 (20 Gbps)";
        
        // USB 3.2 Gen 2 = 10 Gbps  
        if (combined.Contains("GEN 2") || combined.Contains("GEN2") ||
            combined.Contains("USB 3.1") || combined.Contains("USB3.1") ||
            combined.Contains("10G") || combined.Contains("10GBPS"))
            return "USB 3.2 Gen 2 (10 Gbps)";
        
        // USB 3.2 Gen 1 = 5 Gbps (formerly USB 3.0)
        if (combined.Contains("USB 3.2") || combined.Contains("USB3.2") ||
            combined.Contains("USB 3.0") || combined.Contains("USB3.0") || 
            combined.Contains("SUPERSPEED") ||
            combined.Contains("GEN 1") || combined.Contains("GEN1"))
            return "USB 3.2 Gen 1 (5 Gbps)";
            
        if (combined.Contains("USB 2.0") || combined.Contains("USB2.0")) 
            return "USB 2.0 (480 Mbps)";
        return "USB";
    }

    internal static Dictionary<string, string> LoadUsbHubVersions()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var hub in NativeWmiClient.Query("SELECT DeviceID, USBVersion FROM Win32_USBHub"))
            {
                var hubId = hub.GetValueOrDefault("DeviceID")?.ToString();
                var usbVersion = hub.GetValueOrDefault("USBVersion")?.ToString();
                if (!string.IsNullOrWhiteSpace(hubId) && !string.IsNullOrWhiteSpace(usbVersion))
                {
                    map[hubId] = usbVersion;
                }
            }
        }
        catch { /* WMI unavailable */ }
        return map;
    }

    internal static string? LookupHubSpeedFromSnapshot(
        string deviceId,
        IReadOnlyDictionary<string, string> hubVersions)
    {
        if (string.IsNullOrWhiteSpace(deviceId) ||
            !deviceId.Contains("USB\\", StringComparison.OrdinalIgnoreCase) ||
            hubVersions.Count == 0)
        {
            return null;
        }

        if (hubVersions.TryGetValue(deviceId, out var exactVersion))
        {
            var mapped = MapUsbVersionToSpeed(exactVersion);
            if (mapped != null) return mapped;
        }

        foreach (var kv in hubVersions)
        {
            if (kv.Key.Contains(deviceId, StringComparison.OrdinalIgnoreCase))
            {
                var mapped = MapUsbVersionToSpeed(kv.Value);
                if (mapped != null) return mapped;
            }
        }

        return null;
    }

    private static string? MapUsbVersionToSpeed(string? usbVersion) => usbVersion switch
    {
        "3.20" or "3.2" => "USB 3.2 (actual)",
        "3.10" or "3.1" => "USB 3.2 Gen 2 (10 Gbps, actual)",
        "3.00" or "3.0" => "USB 3.2 Gen 1 (5 Gbps, actual)",
        "2.10" or "2.1" => "USB 2.1 (480 Mbps, actual)",
        "2.00" or "2.0" => "USB 2.0 (480 Mbps, actual)",
        "1.10" or "1.1" => "USB 1.1 (12 Mbps, actual)",
        _ => null
    };

    /// <summary>
    /// Try to determine actual USB connection speed from registry.
    /// The USB stack writes ConnectionStatus and Speed for each connected device.
    /// </summary>
    private static string? GetActualUsbSpeedFromRegistry(string deviceId)
    {
        try
        {
            // Extract VID/PID from device ID (format: USB\VID_XXXX&PID_XXXX\...)
            if (!deviceId.Contains("USB\\", StringComparison.OrdinalIgnoreCase)) return null;
            
            // Check if device is connected via a USB 3.0 hub/root by checking parent controller
            foreach (var hub in NativeWmiClient.Query(
                $"SELECT USBVersion FROM Win32_USBHub WHERE DeviceID LIKE '%{EscapeWmiString(deviceId.Replace("\\", "\\\\"))}%'"))
            {
                var mapped = MapUsbVersionToSpeed(hub.GetValueOrDefault("USBVersion")?.ToString());
                if (!string.IsNullOrEmpty(mapped))
                    return mapped;
            }
        }
        catch { /* Registry/WMI not available for this device */ }
        return null;
    }
    
    private static string EscapeWmiString(string input) => input.Replace("'", "\\'");

    private static string DetectPortName(string deviceId)
    {
        var match = System.Text.RegularExpressions.Regex.Match(deviceId, @"Port_#(\d+)");
        if (match.Success)
        {
            return $"Port {match.Groups[1].Value}";
        }
        return "USB";
    }

    private static int EstimatePortCount(string controllerName)
    {
        // Most USB controllers have 2-4 ports
        if (controllerName.Contains("Hub")) return 4;
        return 2;
    }

    public void Dispose()
    {
        lock (_watcherLock)
        {
            if (_disposed) return;
            _disposed = true;
            _deviceConnected = null;
            _deviceDisconnected = null;
            DisposeWatchersLocked();
        }
        GC.SuppressFinalize(this);
    }
}
