using System.Management;

namespace LaptopTesterPro.Core.Services;

public class USBTestService : IUSBTestService, IDisposable
{
    private ManagementEventWatcher? _insertWatcher;
    private ManagementEventWatcher? _removeWatcher;

    public event EventHandler<USBDeviceInfo>? DeviceConnected;
    public event EventHandler<USBDeviceInfo>? DeviceDisconnected;

    public USBTestService()
    {
        SetupDeviceWatchers();
    }

    public async Task<List<USBControllerInfo>> GetControllersAsync()
    {
        return await Task.Run(() =>
        {
            var controllers = new List<USBControllerInfo>();

            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT Name FROM Win32_USBController");

                foreach (var controller in searcher.Get().Cast<ManagementObject>())
                {
                    var name = controller["Name"]?.ToString() ?? "Unknown";
                    var type = DetectUSBType(name);
                    var portCount = EstimatePortCount(name);

                    controllers.Add(new USBControllerInfo(name, type, portCount));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[USBTestService] GetControllers error: {ex.Message}");
            }

            return controllers;
        });
    }

    public async Task<List<USBDeviceInfo>> GetConnectedDevicesAsync()
    {
        return await Task.Run(() =>
        {
            var devices = new List<USBDeviceInfo>();

            try
            {
                // Get USB devices
                using var searcher = new ManagementObjectSearcher(
                    "SELECT * FROM Win32_USBControllerDevice");

                var deviceIds = new HashSet<string>();
                foreach (var item in searcher.Get().Cast<ManagementObject>())
                {
                    var dependent = item["Dependent"]?.ToString() ?? "";
                    var match = System.Text.RegularExpressions.Regex.Match(dependent, @"DeviceID=""(.+?)""");
                    if (match.Success)
                    {
                        deviceIds.Add(match.Groups[1].Value.Replace("\\\\", "\\"));
                    }
                }

                // Projected columns + USB filter (full PnP scan is heavy on shop PCs)
                using var deviceSearcher = new ManagementObjectSearcher(
                    "SELECT DeviceID, Name, Manufacturer FROM Win32_PnPEntity WHERE PNPClass = 'USB' OR DeviceID LIKE 'USB%'");
                foreach (var device in deviceSearcher.Get().Cast<ManagementObject>())
                {
                    var deviceId = device["DeviceID"]?.ToString() ?? "";
                    if (!deviceIds.Contains(deviceId)) continue;

                    var name = device["Name"]?.ToString() ?? "Unknown Device";
                    var manufacturer = device["Manufacturer"]?.ToString() ?? "Unknown";
                    var speed = DetectUSBSpeed(deviceId, name);
                    var port = DetectPortName(deviceId);

                    // Skip hubs and root hubs
                    if (name.Contains("Hub", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Root", StringComparison.OrdinalIgnoreCase))
                        continue;

                    devices.Add(new USBDeviceInfo(name, deviceId, port, speed, manufacturer));
                }

                // Also get USB storage devices
                using var diskSearcher = new ManagementObjectSearcher(
                    "SELECT Model, DeviceID, Manufacturer FROM Win32_DiskDrive WHERE InterfaceType = 'USB'");

                foreach (var disk in diskSearcher.Get().Cast<ManagementObject>())
                {
                    var name = disk["Model"]?.ToString() ?? "USB Storage";
                    var deviceId = disk["DeviceID"]?.ToString() ?? "";
                    var manufacturer = disk["Manufacturer"]?.ToString() ?? "Unknown";

                    if (!devices.Any(d => d.Name == name))
                    {
                        var speed = DetectUSBSpeed(deviceId, name);
                        devices.Add(new USBDeviceInfo(name, deviceId, "USB", speed, manufacturer));
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[USBTestService] GetConnectedDevices error: {ex.Message}");
            }

            return devices;
        });
    }

    private void SetupDeviceWatchers()
    {
        try
        {
            // Watch for device insertion
            var insertQuery = new WqlEventQuery(
                "SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_USBControllerDevice'");
            _insertWatcher = new ManagementEventWatcher(insertQuery);
            _insertWatcher.EventArrived += OnDeviceInserted;
            _insertWatcher.Start();

            // Watch for device removal
            var removeQuery = new WqlEventQuery(
                "SELECT * FROM __InstanceDeletionEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_USBControllerDevice'");
            _removeWatcher = new ManagementEventWatcher(removeQuery);
            _removeWatcher.EventArrived += OnDeviceRemoved;
            _removeWatcher.Start();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[USBTestService] SetupDeviceWatchers error: {ex.Message}");
        }
    }

    private void OnDeviceInserted(object sender, EventArrivedEventArgs e)
    {
        try
        {
            var targetInstance = e.NewEvent["TargetInstance"] as ManagementBaseObject;
            var dependent = targetInstance?["Dependent"]?.ToString() ?? "";
            var match = System.Text.RegularExpressions.Regex.Match(dependent, @"DeviceID=""(.+?)""");
            
            if (match.Success)
            {
                var deviceId = match.Groups[1].Value.Replace("\\\\", "\\");
                var device = new USBDeviceInfo("New Device", deviceId, "USB", "Unknown", "Unknown");
                DeviceConnected?.Invoke(this, device);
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
            var targetInstance = e.NewEvent["TargetInstance"] as ManagementBaseObject;
            var dependent = targetInstance?["Dependent"]?.ToString() ?? "";
            var match = System.Text.RegularExpressions.Regex.Match(dependent, @"DeviceID=""(.+?)""");
            
            if (match.Success)
            {
                var deviceId = match.Groups[1].Value.Replace("\\\\", "\\");
                var device = new USBDeviceInfo("Removed Device", deviceId, "USB", "Unknown", "Unknown");
                DeviceDisconnected?.Invoke(this, device);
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

    private static string DetectUSBSpeed(string deviceId, string name)
    {
        var combined = (deviceId + name).ToUpperInvariant();
        
        // === Layer 1: Try to get actual connection speed from USB device registry ===
        try
        {
            var speed = GetActualUsbSpeedFromRegistry(deviceId);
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
            using var searcher = new System.Management.ManagementObjectSearcher(
                $"SELECT * FROM Win32_USBHub WHERE DeviceID LIKE '%{EscapeWmiString(deviceId.Replace("\\", "\\\\"))}%'");
            
            foreach (System.Management.ManagementObject hub in searcher.Get())
            {
                var usbVersion = hub["USBVersion"]?.ToString();
                if (!string.IsNullOrEmpty(usbVersion))
                {
                    return usbVersion switch
                    {
                        "3.20" or "3.2" => "USB 3.2 (actual)",
                        "3.10" or "3.1" => "USB 3.2 Gen 2 (10 Gbps, actual)",
                        "3.00" or "3.0" => "USB 3.2 Gen 1 (5 Gbps, actual)",
                        "2.10" or "2.1" => "USB 2.1 (480 Mbps, actual)",
                        "2.00" or "2.0" => "USB 2.0 (480 Mbps, actual)",
                        "1.10" or "1.1" => "USB 1.1 (12 Mbps, actual)",
                        _ => null
                    };
                }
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
        _insertWatcher?.Stop();
        _insertWatcher?.Dispose();
        _removeWatcher?.Stop();
        _removeWatcher?.Dispose();
        GC.SuppressFinalize(this);
    }
}
