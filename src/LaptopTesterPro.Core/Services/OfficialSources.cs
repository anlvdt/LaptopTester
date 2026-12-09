namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Official distribution and contact endpoints for LaptopTester.
/// Only these channels are developer-supported for downloads and community contributions.
/// </summary>
public static class OfficialSources
{
    public const string AuthorName = "Lê Ẩn";
    public const string AuthorDisplay = "Lê Ẩn (anlvdt)";
    public const string BrandAttribution = "LaptopTester · by Lê Ẩn";
    public const string AppVersion = "4.0.0";

    public const string FacebookUrl = "https://fb.com/anlvdt";
    public const string FacebookDisplay = "fb.com/anlvdt";

    public const string GitHubUrl = "https://github.com/anlvdt/LaptopTester";
    public const string GitHubDisplay = "github.com/anlvdt/LaptopTester";
    public const string ReleasesUrl = "https://github.com/anlvdt/LaptopTester/releases";
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/anlvdt/LaptopTester/releases/latest";
    public const string LicenseUrl = "https://github.com/anlvdt/LaptopTester/blob/main/LICENSE";

    /// <summary>
    /// Hosts allowed for auto-update package downloads.
    /// Keep aligned with GitHub Release download locations.
    /// </summary>
    public static readonly string[] AllowedDownloadHosts =
    {
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    };
}
