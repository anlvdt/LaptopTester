using System.Reflection;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Shared logo assets for PDF/HTML report headers.
/// </summary>
internal static class ReportBranding
{
    private static readonly Lazy<byte[]?> LogoPng = new(LoadLogoPng);
    private static readonly Lazy<string> LogoDataUri = new(BuildDataUri);

    public static byte[]? LogoPngBytes => LogoPng.Value;

    /// <summary>data:image/png;base64,... for HTML reports (works offline).</summary>
    public static string LogoImgDataUri => LogoDataUri.Value;

    public static bool HasLogo => LogoPngBytes is { Length: > 0 };

    public static string HtmlLogoBlock(int heightPx = 40)
    {
        if (!HasLogo || string.IsNullOrEmpty(LogoImgDataUri))
            return "";
        return $"<img class=\"brand-logo\" src=\"{LogoImgDataUri}\" alt=\"LaptopTester\" " +
               $"width=\"{heightPx}\" height=\"{heightPx}\" />";
    }

    private static byte[]? LoadLogoPng()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            // Logical names from csproj
            foreach (var logical in new[] { "logo-mark-64.png", "logo-mark-256.png" })
            {
                using var stream = asm.GetManifestResourceStream(logical);
                if (stream == null) continue;
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                var bytes = ms.ToArray();
                if (bytes.Length > 0) return bytes;
            }

            // Fallback: any embedded name ending with logo-mark-*.png
            foreach (var name in asm.GetManifestResourceNames())
            {
                if (!name.Contains("logo-mark", StringComparison.OrdinalIgnoreCase))
                    continue;
                using var stream = asm.GetManifestResourceStream(name);
                if (stream == null) continue;
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                var bytes = ms.ToArray();
                if (bytes.Length > 0) return bytes;
            }
        }
        catch
        {
            // Reports still work without logo
        }
        return null;
    }

    private static string BuildDataUri()
    {
        var bytes = LogoPngBytes;
        if (bytes == null || bytes.Length == 0)
            return "";
        return "data:image/png;base64," + Convert.ToBase64String(bytes);
    }
}
