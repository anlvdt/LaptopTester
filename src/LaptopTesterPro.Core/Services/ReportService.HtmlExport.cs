using System.Text;
using System.Text.Json;
using LaptopTesterPro.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    
    public Task<string> ExportToHtmlAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes: null, watermark, maskSensitiveData);

    public Task<string> ExportToHtmlBWAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes: null, watermark, maskSensitiveData);

    public Task<string> ExportToHtmlWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes, watermark, maskSensitiveData);

    public Task<string> ExportToHtmlBWWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false)
        => ExportHtmlCoreAsync(report, outputPath, notes, watermark, maskSensitiveData);

    private async Task<string> ExportHtmlCoreAsync(
        FullTestReport report, string outputPath, string? notes, bool watermark, bool maskSensitiveData)
    {
        // Keep sync context (WPF UI) after await — callers update StatusMessage / open files.
        return await Task.Run(() =>
        {
            var masked = ReportPrivacyHelper.MaybeMask(report, maskSensitiveData);
            var html = GenerateHtmlReport(masked, notes, watermark);
            var htmlPath = Path.ChangeExtension(outputPath, ".html");
            Directory.CreateDirectory(Path.GetDirectoryName(htmlPath)!);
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
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };
            var json = JsonSerializer.Serialize(dto, options);
            var jsonPath = Path.ChangeExtension(outputPath, ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(jsonPath)!);
            File.WriteAllText(jsonPath, json);
            return jsonPath;
        });
    }

    private static object ToJsonExportDto(FullTestReport report) => new
    {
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
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), null);

    public string GenerateHtmlContentBW(FullTestReport report, bool maskSensitiveData = false) =>
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), null);

    public string GenerateHtmlContentWithNotes(FullTestReport report, string? notes, bool maskSensitiveData = false) =>
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), notes);

    public string GenerateHtmlContentBWWithNotes(FullTestReport report, string? notes, bool maskSensitiveData = false) =>
        GenerateHtmlReport(ReportPrivacyHelper.MaybeMask(report, maskSensitiveData), notes);
}
