using System.Text;
using System.Text.Json;
using LaptopTesterPro.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Clean, Professional Report Colors — see ReportColors.cs
/// </summary>
public partial class ReportService : IReportService
{
    private readonly ILocalizationService _localization;
    private readonly IHardwareService? _hardwareService;
    
    // Cached hardware data for report generation
    private CpuInfo? _cachedCpuInfo;
    private RamInfo? _cachedRamInfo;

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
            try { _cachedCpuInfo = await _hardwareService.GetCpuInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] Cache CPU info failed: {ex.Message}"); }
            try { _cachedRamInfo = await _hardwareService.GetRamInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] Cache RAM info failed: {ex.Message}"); }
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
