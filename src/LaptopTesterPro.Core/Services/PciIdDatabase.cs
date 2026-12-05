using System.Collections.Concurrent;
using System.IO;
using System.Reflection;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Offline PCI ID database for resolving vendor/device IDs to human-readable names.
/// Source: https://pci-ids.ucw.cz/ (Public Domain)
/// Loaded from embedded resource, parsed lazily, cached in memory.
/// </summary>
public static class PciIdDatabase
{
    private static readonly Lazy<PciDatabase> _db = new(LoadDatabase);

    /// <summary>
    /// Look up vendor name by PCI Vendor ID (e.g., "8086" → "Intel Corporation")
    /// </summary>
    public static string? GetVendorName(string vendorId)
    {
        vendorId = vendorId.ToLowerInvariant().Trim();
        return _db.Value.Vendors.TryGetValue(vendorId, out var name) ? name : null;
    }

    /// <summary>
    /// Look up device name by PCI Vendor + Device ID (e.g., "8086", "1237" → "82801BA AC'97")
    /// </summary>
    public static string? GetDeviceName(string vendorId, string deviceId)
    {
        var key = $"{vendorId.ToLowerInvariant().Trim()}:{deviceId.ToLowerInvariant().Trim()}";
        return _db.Value.Devices.TryGetValue(key, out var name) ? name : null;
    }

    /// <summary>
    /// Get full name: "VendorName DeviceName" or fallback to vendor only.
    /// </summary>
    public static string GetFullName(string vendorId, string deviceId)
    {
        var vendor = GetVendorName(vendorId) ?? $"Unknown [{vendorId}]";
        var device = GetDeviceName(vendorId, deviceId);
        return device != null ? $"{vendor} {device}" : vendor;
    }

    /// <summary>
    /// Try to resolve a PCI hardware ID string (e.g., "PCI\\VEN_8086&DEV_1237")
    /// </summary>
    public static string? ResolveHardwareId(string hardwareId)
    {
        try
        {
            var upper = hardwareId.ToUpperInvariant();
            var venMatch = System.Text.RegularExpressions.Regex.Match(upper, @"VEN_([0-9A-F]{4})");
            var devMatch = System.Text.RegularExpressions.Regex.Match(upper, @"DEV_([0-9A-F]{4})");

            if (!venMatch.Success) return null;

            var vendorId = venMatch.Groups[1].Value;
            var deviceId = devMatch.Success ? devMatch.Groups[1].Value : "";

            if (!string.IsNullOrEmpty(deviceId))
                return GetFullName(vendorId, deviceId);

            return GetVendorName(vendorId);
        }
        catch { return null; }
    }

    /// <summary>Total number of vendors in database.</summary>
    public static int VendorCount => _db.Value.Vendors.Count;

    /// <summary>Total number of devices in database.</summary>
    public static int DeviceCount => _db.Value.Devices.Count;

    private static PciDatabase LoadDatabase()
    {
        var vendors = new Dictionary<string, string>();
        var devices = new Dictionary<string, string>();

        try
        {
            var assembly = typeof(PciIdDatabase).Assembly;
            using var stream = assembly.GetManifestResourceStream("pci.ids");
            if (stream == null)
            {
                System.Diagnostics.Debug.WriteLine("[PciIdDatabase] Embedded resource 'pci.ids' not found");
                return new PciDatabase(vendors, devices);
            }

            using var reader = new StreamReader(stream);
            string currentVendorId = "";

            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    continue;

                // Class entries start with 'C ' — skip
                if (line.StartsWith('C'))
                    continue;

                if (line[0] != '\t')
                {
                    // Vendor line: "VendorID  VendorName"
                    if (line.Length >= 6)
                    {
                        currentVendorId = line[..4].Trim().ToLowerInvariant();
                        var name = line[4..].Trim();
                        if (!string.IsNullOrEmpty(currentVendorId) && !string.IsNullOrEmpty(name))
                            vendors[currentVendorId] = name;
                    }
                }
                else if (line[0] == '\t' && line.Length > 1 && line[1] != '\t')
                {
                    // Device line: "\tDeviceID  DeviceName"
                    var trimmed = line.TrimStart('\t');
                    if (trimmed.Length >= 6 && !string.IsNullOrEmpty(currentVendorId))
                    {
                        var deviceId = trimmed[..4].Trim().ToLowerInvariant();
                        var name = trimmed[4..].Trim();
                        if (!string.IsNullOrEmpty(deviceId) && !string.IsNullOrEmpty(name))
                            devices[$"{currentVendorId}:{deviceId}"] = name;
                    }
                }
                // Skip subsystem lines (two tabs)
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[PciIdDatabase] Failed to load: {ex.Message}");
        }

        return new PciDatabase(vendors, devices);
    }

    private record PciDatabase(Dictionary<string, string> Vendors, Dictionary<string, string> Devices);
}
