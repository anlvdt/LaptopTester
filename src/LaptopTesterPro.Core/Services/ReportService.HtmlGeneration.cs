using System.Text;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    private string GenerateHtmlReport(
        FullTestReport report,
        string? notes,
        bool watermark = false,
        CpuInfo? cpuInfo = null,
        RamInfo? ramInfo = null,
        bool blackAndWhite = false)
    {
        var palette = ReportPalette.Get(blackAndWhite);
        var passRate = CalculatePassRate(report);
        var overallStatus = GetOverallStatus(report, passRate);
        var statusColor = GetOverallStatusColor(report, passRate, palette);
        var passRateColor = passRate >= VerdictBands.GoodMin
            ? palette.Success
            : passRate >= VerdictBands.PoorMin
                ? palette.Warning
                : palette.Error;

        var cpuHtml = cpuInfo != null
            ? $"<div class=\"device-item\"><span class=\"label\">CPU:</span><span class=\"value\">{EscapeHtml(cpuInfo.Name)}</span></div>"
            : "";
        var ramHtml = "";
        if (ramInfo != null)
        {
            ramHtml = $"<div class=\"device-item\"><span class=\"label\">RAM:</span><span class=\"value\">{EscapeHtml(FormatRamSummary(ramInfo))}</span></div>";
        }

        var generatedLabel = _localization.CurrentLanguage == "en" ? "Report generated" : "Báo cáo tạo lúc";
        var footerHtml = BuildHtmlFooterLinks($"{generatedLabel} {report.GeneratedAt:dd/MM/yyyy HH:mm}", palette);

        var sb = new StringBuilder();
        sb.AppendLine($@"<!DOCTYPE html>
<html lang=""{(_localization.CurrentLanguage == "en" ? "en" : "vi")}"">
<head>
<meta charset=""UTF-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
<title>{EscapeHtml(_localization.Get("report.reporttitle"))} - {EscapeHtml(report.System.Model)}</title>
<style>
* {{ margin: 0; padding: 0; box-sizing: border-box; }}
body {{ 
    font-family: 'Lato', 'Segoe UI', -apple-system, BlinkMacSystemFont, sans-serif; 
    background: {palette.Surface}; 
    color: {palette.Text}; 
    line-height: 1.5;
    font-size: 14px;
}}
.page {{ max-width: 800px; margin: 0 auto; padding: 40px 32px; }}

/* Header */
.header {{
    display: flex;
    justify-content: space-between;
    align-items: center;
    padding-bottom: 20px;
    border-bottom: 2px solid {palette.Text};
    margin-bottom: 24px;
    gap: 16px;
}}
.header-brand {{ display: flex; align-items: center; gap: 12px; }}
.header-brand .brand-logo {{ width: 40px; height: 40px; border-radius: 10px; flex-shrink: 0; }}
.header-left h1 {{ font-size: 20px; font-weight: 700; margin-bottom: 4px; }}
.header-left .subtitle {{ font-size: 12px; color: {palette.TextMuted}; }}
.header-right {{ text-align: right; }}
.header-right .date {{ font-size: 13px; }}
.header-right .serial {{ font-size: 11px; color: {palette.TextMuted}; }}

/* Device Info */
.device-info {{
    margin-bottom: 20px;
}}
.device-info h2 {{
    font-size: 12px;
    font-weight: 600;
    color: {palette.TextSecondary};
    text-transform: uppercase;
    letter-spacing: 0.5px;
    margin-bottom: 12px;
}}
.device-grid {{
    display: grid;
    grid-template-columns: repeat(2, 1fr);
    gap: 8px 24px;
}}
.device-item {{ display: flex; gap: 8px; font-size: 13px; }}
.device-item .label {{ color: {palette.TextMuted}; }}
.device-item .value {{ font-weight: 500; }}

/* Summary Box */
.summary {{
    border: 1px solid {palette.Border};
    margin-bottom: 24px;
}}
.summary-header {{
    background: {palette.Background};
    padding: 16px 20px;
    display: flex;
    justify-content: space-between;
    align-items: center;
}}
.summary-header h3 {{ font-size: 13px; font-weight: 600; }}
.summary-header .pass-rate {{
    font-size: 16px;
    font-weight: 700;
    color: {passRateColor};
}}
.summary-header .status {{
    font-size: 18px;
    font-weight: 700;
    color: {statusColor};
}}
.summary-stats {{
    padding: 12px 20px;
    display: flex;
    gap: 24px;
    font-size: 13px;
}}
.summary-stats .stat {{ display: flex; align-items: center; gap: 6px; }}
.summary-stats .passed {{ color: {palette.Success}; }}
.summary-stats .warning {{ color: {palette.Warning}; }}
.summary-stats .failed {{ color: {palette.Error}; }}

/* Test Table */
.test-section {{ margin-bottom: 24px; }}
.test-section h2 {{
    font-size: 12px;
    font-weight: 600;
    color: {palette.TextSecondary};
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
    background: {palette.Background};
    border: 1px solid {palette.Border};
    padding: 10px 12px;
    text-align: left;
    font-weight: 600;
    font-size: 12px;
}}
.test-table td {{
    border: 1px solid {palette.Border};
    padding: 10px 12px;
    vertical-align: top;
}}
.test-table tr:hover td {{ background: {palette.Background}; }}
.test-table .num {{ width: 40px; text-align: center; color: {palette.TextMuted}; }}
.test-table .name {{ font-weight: 500; }}
.test-table .status {{ white-space: nowrap; }}
.test-table .status.passed {{ color: {palette.Success}; }}
.test-table .status.warning {{ color: {palette.Warning}; }}
.test-table .status.failed {{ color: {palette.Error}; }}
.test-table .status.notstarted, .test-table .status.skipped {{ color: {palette.Neutral}; }}
.test-table .details {{ color: {palette.TextSecondary}; font-size: 12px; }}

/* Notes */
.notes {{
    margin-top: 24px;
}}
.notes h2 {{
    font-size: 12px;
    font-weight: 600;
    color: {palette.TextSecondary};
    text-transform: uppercase;
    letter-spacing: 0.5px;
    margin-bottom: 12px;
}}
.notes-content {{
    border: 1px solid {palette.Border};
    background: {palette.Background};
    padding: 16px;
    font-size: 13px;
    line-height: 1.6;
    white-space: pre-wrap;
}}

/* Footer */
.footer {{
    margin-top: 32px;
    padding-top: 16px;
    border-top: 1px solid {palette.Border};
    font-size: 11px;
    color: {palette.TextMuted};
    text-align: center;
}}

/* Print Styles */
@media print {{
    body {{ font-size: 12px; color: #000; background: #fff; -webkit-print-color-adjust: exact; print-color-adjust: exact; }}
    .page {{ max-width: 100%; padding: 20px; }}
    .test-table tr:hover td {{ background: transparent; }}
    a {{ color: #000 !important; text-decoration: underline; }}
}}

@media (max-width: 600px) {{
    .page {{ padding: 20px 16px; }}
    .header {{ flex-direction: column; gap: 12px; }}
    .header-right {{ text-align: left; }}
    .device-grid {{ grid-template-columns: 1fr; }}
    .summary-header {{ flex-direction: column; gap: 8px; align-items: flex-start; }}
    .summary-stats {{ flex-wrap: wrap; gap: 12px; }}
}}
</style>
</head>
<body>
<div class=""page"">
    <!-- Header -->
    <div class=""header"">
        <div class=""header-brand"">
            {ReportHtmlLogoBlock(40)}
            <div class=""header-left"">
                <h1>{EscapeHtml(ReportBrandName(_localization.Get("report.reporttitle")))}</h1>
                <div class=""subtitle"">{EscapeHtml(ReportBrandSubtitle(_localization.Get("report.reporttitle"), "LaptopTester"))}</div>
            </div>
        </div>
        <div class=""header-right"">
            <div class=""date"">{report.GeneratedAt:dd/MM/yyyy HH:mm}</div>
            <div class=""serial"">S/N: {EscapeHtml(report.System.SerialNumber)}</div>
        </div>
    </div>

    <!-- Device Info -->
    <div class=""device-info"">
        <h2>{EscapeHtml(_localization.Get("report.export.deviceInfo"))}</h2>
        <div class=""device-grid"">
            <div class=""device-item""><span class=""label"">{EscapeHtml(_localization.Get("report.export.manufacturer"))}:</span><span class=""value"">{EscapeHtml(report.System.Manufacturer)}</span></div>
            <div class=""device-item""><span class=""label"">Model:</span><span class=""value"">{EscapeHtml(report.System.Model)}</span></div>
            <div class=""device-item""><span class=""label"">BIOS:</span><span class=""value"">{EscapeHtml(report.System.BiosVersion)}</span></div>
            <div class=""device-item""><span class=""label"">OS:</span><span class=""value"">{EscapeHtml(report.System.OsVersion)}</span></div>
            {cpuHtml}
            {ramHtml}
        </div>
    </div>

    <!-- Summary -->
    <div class=""summary"">
        <div class=""summary-header"">
            <div>
                <h3>{EscapeHtml(_localization.Get("report.export.summary"))}</h3>
                <div class=""pass-rate"">{EscapeHtml(string.Format(_localization.Get("report.export.passRate"), $"{passRate:F0}"))}</div>
            </div>
            <div class=""status"">{overallStatus}</div>
        </div>
        <div class=""summary-stats"">
            <div class=""stat""><strong>{EscapeHtml(_localization.Get("report.total"))}: {report.TotalTests}</strong></div>
            <div class=""stat passed"">✓ {EscapeHtml(_localization.Get("report.passed"))}: {report.PassedTests}</div>
            <div class=""stat warning"">⚠ {EscapeHtml(_localization.Get("report.warning"))}: {report.WarningTests}</div>
            <div class=""stat failed"">✗ {EscapeHtml(_localization.Get("report.failed"))}: {report.FailedTests}</div>
            <div class=""stat"">– {EscapeHtml(_localization.Get("evaluation.skipped"))}: {report.TestResults.Count(result => result.Status == TestStatus.Skipped)}</div>
        </div>
    </div>

    <!-- Test Results -->
    <div class=""test-section"">
        <h2>{EscapeHtml(_localization.Get("report.export.details"))}</h2>
        <table class=""test-table"">
            <thead>
                <tr>
                    <th class=""num"">#</th>
                    <th>{EscapeHtml(_localization.Get("report.test"))}</th>
                    <th>{EscapeHtml(_localization.Get("report.result"))}</th>
                    <th>{EscapeHtml(_localization.Get("report.details"))}</th>
                </tr>
            </thead>
            <tbody>");

        int index = 1;
        foreach (var result in report.TestResults)
        {
            var statusClass = result.Status.ToString().ToLower();
            var statusIcon = GetStatusIcon(result.Status);
            var statusText = GetStatusTextVi(result.Status);
            var testName = GetLocalizedTestName(result.TestName);
            var message = string.IsNullOrEmpty(result.Message) ? "—" : EscapeHtml(result.Message);

            sb.AppendLine($@"                <tr>
                    <td class=""num"">{index}</td>
                    <td class=""name"">{EscapeHtml(testName)}</td>
                    <td class=""status {statusClass}"">{statusIcon} {statusText}</td>
                    <td class=""details"">{message}</td>
                </tr>");
            index++;
        }

        sb.AppendLine(@"            </tbody>
        </table>
    </div>");

        // Cross-Check Verification section
        if (report.CrossCheckFindings is { Count: > 0 })
        {
            var ccTitle = _localization.Get("crossCheck.sectionTitle");
            if (string.IsNullOrEmpty(ccTitle) || ccTitle == "crossCheck.sectionTitle")
                ccTitle = _localization.CurrentLanguage == "en" ? "Cross-Check Verification" : "Kiểm chứng chéo giữa các bài test";
            sb.AppendLine($@"
    <!-- Cross-Check Verification -->
    <div class=""test-section"">
        <h2>{EscapeHtml(ccTitle)}</h2>
        <table class=""test-table"">
            <tbody>");
            foreach (var f in report.CrossCheckFindings)
            {
                var (ftitle, fexp) = CrossTestVerificationEngine.FormatFindingText(f, key => _localization.Get(key));
                var badgeClass = f.Severity switch
                {
                    CrossTestFindingSeverity.Verified => "passed",
                    CrossTestFindingSeverity.CorroboratedFailure => "failed",
                    _ => "warning"
                };
                sb.AppendLine($@"                <tr>
                    <td class=""num"">{EscapeHtml(f.RuleId)}</td>
                    <td class=""name {badgeClass}"">{EscapeHtml(ftitle)}</td>
                    <td class=""details"">{EscapeHtml(fexp)}</td>
                </tr>");
            }
            sb.AppendLine(@"            </tbody>
        </table>
    </div>");
        }

        // Notes section
        if (!string.IsNullOrWhiteSpace(notes))
        {
            sb.AppendLine($@"
    <!-- Notes -->
    <div class=""notes"">
        <h2>{EscapeHtml(_localization.Get("report.notes"))}</h2>
        <div class=""notes-content"">{EscapeHtml(notes)}</div>
    </div>");
        }

        sb.AppendLine($@"
    <!-- Footer -->
    <div class=""footer"">
        {footerHtml}
    </div>
</div>
</body>
</html>");

        return sb.ToString();
    }

    private static string EscapeHtml(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return System.Net.WebUtility.HtmlEncode(text);
    }
}
