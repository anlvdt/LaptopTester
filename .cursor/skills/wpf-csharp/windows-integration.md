# Windows System Integration

Patterns cho Windows-specific APIs beyond WMI — license detection, WiFi scanning, Registry, display APIs, battery reports.

## Quick Reference

| Feature | API/Tool | Key Pattern |
|---------|----------|-------------|
| Windows license | `slmgr.vbs` via `cscript` | Process.Start + output parsing |
| WiFi scanning | `netsh wlan show networks` | Regex parsing of network list |
| Registry access | `Microsoft.Win32.Registry` | HKLM for BIOS/CPU/installed apps |
| Display resolution | `GetDeviceCaps` Win32 API | P/Invoke `gdi32.dll` |
| Multi-monitor | `EnumDisplayDevices` Win32 API | P/Invoke `user32.dll` |
| Battery charge | `GetSystemPowerStatus` | P/Invoke `kernel32.dll` |
| Battery history | `powercfg /batteryreport` | XML parsing of report |

---

## 1. Windows License Detection — slmgr.vbs

```csharp
public class WindowsLicenseService
{
    /// <summary>
    /// Detect Windows activation status using slmgr.vbs via cscript.
    /// Returns activation status, partial product key, and license expiration.
    /// </summary>
    public async Task<WindowsLicenseInfo> GetLicenseInfoAsync(CancellationToken ct)
    {
        var result = new WindowsLicenseInfo();

        // Get activation status
        var dlvOutput = await RunSlmgrAsync("/dlv", ct);
        if (dlvOutput != null)
        {
            // Parse "License Status: Licensed"
            var statusMatch = Regex.Match(dlvOutput, @"License Status:\s*(.+)", RegexOptions.IgnoreCase);
            result.ActivationStatus = statusMatch.Success ? statusMatch.Groups[1].Value.Trim() : "Unknown";

            // Parse "Partial Product Key: XXXXX"
            var keyMatch = Regex.Match(dlvOutput, @"Partial Product Key:\s*(\S+)", RegexOptions.IgnoreCase);
            result.PartialProductKey = keyMatch.Success ? keyMatch.Groups[1].Value.Trim() : null;
        }

        // Get expiration date
        var xprOutput = await RunSlmgrAsync("/xpr", ct);
        if (xprOutput != null)
        {
            result.ExpirationInfo = xprOutput.Trim();
            result.IsPermanent = xprOutput.Contains("permanently activated", StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    private static async Task<string?> RunSlmgrAsync(string args, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "cscript",
                Arguments = $"//Nologo {Environment.SystemDirectory}\\slmgr.vbs {args}",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null) return null;

            var output = await process.StandardOutput.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            return output;
        }
        catch (Exception ex)
        {
            // slmgr may fail without admin rights on minimal Windows environments
            Debug.WriteLine($"slmgr failed: {ex.Message}");
            return null;
        }
    }
}

public record WindowsLicenseInfo
{
    public string ActivationStatus { get; set; } = "Unknown";
    public string? PartialProductKey { get; set; }
    public string? ExpirationInfo { get; set; }
    public bool IsPermanent { get; set; }
}
```


---

## 2. WiFi Network Scanning — netsh

```csharp
public class WiFiScanService
{
    /// <summary>
    /// Scan available WiFi networks using netsh wlan show networks.
    /// </summary>
    public async Task<List<WiFiNetwork>> ScanNetworksAsync(CancellationToken ct)
    {
        var networks = new List<WiFiNetwork>();

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh",
                Arguments = "wlan show networks mode=bssid",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null) return networks;

            var output = await process.StandardOutput.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);

            // Parse output: each network block starts with "SSID N :"
            var blocks = Regex.Split(output, @"(?=SSID \d+ :)");
            foreach (var block in blocks)
            {
                if (string.IsNullOrWhiteSpace(block)) continue;

                var ssidMatch = Regex.Match(block, @"SSID \d+ :\s*(.+)");
                var authMatch = Regex.Match(block, @"Authentication\s*:\s*(.+)");
                var signalMatch = Regex.Match(block, @"Signal\s*:\s*(\d+)%");
                var channelMatch = Regex.Match(block, @"Channel\s*:\s*(\d+)");

                if (ssidMatch.Success)
                {
                    networks.Add(new WiFiNetwork
                    {
                        Ssid = ssidMatch.Groups[1].Value.Trim(),
                        Authentication = authMatch.Success ? authMatch.Groups[1].Value.Trim() : "Unknown",
                        SignalPercent = signalMatch.Success ? int.Parse(signalMatch.Groups[1].Value) : 0,
                        Channel = channelMatch.Success ? int.Parse(channelMatch.Groups[1].Value) : 0
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WiFi scan failed: {ex.Message}");
        }

        return networks;
    }
}

public record WiFiNetwork
{
    public string Ssid { get; init; } = "";
    public string Authentication { get; init; } = "";
    public int SignalPercent { get; init; }
    public int Channel { get; init; }
}
```

