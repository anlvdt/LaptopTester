using System.Globalization;

namespace LaptopTesterPro.Core.Services;

public class TouchpadTestService : ITouchpadTestService
{
    private TouchpadInfo? _cachedInfo;
    public MissingDriverDevice? LastMissingDriver { get; private set; }

    public bool IsMultiTouchSupported => _cachedInfo?.MaxTouchPoints > 1;
    public int MaxTouchPoints => _cachedInfo?.MaxTouchPoints ?? 0;

    public Task<TouchpadInfo> GetTouchpadInfoAsync() => GetTouchpadInfoAsync(forceRefresh: false);

    public async Task<TouchpadInfo> GetTouchpadInfoAsync(bool forceRefresh)
    {
        if (!forceRefresh && _cachedInfo != null) return _cachedInfo;

        LastMissingDriver = null;

        return await Task.Run(() =>
        {
            try
            {
                var pnpRows = NativeWmiClient.Query(
                    "SELECT Name, DeviceID, HardwareID, CompatibleID FROM Win32_PnPEntity WHERE PNPClass = 'HIDClass' OR PNPClass = 'Mouse'");

                bool hasPtpHidCollection = pnpRows.Any(row =>
                    HasPrecisionTouchpadHidUsage(ExtractStringArray(row.GetValueOrDefault("HardwareID"))) ||
                    HasPrecisionTouchpadHidUsage(ExtractStringArray(row.GetValueOrDefault("CompatibleID"))));

                // Query HID devices for touchpad
                foreach (var device in pnpRows)
                {
                    var name = device.GetValueOrDefault("Name")?.ToString() ?? "";
                    var deviceId = device.GetValueOrDefault("DeviceID")?.ToString() ?? "";

                    if (name.Contains("Touchpad", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Precision", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("TrackPad", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("ClickPad", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("GlidePoint", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("SMBus Touchpad", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Touch Pad", StringComparison.OrdinalIgnoreCase) ||
                        // Note: "I2C HID Device" removed — too broad, matches fingerprint readers, sensors, etc.
                        deviceId.Contains("ELAN", StringComparison.OrdinalIgnoreCase) ||
                        deviceId.Contains("SYNA", StringComparison.OrdinalIgnoreCase) ||
                        deviceId.Contains("ALPS", StringComparison.OrdinalIgnoreCase) ||
                        deviceId.Contains("GDIX", StringComparison.OrdinalIgnoreCase) || // Goodix (Surface, Dell)
                        deviceId.Contains("GXTP", StringComparison.OrdinalIgnoreCase) || // Goodix alternate
                        deviceId.Contains("CIRQ", StringComparison.OrdinalIgnoreCase) || // Cirque (ThinkPad)
                        deviceId.Contains("FTSC", StringComparison.OrdinalIgnoreCase) || // FocalTech
                        deviceId.Contains("MSFT", StringComparison.OrdinalIgnoreCase) || // Microsoft Precision
                        deviceId.Contains("HTIX", StringComparison.OrdinalIgnoreCase) || // Hynitron (budget Acer/ASUS)
                        deviceId.Contains("PNP0F13", StringComparison.OrdinalIgnoreCase) || // PS/2 compatible (legacy ThinkPad)
                        name.Contains("Goodix", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Cirque", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("FocalTech", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Hynitron", StringComparison.OrdinalIgnoreCase))
                    {
                        var hardwareIds = ExtractStringArray(device.GetValueOrDefault("HardwareID"))
                            .Concat(ExtractStringArray(device.GetValueOrDefault("CompatibleID")));
                        bool isPrecision = ClassifyPrecisionTouchpad(
                            name,
                            deviceId,
                            hardwareIds,
                            hasPtpHidCollection,
                            CheckHklmPrecisionTouchpadValues(),
                            CheckHkcuPrecisionTouchpadSettings());
                        int maxTouch = isPrecision ? 5 : 2;

                        _cachedInfo = new TouchpadInfo(name, true, isPrecision, maxTouch);
                        return _cachedInfo;
                    }
                }

                // Fallback: check for any pointing device
                foreach (var device in NativeWmiClient.Query("SELECT Name, PointingType FROM Win32_PointingDevice"))
                {
                    var type = Convert.ToInt32(device.GetValueOrDefault("PointingType") ?? 0, CultureInfo.InvariantCulture);
                    // Type 4 = Touch Pad, Type 6 = Touch Finger
                    if (type == 4 || type == 6)
                    {
                        var name = device.GetValueOrDefault("Name")?.ToString() ?? "Touchpad";
                        bool isPrecision = ClassifyPrecisionTouchpad(
                            name,
                            "",
                            Array.Empty<string>(),
                            hasPtpHidCollection,
                            CheckHklmPrecisionTouchpadValues(),
                            CheckHkcuPrecisionTouchpadSettings());
                        _cachedInfo = new TouchpadInfo(name, true, isPrecision, isPrecision ? 5 : 2);
                        return _cachedInfo;
                    }
                }

                LastMissingDriver = PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Touchpad);
                _cachedInfo = new TouchpadInfo("Not Detected", false, false, 0);
                return _cachedInfo;
            }
            catch
            {
                LastMissingDriver = PnpDriverProbe.FindMissingDriver(PnpDeviceCategory.Touchpad);
                _cachedInfo = new TouchpadInfo("Unknown", false, false, 0);
                return _cachedInfo;
            }
        });
    }

    internal static bool HasPrecisionTouchpadHidUsage(IEnumerable<string>? ids)
    {
        if (ids == null) return false;
        foreach (var id in ids)
        {
            if (id.Contains("HID_DEVICE_UP:000D_U:0005", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    internal static bool ClassifyPrecisionTouchpad(
        string? name,
        string? deviceId,
        IEnumerable<string>? hardwareIds,
        bool hasPtpHidCollection,
        bool hasHklmKeyWithValues,
        bool hasHkcuPrecisionSettings)
    {
        if (hasPtpHidCollection || HasPrecisionTouchpadHidUsage(hardwareIds))
            return true;

        if (!string.IsNullOrWhiteSpace(name) &&
            name.Contains("Precision", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!string.IsNullOrWhiteSpace(deviceId) &&
            deviceId.Contains("MSFT", StringComparison.OrdinalIgnoreCase))
            return true;

        // Require actual populated PTP configuration rather than bare HKLM key existence
        return hasHklmKeyWithValues && hasHkcuPrecisionSettings;
    }

    private static IEnumerable<string> ExtractStringArray(object? raw)
    {
        if (raw is string[] arr) return arr;
        if (raw is IEnumerable<string> seq) return seq;
        if (raw is string s && !string.IsNullOrWhiteSpace(s)) return new[] { s };
        return Array.Empty<string>();
    }

    private static bool CheckHklmPrecisionTouchpadValues()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad");
            return key != null && (key.ValueCount > 0 || key.SubKeyCount > 0);
        }
        catch
        {
            return false;
        }
    }

    private static bool CheckHkcuPrecisionTouchpadSettings()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad");
            return key != null && key.ValueCount > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Gets detailed Precision Touchpad compliance settings from Windows registry.
    /// Returns palm rejection threshold, gesture support, and other precision settings.
    /// </summary>
    public async Task<Dictionary<string, string>> GetPrecisionSettingsAsync()
    {
        return await Task.Run(() =>
        {
            var settings = new Dictionary<string, string>();
            try
            {
                // Read from HKCU (user-level precision settings)
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad");

                if (key == null)
                {
                    settings["PrecisionTouchpad"] = "Not Available";
                    return settings;
                }

                settings["PrecisionTouchpad"] = "Supported";

                // AAPThreshold = Accidental Activation Prevention threshold
                var aap = key.GetValue("AAPThreshold");
                settings["PalmRejectionLevel"] = aap switch
                {
                    0 => "Most Sensitive",
                    1 => "High Sensitivity",
                    2 => "Medium Sensitivity",
                    3 => "Low Sensitivity",
                    _ => aap?.ToString() ?? "Default"
                };

                // Tap gestures (Windows 10/11 stores plural "TapsEnabled"; legacy/OEM drivers may use "TapEnabled")
                var tapEnabled = key.GetValue("TapsEnabled") ?? key.GetValue("TapEnabled");
                settings["TapToClick"] = IsRegistryFlagEnabled(tapEnabled) ? "Enabled" : "Disabled";

                // Multi-finger taps
                var twoFingerTap = key.GetValue("TwoFingerTapEnabled");
                settings["TwoFingerTap"] = IsRegistryFlagEnabled(twoFingerTap) ? "Enabled" : "Disabled";

                var threeFingerTap = key.GetValue("ThreeFingerTapEnabled");
                settings["ThreeFingerTap"] = IsRegistryFlagEnabled(threeFingerTap) ? "Enabled" : "Disabled";

                // Pan/Scroll
                var panEnabled = key.GetValue("PanEnabled");
                settings["TwoFingerScroll"] = IsRegistryFlagEnabled(panEnabled) ? "Enabled" : "Disabled";

                // Pinch zoom
                var zoomEnabled = key.GetValue("ZoomEnabled");
                settings["PinchZoom"] = IsRegistryFlagEnabled(zoomEnabled) ? "Enabled" : "Disabled";

                // Three/Four finger gestures
                var threeFingerSlide = key.GetValue("ThreeFingerSlideEnabled");
                settings["ThreeFingerGestures"] = IsRegistryFlagEnabled(threeFingerSlide) ? "Enabled" : "Disabled";

                var fourFingerSlide = key.GetValue("FourFingerSlideEnabled");
                settings["FourFingerGestures"] = IsRegistryFlagEnabled(fourFingerSlide) ? "Enabled" : "Disabled";

                // Touchpad speed
                var cursorSpeed = key.GetValue("CursorSpeed");
                settings["CursorSpeed"] = cursorSpeed?.ToString() ?? "Default";
            }
            catch
            {
                settings["PrecisionTouchpad"] = "Error Reading Settings";
            }
            return settings;
        });
    }

    internal static bool IsRegistryFlagEnabled(object? value)
    {
        if (value == null) return false;
        if (value is int i) return i != 0;
        if (value is long l) return l != 0;
        if (value is bool b) return b;
        var s = value.ToString()?.Trim();
        return string.Equals(s, "1", StringComparison.Ordinal) ||
               string.Equals(s, "true", StringComparison.OrdinalIgnoreCase);
    }
}
