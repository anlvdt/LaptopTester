using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LaptopTesterPro.Core.Services;

public class BluetoothTestService : IBluetoothTestService
{
    private readonly ILocalizationService _localization;

    // === Bluetooth Win32 API P/Invoke ===
    [DllImport("BluetoothApis.dll", SetLastError = true)]
    private static extern IntPtr BluetoothFindFirstRadio(ref BLUETOOTH_FIND_RADIO_PARAMS pbtfrp, out IntPtr phRadio);

    [DllImport("BluetoothApis.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BluetoothFindRadioClose(IntPtr hFind);

    [DllImport("BluetoothApis.dll", SetLastError = true)]
    private static extern int BluetoothGetRadioInfo(IntPtr hRadio, ref BLUETOOTH_RADIO_INFO pRadioInfo);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential)]
    private struct BLUETOOTH_FIND_RADIO_PARAMS
    {
        public int dwSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BLUETOOTH_RADIO_INFO
    {
        public int dwSize;
        public long address; // BLUETOOTH_ADDRESS (6 bytes stored as 8)
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string szName;
        public uint ulClassofDevice;
        public ushort lmpSubversion;
        public ushort manufacturer;
    }

    public BluetoothTestService(ILocalizationService localization)
    {
        _localization = localization;
    }
    public async Task<BluetoothAdapterInfo> GetAdapterInfoAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                // === Layer 1: BluetoothFindFirstRadio (direct Win32 BT API) ===
                try
                {
                    var btParams = new BLUETOOTH_FIND_RADIO_PARAMS { dwSize = Marshal.SizeOf<BLUETOOTH_FIND_RADIO_PARAMS>() };
                    var findHandle = BluetoothFindFirstRadio(ref btParams, out var radioHandle);
                    
                    if (findHandle != IntPtr.Zero && radioHandle != IntPtr.Zero)
                    {
                        try
                        {
                            var radioInfo = new BLUETOOTH_RADIO_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_RADIO_INFO>() };
                            if (BluetoothGetRadioInfo(radioHandle, ref radioInfo) == 0)
                            {
                                var name = !string.IsNullOrEmpty(radioInfo.szName) 
                                    ? radioInfo.szName 
                                    : "Bluetooth Radio";
                                var mac = FormatBluetoothAddress(radioInfo.address);
                                var version = DetectBluetoothVersion(name);
                                var (supportsLe, leNote) = GetLeAudioInfo(version);
                                return new BluetoothAdapterInfo(name, version, mac, true, supportsLe, leNote);
                            }
                        }
                        finally
                        {
                            CloseHandle(radioHandle);
                            BluetoothFindRadioClose(findHandle);
                        }
                    }
                }
                catch { /* BluetoothAPIs not available, try WMI */ }

                // === Layer 2: WMI PNPClass === 
                using var searcher = new ManagementObjectSearcher(
                    "SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth'");

                foreach (var device in searcher.Get().Cast<ManagementObject>())
                {
                    var name = device["Name"]?.ToString() ?? "Unknown";
                    var deviceId = device["DeviceID"]?.ToString() ?? "";
                    
                    // Skip child devices — only want the adapter itself
                    if (deviceId.StartsWith("BTHENUM", StringComparison.OrdinalIgnoreCase)) continue;
                    
                    var mac = ExtractMacFromDeviceId(deviceId);
                    var version = DetectBluetoothVersion(name);
                    var enabled = device["Status"]?.ToString() == "OK";

                    var (supportsLe, leNote) = GetLeAudioInfo(version);
                    return new BluetoothAdapterInfo(name, version, mac, enabled, supportsLe, leNote);
                }

                // === Layer 3: USB VID fallback ===
                using var fallbackSearcher = new ManagementObjectSearcher(
                    "SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB\\\\VID_%' AND (Name LIKE '%Bluetooth%' OR Name LIKE '%BT%')");

                foreach (var device in fallbackSearcher.Get().Cast<ManagementObject>())
                {
                    var name = device["Name"]?.ToString() ?? "Unknown";
                    var deviceId = device["DeviceID"]?.ToString() ?? "";
                    var mac = ExtractMacFromDeviceId(deviceId);
                    var version = DetectBluetoothVersion(name);
                    var enabled = device["Status"]?.ToString() == "OK";

                    var (supportsLe3, leNote3) = GetLeAudioInfo(version);
                    return new BluetoothAdapterInfo(name, version, mac, enabled, supportsLe3, leNote3);
                }

                // === Layer 4: Registry ===
                using var key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices");
                
                if (key != null)
                {
                    return new BluetoothAdapterInfo("Bluetooth Adapter", "Unknown", "N/A", true);
                }