---

## 3. Registry Access Patterns

```csharp
public class RegistryService
{
    /// <summary>
    /// Read BIOS info from Registry (faster than WMI for some fields).
    /// HKLM\HARDWARE\DESCRIPTION\System for BIOS/CPU info.
    /// </summary>
    public BiosInfo GetBiosFromRegistry()
    {
        try
        {
            using var biosKey = Registry.LocalMachine.OpenSubKey(
                @"HARDWARE\DESCRIPTION\System\BIOS");

            return new BiosInfo
            {
                Manufacturer = biosKey?.GetValue("SystemManufacturer")?.ToString() ?? "Unknown",
                ProductName = biosKey?.GetValue("SystemProductName")?.ToString() ?? "Unknown",
                BiosVersion = biosKey?.GetValue("BIOSVersion")?.ToString() ?? "Unknown",
                BiosDate = biosKey?.GetValue("BIOSReleaseDate")?.ToString() ?? "Unknown"
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Registry BIOS read failed: {ex.Message}");
            return new BiosInfo();
        }
    }

    /// <summary>
    /// Dynamically detect installed application paths from Registry.
    /// ❌ Anti-pattern: hardcoded "C:\Program Files\AppName"
    /// ✅ Correct: search Registry for install location
    /// </summary>
    public string? FindInstalledAppPath(string appName)
    {
        // Search both 64-bit and 32-bit uninstall keys
        string[] uninstallKeys =
        [
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        ];

        foreach (var keyPath in uninstallKeys)
        {
            using var key = Registry.LocalMachine.OpenSubKey(keyPath);
            if (key == null) continue;

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                using var subKey = key.OpenSubKey(subKeyName);
                var displayName = subKey?.GetValue("DisplayName")?.ToString();
                if (displayName != null &&
                    displayName.Contains(appName, StringComparison.OrdinalIgnoreCase))
                {
                    return subKey?.GetValue("InstallLocation")?.ToString();
                }
            }
        }

        return null;
    }
}

public record BiosInfo
{
    public string Manufacturer { get; init; } = "Unknown";
    public string ProductName { get; init; } = "Unknown";
    public string BiosVersion { get; init; } = "Unknown";
    public string BiosDate { get; init; } = "Unknown";
}
```

### Anti-pattern: Hardcoded Paths

```csharp
// ❌ WRONG — hardcoded path breaks on different systems
var appPath = @"C:\Program Files\MyApp\app.exe";

// ✅ CORRECT — dynamic detection via Registry
var appPath = _registryService.FindInstalledAppPath("MyApp");
if (appPath == null)
{
    _logger.LogWarning("MyApp not found in Registry");
}
```

---

## 4. Display Resolution — GetDeviceCaps Win32 API

```csharp
public class DisplayService
{
    /// <summary>
    /// Get display resolution and refresh rate using GetDeviceCaps.
    /// More reliable than WMI for actual rendering resolution.
    /// </summary>
    public DisplayInfo GetPrimaryDisplayInfo()
    {
        IntPtr hdc = GetDC(IntPtr.Zero); // screen DC
        try
        {
            return new DisplayInfo
            {
                WidthPixels = GetDeviceCaps(hdc, HORZRES),
                HeightPixels = GetDeviceCaps(hdc, VERTRES),
                RefreshRateHz = GetDeviceCaps(hdc, VREFRESH),
                BitsPerPixel = GetDeviceCaps(hdc, BITSPIXEL),
                DpiX = GetDeviceCaps(hdc, LOGPIXELSX),
                DpiY = GetDeviceCaps(hdc, LOGPIXELSY)
            };
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, hdc);
        }
    }

    // GetDeviceCaps constants
    private const int HORZRES = 8;
    private const int VERTRES = 10;
    private const int BITSPIXEL = 12;
    private const int VREFRESH = 116;
    private const int LOGPIXELSX = 88;
    private const int LOGPIXELSY = 90;

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr hdc, int index);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
}

public record DisplayInfo
{
    public int WidthPixels { get; init; }
    public int HeightPixels { get; init; }
    public int RefreshRateHz { get; init; }
    public int BitsPerPixel { get; init; }
    public int DpiX { get; init; }
    public int DpiY { get; init; }
    public double ScaleFactor => DpiX / 96.0;
}
```

