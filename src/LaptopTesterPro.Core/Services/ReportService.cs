using System.Text;
using System.Text.Json;
using LaptopTesterPro.Core.Models;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Clean, Professional Report Colors — see ReportColors.cs
/// </summary>
public partial class ReportService : IReportService
{
    private static readonly string[] BundledLatoFontFiles =
    {
        "Lato-Regular.ttf",
        "Lato-Bold.ttf",
        "Lato-SemiBold.ttf",
        "Lato-Italic.ttf"
    };

    private static readonly bool HasLatoFont;
    internal static string PdfFontFamily => HasLatoFont ? "Lato" : "Segoe UI";

    private readonly ILocalizationService _localization;
    private readonly IHardwareService? _hardwareService;

    static ReportService()
    {
        try
        {
            // QuestPDF 2026.7+ ships win-arm64/win-x64/win-x86 native Skia. Fail soft if init fails.
            QuestPDF.Settings.License = LicenseType.Community;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ReportService] QuestPDF init skipped: {ex.Message}");
        }

        HasLatoFont = RegisterBundledFonts();
    }

    internal static bool RegisterBundledFonts(bool allowDiskScan = true)
    {
        var registeredAny = false;
        var regularRegistered = false;

        if (allowDiskScan)
        {
            try
            {
                var candidateDirs = new[]
                {
                    Path.Combine(AppContext.BaseDirectory, "LatoFont"),
                    Path.Combine(Directory.GetCurrentDirectory(), "LatoFont")
                };

                var fontDir = candidateDirs.FirstOrDefault(Directory.Exists);
                if (fontDir != null)
                {
                    foreach (var fileName in BundledLatoFontFiles)
                    {
                        var fullPath = Path.Combine(fontDir, fileName);
                        if (!File.Exists(fullPath))
                            continue;

                        try
                        {
                            using var stream = File.OpenRead(fullPath);
                            FontManager.RegisterFont(stream);
                            registeredAny = true;
                            if (string.Equals(fileName, "Lato-Regular.ttf", StringComparison.OrdinalIgnoreCase))
                                regularRegistered = true;
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"[ReportService] Font registration skipped for {fileName}: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ReportService] Bundled font scan skipped: {ex.Message}");
            }
        }

        if (!regularRegistered)
        {
            try
            {
                using var embeddedStream = typeof(ReportService).Assembly.GetManifestResourceStream("Lato-Regular.ttf");
                if (embeddedStream != null)
                {
                    FontManager.RegisterFont(embeddedStream);
                    registeredAny = true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ReportService] Embedded Lato-Regular fallback skipped: {ex.Message}");
            }
        }

        return registeredAny;
    }

    public ReportService(
        ILocalizationService localization,
        IHardwareService? hardwareService = null)
    {
        _localization = localization;
        _hardwareService = hardwareService;
    }

    public async Task<FullTestReport> GenerateReportAsync(Dictionary<string, object> testResults)
    {
        var results = new List<TestResult>();
        foreach (var (testName, result) in testResults)
        {
            TestStatus status;
            string message;

            var resultType = result?.GetType();
            var statusProp = resultType?.GetProperty("Status");
            var detailsProp = resultType?.GetProperty("Details");

            if (statusProp != null && detailsProp != null)
            {
                var statusStr = statusProp.GetValue(result)?.ToString() ?? "NotStarted";
                var detailsStr = detailsProp.GetValue(result)?.ToString() ?? "";
                status = DetermineStatus(statusStr);
                message = !string.IsNullOrEmpty(detailsStr) ? detailsStr : GetResultMessage(testName, statusStr);
            }
            else if (result is System.Dynamic.ExpandoObject expando)
            {
                var dict = (IDictionary<string, object?>)expando;
                var statusStr = dict.TryGetValue("Status", out var s) ? s?.ToString() ?? "NotStarted" : "NotStarted";
                var detailsStr = dict.TryGetValue("Details", out var d) ? d?.ToString() ?? "" : "";
                status = DetermineStatus(statusStr);
                message = !string.IsNullOrEmpty(detailsStr) ? detailsStr : GetResultMessage(testName, statusStr);
            }
            else
            {
                status = DetermineStatus(result);
                message = GetResultMessage(testName, result);
            }

            var details = ExtractDetails(result);
            results.Add(new TestResult(testName, status, message, details, DateTime.Now.AddMinutes(-results.Count), DateTime.Now));
        }

        SystemInfo systemInfo;
        if (_hardwareService != null)
        {
            systemInfo = await _hardwareService.GetSystemInfoAsync();
        }
        else
        {
            systemInfo = new SystemInfo(Environment.MachineName, "N/A", "N/A", "N/A", Environment.OSVersion.ToString());
        }

        return new FullTestReport(DateTime.Now, systemInfo, results, results.Count,
            results.Count(r => r.Status == TestStatus.Passed),
            results.Count(r => r.Status == TestStatus.Failed),
            results.Count(r => r.Status == TestStatus.Warning));
    }
}
