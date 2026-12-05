namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Official distribution and contact endpoints for LaptopTester.
/// Only these channels are developer-supported for downloads and community contributions.
/// </summary>
public static class OfficialSources
{
    public const string WebsiteHost = "laptoptester.io.vn";
    public const string WebsiteUrl = "https://laptoptester.io.vn";
    public const string WebsiteDisplay = "laptoptester.io.vn";

    public const string FacebookUrl = "https://fb.com/anlvdt";
    public const string FacebookDisplay = "fb.com/anlvdt";

    public const string GitHubUrl = "https://github.com/anlvdt/LaptopTester";
    public const string GitHubDisplay = "github.com/anlvdt/LaptopTester";
    public const string LicenseUrl = "https://github.com/anlvdt/LaptopTester/blob/main/LICENSE";

    /// <summary>Web app entry (localized).</summary>
    public const string WebAppUrl = "https://app.laptoptester.io.vn/vi";

    public static string WebsiteWithPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return WebsiteUrl;
        path = path.TrimStart('/');
        return $"{WebsiteUrl}/{path}";
    }

    /// <summary>
    /// Hosts allowed for auto-update package downloads.
    /// Keep aligned with developer-published release locations.
    /// </summary>
    public static readonly string[] AllowedDownloadHosts =
    {
        WebsiteHost,
        "www.laptoptester.io.vn",
        "app.laptoptester.io.vn",
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    };
}
