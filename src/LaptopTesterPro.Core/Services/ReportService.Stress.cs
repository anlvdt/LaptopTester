using System.Globalization;
using System.Text;
using System.Text.Json;
using LaptopTesterPro.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{

    public async Task<string> ExportStressTestHtmlAsync(StressTestResultDto result, string outputPath, bool watermark = false, bool maskSensitiveData = false)
    {
        SystemInfo? system = null;
        if (_hardwareService != null)
        {
            try { system = await _hardwareService.GetSystemInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] Stress HTML system info failed: {ex.Message}"); }
        }
        system ??= new SystemInfo(
            maskSensitiveData ? ReportPrivacyHelper.MaskSerial(Environment.MachineName) : Environment.MachineName,
            "N/A", "N/A", "N/A", Environment.OSVersion.ToString());
        system = ReportPrivacyHelper.MaybeMask(system, maskSensitiveData);

        var html = GenerateStressTestHtmlReport(result, system, watermark);
        var htmlPath = Path.ChangeExtension(outputPath, ".html");
        var dir = Path.GetDirectoryName(htmlPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(htmlPath, html);
        return htmlPath;
    }

    public async Task<string> ExportStressTestPdfAsync(StressTestResultDto result, string outputPath, bool watermark = false, bool maskSensitiveData = false)
    {
        SystemInfo? system = null;
        if (_hardwareService != null)
        {
            try { system = await _hardwareService.GetSystemInfoAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[ReportService] Stress PDF system info failed: {ex.Message}"); }
        }
        system ??= new SystemInfo(
            maskSensitiveData ? ReportPrivacyHelper.MaskSerial(Environment.MachineName) : Environment.MachineName,
            "N/A", "N/A", "N/A", Environment.OSVersion.ToString());
        system = ReportPrivacyHelper.MaybeMask(system, maskSensitiveData);

        return await Task.Run(() =>
        {
            var pdfPath = Path.ChangeExtension(outputPath, ".pdf");
            var dir = Path.GetDirectoryName(pdfPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            GenerateStressTestPdfDocument(result, system, pdfPath, watermark);
            return pdfPath;
        });
    }

    // ===================== STRESS TEST HTML =====================

    private string GenerateStressTestHtmlReport(StressTestResultDto result, SystemInfo system, bool watermark = false)
    {
        var elapsed = TimeSpan.FromSeconds(result.ElapsedSeconds);
        var verdict = GetStressTestVerdict(result);
        var verdictColor = verdict.Item2;
        var verdictText = verdict.Item1;
        var recommendations = GetStressTestRecommendations(result);

        var sb = new StringBuilder();
        sb.AppendLine($@"<!DOCTYPE html>
<html lang=""vi"">
<head>
<meta charset=""UTF-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
<title>Báo Cáo Stress Test Pin - {EscapeHtml(system.Model)}</title>
<style>
* {{ margin: 0; padding: 0; box-sizing: border-box; }}
body {{ 
    font-family: 'Segoe UI', -apple-system, BlinkMacSystemFont, sans-serif; 
    background: #fff; color: {ReportColors.Text}; line-height: 1.5; font-size: 14px;
}}
.page {{ max-width: 800px; margin: 0 auto; padding: 40px 32px; }}
.header {{
    display: flex; justify-content: space-between; align-items: flex-start;
    padding-bottom: 20px; border-bottom: 2px solid {ReportColors.Text}; margin-bottom: 24px;
}}
.header-left h1 {{ font-size: 20px; font-weight: 700; margin-bottom: 4px; }}
.header-left .subtitle {{ font-size: 12px; color: {ReportColors.TextMuted}; }}
.header-right {{ text-align: right; }}
.header-right .date {{ font-size: 13px; }}
.header-right .serial {{ font-size: 11px; color: {ReportColors.TextMuted}; }}
.section-title {{
    font-size: 12px; font-weight: 600; color: {ReportColors.TextSecondary};
    text-transform: uppercase; letter-spacing: 0.5px; margin-bottom: 12px;
}}
.device-info {{ margin-bottom: 20px; }}
.device-grid {{ display: grid; grid-template-columns: repeat(2, 1fr); gap: 8px 24px; }}
.device-item {{ display: flex; gap: 8px; font-size: 13px; }}
.device-item .label {{ color: {ReportColors.TextMuted}; }}
.device-item .value {{ font-weight: 500; }}

/* Summary Cards */
.summary-grid {{
    display: grid; grid-template-columns: repeat(3, 1fr); gap: 16px; margin-bottom: 24px;
}}
.summary-card {{
    border: 1px solid {ReportColors.Border}; border-radius: 8px; padding: 16px; text-align: center;
}}
.summary-card .card-value {{ font-size: 28px; font-weight: 700; margin: 4px 0; }}
.summary-card .card-label {{ font-size: 11px; color: {ReportColors.TextMuted}; text-transform: uppercase; }}
.summary-card .card-sub {{ font-size: 12px; color: {ReportColors.TextSecondary}; margin-top: 4px; }}

/* Verdict */
.verdict-box {{
    border: 2px solid {verdictColor}; border-radius: 8px; padding: 20px;
    margin-bottom: 24px; display: flex; justify-content: space-between; align-items: center;
}}
.verdict-box .verdict-label {{ font-size: 13px; font-weight: 600; }}
.verdict-box .verdict-value {{ font-size: 24px; font-weight: 700; color: {verdictColor}; }}
.verdict-box .verdict-detail {{ font-size: 12px; color: {ReportColors.TextSecondary}; margin-top: 4px; }}

/* Charts */
.chart-section {{ margin-bottom: 24px; }}
.chart-container {{
    border: 1px solid {ReportColors.Border}; border-radius: 8px; padding: 16px;
    background: {ReportColors.Background};
}}
.chart-row {{ display: grid; grid-template-columns: 1fr 1fr; gap: 16px; margin-bottom: 24px; }}

/* Log Table */
.log-table {{ width: 100%; border-collapse: collapse; font-size: 12px; }}
.log-table th {{
    background: {ReportColors.Background}; border: 1px solid {ReportColors.Border};
    padding: 8px 10px; text-align: left; font-weight: 600; font-size: 11px;
}}
.log-table td {{ border: 1px solid {ReportColors.Border}; padding: 8px 10px; }}
.log-table tr:hover td {{ background: {ReportColors.Background}; }}

/* Recommendations */
.rec-section {{ margin-top: 24px; }}
.rec-card {{
    border: 1px solid {ReportColors.Border}; border-radius: 8px; padding: 16px;
    margin-bottom: 12px; background: #fefce8;
}}
.rec-card.tip {{ background: #f0fdf4; }}
.rec-card .rec-title {{ font-weight: 600; font-size: 13px; margin-bottom: 6px; }}
.rec-card .rec-text {{ font-size: 12px; color: {ReportColors.TextSecondary}; line-height: 1.6; }}
.rec-card .rec-link {{
    display: inline-block; margin-top: 8px; font-size: 11px; color: {ReportColors.Success};
    text-decoration: none; border: 1px solid {ReportColors.Success}; border-radius: 4px;
    padding: 4px 10px;
}}
.rec-card .rec-link:hover {{ background: {ReportColors.Success}; color: #fff; }}

/* Footer */
.footer {{
    margin-top: 32px; padding-top: 16px; border-top: 1px solid {ReportColors.Border};
    font-size: 11px; color: {ReportColors.TextMuted}; text-align: center;
}}

@media print {{
    body {{ font-size: 12px; }}
    .page {{ max-width: 100%; padding: 20px; }}
    .rec-card .rec-link {{ border: none; padding: 0; }}
}}
@media (max-width: 600px) {{
    .page {{ padding: 20px 16px; }}
    .header {{ flex-direction: column; gap: 12px; }}
    .summary-grid {{ grid-template-columns: 1fr; }}
    .chart-row {{ grid-template-columns: 1fr; }}
}}
</style>
</head>
<body>
<div class=""page"">
    <!-- Header -->
    <div class=""header"">
        <div class=""header-brand"" style=""display:flex;align-items:center;gap:12px"">
            {ReportHtmlLogoBlock(40)}
            <div class=""header-left"">
                <h1>{EscapeHtml(ReportBrandName(_localization.Get("report.stress.title")))}</h1>
                <div class=""subtitle"">{EscapeHtml(ReportBrandSubtitle(_localization.Get("report.stress.title"), _localization.Get("report.stress.subtitle")))}</div>
            </div>
        </div>
        <div class=""header-right"">
            <div class=""date"">{result.StartTime:dd/MM/yyyy HH:mm}</div>
            <div class=""serial"">S/N: {EscapeHtml(system.SerialNumber)}</div>
        </div>
    </div>

    <!-- Device Info -->
    <div class=""device-info"">
        <div class=""section-title"">Thông tin thiết bị</div>
        <div class=""device-grid"">
            <div class=""device-item""><span class=""label"">Nhà sản xuất:</span><span class=""value"">{EscapeHtml(system.Manufacturer)}</span></div>
            <div class=""device-item""><span class=""label"">Model:</span><span class=""value"">{EscapeHtml(system.Model)}</span></div>
            <div class=""device-item""><span class=""label"">BIOS:</span><span class=""value"">{EscapeHtml(system.BiosVersion)}</span></div>
            <div class=""device-item""><span class=""label"">OS:</span><span class=""value"">{EscapeHtml(system.OsVersion)}</span></div>
        </div>
    </div>

    <!-- Test Parameters -->
    <div class=""device-info"">
        <div class=""section-title"">Tham số kiểm tra</div>
        <div class=""device-grid"">
            <div class=""device-item""><span class=""label"">Bắt đầu:</span><span class=""value"">{result.StartTime:HH:mm:ss dd/MM/yyyy}</span></div>
            <div class=""device-item""><span class=""label"">Kết thúc:</span><span class=""value"">{result.LastUpdateTime:HH:mm:ss dd/MM/yyyy}</span></div>
            <div class=""device-item""><span class=""label"">Pin ban đầu:</span><span class=""value"">{result.StartChargePercent}%</span></div>
            <div class=""device-item""><span class=""label"">Trạng thái:</span><span class=""value"">{(result.IsCompleted ? "✅ Hoàn tất" : "⚠️ Bị gián đoạn")}</span></div>
        </div>
    </div>

    <!-- Verdict -->
    <div class=""verdict-box"">
        <div>
            <div class=""verdict-label"">ĐÁNH GIÁ THỜI LƯỢNG PIN</div>
            <div class=""verdict-detail"">Dựa trên tải công việc thực tế</div>
        </div>
        <div class=""verdict-value"">{verdictText}</div>
    </div>

    <!-- Summary Cards -->
    <div class=""summary-grid"">
        <div class=""summary-card"">
            <div class=""card-label"">Thời lượng ước tính</div>
            <div class=""card-value"" style=""color:{verdictColor}"">{result.FormatEstimatedRuntime()}</div>
            <div class=""card-sub"">từ 100% → 0%</div>
        </div>
        <div class=""summary-card"">
            <div class=""card-label"">Thời gian test</div>
            <div class=""card-value"">{result.FormatElapsed()}</div>
            <div class=""card-sub"">Xả {result.DrainedPercent}% pin</div>
        </div>
        <div class=""summary-card"">
            <div class=""card-label"">Công suất trung bình</div>
            <div class=""card-value"">{result.AverageWattage:F1}W</div>
            <div class=""card-sub"">{GetPowerAssessment(result.AverageWattage)}</div>
        </div>
    </div>");

        // Charts
        sb.AppendLine(@"    <!-- Charts -->");
        sb.AppendLine(@"    <div class=""chart-row"">");
        
        // Battery drain chart
        sb.AppendLine(@"        <div class=""chart-container"">");
        sb.AppendLine(@"            <div class=""section-title"">Biểu đồ xả pin (%)</div>");
        sb.AppendLine(GenerateSvgLineChart(result, "charge"));
        sb.AppendLine(@"        </div>");

        // Power chart
        sb.AppendLine(@"        <div class=""chart-container"">");
        sb.AppendLine(@"            <div class=""section-title"">Công suất tiêu thụ (W)</div>");
        sb.AppendLine(GenerateSvgLineChart(result, "power"));
        sb.AppendLine(@"        </div>");
        sb.AppendLine(@"    </div>");

        // Log table
        sb.AppendLine(@"    <div class=""chart-section"">
        <div class=""section-title"">Nhật ký chi tiết</div>
        <table class=""log-table"">
            <thead>
                <tr>
                    <th>#</th>
                    <th>Thời gian</th>
                    <th>Pin (%)</th>
                    <th>Công suất (W)</th>
                    <th>Tác vụ</th>
                </tr>
            </thead>
            <tbody>");

        int idx = 1;
        foreach (var entry in result.LogEntries)
        {
            var sinceStart = entry.Time - result.StartTime;
            sb.AppendLine($@"                <tr>
                    <td style=""color:{ReportColors.TextMuted}"">{idx}</td>
                    <td>{sinceStart:hh\:mm\:ss}</td>
                    <td><strong>{entry.ChargePercent}%</strong></td>
                    <td>{entry.Wattage:F1}W</td>
                    <td>{EscapeHtml(entry.Task)}</td>
                </tr>");
            idx++;
        }

        sb.AppendLine(@"            </tbody>
        </table>
    </div>");

        // Recommendations
        if (recommendations.Count > 0)
        {
            sb.AppendLine(@"    <!-- Recommendations -->
    <div class=""rec-section"">
        <div class=""section-title"">💡 Khuyến nghị từ chuyên gia</div>");

            foreach (var rec in recommendations)
            {
                var cardClass = rec.IsPositive ? "rec-card tip" : "rec-card";
                sb.AppendLine($@"        <div class=""{cardClass}"">
            <div class=""rec-title"">{EscapeHtml(rec.Title)}</div>
            <div class=""rec-text"">{EscapeHtml(rec.Description)}</div>");
                if (!string.IsNullOrEmpty(rec.LinkUrl) &&
                    Uri.TryCreate(rec.LinkUrl, UriKind.Absolute, out var linkUri) &&
                    string.Equals(linkUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                {
                    sb.AppendLine($@"            <a class=""rec-link"" href=""{EscapeHtml(linkUri.AbsoluteUri)}"" target=""_blank"" rel=""noopener noreferrer"">{EscapeHtml(rec.LinkText)} →</a>");
                }
                sb.AppendLine(@"        </div>");
            }

            sb.AppendLine(@"    </div>");
        }

        // Footer
        sb.AppendLine($@"
    <!-- Footer -->
    <div class=""footer"">
        {EscapeHtml(ReportFooterBrand)} • Báo cáo stress test tạo lúc {DateTime.Now:dd/MM/yyyy HH:mm}
    </div>
</div>
</body>
</html>");

        return sb.ToString();
    }

    // ===================== SVG CHARTS =====================

    private static string GenerateSvgLineChart(StressTestResultDto result, string type)
    {
        if (result.LogEntries.Count < 2) return "<p style='color:#999;font-size:12px;text-align:center'>Không đủ dữ liệu để vẽ biểu đồ</p>";

        const int W = 340, H = 160, padL = 40, padR = 10, padT = 10, padB = 25;
        var plotW = W - padL - padR;
        var plotH = H - padT - padB;

        var entries = result.LogEntries;
        var startTime = entries.First().Time;
        var endTime = entries.Last().Time;
        var totalSeconds = Math.Max((endTime - startTime).TotalSeconds, 1);

        double minVal, maxVal;
        if (type == "charge")
        {
            minVal = entries.Min(e => e.ChargePercent);
            maxVal = entries.Max(e => e.ChargePercent);
            if (maxVal - minVal < 5) { minVal = Math.Max(0, minVal - 5); maxVal = Math.Min(100, maxVal + 5); }
        }
        else
        {
            minVal = 0;
            maxVal = Math.Max(entries.Max(e => e.Wattage), 1);
            maxVal = Math.Ceiling(maxVal / 5) * 5; // Round up to nearest 5
        }
        var range = Math.Max(maxVal - minVal, 1);

        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine(string.Create(inv, $@"<svg width=""100%"" viewBox=""0 0 {W} {H}"" xmlns=""http://www.w3.org/2000/svg"">"));

        // Grid lines
        for (int i = 0; i <= 4; i++)
        {
            var y = padT + plotH * i / 4.0;
            var val = maxVal - range * i / 4.0;
            sb.AppendLine(string.Create(inv, $@"<line x1=""{padL}"" y1=""{y:F0}"" x2=""{padL + plotW}"" y2=""{y:F0}"" stroke=""#e5e7eb"" stroke-width=""0.5""/>"));
            sb.AppendLine(string.Create(inv, $@"<text x=""{padL - 4}"" y=""{y + 4:F0}"" text-anchor=""end"" fill=""#999"" font-size=""9"">{val:F0}</text>"));
        }

        // X-axis labels
        var totalMin = totalSeconds / 60;
        for (int i = 0; i <= 4; i++)
        {
            var x = padL + plotW * i / 4.0;
            var min = totalMin * i / 4;
            sb.AppendLine(string.Create(inv, $@"<text x=""{x:F0}"" y=""{H - 4}"" text-anchor=""middle"" fill=""#999"" font-size=""9"">{min:F0}m</text>"));
        }

        // Line path
        var color = type == "charge" ? "#3b82f6" : "#f59e0b";
        var points = new StringBuilder();
        foreach (var entry in entries)
        {
            var x = padL + ((entry.Time - startTime).TotalSeconds / totalSeconds) * plotW;
            var val = type == "charge" ? entry.ChargePercent : entry.Wattage;
            var y = padT + plotH - ((val - minVal) / range) * plotH;
            points.Append(string.Create(inv, $"{x:F1},{y:F1} "));
        }

        // Fill area
        var lastX = padL + plotW;
        sb.AppendLine(string.Create(inv, $@"<polygon points=""{padL:F1},{padT + plotH:F0} {points}{lastX:F1},{padT + plotH:F0}"" fill=""{color}"" fill-opacity=""0.1""/>"));
        sb.AppendLine(string.Create(inv, $@"<polyline points=""{points}"" fill=""none"" stroke=""{color}"" stroke-width=""2""/>"));

        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    // ===================== STRESS TEST PDF =====================

    private void GenerateStressTestPdfDocument(StressTestResultDto result, SystemInfo system, string outputPath, bool watermark = false)
    {
        var verdict = GetStressTestVerdict(result);
        var elapsed = TimeSpan.FromSeconds(result.ElapsedSeconds);
        var recommendations = GetStressTestRecommendations(result);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Segoe UI").FontColor(ReportColors.Text));

                // Header
                page.Header().PaddingBottom(20).BorderBottom(2).BorderColor(ReportColors.Text).Row(row =>
                {
                    var logo = ReportLogoBytes;
                    if (logo is { Length: > 0 })
                    {
                        row.ConstantItem(ReportLogoWidth).Height(40).AlignMiddle().Image(logo).FitArea();
                        row.ConstantItem(12);
                    }
                    row.RelativeItem().AlignMiddle().Column(col =>
                    {
                        AddPdfBranding(col, _localization.Get("report.stress.title"), _localization.Get("report.stress.subtitle"));
                    });
                    row.ConstantItem(150).AlignRight().Column(col =>
                    {
                        col.Item().Text(result.StartTime.ToString("dd/MM/yyyy HH:mm")).FontSize(10).AlignRight();
                        col.Item().Text($"S/N: {system.SerialNumber}").FontSize(9).FontColor(ReportColors.TextMuted).AlignRight();
                    });
                });

                // Content 
                page.Content().PaddingTop(15).Column(column =>
                {
                    // Device Info
                    column.Item().PaddingBottom(12).Column(info =>
                    {
                        info.Item().Text(_localization.Get("report.export.deviceInfo")).FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                        info.Item().PaddingTop(6).Table(table =>
                        {
                            table.ColumnsDefinition(cols => { cols.RelativeColumn(); cols.RelativeColumn(); });
                            table.Cell().Padding(3).Text(t => { t.Span("Nhà sản xuất: ").FontColor(ReportColors.TextMuted); t.Span(system.Manufacturer).Bold(); });
                            table.Cell().Padding(3).Text(t => { t.Span("Model: ").FontColor(ReportColors.TextMuted); t.Span(system.Model).Bold(); });
                            table.Cell().Padding(3).Text(t => { t.Span("BIOS: ").FontColor(ReportColors.TextMuted); t.Span(system.BiosVersion); });
                            table.Cell().Padding(3).Text(t => { t.Span("OS: ").FontColor(ReportColors.TextMuted); t.Span(system.OsVersion); });
                        });
                    });

                    // Test Parameters
                    column.Item().PaddingBottom(12).Column(info =>
                    {
                        info.Item().Text("THAM SỐ KIỂM TRA").FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                        info.Item().PaddingTop(6).Table(table =>
                        {
                            table.ColumnsDefinition(cols => { cols.RelativeColumn(); cols.RelativeColumn(); });
                            table.Cell().Padding(3).Text(t => { t.Span("Bắt đầu: ").FontColor(ReportColors.TextMuted); t.Span(result.StartTime.ToString("HH:mm:ss dd/MM/yyyy")); });
                            table.Cell().Padding(3).Text(t => { t.Span("Kết thúc: ").FontColor(ReportColors.TextMuted); t.Span(result.LastUpdateTime.ToString("HH:mm:ss dd/MM/yyyy")); });
                            table.Cell().Padding(3).Text(t => { t.Span("Pin ban đầu: ").FontColor(ReportColors.TextMuted); t.Span($"{result.StartChargePercent}%"); });
                            table.Cell().Padding(3).Text(t => { t.Span("Trạng thái: ").FontColor(ReportColors.TextMuted); t.Span(result.IsCompleted ? "Hoàn tất" : "Bị gián đoạn"); });
                        });
                    });

                    // Verdict
                    column.Item().PaddingBottom(15).Border(2).BorderColor(verdict.Item2)
                        .Padding(12).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("ĐÁNH GIÁ THỜI LƯỢNG PIN").FontSize(11).Bold();
                            c.Item().Text("Dựa trên tải công việc thực tế").FontSize(9).FontColor(ReportColors.TextMuted);
                        });
                        row.ConstantItem(120).AlignRight().Text(verdict.Item1).FontSize(20).Bold().FontColor(verdict.Item2);
                    });

                    // Summary Stats
                    column.Item().PaddingBottom(15).Table(table =>
                    {
                        table.ColumnsDefinition(cols => { cols.RelativeColumn(); cols.RelativeColumn(); cols.RelativeColumn(); });

                        // Row 1 - Labels
                        table.Cell().Border(1).BorderColor(ReportColors.Border).Background(ReportColors.Background)
                            .Padding(8).Column(c => {
                                c.Item().AlignCenter().Text("Thời lượng ước tính").FontSize(9).FontColor(ReportColors.TextMuted);
                                c.Item().AlignCenter().Text(result.FormatEstimatedRuntime()).FontSize(18).Bold().FontColor(verdict.Item2);
                                c.Item().AlignCenter().Text("từ 100% → 0%").FontSize(8).FontColor(ReportColors.TextMuted);
                            });
                        table.Cell().Border(1).BorderColor(ReportColors.Border).Background(ReportColors.Background)
                            .Padding(8).Column(c => {
                                c.Item().AlignCenter().Text("Thời gian test").FontSize(9).FontColor(ReportColors.TextMuted);
                                c.Item().AlignCenter().Text(result.FormatElapsed()).FontSize(18).Bold();
                                c.Item().AlignCenter().Text($"Xả {result.DrainedPercent}% pin").FontSize(8).FontColor(ReportColors.TextMuted);
                            });
                        table.Cell().Border(1).BorderColor(ReportColors.Border).Background(ReportColors.Background)
                            .Padding(8).Column(c => {
                                c.Item().AlignCenter().Text("Công suất TB").FontSize(9).FontColor(ReportColors.TextMuted);
                                c.Item().AlignCenter().Text($"{result.AverageWattage:F1}W").FontSize(18).Bold();
                                c.Item().AlignCenter().Text(GetPowerAssessment(result.AverageWattage)).FontSize(8).FontColor(ReportColors.TextMuted);
                            });
                    });

                    // Log Table
                    column.Item().Text("NHẬT KÝ CHI TIẾT").FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                    column.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(25);
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(1);
                            cols.RelativeColumn(1);
                            cols.RelativeColumn(1.5f);
                        });

                        table.Header(header =>
                        {
                            var headerStyle = (IContainer c) => c.Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border).Padding(5);
                            headerStyle(header.Cell()).Text("#").Bold().FontSize(8);
                            headerStyle(header.Cell()).Text("Thời gian").Bold().FontSize(8);
                            headerStyle(header.Cell()).Text("Pin (%)").Bold().FontSize(8);
                            headerStyle(header.Cell()).Text("Công suất").Bold().FontSize(8);
                            headerStyle(header.Cell()).Text("Tác vụ").Bold().FontSize(8);
                        });

                        int i = 1;
                        foreach (var entry in result.LogEntries)
                        {
                            var since = entry.Time - result.StartTime;
                            table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(4).Text(i.ToString()).FontSize(8).FontColor(ReportColors.TextMuted);
                            table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(4).Text(since.ToString(@"hh\:mm\:ss")).FontSize(8);
                            table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(4).Text($"{entry.ChargePercent}%").FontSize(8).Bold();
                            table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(4).Text($"{entry.Wattage:F1}W").FontSize(8);
                            table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(4).Text(entry.Task).FontSize(8).FontColor(ReportColors.TextSecondary);
                            i++;
                        }
                    });

                    // Recommendations
                    if (recommendations.Count > 0)
                    {
                        column.Item().PaddingTop(20).Text("KHUYẾN NGHỊ TỪ CHUYÊN GIA").FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                        foreach (var rec in recommendations)
                        {
                            column.Item().PaddingTop(8).Border(1).BorderColor(ReportColors.Border)
                                .Background(rec.IsPositive ? "#f0fdf4" : "#fefce8")
                                .Padding(10).Column(c =>
                                {
                                    c.Item().Text(rec.Title).FontSize(10).Bold();
                                    c.Item().PaddingTop(4).Text(rec.Description).FontSize(9).FontColor(ReportColors.TextSecondary).LineHeight(1.5f);
                                    if (!string.IsNullOrEmpty(rec.LinkUrl))
                                    {
                                        c.Item().PaddingTop(6).Text(t =>
                                        {
                                            t.Span($"{rec.LinkText}: ").FontSize(8).FontColor(ReportColors.Success);
                                            t.Span(rec.LinkUrl).FontSize(8).FontColor(ReportColors.Success);
                                        });
                                    }
                                });
                        }
                    }
                });

                // Footer
                page.Footer().PaddingTop(10).BorderTop(1).BorderColor(ReportColors.Border).PaddingTop(8).Row(row =>
                {
                    row.RelativeItem().Text($"{ReportFooterBrand} • Báo cáo stress test tạo lúc {DateTime.Now:dd/MM/yyyy HH:mm}")
                        .FontSize(8).FontColor(ReportColors.TextMuted);
                    row.ConstantItem(80).AlignRight().Text(x =>
                    {
                        x.Span("Trang ").FontSize(8).FontColor(ReportColors.TextMuted);
                        x.CurrentPageNumber().FontSize(8).FontColor(ReportColors.TextMuted);
                        x.Span("/").FontSize(8).FontColor(ReportColors.TextMuted);
                        x.TotalPages().FontSize(8).FontColor(ReportColors.TextMuted);
                    });
                });
            });
        }).GeneratePdf(outputPath);
    }

    // ===================== VERDICT & RECOMMENDATIONS =====================

    private static (string, string) GetStressTestVerdict(StressTestResultDto result)
    {
        var runtimeMinutes = result.EstimatedTotalRuntimeMinutes;
        if (runtimeMinutes <= 0) return ("CHƯA XÁC ĐỊNH", ReportColors.Neutral);
        if (runtimeMinutes >= 360) return ("XUẤT SẮC", ReportColors.Success);   // 6h+
        if (runtimeMinutes >= 240) return ("TỐT", ReportColors.Success);        // 4h+
        if (runtimeMinutes >= 180) return ("KHÁ", "#2563eb");                   // 3h+
        if (runtimeMinutes >= 120) return ("TRUNG BÌNH", ReportColors.Warning); // 2h+
        return ("YẾU", ReportColors.Error);                                     // <2h
    }

    private static string GetPowerAssessment(double avgWattage)
    {
        if (avgWattage <= 10) return "Rất tiết kiệm";
        if (avgWattage <= 20) return "Tiết kiệm";
        if (avgWattage <= 30) return "Bình thường";
        if (avgWattage <= 45) return "Khá cao";
        return "Rất cao";
    }

    private static List<StressTestRecommendation> GetStressTestRecommendations(StressTestResultDto result)
    {
        var recs = new List<StressTestRecommendation>();
        var runtimeHours = result.EstimatedTotalRuntimeMinutes / 60.0;

        // Always: positive tip if battery is good
        if (runtimeHours >= 4)
        {
            recs.Add(new StressTestRecommendation
            {
                Title = "✅ Pin laptop bạn rất tốt",
                Description = $"Thời lượng ước tính {runtimeHours:F1} giờ là mức tốt cho sử dụng hàng ngày. " +
                    "Để duy trì tuổi thọ pin, nên sạc trong khoảng 20-80% và tránh để pin ở mức 0% thường xuyên.",
                IsPositive = true
            });
        }

        // Runtime < 3h: suggest powerbank
        if (runtimeHours > 0 && runtimeHours < 3)
        {
            recs.Add(new StressTestRecommendation
            {
                Title = "🔌 Nên trang bị sạc dự phòng laptop",
                Description = $"Với thời lượng ước tính chỉ {runtimeHours:F1} giờ, bạn có thể gặp khó khăn khi làm việc " +
                    "xa ổ cắm. Sạc dự phòng PD 65W (20.000mAh trở lên) có thể kéo dài thêm 2-4 giờ sử dụng — " +
                    "rất phù hợp cho di chuyển và làm việc tại quán café."
            });
        }

        // Runtime < 2h: suggest replacement battery
        if (runtimeHours > 0 && runtimeHours < 2)
        {
            recs.Add(new StressTestRecommendation
            {
                Title = "⚠️ Cân nhắc thay pin mới",
                Description = $"Thời lượng {runtimeHours:F1} giờ cho thấy pin đã chai đáng kể. " +
                    "Pin laptop thường có tuổi thọ 2-4 năm (300-500 chu kỳ sạc). " +
                    "Thay pin chính hãng sẽ giúp phục hồi thời lượng gần như ban đầu " +
                    "và an toàn hơn so với pin tương thích không rõ nguồn gốc."
            });
        }

        // High power draw
        if (result.AverageWattage > 35)
        {
            recs.Add(new StressTestRecommendation
            {
                Title = "⚡ Máy tiêu thụ điện năng cao",
                Description = $"Công suất trung bình {result.AverageWattage:F1}W khá cao. Nếu bạn thường sử dụng các tác vụ nặng, " +
                    "hãy đảm bảo sử dụng adapter sạc chính hãng đúng công suất (thường 65W-135W tùy máy). " +
                    "Adapter kém chất lượng có thể gây sạc chậm và ảnh hưởng tuổi thọ pin."
            });
        }

        // General battery care tip
        recs.Add(new StressTestRecommendation
        {
            Title = "💡 Mẹo chăm sóc pin laptop",
            Description = "• Tránh sạc qua đêm liên tục — nhiều hãng có tính năng giới hạn sạc 80%\n" +
                "• Không sử dụng laptop trên bề mặt mềm (giường, gối) — ảnh hưởng tản nhiệt\n" +
                "• Sử dụng đế tản nhiệt nếu chạy các ứng dụng nặng thường xuyên\n" +
                "• Tháo sạc khi pin đầy nếu laptop của bạn không có Battery Management",
            IsPositive = true
        });

        return recs;
    }

    private class StressTestRecommendation
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string LinkText { get; set; } = "";
        public string LinkUrl { get; set; } = "";
        public bool IsPositive { get; set; }
    }
}
