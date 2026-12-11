namespace LaptopTesterPro.Core.Services;

public enum PnpDeviceCategory
{
    Camera,
    Touchpad,
    Audio,
    WiFi,
    Bluetooth
}

public sealed record MissingDriverDevice(
    string DeviceName,
    string DeviceId,
    string PnpClass,
    uint ErrorCode,
    string ErrorDescription
);

/// <summary>
/// Probes Win32_PnPEntity for devices present in hardware that have missing or broken drivers
/// (common on clean Windows installs and WinPE rescue environments).
/// </summary>
public static class PnpDriverProbe
{
    private const string MissingDriverQuery =
        "SELECT Name, DeviceID, PNPClass, Status, ConfigManagerErrorCode, Service " +
        "FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0 OR Status = 'Error'";

    public static MissingDriverDevice? FindMissingDriver(PnpDeviceCategory category)
    {
        try
        {
            var rows = NativeWmiClient.Query(MissingDriverQuery, timeoutMs: 2000);
            return FindMissingDriverInRows(rows, category);
        }
        catch
        {
            return null;
        }
    }

    internal static MissingDriverDevice? FindMissingDriverInRows(
        IEnumerable<Dictionary<string, object?>> rows,
        PnpDeviceCategory category)
    {
        if (rows == null) return null;

        MissingDriverDevice? best = null;
        int bestPriority = int.MaxValue;

        foreach (var row in rows)
        {
            var name = row.GetValueOrDefault("Name")?.ToString()?.Trim() ?? "";
            var deviceId = row.GetValueOrDefault("DeviceID")?.ToString()?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(deviceId))
                continue;

            var pnpClass = row.GetValueOrDefault("PNPClass")?.ToString()?.Trim() ?? "";
            var service = row.GetValueOrDefault("Service")?.ToString()?.Trim() ?? "";
            uint errorCode = 0;
            var rawCode = row.GetValueOrDefault("ConfigManagerErrorCode");
            if (rawCode != null)
            {
                try { errorCode = Convert.ToUInt32(rawCode); }
                catch { errorCode = 0; }
            }

            if (errorCode == 22)
                continue;

            bool isDriverIssue = errorCode is 1u or 18u or 28u or 31u or 37u or 39u or 52u
                || (errorCode != 0 && string.IsNullOrWhiteSpace(service));
            if (!isDriverIssue)
                continue;

            if (!MatchesCategory(name, deviceId, pnpClass, category))
                continue;

            // Prefer explicit missing-driver codes (28 = CM_PROB_FAILED_INSTALL, 18 = REINSTALL)
            int priority = errorCode switch
            {
                28 => 0,
                18 => 1,
                1 => 2,
                37 or 39 => 3,
                52 => 4,
                _ => 5
            };

            if (priority < bestPriority)
            {
                bestPriority = priority;
                var displayName = !string.IsNullOrWhiteSpace(name) ? name : deviceId;
                best = new MissingDriverDevice(
                    displayName,
                    deviceId,
                    pnpClass,
                    errorCode,
                    DriverHealthService.DescribeConfigManagerError(errorCode));
                if (priority == 0)
                    break;
            }
        }

        return best;
    }

    private static bool MatchesCategory(
        string name,
        string deviceId,
        string pnpClass,
        PnpDeviceCategory category)
    {
        switch (category)
        {
            case PnpDeviceCategory.Camera:
                if (name.Contains("Audio", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Microphone", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Speaker", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Sound", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                return pnpClass.Equals("Camera", StringComparison.OrdinalIgnoreCase) ||
                       pnpClass.Equals("Image", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Camera", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Webcam", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Web Cam", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("IR Camera", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Imaging", StringComparison.OrdinalIgnoreCase);

            case PnpDeviceCategory.Touchpad:
                return name.Contains("Touchpad", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Touch Pad", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("TrackPad", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("ClickPad", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Synaptics", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("ELAN", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("ALPS", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Goodix", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("FocalTech", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Cirque", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Precision", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("I2C HID", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("SYNA", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("ELAN", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("ALPS", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("GDIX", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("GXTP", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("FTSC", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("CIRQ", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("HTIX", StringComparison.OrdinalIgnoreCase) ||
                       deviceId.Contains("PNP0F13", StringComparison.OrdinalIgnoreCase);

            case PnpDeviceCategory.Audio:
                if (name.Contains("Camera", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Webcam", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Display", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                return pnpClass.Equals("MEDIA", StringComparison.OrdinalIgnoreCase) ||
                       pnpClass.Equals("AudioEndpoint", StringComparison.OrdinalIgnoreCase) ||
                       pnpClass.Equals("Sound", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Audio", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Sound", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Realtek", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("High Definition Audio", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Microphone", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Speaker", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Smart Sound", StringComparison.OrdinalIgnoreCase);

            case PnpDeviceCategory.WiFi:
                return name.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("WiFi", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Wireless", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("WLAN", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("802.11", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Network Controller", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("AX200", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("AX201", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("AX210", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("AC 8260", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("AC 8265", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("AC 9560", StringComparison.OrdinalIgnoreCase);

            case PnpDeviceCategory.Bluetooth:
                return pnpClass.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
                       name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase);

            default:
                return false;
        }
    }
}