---

## 5. Multi-Monitor Enumeration — EnumDisplayDevices

```csharp
public class MultiMonitorService
{
    /// <summary>
    /// Enumerate all connected monitors using EnumDisplayDevices Win32 API.
    /// </summary>
    public List<MonitorInfo> GetAllMonitors()
    {
        var monitors = new List<MonitorInfo>();
        var device = new DISPLAY_DEVICE();
        device.cb = Marshal.SizeOf(device);

        for (uint i = 0; EnumDisplayDevices(null, i, ref device, 0); i++)
        {
            // Skip non-active devices
            if ((device.StateFlags & DisplayDeviceStateFlags.AttachedToDesktop) == 0)
                continue;

            var monitor = new MonitorInfo
            {
                DeviceName = device.DeviceName,
                DeviceString = device.DeviceString,
                IsPrimary = (device.StateFlags & DisplayDeviceStateFlags.PrimaryDevice) != 0,
                Index = (int)i
            };

            // Get resolution from DEVMODE
            var devMode = new DEVMODE();
            devMode.dmSize = (short)Marshal.SizeOf(devMode);
            if (EnumDisplaySettings(device.DeviceName, ENUM_CURRENT_SETTINGS, ref devMode))
            {
                monitor.Width = devMode.dmPelsWidth;
                monitor.Height = devMode.dmPelsHeight;
                monitor.RefreshRate = devMode.dmDisplayFrequency;
            }

            monitors.Add(monitor);
            device = new DISPLAY_DEVICE();
            device.cb = Marshal.SizeOf(device);
        }

        return monitors;
    }

    private const int ENUM_CURRENT_SETTINGS = -1;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool EnumDisplayDevices(
        string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool EnumDisplaySettings(
        string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public DisplayDeviceStateFlags StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
    }

    [Flags]
    private enum DisplayDeviceStateFlags
    {
        AttachedToDesktop = 0x1,
        PrimaryDevice = 0x4
    }
}

public record MonitorInfo
{
    public string DeviceName { get; set; } = "";
    public string DeviceString { get; set; } = "";
    public bool IsPrimary { get; set; }
    public int Index { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int RefreshRate { get; set; }
}
```


---

## 6. Battery Charge Status — GetSystemPowerStatus

```csharp
public class BatteryStatusService
{
    /// <summary>
    /// Get real-time battery charge status using kernel32 GetSystemPowerStatus.
    /// Faster than WMI for current charge percentage.
    /// </summary>
    public BatteryChargeStatus GetChargeStatus()
    {
        var status = new SYSTEM_POWER_STATUS();
        if (!GetSystemPowerStatus(ref status))
            return new BatteryChargeStatus { Available = false };

        return new BatteryChargeStatus
        {
            Available = status.BatteryFlag != 128, // 128 = no battery
            IsCharging = status.ACLineStatus == 1,
            ChargePercent = status.BatteryLifePercent <= 100
                ? status.BatteryLifePercent : -1,
            RemainingSeconds = status.BatteryLifeTime != -1
                ? status.BatteryLifeTime : null,
            IsCritical = (status.BatteryFlag & 4) != 0 // bit 2 = critical
        };
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(ref SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;        // 0=offline, 1=online
        public byte BatteryFlag;         // bit flags: 1=high, 2=low, 4=critical, 8=charging, 128=no battery
        public byte BatteryLifePercent;  // 0-100 or 255=unknown
        public byte SystemStatusFlag;
        public int BatteryLifeTime;      // seconds remaining, -1=unknown
        public int BatteryFullLifeTime;  // seconds at full charge, -1=unknown
    }
}

public record BatteryChargeStatus
{
    public bool Available { get; init; }
    public bool IsCharging { get; init; }
    public int ChargePercent { get; init; }
    public int? RemainingSeconds { get; init; }
    public bool IsCritical { get; init; }
}
```

