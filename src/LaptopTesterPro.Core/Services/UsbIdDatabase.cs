using System.Reflection;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Offline USB ID database for resolving vendor/product IDs to human-readable names.
/// Source: http://www.linux-usb.org/usb.ids (Public Domain)
/// Loaded from embedded resource, parsed lazily, cached in memory.
/// </summary>
public static class UsbIdDatabase
{
    private static readonly Lazy<UsbDatabase> _db = new(LoadDatabase);

    /// <summary>
    /// Look up vendor name by USB Vendor ID (e.g., "046d" → "Logitech, Inc.")
    /// </summary>
    public static string? GetVendorName(string vendorId)
    {
        vendorId = vendorId.ToLowerInvariant().Trim();
        return _db.Value.Vendors.TryGetValue(vendorId, out var name) ? name : null;
    }

    /// <summary>
    /// Look up product name by USB Vendor + Product ID (e.g., "046d", "c52b" → "Unifying Receiver")
    /// </summary>
    public static string? GetProductName(string vendorId, string productId)
    {
        var key = $"{vendorId.ToLowerInvariant().Trim()}:{productId.ToLowerInvariant().Trim()}";
        return _db.Value.Products.TryGetValue(key, out var name) ? name : null;
    }

    /// <summary>
    /// Get full name: "VendorName ProductName" or fallback to vendor-only.
    /// </summary>
    public static string GetFullName(string vendorId, string productId)
    {
        var vendor = GetVendorName(vendorId) ?? $"Unknown [{vendorId}]";
        var product = GetProductName(vendorId, productId);
        return product != null ? $"{vendor} {product}" : vendor;
    }

    /// <summary>
    /// Try to resolve a USB hardware ID string (e.g., "USB\\VID_046D&PID_C52B")
    /// </summary>
    public static string? ResolveHardwareId(string hardwareId)
    {
        try
        {
            var upper = hardwareId.ToUpperInvariant();
            var vidMatch = System.Text.RegularExpressions.Regex.Match(upper, @"VID_([0-9A-F]{4})");
            var pidMatch = System.Text.RegularExpressions.Regex.Match(upper, @"PID_([0-9A-F]{4})");

            if (!vidMatch.Success) return null;

            var vendorId = vidMatch.Groups[1].Value;
            var productId = pidMatch.Success ? pidMatch.Groups[1].Value : "";

            if (!string.IsNullOrEmpty(productId))
                return GetFullName(vendorId, productId);

            return GetVendorName(vendorId);
        }
        catch { return null; }
    }

    /// <summary>Total number of vendors in database.</summary>
    public static int VendorCount => _db.Value.Vendors.Count;

    /// <summary>Total number of products in database.</summary>
    public static int ProductCount => _db.Value.Products.Count;

    private static UsbDatabase LoadDatabase()
    {
        var vendors = new Dictionary<string, string>();
        var products = new Dictionary<string, string>();

        try
        {
            var assembly = typeof(UsbIdDatabase).Assembly;
            using var stream = assembly.GetManifestResourceStream("usb.ids");
            if (stream == null)
            {
                System.Diagnostics.Debug.WriteLine("[UsbIdDatabase] Embedded resource 'usb.ids' not found");
                return new UsbDatabase(vendors, products);
            }

            using var reader = new StreamReader(stream);
            string currentVendorId = "";

            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    continue;

                // Stop at non-vendor sections like device classes, audio terminals, HID descriptors
                // These sections start with specific markers
                if (line.StartsWith("C ") || line.StartsWith("AT ") ||
                    line.StartsWith("HID ") || line.StartsWith("R ") ||
                    line.StartsWith("BIAS ") || line.StartsWith("PHY ") ||
                    line.StartsWith("HUT ") || line.StartsWith("L ") ||
                    line.StartsWith("HCC ") || line.StartsWith("VT "))
                    break;

                if (line[0] != '\t')
                {
                    // Vendor line: "VendorID  VendorName"
                    if (line.Length >= 6 && IsHexChar(line[0]))
                    {
                        currentVendorId = line[..4].Trim().ToLowerInvariant();
                        var name = line[4..].Trim();
                        if (!string.IsNullOrEmpty(currentVendorId) && !string.IsNullOrEmpty(name))
                            vendors[currentVendorId] = name;
                    }
                }
                else if (line[0] == '\t' && line.Length > 1 && line[1] != '\t')
                {
                    // Product line: "\tProductID  ProductName"
                    var trimmed = line.TrimStart('\t');
                    if (trimmed.Length >= 6 && !string.IsNullOrEmpty(currentVendorId))
                    {
                        var productId = trimmed[..4].Trim().ToLowerInvariant();
                        var name = trimmed[4..].Trim();
                        if (!string.IsNullOrEmpty(productId) && !string.IsNullOrEmpty(name))
                            products[$"{currentVendorId}:{productId}"] = name;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[UsbIdDatabase] Failed to load: {ex.Message}");
        }

        return new UsbDatabase(vendors, products);
    }

    private static bool IsHexChar(char c) =>
        (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

    private record UsbDatabase(Dictionary<string, string> Vendors, Dictionary<string, string> Products);
}
