using System.Text;
using System.Text.Json;
using LaptopTesterPro.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{

    /// <summary>
    /// Generate Quick Test PDF report with only Quick Test results.
    /// </summary>
    public async Task<string> GenerateQuickReportPdfAsync(QuickTestSession session, string outputPath, bool watermark = false, bool maskSensitiveData = false)
    {
        session = ReportPrivacyHelper.MaybeMask(session, maskSensitiveData);
        return await Task.Run(() =>
        {
            var pdfPath = Path.ChangeExtension(outputPath, ".pdf");
            var dir = Path.GetDirectoryName(pdfPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            GenerateQuickPdfDocument(session, pdfPath, watermark);
            return pdfPath;
        });
    }

    /// <summary>
    /// Generate Quick Test HTML report with only Quick Test results.
    /// </summary>
    public async Task<string> GenerateQuickReportHtmlAsync(QuickTestSession session, string outputPath, bool watermark = false, bool maskSensitiveData = false)
    {
        session = ReportPrivacyHelper.MaybeMask(session, maskSensitiveData);
        var html = GenerateQuickHtmlReport(session, watermark);
        var htmlPath = Path.ChangeExtension(outputPath, ".html");
        var dir = Path.GetDirectoryName(htmlPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(htmlPath, html);
        return htmlPath;
    }

    private string ResolveQuickVerdictColor(QuickTestSession session)
    {
        var results = session.Results;
        var hasFailedCritical = results?.Any(r =>
            string.Equals(EvaluationService.NormalizeStatus(r.Status), "Failed", StringComparison.OrdinalIgnoreCase) &&
            VerdictBands.IsCriticalTestName(r.TestName)) ?? false;

        double completionRate = 0;
        if (results is { Count: > 0 })
        {
            var testedCount = results.Count(r =>
                EvaluationService.NormalizeStatus(r.Status) is "Passed" or "Warning" or "Failed");
            var denominator = Math.Max(EvaluationService.TestPoints.Count, results.Count);
            completionRate = (double)testedCount / denominator * 100;
        }

        return EvaluationService.GetVerdictColorCore(session.Score, hasFailedCritical, completionRate);
    }

    private string ResolveQuickVerdictText(string? verdict)
    {
        if (string.IsNullOrWhiteSpace(verdict)) return string.Empty;
        if (verdict.StartsWith("evaluation.", StringComparison.Ordinal))
        {
            var localized = _localization.Get(verdict);
            if (!string.IsNullOrEmpty(localized) && localized != verdict)
                return localized;
        }
        return verdict;
    }

    private string FormatDeductionReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return string.Empty;
        var parts = reason.Split('|');
        if (parts.Length >= 3 && parts[0].StartsWith("evaluation.deduction.", StringComparison.Ordinal))
        {
            var testKey = $"evaluation.testName.{parts[1].ToLowerInvariant()}";
            var testDisplay = _localization.Get(testKey);
            if (string.IsNullOrEmpty(testDisplay) || testDisplay == testKey)
            {
                testDisplay = GetQuickTestNameLocalized(parts[1]);
            }

            var fmt = _localization.Get(parts[0]);
            if (!string.IsNullOrEmpty(fmt) && fmt != parts[0])
                return string.Format(fmt, testDisplay, parts[2]);

            return $"{testDisplay} (-{parts[2]} pts)";
        }
        return reason;
    }

    private string GetQuickTestNameLocalized(string testName) =>
        string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase)
            ? testName
            : GetQuickTestNameVi(testName);

    private void GenerateQuickPdfDocument(QuickTestSession session, string outputPath, bool watermark = false)
    {
        var verdictColor = ResolveQuickVerdictColor(session);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Segoe UI").FontColor(ReportColors.Text));
                
                page.Header().Element(c => QuickPdfHeader(c, session));
                page.Content().Element(c => QuickPdfContent(c, session, verdictColor));
                page.Footer().Element(c => QuickPdfFooter(c, session));
            });
        }).GeneratePdf(outputPath);
    }

    private void QuickPdfHeader(IContainer container, QuickTestSession session)
    {
        container.PaddingBottom(20).BorderBottom(2).BorderColor(ReportColors.Text).Row(row =>
        {
            var logo = ReportLogoBytes;
            if (logo is { Length: > 0 })
            {
                row.ConstantItem(ReportLogoWidth).Height(40).AlignMiddle().Image(logo).FitArea();
                row.ConstantItem(12);
            }
            row.RelativeItem().AlignMiddle().Column(col =>
            {
                AddPdfBranding(col, _localization.Get("report.quick.title"), _localization.Get("report.quick.subtitle"));
            });
            row.ConstantItem(150).AlignRight().Column(col =>
            {
                col.Item().Text(session.Date.ToString("dd/MM/yyyy HH:mm")).FontSize(10).AlignRight();
                col.Item().Text(session.MachineName).FontSize(9).FontColor(ReportColors.TextMuted).AlignRight();
            });
        });
    }

    private void QuickPdfContent(IContainer container, QuickTestSession session, string verdictColor)
    {
        var isEn = string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);

        container.PaddingTop(15).Column(column =>
        {
            // Hardware Summary
            column.Item().PaddingBottom(15).Column(info =>
            {
                info.Item().Text(_localization.Get("report.quick.hardware")).FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                info.Item().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn();
                        cols.RelativeColumn();
                    });
                    
                    table.Cell().Padding(4).Text(t => { t.Span(isEn ? "Device: " : "Máy: ").FontColor(ReportColors.TextMuted); t.Span($"{session.Hardware.Manufacturer} {session.Hardware.Model}".Trim() is var m && m.Length > 0 ? m : "N/A").Bold(); });
                    table.Cell().Padding(4).Text(t => { t.Span("S/N: ").FontColor(ReportColors.TextMuted); t.Span(session.Hardware.SerialNumber is var sn && !string.IsNullOrEmpty(sn) ? sn : "N/A"); });
                    table.Cell().Padding(4).Text(t => { t.Span("CPU: ").FontColor(ReportColors.TextMuted); t.Span(session.Hardware.CPU ?? "N/A").Bold(); });
                    table.Cell().Padding(4).Text(t => { t.Span("RAM: ").FontColor(ReportColors.TextMuted); t.Span(session.Hardware.RAM ?? "N/A").Bold(); });
                    table.Cell().Padding(4).Text(t => { t.Span("GPU: ").FontColor(ReportColors.TextMuted); t.Span(session.Hardware.GPU ?? "N/A"); });
                    table.Cell().Padding(4).Text(t => { t.Span(isEn ? "Storage: " : "Ổ cứng: ").FontColor(ReportColors.TextMuted); t.Span($"{session.Hardware.Storage} ({session.Hardware.StorageType})"); });
                    table.Cell().Padding(4).Text(t => { t.Span(isEn ? "Display: " : "Màn hình: ").FontColor(ReportColors.TextMuted); t.Span(session.Hardware.Display ?? "N/A"); });
                    table.Cell().Padding(4).Text(t => { t.Span(isEn ? "Battery: " : "Pin: ").FontColor(ReportColors.TextMuted); t.Span(session.Hardware.Battery ?? "N/A"); });
                    table.Cell().ColumnSpan(2).Padding(4).Text(t => { t.Span(isEn ? "OS: " : "Hệ điều hành: ").FontColor(ReportColors.TextMuted); t.Span(session.Hardware.OS ?? "N/A"); });
                });
            });

            // Score Summary
            column.Item().PaddingBottom(15).Border(1).BorderColor(ReportColors.Border).Column(summary =>
            {
                summary.Item().Background(ReportColors.Background).Padding(12).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text(isEn ? "EVALUATION SCORE" : "ĐIỂM ĐÁNH GIÁ").FontSize(11).Bold();
                        c.Item().PaddingTop(4).Text(isEn ? $"{session.Score}/100 pts" : $"{session.Score}/100 điểm").FontSize(18).Bold()
                            .FontColor(verdictColor);
                    });
                    row.ConstantItem(200).AlignRight().Column(c =>
                    {
                        c.Item().Text(ResolveQuickVerdictText(session.Verdict)).FontSize(16).Bold().FontColor(verdictColor);
                    });
                });
            });

            // Test Results Table
            var testCount = session.Results?.Count > 0 ? session.Results.Count : 9;
            column.Item().Text(isEn ? $"RESULTS ({testCount} TESTS)" : $"KẾT QUẢ {testCount} BÀI KIỂM TRA").FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
            column.Item().PaddingTop(8).Element(c => QuickPdfTestTable(c, session.Results ?? new List<QuickTestResultItem>()));

            // Deductions Section
            if (session.Deductions?.Any() == true)
            {
                column.Item().PaddingTop(20).Column(deductCol =>
                {
                    deductCol.Item().Text(isEn ? "DEDUCTION DETAILS" : "CHI TIẾT TRỪ ĐIỂM").FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                    deductCol.Item().PaddingTop(8).Border(1).BorderColor(ReportColors.Border)
                        .Background(ReportColors.Background).Padding(10).Column(dc =>
                        {
                            foreach (var d in session.Deductions)
                            {
                                dc.Item().Text(FormatDeductionReason(d.Reason)).FontSize(9).FontColor(ReportColors.TextSecondary);
                            }
                        });
                });
            }
        });
    }

    private void QuickPdfTestTable(IContainer container, List<QuickTestResultItem> results)
    {
        var isEn = string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);

        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(25);      // #
                columns.RelativeColumn(2f);      // Test name
                columns.RelativeColumn(1.2f);    // Result
                columns.ConstantColumn(60);      // Points
                columns.RelativeColumn(2.5f);    // Details
            });

            // Header
            table.Header(header =>
            {
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text("#").Bold().FontSize(9);
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text(isEn ? "Test" : "Bài kiểm tra").Bold().FontSize(9);
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text(isEn ? "Result" : "Kết quả").Bold().FontSize(9);
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text(isEn ? "Points" : "Điểm").Bold().FontSize(9);
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text(isEn ? "Details" : "Chi tiết").Bold().FontSize(9);
            });

            // Rows
            int index = 1;
            foreach (var result in results)
            {
                var status = EvaluationService.NormalizeStatus(result.Status) switch
                {
                    "Passed" => TestStatus.Passed,
                    "Warning" => TestStatus.Warning,
                    "Failed" => TestStatus.Failed,
                    "Skipped" => TestStatus.Skipped,
                    _ => TestStatus.NotStarted
                };
                var statusColor = GetStatusColor(status);
                var statusIcon = GetStatusIcon(status);
                var statusText = GetStatusTextVi(status);
                var testNameDisplay = GetQuickTestNameLocalized(result.TestName);
                
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text(index.ToString()).FontSize(9).FontColor(ReportColors.TextMuted);
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text(testNameDisplay).FontSize(9);
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text($"{statusIcon} {statusText}").FontSize(9).FontColor(statusColor);
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text($"{result.EarnedPoints}/{result.MaxPoints}").FontSize(9).FontColor(ReportColors.TextSecondary);
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text(string.IsNullOrEmpty(result.Details) ? "—" : result.Details).FontSize(9).FontColor(ReportColors.TextSecondary);
                
                index++;
            }
        });
    }

    private void QuickPdfFooter(IContainer container, QuickTestSession session)
    {
        var isEn = string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);

        container.PaddingTop(10).BorderTop(1).BorderColor(ReportColors.Border).PaddingTop(8).Row(row =>
        {
            row.RelativeItem().Text($"{ReportFooterBrand} • {(isEn ? "Quick test report" : "Báo cáo kiểm tra nhanh")} • {session.Date:dd/MM/yyyy HH:mm}")
                .FontSize(8).FontColor(ReportColors.TextMuted);
            row.ConstantItem(80).AlignRight().Text(x =>
            {
                x.Span(isEn ? "Page " : "Trang ").FontSize(8).FontColor(ReportColors.TextMuted);
                x.CurrentPageNumber().FontSize(8).FontColor(ReportColors.TextMuted);
                x.Span("/").FontSize(8).FontColor(ReportColors.TextMuted);
                x.TotalPages().FontSize(8).FontColor(ReportColors.TextMuted);
            });
        });
    }

    private string GenerateQuickHtmlReport(QuickTestSession session, bool watermark = false)
    {
        var isEn = string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);
        var verdictColor = ResolveQuickVerdictColor(session);
        var verdictText = ResolveQuickVerdictText(session.Verdict);
        var results = session.Results ?? new List<QuickTestResultItem>();
        var testCount = results.Count > 0 ? results.Count : 9;

        var sb = new StringBuilder();
        sb.AppendLine($@"<!DOCTYPE html>
<html lang=""{(isEn ? "en" : "vi")}"">
<head>
<meta charset=""UTF-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
<title>{EscapeHtml(_localization.Get("report.quick.title"))} - {EscapeHtml(session.MachineName)}</title>
<style>
* {{ margin: 0; padding: 0; box-sizing: border-box; }}
body {{ 
    font-family: 'Segoe UI', -apple-system, BlinkMacSystemFont, sans-serif; 
    background: #fff; 
    color: {ReportColors.Text}; 
    line-height: 1.5;
    font-size: 14px;
}}
.page {{ max-width: 800px; margin: 0 auto; padding: 40px 32px; }}
.header {{
    display: flex;
    justify-content: space-between;
    align-items: flex-start;
    padding-bottom: 20px;
    border-bottom: 2px solid {ReportColors.Text};
    margin-bottom: 24px;
}}
.header-left h1 {{ font-size: 20px; font-weight: 700; margin-bottom: 4px; }}
.header-left .subtitle {{ font-size: 12px; color: {ReportColors.TextMuted}; }}
.header-right {{ text-align: right; }}
.header-right .date {{ font-size: 13px; }}
.header-right .machine {{ font-size: 11px; color: {ReportColors.TextMuted}; }}
.hardware-info {{
    margin-bottom: 20px;
}}
.hardware-info h2 {{
    font-size: 12px;
    font-weight: 600;
    color: {ReportColors.TextSecondary};
    text-transform: uppercase;
    letter-spacing: 0.5px;
    margin-bottom: 12px;
}}
.hardware-grid {{
    display: grid;
    grid-template-columns: repeat(2, 1fr);
    gap: 8px 24px;
}}
.hardware-item {{ display: flex; gap: 8px; font-size: 13px; }}
.hardware-item .label {{ color: {ReportColors.TextMuted}; }}
.hardware-item .value {{ font-weight: 500; }}
.score-box {{
    border: 1px solid {ReportColors.Border};
    margin-bottom: 24px;
}}
.score-header {{
    background: {ReportColors.Background};
    padding: 16px 20px;
    display: flex;
    justify-content: space-between;
    align-items: center;
}}
.score-header h3 {{ font-size: 13px; font-weight: 600; }}
.score-header .score {{
    font-size: 20px;
    font-weight: 700;
    color: {verdictColor};
}}
.score-header .verdict {{
    font-size: 18px;
    font-weight: 700;
    color: {verdictColor};
}}
.test-section {{ margin-bottom: 24px; }}
.test-section h2 {{
    font-size: 12px;
    font-weight: 600;
    color: {ReportColors.TextSecondary};
    text-transform: uppercase;
    letter-spacing: 0.5px;
    margin-bottom: 12px;
}}
.test-table {{
    width: 100%;
    border-collapse: collapse;
    font-size: 13px;
}}
.test-table th {{
    background: {ReportColors.Background};
    border: 1px solid {ReportColors.Border};
    padding: 10px 12px;
    text-align: left;
    font-weight: 600;
    font-size: 12px;
}}
.test-table td {{
    border: 1px solid {ReportColors.Border};
    padding: 10px 12px;
    vertical-align: top;
}}
.test-table tr:hover td {{ background: {ReportColors.Background}; }}
.test-table .num {{ width: 40px; text-align: center; color: {ReportColors.TextMuted}; }}
.test-table .name {{ font-weight: 500; }}
.test-table .status {{ white-space: nowrap; }}
.test-table .status.passed {{ color: {ReportColors.Success}; }}
.test-table .status.warning {{ color: {ReportColors.Warning}; }}
.test-table .status.failed {{ color: {ReportColors.Error}; }}
.test-table .status.skipped {{ color: {ReportColors.Neutral}; }}
.test-table .points {{ text-align: center; color: {ReportColors.TextSecondary}; }}
.test-table .details {{ color: {ReportColors.TextSecondary}; font-size: 12px; }}
.deductions {{
    margin-top: 24px;
}}
.deductions h2 {{
    font-size: 12px;
    font-weight: 600;
    color: {ReportColors.TextSecondary};
    text-transform: uppercase;
    letter-spacing: 0.5px;
    margin-bottom: 12px;
}}
.deductions-content {{
    border: 1px solid {ReportColors.Border};
    background: {ReportColors.Background};
    padding: 16px;
    font-size: 13px;
}}
.deductions-content li {{
    margin-bottom: 4px;
    color: {ReportColors.TextSecondary};
}}
.footer {{
    margin-top: 32px;
    padding-top: 16px;
    border-top: 1px solid {ReportColors.Border};
    font-size: 11px;
    color: {ReportColors.TextMuted};
    text-align: center;
}}
@media print {{
    body {{ font-size: 12px; }}
    .page {{ max-width: 100%; padding: 20px; }}
}}
</style>
</head>
<body>
<div class=""page"">
    <div class=""header"">
        <div class=""header-brand"" style=""display:flex;align-items:center;gap:12px"">
            {ReportHtmlLogoBlock(40)}
            <div class=""header-left"">
                <h1>{EscapeHtml(ReportBrandName(_localization.Get("report.quick.title")))}</h1>
                <div class=""subtitle"">{EscapeHtml(ReportBrandSubtitle(_localization.Get("report.quick.title"), _localization.Get("report.quick.subtitle")))}</div>
            </div>
        </div>
        <div class=""header-right"">
            <div class=""date"">{session.Date:dd/MM/yyyy HH:mm}</div>
            <div class=""machine"">{EscapeHtml(session.MachineName)}</div>
        </div>
    </div>

    <div class=""hardware-info"">
        <h2>{EscapeHtml(_localization.Get("report.quick.hardware"))}</h2>
        <div class=""hardware-grid"">
            <div class=""hardware-item""><span class=""label"">{(isEn ? "Device:" : "Máy:")}</span><span class=""value"">{EscapeHtml($"{session.Hardware.Manufacturer} {session.Hardware.Model}".Trim())}</span></div>
            <div class=""hardware-item""><span class=""label"">S/N:</span><span class=""value"">{EscapeHtml(session.Hardware.SerialNumber is var sn && !string.IsNullOrEmpty(sn) ? sn : "N/A")}</span></div>
            <div class=""hardware-item""><span class=""label"">CPU:</span><span class=""value"">{EscapeHtml(session.Hardware.CPU ?? "N/A")}</span></div>
            <div class=""hardware-item""><span class=""label"">RAM:</span><span class=""value"">{EscapeHtml(session.Hardware.RAM ?? "N/A")}</span></div>
            <div class=""hardware-item""><span class=""label"">GPU:</span><span class=""value"">{EscapeHtml(session.Hardware.GPU ?? "N/A")}</span></div>
            <div class=""hardware-item""><span class=""label"">{(isEn ? "Storage:" : "Ổ cứng:")}</span><span class=""value"">{EscapeHtml(session.Hardware.Storage ?? "N/A")} ({EscapeHtml(session.Hardware.StorageType)})</span></div>
            <div class=""hardware-item""><span class=""label"">{(isEn ? "Display:" : "Màn hình:")}</span><span class=""value"">{EscapeHtml(session.Hardware.Display ?? "N/A")}</span></div>
            <div class=""hardware-item""><span class=""label"">{(isEn ? "Battery:" : "Pin:")}</span><span class=""value"">{EscapeHtml(session.Hardware.Battery ?? "N/A")}</span></div>
            <div class=""hardware-item"" style=""grid-column: span 2""><span class=""label"">{(isEn ? "OS:" : "Hệ điều hành:")}</span><span class=""value"">{EscapeHtml(session.Hardware.OS ?? "N/A")}</span></div>
        </div>
    </div>

    <div class=""score-box"">
        <div class=""score-header"">
            <div>
                <h3>{(isEn ? "EVALUATION SCORE" : "ĐIỂM ĐÁNH GIÁ")}</h3>
                <div class=""score"">{(isEn ? $"{session.Score}/100 pts" : $"{session.Score}/100 điểm")}</div>
            </div>
            <div class=""verdict"">{EscapeHtml(verdictText)}</div>
        </div>
    </div>

    <div class=""test-section"">
        <h2>{(isEn ? $"Results ({testCount} tests)" : $"Kết quả {testCount} bài kiểm tra")}</h2>
        <table class=""test-table"">
            <thead>
                <tr>
                    <th class=""num"">#</th>
                    <th>{(isEn ? "Test" : "Bài kiểm tra")}</th>
                    <th>{(isEn ? "Result" : "Kết quả")}</th>
                    <th>{(isEn ? "Points" : "Điểm")}</th>
                    <th>{(isEn ? "Details" : "Chi tiết")}</th>
                </tr>
            </thead>
            <tbody>");

        int index = 1;
        foreach (var result in results)
        {
            var normalizedStatus = EvaluationService.NormalizeStatus(result.Status);
            var statusClass = normalizedStatus.ToLowerInvariant();
            var statusIcon = normalizedStatus switch
            {
                "Passed" => "✓",
                "Warning" => "⚠",
                "Failed" => "✗",
                _ => "—"
            };
            var statusText = normalizedStatus switch
            {
                "Passed" => isEn ? "Passed" : "Đạt",
                "Warning" => isEn ? "Warning" : "Cảnh báo",
                "Failed" => isEn ? "Failed" : "Không đạt",
                "Skipped" => isEn ? "Skipped" : "Bỏ qua",
                _ => "N/A"
            };
            var testNameDisplay = GetQuickTestNameLocalized(result.TestName);
            var details = string.IsNullOrEmpty(result.Details) ? "—" : EscapeHtml(result.Details);

            sb.AppendLine($@"                <tr>
                    <td class=""num"">{index}</td>
                    <td class=""name"">{EscapeHtml(testNameDisplay)}</td>
                    <td class=""status {statusClass}"">{statusIcon} {statusText}</td>
                    <td class=""points"">{result.EarnedPoints}/{result.MaxPoints}</td>
                    <td class=""details"">{details}</td>
                </tr>");
            index++;
        }

        sb.AppendLine(@"            </tbody>
        </table>
    </div>");

        // Deductions section
        if (session.Deductions?.Any() == true)
        {
            sb.AppendLine($@"
    <div class=""deductions"">
        <h2>{(isEn ? "Deduction details" : "Chi tiết trừ điểm")}</h2>
        <div class=""deductions-content"">
            <ul>");
            foreach (var d in session.Deductions)
            {
                sb.AppendLine($@"                <li>{EscapeHtml(FormatDeductionReason(d.Reason))}</li>");
            }
            sb.AppendLine(@"            </ul>
        </div>
    </div>");
        }

        sb.AppendLine($@"
    <div class=""footer"">
        {EscapeHtml(ReportFooterBrand)} • {(isEn ? "Quick test report" : "Báo cáo kiểm tra nhanh")} • {session.Date:dd/MM/yyyy HH:mm}
    </div>
</div>
</body>
</html>");

        return sb.ToString();
    }

    private static string GetQuickTestNameVi(string testName) => testName switch
    {
        "Hardware" => "Phần cứng",
        "Storage" => "Ổ cứng",
        "Battery" => "Pin",
        "Display" => "Màn hình",
        "Keyboard" => "Bàn phím",
        "Touchpad" => "Touchpad",
        "Speaker" => "Loa",
        "Microphone" => "Microphone",
        "Camera" => "Camera",
        _ => testName
    };
}