                return new BluetoothAdapterInfo("Not Found", "N/A", "N/A", false);
            }
            catch
            {
                return new BluetoothAdapterInfo("Unknown", "N/A", "N/A", false);
            }
        });
    }

    private static string FormatBluetoothAddress(long address)
    {
        var bytes = BitConverter.GetBytes(address);
        return string.Join(":", bytes.Take(6).Reverse().Select(b => b.ToString("X2")));
    }

    public async Task<List<BluetoothDeviceInfo>> GetPairedDevicesAsync()
    {
        return await Task.Run(() =>
        {
            var devices = new List<BluetoothDeviceInfo>();

            try
            {
                // Query paired Bluetooth devices
                using var searcher = new ManagementObjectSearcher(
                    "SELECT * FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth' AND Status = 'OK'");

                foreach (var device in searcher.Get().Cast<ManagementObject>())
                {
                    var name = device["Name"]?.ToString() ?? "Unknown";
                    var deviceId = device["DeviceID"]?.ToString() ?? "";

                    // Skip the adapter itself
                    if (name.Contains("Radio", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Adapter", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Controller", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var mac = ExtractMacFromDeviceId(deviceId);
                    var type = DetectDeviceType(name);
                    var isConnected = device["Status"]?.ToString() == "OK";

                    devices.Add(new BluetoothDeviceInfo(name, mac, type, true, isConnected, -50));
                }

                // Also check registry for paired devices
                using var key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices");

                if (key != null)
                {
                    foreach (var subKeyName in key.GetSubKeyNames())
                    {
                        using var subKey = key.OpenSubKey(subKeyName);
                        if (subKey == null) continue;

                        var name = subKey.GetValue("Name") as byte[];
                        if (name != null)
                        {
                            var deviceName = System.Text.Encoding.UTF8.GetString(name).TrimEnd('\0');
                            if (!devices.Any(d => d.Name == deviceName))
                            {
                                var type = DetectDeviceType(deviceName);
                                devices.Add(new BluetoothDeviceInfo(deviceName, subKeyName, type, true, false, -70));
                            }
                        }
                    }
                }
            }
            catch {
                    // Intentionally empty - exception swallowed
                }

            return devices;
        });
    }

    public async Task<List<BluetoothDeviceInfo>> ScanNearbyDevicesAsync(int timeoutSeconds = 10, CancellationToken ct = default)
    {
        // Note: Full Bluetooth discovery requires Windows.Devices.Bluetooth API
        // This is a simplified version using WMI
        var devices = new List<BluetoothDeviceInfo>();

        await Task.Run(async () =>
        {
            try
            {
                // Simulate scanning delay
                await Task.Delay(timeoutSeconds * 100, ct);

                using var searcher = new ManagementObjectSearcher(
                    "SELECT * FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth'");

                foreach (var device in searcher.Get().Cast<ManagementObject>())
                {
                    if (ct.IsCancellationRequested) break;

                    var name = device["Name"]?.ToString() ?? "Unknown";
                    var deviceId = device["DeviceID"]?.ToString() ?? "";

                    // Skip adapters
                    if (name.Contains("Radio", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Adapter", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var mac = ExtractMacFromDeviceId(deviceId);
                    var type = DetectDeviceType(name);

                    devices.Add(new BluetoothDeviceInfo(name, mac, type, false, false, -65));
                }
            }
            catch {
                    // Intentionally empty - exception swallowed
                }
        }, ct);

        return devices;
    }

    public async Task<bool> IsBluetoothEnabledAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT Status FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth'");

                foreach (var device in searcher.Get().Cast<ManagementObject>())
                {
                    if (device["Status"]?.ToString() == "OK")
                        return true;
                }

                // Also check registry
                using var key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices");
                return key != null;
            }
            catch
            {
                return false;
            }
        });
    }

    private static string ExtractMacFromDeviceId(string deviceId)
    {
        // Device ID format: BTHENUM\{...}_VID&..._PID&...\{MAC}
        var parts = deviceId.Split('\\', '_');
        foreach (var part in parts)
        {
            if (part.Length == 12 && part.All(c => char.IsLetterOrDigit(c)))
            {
                return string.Join(":", Enumerable.Range(0, 6).Select(i => part.Substring(i * 2, 2)));
            }
        }
        return "N/A";
    }

    private static string DetectBluetoothVersion(string adapterName)
    {
        // First try: Get LMP version from registry (most reliable)
        try
        {
            using var radioKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters");
            if (radioKey != null)
            {
                // Check for HCI version (more accurate for modern adapters)
                var hciVersion = radioKey.GetValue("HCI Version");
                if (hciVersion != null)
                {
                    var version = Convert.ToInt32(hciVersion);
                    return version switch
                    {
                        >= 12 => "5.3", // BT 5.3+ (Core Spec 5.3)
                        11 => "5.2",    // BT 5.2
                        10 => "5.1",    // BT 5.1
                        9 => "5.0",     // BT 5.0
                        8 => "4.2",     // BT 4.2
                        7 => "4.1",     // BT 4.1
                        6 => "4.0",     // BT 4.0
                        5 => "3.0",     // BT 3.0+HS
                        4 => "2.1",     // BT 2.1+EDR
                        _ => "Unknown"
                    };
                }
            }
            
            // Fallback: Check LMP Version in Bluetooth radio properties
            using var btRadio = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Enum\USB");
            if (btRadio != null)
            {
                foreach (var subKeyName in btRadio.GetSubKeyNames())
                {
                    if (subKeyName.Contains("VID") && subKeyName.Contains("PID"))
                    {
                        using var deviceKey = btRadio.OpenSubKey(subKeyName);
                        if (deviceKey != null)
                        {
                            foreach (var instanceName in deviceKey.GetSubKeyNames())
                            {
                                using var instanceKey = deviceKey.OpenSubKey($"{instanceName}\\Device Parameters");
                                if (instanceKey != null)
                                {
                                    var lmpVersion = instanceKey.GetValue("LMPVersion");
                                    if (lmpVersion != null)
                                    {
                                        var lmp = Convert.ToInt32(lmpVersion);
                                        return lmp switch
                                        {
                                            >= 12 => "5.3",
                                            11 => "5.2",
                                            10 => "5.1",
                                            9 => "5.0",
                                            8 => "4.2",
                                            7 => "4.1",
                                            6 => "4.0",
                                            _ => "Unknown"
                                        };
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        catch {
                    // Intentionally empty - exception swallowed
                }
        
        // Fallback: Parse from adapter name (least reliable)
        if (adapterName.Contains("5.3")) return "5.3";
        if (adapterName.Contains("5.2")) return "5.2";
        if (adapterName.Contains("5.1")) return "5.1";
        if (adapterName.Contains("5.0")) return "5.0";
        if (adapterName.Contains("4.2")) return "4.2";
        if (adapterName.Contains("4.1")) return "4.1";
        if (adapterName.Contains("4.0")) return "4.0";
        
        // Modern Intel/Realtek adapters typically support BT 5.x
        var nameUpper = adapterName.ToUpperInvariant();
        if (nameUpper.Contains("INTEL") || nameUpper.Contains("AX2") || nameUpper.Contains("BE2"))
            return "5.2+"; // Intel AX/BE series typically BT 5.2+
        if (nameUpper.Contains("REALTEK"))
            return "5.0+"; // Realtek typically BT 5.0+
        
        return "Unknown";
    }
    
    /// <summary>
    /// Determine LE Audio support from Bluetooth version.
    /// BT 5.2+ introduced LE Audio with LC3 codec — required for modern wireless earbuds.
    /// </summary>
    private static (bool SupportsLeAudio, string? Note) GetLeAudioInfo(string version)
    {
        // Parse version number
        if (double.TryParse(version.Replace("+", ""), System.Globalization.NumberStyles.Any, 
            System.Globalization.CultureInfo.InvariantCulture, out var ver))
        {
            if (ver >= 5.2)
                return (true, "✅ Supports LE Audio (LC3 codec) — compatible with modern wireless earbuds");
            if (ver >= 5.0)
                return (false, "ℹ️ BT 5.0/5.1 — no LE Audio, but supports BLE extended features");
            if (ver >= 4.0)
                return (false, "ℹ️ BT 4.x — BLE supported, but no LE Audio (needs BT 5.2+)");
            return (false, "⚠️ BT <4.0 — no BLE support, very outdated");
        }
        return (false, null);
    }

    private string DetectDeviceType(string deviceName)
    {
        var name = deviceName.ToLowerInvariant();
        if (name.Contains("airpod") || name.Contains("headphone") || name.Contains("earphone") || 
            name.Contains("buds") || name.Contains("headset"))
            return _localization.Get("bluetooth.headphone");
        if (name.Contains("mouse"))
            return _localization.Get("bluetooth.mouse");
        if (name.Contains("keyboard"))
            return _localization.Get("bluetooth.keyboard");
        if (name.Contains("speaker") || name.Contains("soundbar"))
            return _localization.Get("bluetooth.speaker");
        if (name.Contains("phone") || name.Contains("iphone") || name.Contains("samsung") || name.Contains("xiaomi"))
            return _localization.Get("bluetooth.phone");
        if (name.Contains("watch") || name.Contains("band") || name.Contains("fit"))
            return _localization.Get("bluetooth.watch");
        if (name.Contains("controller") || name.Contains("gamepad") || name.Contains("xbox") || name.Contains("playstation"))
            return _localization.Get("bluetooth.controller");
        // New device types
        if (name.Contains("pen") || name.Contains("stylus") || name.Contains("pencil"))
            return _localization.Get("bluetooth.pen");
        if (name.Contains("car") || name.Contains("vehicle") || name.Contains("auto") || name.Contains("carplay"))
            return _localization.Get("bluetooth.car");
        if (name.Contains("printer"))
            return _localization.Get("bluetooth.printer");
        return _localization.Get("common.unknown");
    }
}
