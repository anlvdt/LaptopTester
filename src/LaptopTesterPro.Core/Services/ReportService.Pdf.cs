using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    public Task<string> ExportToPdfAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false)
        => ExportPdfCoreAsync(report, outputPath, notes: null, watermark, maskSensitiveData, blackAndWhite: false);

    public Task<string> ExportToPdfBWAsync(FullTestReport report, string outputPath, bool watermark = false, bool maskSensitiveData = false)
        => ExportPdfCoreAsync(report, outputPath, notes: null, watermark, maskSensitiveData, blackAndWhite: true);

    public Task<string> ExportToPdfWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false)
        => ExportPdfCoreAsync(report, outputPath, notes, watermark, maskSensitiveData, blackAndWhite: false);

    public Task<string> ExportToPdfBWWithNotesAsync(FullTestReport report, string outputPath, string? notes, bool watermark = false, bool maskSensitiveData = false)
        => ExportPdfCoreAsync(report, outputPath, notes, watermark, maskSensitiveData, blackAndWhite: true);

    private async Task<string> ExportPdfCoreAsync(
        FullTestReport report, string outputPath, string? notes, bool watermark, bool maskSensitiveData, bool blackAndWhite)
    {
        CpuInfo? cpuInfo = null;
        RamInfo? ramInfo = null;
        if (_hardwareService != null)
        {
            try { cpuInfo = await _hardwareService.GetCpuInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] PDF CPU info failed: {ex.Message}"); }
            try { ramInfo = await _hardwareService.GetRamInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] PDF RAM info failed: {ex.Message}"); }
        }

        // Mask + generate on thread pool so UI stays responsive.
        // Do not ConfigureAwait(false): WPF callers set StatusMessage / open the file on the UI thread.
        return await Task.Run(() =>
        {
            var masked = ReportPrivacyHelper.MaybeMask(report, maskSensitiveData);
            var pdfPath = Path.ChangeExtension(outputPath, ".pdf");
            var dir = Path.GetDirectoryName(pdfPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            // Warm branding cache off the UI thread
            _ = ReportBranding.LogoPngBytes;
            GeneratePdfDocument(masked, pdfPath, notes, watermark, cpuInfo, ramInfo, blackAndWhite);
            return pdfPath;
        });
    }
}