---

## 7. Battery History — powercfg /batteryreport

```csharp
public class BatteryReportService
{
    /// <summary>
    /// Generate and parse powercfg /batteryreport for historical battery data.
    /// Report is generated as XML, parsed for capacity history.
    /// </summary>
    public async Task<BatteryReport?> GetBatteryReportAsync(CancellationToken ct)
    {
        var reportPath = Path.Combine(Path.GetTempPath(), "battery-report.xml");

        try
        {
            // Generate report as XML
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg",
                Arguments = $"/batteryreport /output \"{reportPath}\" /xml",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = Process.Start(psi);
            if (process == null) return null;
            await process.WaitForExitAsync(ct);

            if (!File.Exists(reportPath)) return null;

            // Parse XML report
            var xml = XDocument.Load(reportPath);
            var ns = xml.Root?.GetDefaultNamespace() ?? XNamespace.None;

            var report = new BatteryReport();

            // Design capacity
            var designCap = xml.Descendants(ns + "DesignCapacity").FirstOrDefault();
            if (designCap != null && int.TryParse(designCap.Value, out var dc))
                report.DesignCapacityMwh = dc;

            // Full charge capacity
            var fullCharge = xml.Descendants(ns + "FullChargeCapacity").FirstOrDefault();
            if (fullCharge != null && int.TryParse(fullCharge.Value, out var fc))
                report.FullChargeCapacityMwh = fc;

            // Cycle count
            var cycleCount = xml.Descendants(ns + "CycleCount").FirstOrDefault();
            if (cycleCount != null && int.TryParse(cycleCount.Value, out var cc))
                report.CycleCount = cc;

            // Capacity history entries
            report.CapacityHistory = xml.Descendants(ns + "CapacityHistory")
                .Elements(ns + "CapacityHistoryEntry")
                .Select(e => new CapacityHistoryEntry
                {
                    Period = e.Element(ns + "Period")?.Value ?? "",
                    FullChargeCapacity = int.TryParse(
                        e.Element(ns + "FullChargeCapacity")?.Value, out var fcc) ? fcc : 0,
                    DesignCapacity = int.TryParse(
                        e.Element(ns + "DesignCapacity")?.Value, out var dcc) ? dcc : 0
                })
                .ToList();

            return report;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Battery report failed: {ex.Message}");
            return null;
        }
        finally
        {
            if (File.Exists(reportPath))
                File.Delete(reportPath);
        }
    }
}

public record BatteryReport
{
    public int DesignCapacityMwh { get; set; }
    public int FullChargeCapacityMwh { get; set; }
    public int CycleCount { get; set; }
    public List<CapacityHistoryEntry> CapacityHistory { get; set; } = new();
    public double HealthPercent => DesignCapacityMwh > 0
        ? Math.Round((double)FullChargeCapacityMwh / DesignCapacityMwh * 100, 1)
        : 0;
}

public record CapacityHistoryEntry
{
    public string Period { get; init; } = "";
    public int FullChargeCapacity { get; init; }
    public int DesignCapacity { get; init; }
}
```

---

## Checklist

- [ ] `slmgr.vbs` invoked via `cscript //Nologo` with output parsing
- [ ] WiFi scan uses `netsh wlan show networks mode=bssid` for full details
- [ ] Registry access uses `OpenSubKey` with null checks (key may not exist)
- [ ] No hardcoded `C:\Program Files` paths — use Registry `InstallLocation`
- [ ] `GetDeviceCaps` DC handle released via `ReleaseDC` in finally block
- [ ] `EnumDisplayDevices` skips non-active devices (check `AttachedToDesktop` flag)
- [ ] `GetSystemPowerStatus` checks `BatteryFlag == 128` for no-battery case
- [ ] `powercfg /batteryreport` temp file cleaned up in finally block
- [ ] All P/Invoke methods have correct `DllImport` attributes and struct layouts
