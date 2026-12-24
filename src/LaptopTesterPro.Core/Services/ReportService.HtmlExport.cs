using System.Text.Json;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    private static readonly JsonSerializerOptions JsonExportOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public Task<string> ExportToHtmlAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes: null, watermark, maskSensitiveData, blackAndWhite: false);

    public Task<string> ExportToHtmlBWAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes: null, watermark, maskSensitiveData, blackAndWhite: true);

    public Task<string> ExportToHtmlWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes, watermark, maskSensitiveData, blackAndWhite: false);

    public Task<string> ExportToHtmlBWWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes, watermark, maskSensitiveData, blackAndWhite: true);

    private async Task<string> ExportHtmlCoreAsync(
        FullTestReport report, string outputPath, string? notes, bool watermark, bool maskSensitiveData, bool blackAndWhite)
    {
        CpuInfo? cpuInfo = null;
        RamInfo? ramInfo = null;
        if (_hardwareService != null)
        {
            try { cpuInfo = await _hardwareService.GetCpuInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] HTML CPU info failed: {ex.Message}"); }
            try { ramInfo = await _hardwareService.GetRamInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] HTML RAM info failed: {ex.Message}"); }
        }

        // Keep sync context (WPF UI) after await — callers update StatusMessage / open files.
        return await Task.Run(() =>
        {
            var masked = ReportPrivacyHelper.MaybeMask(report, maskSensitiveData);
            var html = GenerateHtmlReport(masked, notes, watermark, cpuInfo, ramInfo, blackAndWhite);
            var htmlPath = Path.ChangeExtension(outputPath, ".html");
            var dir = Path.GetDirectoryName(htmlPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(htmlPath, html);
            return htmlPath;
        });
    }

    public async Task<string> ExportToJsonAsync(FullTestReport report, string outputPath, bool maskSensitiveData = false)
    {
        // Keep sync context after await for WPF bindings.
        return await Task.Run(() =>
        {
            var masked = ReportPrivacyHelper.MaybeMask(report, maskSensitiveData);
            // System.Text.Json cannot reliably serialize Dictionary<string, object> (TestResult.Details).
            // Export a plain DTO with stringified detail values.
            var dto = ToJsonExportDto(masked);
            var json = JsonSerializer.Serialize(dto, JsonExportOptions);
            var jsonPath = Path.ChangeExtension(outputPath, ".json");
            var dir = Path.GetDirectoryName(jsonPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(jsonPath, json);
            return jsonPath;
        });
    }

    private static object ToJsonExportDto(FullTestReport report) => new
    {
        Generator = new
        {
            Name = "LaptopTester",
            Version = OfficialSources.AppVersion,
            Author = OfficialSources.AuthorDisplay,
            Url = OfficialSources.GitHubUrl
        },
        report.GeneratedAt,
        System = new
        {
            report.System.Manufacturer,
            report.System.Model,
            report.System.SerialNumber,
            report.System.BiosVersion,
            report.System.OsVersion
        },
        report.TotalTests,
        report.PassedTests,
        report.FailedTests,
        report.WarningTests,
        CrossCheckFindings = (report.CrossCheckFindings ?? Array.Empty<CrossTestFinding>()).Select(f => new
        {
            f.RuleId,
            Severity = f.Severity.ToString(),
            f.InvolvedTestKeys,
            f.AffectedTestKey,
            RecommendedStatus = f.RecommendedStatus?.ToString(),
            f.TitleKey,
            f.ExplanationKey,
            f.FormatArgs,
            f.RootCauseCategory
        }).ToList(),
        TestResults = (report.TestResults ?? new List<TestResult>()).Select(t => new
        {
            t.TestName,
            Status = t.Status.ToString(),
            t.Message,
            Details = t.Details?.ToDictionary(
                kv => kv.Key,
                kv => kv.Value switch
                {
                    null => "",
                    string s => s,
                    System.Text.Json.JsonElement je => je.ToString(),
                    _ => Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture) ?? ""
                }),
            t.StartTime,
            t.EndTime
        }).ToList()
    };

    public string GenerateHtmlContent(FullTestReport report, bool maskSensitiveData = false) =>
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), null, blackAndWhite: false);

    public string GenerateHtmlContentBW(FullTestReport report, bool maskSensitiveData = false) =>
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), null, blackAndWhite: true);

    public string GenerateHtmlContentWithNotes(FullTestReport report, string? notes, bool maskSensitiveData = false) =>
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), notes, blackAndWhite: false);

    public string GenerateHtmlContentBWWithNotes(FullTestReport report, string? notes, bool maskSensitiveData = false) =>
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), notes, blackAndWhite: true);
}
