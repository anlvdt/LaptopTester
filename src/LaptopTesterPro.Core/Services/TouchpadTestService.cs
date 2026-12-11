namespace LaptopTesterPro.Core.Services;

public class TouchpadTestService : ITouchpadTestService
{
    private TouchpadInfo? _cachedInfo;
    public MissingDriverDevice? LastMissingDriver { get; private set; }

    public bool IsMultiTouchSupported => _cachedInfo?.MaxTouchPoints > 1;
    public int MaxTouchPoints => _cachedInfo?.MaxTouchPoints ?? 0;

    public async Task<TouchpadInfo> GetTouchpadInfoAsync()
    {
        if (_cachedInfo != null) return _cachedInfo;

        return await Task.Run(() =>
        {
            try
            {
                // Query HID devices for touchpad
                foreach (var device in NativeWmiClient.Query(
                    "SELECT Name, DeviceID FROM Win32_PnPEntity WHERE PNPClass = 'HIDClass' OR PNPClass = 'Mouse'"))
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
                        bool isPrecision = name.Contains("Precision", StringComparison.OrdinalIgnoreCase) ||
                                          CheckPrecisionTouchpad();
                        int maxTouch = isPrecision ? 5 : 2;

                        _cachedInfo = new TouchpadInfo(name, true, isPrecision, maxTouch);
                        return _cachedInfo;
                    }
                }

                // Fallback: check for any pointing device
                foreach (var device in NativeWmiClient.Query("SELECT Name, PointingType FROM Win32_PointingDevice"))
                {
                    var type = Convert.ToInt32(device.GetValueOrDefault("PointingType") ?? 0);
                    // Type 4 = Touch Pad, Type 6 = Touch Finger
                    if (type == 4 || type == 6)
                    {
                        var name = device.GetValueOrDefault("Name")?.ToString() ?? "Touchpad";
                        _cachedInfo = new TouchpadInfo(name, true, false, 2);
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

    private static bool CheckPrecisionTouchpad()
    {
        try
        {
            // Check registry for Precision Touchpad
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad");
            return key != null;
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

                // Tap gestures
                var tapEnabled = key.GetValue("TapEnabled");
                settings["TapToClick"] = tapEnabled?.ToString() == "1" ? "Enabled" : "Disabled";

                // Multi-finger taps
                var twoFingerTap = key.GetValue("TwoFingerTapEnabled");
                settings["TwoFingerTap"] = twoFingerTap?.ToString() == "1" ? "Enabled" : "Disabled";

                var threeFingerTap = key.GetValue("ThreeFingerTapEnabled");
                settings["ThreeFingerTap"] = threeFingerTap?.ToString() == "1" ? "Enabled" : "Disabled";

                // Pan/Scroll
                var panEnabled = key.GetValue("PanEnabled");
                settings["TwoFingerScroll"] = panEnabled?.ToString() == "1" ? "Enabled" : "Disabled";

                // Pinch zoom
                var zoomEnabled = key.GetValue("ZoomEnabled");
                settings["PinchZoom"] = zoomEnabled?.ToString() == "1" ? "Enabled" : "Disabled";

                // Three/Four finger gestures
                var threeFingerSlide = key.GetValue("ThreeFingerSlideEnabled");
                settings["ThreeFingerGestures"] = threeFingerSlide?.ToString() == "1" ? "Enabled" : "Disabled";

                var fourFingerSlide = key.GetValue("FourFingerSlideEnabled");
                settings["FourFingerGestures"] = fourFingerSlide?.ToString() == "1" ? "Enabled" : "Disabled";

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
}
