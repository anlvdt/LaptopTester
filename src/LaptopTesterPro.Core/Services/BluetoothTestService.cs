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

    // === CfgMgr32 P/Invoke for DEVPKEY_Bluetooth_RadioLmpVersion / RadioHciVersion ===
    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    // {A92F26CA-EDA7-4B1D-9DB2-27B68AA5A2EB} pid 4 = DEVPKEY_Bluetooth_RadioLmpVersion, pid 6 = RadioHciVersion
    private static readonly Guid BluetoothRadioPropGuid = new("A92F26CA-EDA7-4B1D-9DB2-27B68AA5A2EB");

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNodeW(out uint pdnDevInst, string pDeviceID, uint ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_DevNode_PropertyW(
        uint dnDevInst,
        ref DEVPROPKEY propertyKey,
        out uint propertyType,
        byte[]? propertyBuffer,
        ref uint propertyBufferSize,
        uint ulFlags);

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
                // First try to get the actual physical PnP Bluetooth controller (gives real adapter name + DeviceID for LMP query)
                string? pnpName = null;
                string? pnpDeviceId = null;
                bool pnpEnabled = false;

                try
                {
                    using var searcher = new ManagementObjectSearcher(
                        "SELECT Name, DeviceID, Status, Service FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth'");
                    using var results = searcher.Get();

                    foreach (ManagementObject device in results)
                    {
                        using (device)
                        {
                            var name = device["Name"]?.ToString() ?? "";
                            var deviceId = device["DeviceID"]?.ToString() ?? "";
                            var service = device["Service"]?.ToString() ?? "";
                            var status = device["Status"]?.ToString() ?? "";

                            if (string.IsNullOrWhiteSpace(name)) continue;

                            // Skip child devices and Windows protocol enumerators — keep the actual hardware radio/controller
                            if (IsBluetoothProtocolEnumeratorOrChild(name, deviceId)) continue;

                            bool isHardwareBus = deviceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
                                                 deviceId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) ||
                                                 deviceId.StartsWith("ACPI\\", StringComparison.OrdinalIgnoreCase) ||
                                                 service.Equals("BTHUSB", StringComparison.OrdinalIgnoreCase);

                            if (isHardwareBus || pnpName == null)
                            {
                                pnpName = name;
                                pnpDeviceId = deviceId;
                                pnpEnabled = status.Equals("OK", StringComparison.OrdinalIgnoreCase);
                                if (isHardwareBus) break;
                            }
                        }
                    }
                }
                catch { /* WMI unavailable */ }

                // === Layer 1: BluetoothFindFirstRadio (direct Win32 BT API for MAC + live enabled check) ===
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
                                // Prefer PnP hardware adapter name (e.g. "Intel(R) Wireless Bluetooth(R)")
                                // because radioInfo.szName is typically the Windows PC hostname.
                                var name = !string.IsNullOrWhiteSpace(pnpName)
                                    ? pnpName
                                    : (!string.IsNullOrEmpty(radioInfo.szName) ? radioInfo.szName : "Bluetooth Radio");
                                var mac = FormatBluetoothAddress(radioInfo.address);
                                var version = DetectBluetoothVersion(name, pnpDeviceId);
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
                catch { /* BluetoothAPIs not available, fall through to PnP result */ }

                // === Layer 2: WMI PNPClass result ===
                if (!string.IsNullOrWhiteSpace(pnpName))
                {
                    var mac = ExtractMacFromDeviceId(pnpDeviceId ?? "");
                    var version = DetectBluetoothVersion(pnpName, pnpDeviceId);
                    var (supportsLe, leNote) = GetLeAudioInfo(version);
                    return new BluetoothAdapterInfo(pnpName, version, mac, pnpEnabled, supportsLe, leNote);
                }

                // === Layer 3: USB VID fallback ===
                using var fallbackSearcher = new ManagementObjectSearcher(
                    "SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB\\\\VID_%' AND (Name LIKE '%Bluetooth%' OR Name LIKE '%BT%')");
                using var fallbackResults = fallbackSearcher.Get();

                foreach (ManagementObject device in fallbackResults)
                {
                    using (device)
                    {
                        var name = device["Name"]?.ToString() ?? "Unknown";
                        var deviceId = device["DeviceID"]?.ToString() ?? "";
                        var mac = ExtractMacFromDeviceId(deviceId);
                        var version = DetectBluetoothVersion(name, deviceId);
                        var enabled = device["Status"]?.ToString() == "OK";

                        var (supportsLe3, leNote3) = GetLeAudioInfo(version);
                        return new BluetoothAdapterInfo(name, version, mac, enabled, supportsLe3, leNote3);
                    }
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
                    "SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth' AND Status = 'OK'");
                using var results = searcher.Get();

                foreach (ManagementObject device in results)
                {
                    using (device)
                    {
                        var name = device["Name"]?.ToString() ?? "Unknown";
                        var deviceId = device["DeviceID"]?.ToString() ?? "";

                        // Skip adapters, radios, and Windows Bluetooth PnP enumerators/protocol drivers
                        if (IsSystemBluetoothComponent(name, deviceId))
                            continue;

                        var mac = ExtractMacFromDeviceId(deviceId);
                        var type = DetectDeviceType(name);
                        var isConnected = device["Status"]?.ToString() == "OK";

                        devices.Add(new BluetoothDeviceInfo(name, mac, type, true, isConnected, -50));
                    }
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
                    "SELECT Name, DeviceID FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth'");
                using var results = searcher.Get();

                foreach (ManagementObject device in results)
                {
                    using (device)
                    {
                        if (ct.IsCancellationRequested) break;

                        var name = device["Name"]?.ToString() ?? "Unknown";
                        var deviceId = device["DeviceID"]?.ToString() ?? "";

                        // Skip adapters, radios, and Windows Bluetooth PnP enumerators/protocol drivers
                        if (IsSystemBluetoothComponent(name, deviceId))
                            continue;

                        var mac = ExtractMacFromDeviceId(deviceId);
                        var type = DetectDeviceType(name);

                        devices.Add(new BluetoothDeviceInfo(name, mac, type, false, false, -65));
                    }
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
                using var results = searcher.Get();

                foreach (ManagementObject device in results)
                {
                    using (device)
                    {
                        if (device["Status"]?.ToString() == "OK")
                            return true;
                    }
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

    private static bool IsBluetoothProtocolEnumeratorOrChild(string name, string deviceId)
    {
        if (deviceId.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
            deviceId.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) ||
            deviceId.StartsWith("BTHLEDEVICE\\", StringComparison.OrdinalIgnoreCase) ||
            deviceId.StartsWith("BTH\\MS_", StringComparison.OrdinalIgnoreCase) ||
            deviceId.StartsWith("SWD\\RADIO\\", StringComparison.OrdinalIgnoreCase))
            return true;

        return name.Contains("Enumerator", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("RFCOMM", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Personal Area Network", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns true if a Win32_PnPEntity entry is a local Bluetooth host controller,
    /// radio interface, or Windows protocol enumerator — NOT a paired remote device.
    /// </summary>
    internal static bool IsSystemBluetoothComponent(string? name, string? deviceId)
    {
        var n = (name ?? "").Trim();
        var id = (deviceId ?? "").Trim();

        if (string.IsNullOrEmpty(n))
            return true;

        // DeviceID prefixes that are host controllers or Windows system Bluetooth stack components
        if (id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("ACPI\\", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("SWD\\RADIO\\", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("BTH\\MS_", StringComparison.OrdinalIgnoreCase))
            return true;

        // Well-known Windows Bluetooth enumerator & adapter names
        if (n.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Enumerator", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("RFCOMM Protocol", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Personal Area Network", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Wireless Bluetooth", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Generic Bluetooth", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Radio", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Adapter", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Controller", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Bluetooth Device (", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    internal static string MapLmpVersion(int lmpVersion) => lmpVersion switch
    {
        >= 14 => "6.0",
        13 => "5.4",
        12 => "5.3",
        11 => "5.2",
        10 => "5.1",
        9 => "5.0",
        8 => "4.2",
        7 => "4.1",
        6 => "4.0",
        5 => "3.0",
        4 => "2.1",
        _ => "Unknown"
    };

    internal static string? DetectVersionFromHardwareId(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return null;

        var id = deviceId.ToUpperInvariant();
        if (id.Contains("VID_8087"))
        {
            if (id.Contains("PID_0036")) return "5.4"; // Intel BE200
            if (id.Contains("PID_0033") || id.Contains("PID_0032")) return "5.3"; // Intel AX211 / AX210
            if (id.Contains("PID_0029") || id.Contains("PID_0026")) return "5.2"; // Intel AX200 / AX201
            if (id.Contains("PID_0025") || id.Contains("PID_0AAA")) return "5.1"; // Intel 9260 / 9560
            if (id.Contains("PID_0A2B") || id.Contains("PID_0A2A")) return "4.2"; // Intel 8260 / 8265 / 7265
            if (id.Contains("PID_07DC")) return "4.0"; // Intel 7260
        }
        return null;
    }

    private static int? TryReadLmpVersionFromDevNode(string? deviceId)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(deviceId))
            return null;

        try
        {
            if (CM_Locate_DevNodeW(out uint devInst, deviceId, 0) != 0)
                return null;

            // pid 4 = DEVPKEY_Bluetooth_RadioLmpVersion, pid 6 = DEVPKEY_Bluetooth_RadioHciVersion
            foreach (uint pid in new uint[] { 4, 6 })
            {
                var propKey = new DEVPROPKEY { fmtid = BluetoothRadioPropGuid, pid = pid };
                var buffer = new byte[8];
                uint size = (uint)buffer.Length;
                if (CM_Get_DevNode_PropertyW(devInst, ref propKey, out uint propType, buffer, ref size, 0) == 0 && size > 0)
                {
                    int val = propType switch
                    {
                        3 => buffer[0],                         // DEVPROP_TYPE_BYTE
                        5 when size >= 2 => BitConverter.ToUInt16(buffer, 0), // DEVPROP_TYPE_UINT16
                        7 when size >= 4 => (int)BitConverter.ToUInt32(buffer, 0), // DEVPROP_TYPE_UINT32
                        _ => buffer[0]
                    };
                    if (val >= 4 && val <= 20)
                        return val;
                }
            }
        }
        catch { /* CfgMgr32 unavailable */ }

        return null;
    }

    internal static string DetectBluetoothVersion(string adapterName, string? deviceId = null)
    {
        // 1. Authoritative: DEVPKEY_Bluetooth_RadioLmpVersion / RadioHciVersion via CfgMgr32
        var devNodeLmp = TryReadLmpVersionFromDevNode(deviceId);
        if (devNodeLmp.HasValue)
        {
            var mapped = MapLmpVersion(devNodeLmp.Value);
            if (mapped != "Unknown")
                return mapped;
        }

        // 2. Known USB VID/PID hardware mapping (e.g. Intel 8260 VID_8087&PID_0A2B = BT 4.2)
        var hwVer = DetectVersionFromHardwareId(deviceId);
        if (!string.IsNullOrEmpty(hwVer))
            return hwVer;

        // 3. Registry fallback (BTHPORT HCI Version / USB Device Parameters LMPVersion)
        try
        {
            using var radioKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters");
            if (radioKey != null)
            {
                var hciVersion = radioKey.GetValue("HCI Version");
                if (hciVersion != null)
                {
                    var mapped = MapLmpVersion(Convert.ToInt32(hciVersion));
                    if (mapped != "Unknown") return mapped;
                }
            }
            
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
                                        var mapped = MapLmpVersion(Convert.ToInt32(lmpVersion));
                                        if (mapped != "Unknown") return mapped;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        catch { /* Registry unavailable */ }
        
        // 4. Parse explicit version from adapter name
        if (adapterName.Contains("5.4")) return "5.4";
        if (adapterName.Contains("5.3")) return "5.3";
        if (adapterName.Contains("5.2")) return "5.2";
        if (adapterName.Contains("5.1")) return "5.1";
        if (adapterName.Contains("5.0")) return "5.0";
        if (adapterName.Contains("4.2")) return "4.2";
        if (adapterName.Contains("4.1")) return "4.1";
        if (adapterName.Contains("4.0")) return "4.0";
        
        // Only infer 5.2+ for explicitly modern AX/BE chipsets — NEVER assume generic "Intel" is BT 5.x
        var nameUpper = adapterName.ToUpperInvariant();
        if (nameUpper.Contains("BE200") || nameUpper.Contains("BE202"))
            return "5.4";
        if (nameUpper.Contains("AX210") || nameUpper.Contains("AX211"))
            return "5.3";
        if (nameUpper.Contains("AX200") || nameUpper.Contains("AX201"))
            return "5.2";
        
        return "Unknown";
    }

    public static bool IsIntegratedComboCard(string? wifiName, string? btName)
    {
        var w = (wifiName ?? "").ToLowerInvariant();
        var b = (btName ?? "").ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(w) || string.IsNullOrWhiteSpace(b))
            return false;

        var manufacturers = new[] { "intel", "realtek", "qualcomm", "atheros", "mediatek", "broadcom", "killer" };
        foreach (var mfr in manufacturers)
        {
            if (w.Contains(mfr) && b.Contains(mfr))
                return true;
        }

        // Known Intel/Realtek combo Wi-Fi cards paired with generic Windows Bluetooth radio name
        var knownComboWifi = new[] { "ac 8260", "ac 8265", "ac 9260", "ac 9560", "ac 7265", "ac 7260", "ax200", "ax201", "ax210", "ax211", "be200", "rtl8822", "rtl8852", "mt7921", "mt7922" };
        if (knownComboWifi.Any(k => w.Contains(k)) && (b.Contains("bluetooth") || b.Contains("intel") || b.Contains("realtek") || b.Contains("mediatek")))
            return true;

        return false;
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
