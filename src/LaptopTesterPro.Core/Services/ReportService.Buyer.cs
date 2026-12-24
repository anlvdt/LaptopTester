using System.Text;
using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    /// <summary>
    /// A buyer-facing one-page HTML summary: overall verdict, key specs, and a
    /// pass/fail list — without deep technical diagnostics. Sensitive fields
    /// (serial number) are always masked, since this variant is meant to be
    /// handed to the person buying the machine.
    /// </summary>
    public string GenerateBuyerSummaryHtml(FullTestReport report)
        => GenerateBuyerSummaryHtml(report, blackAndWhite: false);

    public string GenerateBuyerSummaryHtmlBW(FullTestReport report)
        => GenerateBuyerSummaryHtml(report, blackAndWhite: true);

    public string GenerateBuyerSummaryHtml(FullTestReport report, bool blackAndWhite)
    {
        // Buyer copies are shared with a third party — always mask, regardless of settings.
        report = ReportPrivacyHelper.ApplyMasking(report);
        var palette = ReportPalette.Get(blackAndWhite);

        var isEn = string.Equals(_localization.CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);
        var (verdictText, verdictColor) = BuyerVerdict(report, isEn);
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        var passRate = (int)Math.Round(CalculatePassRate(report));

        var titleText = isEn ? "Buyer Summary" : "Tóm tắt cho người mua";
        var rateText = isEn
            ? $"{report.PassedTests}/{testedCount} tested items passed ({passRate}%)"
            : $"{report.PassedTests}/{testedCount} mục đã kiểm tra đạt ({passRate}%)";
        var deviceInfoHeading = isEn ? "Device Information" : "Thông tin máy";
        var mfgLabel = isEn ? "Manufacturer" : "Nhà sản xuất";
        var osLabel = isEn ? "Operating System" : "Hệ điều hành";
        var serialLabel = isEn ? "Serial Number" : "Số sê-ri";
        var resultsHeading = isEn ? "Test Results" : "Kết quả kiểm tra";
        var passedLabel = isEn ? "Passed" : "Đạt";
        var warningLabel = isEn ? "Warning" : "Cảnh báo";
        var failedLabel = isEn ? "Failed" : "Không đạt";

        var brandLinkHtml =
            $"<a href=\"{EscapeHtml(OfficialSources.GitHubUrl)}\" target=\"_blank\" rel=\"noopener noreferrer\" " +
            $"style=\"color:{palette.TextSecondary};text-decoration:underline\">{EscapeHtml(ReportFooterBrand)}</a>" +
            $" (<a href=\"{EscapeHtml(OfficialSources.FacebookUrl)}\" target=\"_blank\" rel=\"noopener noreferrer\" " +
            $"style=\"color:{palette.TextMuted};text-decoration:underline\">{EscapeHtml(OfficialSources.FacebookDisplay)}</a>)";

        var footerHtml = isEn
            ? $"Generated on {report.GeneratedAt:dd/MM/yyyy HH:mm} by {brandLinkHtml}. This summary is for purchase reference only; please verify hardware in person before deciding."
            : $"Tạo lúc {report.GeneratedAt:dd/MM/yyyy HH:mm} bởi {brandLinkHtml}. Đây là bản tóm tắt để tham khảo khi mua bán; vui lòng kiểm tra thực tế trước khi quyết định.";

        var verdictStyle = palette.IsBlackAndWhite
            ? $"background:{palette.Background};color:{palette.Text};border:2px solid {palette.BorderDark}"
            : $"background:{VerdictBands.ToReportTextColor(verdictColor)};color:#ffffff"; // white text needs ≥ 4.5:1 (P3-20)
        var passColor = palette.IsBlackAndWhite ? palette.Text : VerdictBands.ReportColorGood;
        var warnColor = palette.IsBlackAndWhite ? palette.TextSecondary : VerdictBands.ReportColorWarnAccent;
        var failColor = palette.IsBlackAndWhite ? palette.Text : VerdictBands.ReportColorBad;

        var rows = new StringBuilder();
        foreach (var result in report.TestResults)
        {
            var (badge, badgeColor) = BuyerStatusBadge(result.Status, isEn, palette);
            rows.Append(
                $"<tr><td class=\"name\">{EscapeHtml(result.TestName)}</td>" +
                $"<td class=\"status\" style=\"color:{badgeColor}\">{badge}</td></tr>");
        }

        var crossCheckHtml = "";
        var notableFindings = report.CrossCheckFindings?
            .Where(f => f.Severity != CrossTestFindingSeverity.Verified)
            .ToList();
        if (notableFindings is { Count: > 0 })
        {
            var ccHeading = isEn ? "Cross-Check Notes" : "Lưu ý kiểm chứng chéo";
            var ccItems = new StringBuilder();
            foreach (var finding in notableFindings)
            {
                var (ftitle, fexp) = CrossTestVerificationEngine.FormatFindingText(finding, key => _localization.Get(key));
                ccItems.Append(
                    $"<li><strong>[{EscapeHtml(finding.RuleId)}] {EscapeHtml(ftitle)}:</strong> {EscapeHtml(fexp)}</li>");
            }
            crossCheckHtml =
                $"\n            <h2>{EscapeHtml(ccHeading)}</h2>\n" +
                $"            <ul class=\"cc-notes\" style=\"margin:4px 0 0;padding-left:20px;font-size:13px;color:{palette.TextSecondary}\">{ccItems}</ul>";
        }

        return $$"""
        <!DOCTYPE html>
        <html lang="{{(isEn ? "en" : "vi")}}">
        <head>
        <meta charset="UTF-8">
        <meta name="viewport" content="width=device-width, initial-scale=1.0">
        <title>{{EscapeHtml(titleText)}} - {{EscapeHtml(report.System.Model)}}</title>
        <style>
            body { font-family: 'Lato', 'Segoe UI', Arial, sans-serif; max-width: 760px; margin: 0 auto; padding: 24px; color: {{palette.Text}}; background: {{palette.Surface}}; }
            .brand { display: flex; align-items: center; gap: 12px; margin-bottom: 16px; }
            .brand img { width: 40px; height: 40px; border-radius: 10px; }
            .brand .name { font-size: 18px; font-weight: 700; color: {{palette.Text}}; }
            .brand .tag { font-size: 12px; color: {{palette.TextMuted}}; }
            .verdict { border-radius: 12px; padding: 20px 24px; margin-bottom: 20px; }
            .verdict h1 { margin: 0 0 4px; font-size: 22px; }
            .verdict .rate { font-size: 14px; opacity: 0.9; }
            h2 { font-size: 15px; text-transform: uppercase; letter-spacing: 0.04em; color: {{palette.TextMuted}}; margin: 24px 0 8px; }
            .specs div { padding: 6px 0; border-bottom: 1px solid {{palette.Border}}; display: flex; justify-content: space-between; }
            .specs .label { color: {{palette.TextMuted}}; }
            table { width: 100%; border-collapse: collapse; margin-top: 4px; }
            td { padding: 8px 6px; border-bottom: 1px solid {{palette.Border}}; font-size: 14px; }
            td.status { text-align: right; font-weight: 600; white-space: nowrap; }
            .footer { margin-top: 24px; font-size: 12px; color: {{palette.TextMuted}}; }
            .summary { display: flex; gap: 16px; margin-top: 8px; font-size: 14px; }
            .summary span { font-weight: 600; }
            @media print {
                body { color: #000; background: #fff; }
                .verdict { background: #fff !important; color: #000 !important; border: 2px solid #000; }
                a { color: #000 !important; text-decoration: underline; }
            }
        </style>
        </head>
        <body>
            <div class="brand">
                {{ReportHtmlLogoBlock(40)}}
                <div>
                    <div class="name">{{EscapeHtml(ReportBrandName("LaptopTester"))}}</div>
                    <div class="tag">{{EscapeHtml(ReportBrandSubtitle(titleText, titleText))}}</div>
                </div>
            </div>
            <div class="verdict" style="{{verdictStyle}}">
                <h1>{{EscapeHtml(verdictText)}}</h1>
                <div class="rate">{{EscapeHtml(rateText)}}</div>
            </div>

            <h2>{{EscapeHtml(deviceInfoHeading)}}</h2>
            <div class="specs">
                <div><span class="label">{{EscapeHtml(mfgLabel)}}</span><span>{{EscapeHtml(report.System.Manufacturer)}}</span></div>
                <div><span class="label">Model</span><span>{{EscapeHtml(report.System.Model)}}</span></div>
                <div><span class="label">{{EscapeHtml(osLabel)}}</span><span>{{EscapeHtml(report.System.OsVersion)}}</span></div>
                <div><span class="label">{{EscapeHtml(serialLabel)}}</span><span>{{EscapeHtml(report.System.SerialNumber)}}</span></div>
            </div>

            <h2>{{EscapeHtml(resultsHeading)}}</h2>
            <div class="summary">
                <div>{{EscapeHtml(passedLabel)}}: <span style="color:{{passColor}}">{{report.PassedTests}}</span></div>
                <div>{{EscapeHtml(warningLabel)}}: <span style="color:{{warnColor}}">{{report.WarningTests}}</span></div>
                <div>{{EscapeHtml(failedLabel)}}: <span style="color:{{failColor}}">{{report.FailedTests}}</span></div>
            </div>
            <table>
                {{rows}}
            </table>{{crossCheckHtml}}

            <div class="footer">
                {{footerHtml}}
            </div>
        </body>
        </html>
        """;
    }

    internal static (string Text, string Color) BuyerVerdict(FullTestReport report, bool isEnglish = false)
    {
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        var completionRate = report.TotalTests > 0
            ? (double)testedCount / report.TotalTests * 100
            : 0;
        if (testedCount == 0)
            return (isEnglish ? "Insufficient test data" : "Chưa có đủ dữ liệu kiểm tra", VerdictBands.ColorInsufficient);
        var hasFailedCritical = report.TestResults.Any(r =>
            r.Status == TestStatus.Failed && VerdictBands.IsDealBreakerTestName(r.TestName));
        if (hasFailedCritical)
            return (isEnglish ? "Not recommended — critical test failed" : "Không nên mua — hạng mục tới hạn không đạt", VerdictBands.ColorBad);
        if (completionRate < VerdictBands.InsufficientCompletionPercent)
            return (isEnglish ? "Insufficient test data" : "Chưa có đủ dữ liệu kiểm tra", VerdictBands.ColorInsufficient);
        var hasFailedFixableMajor = report.TestResults.Any(r =>
            r.Status == TestStatus.Failed && VerdictBands.IsFixableMajorTestName(r.TestName));
        if (hasFailedFixableMajor)
            return (isEnglish ? "Consider carefully — battery needs replacement (replaceable part)" : "Cân nhắc — pin cần thay (linh kiện thay được)", VerdictBands.ColorFair);
        if (report.FailedTests > 0 || report.WarningTests > 0)
            return (isEnglish ? "Fair — minor warnings noted" : "Khá tốt — có lưu ý nhỏ", VerdictBands.ColorFair);
        return (isEnglish ? "Good — all tested items passed" : "Tốt — tất cả các mục đều đạt", VerdictBands.ColorGood);
    }

    private static (string Badge, string Color) BuyerStatusBadge(TestStatus status, bool isEnglish = false, ReportPalette? palette = null)
    {
        var p = palette ?? ReportPalette.Color;
        if (p.IsBlackAndWhite)
        {
            return status switch
            {
                TestStatus.Passed => (isEnglish ? "Passed" : "Đạt", p.Text),
                TestStatus.Warning => (isEnglish ? "Warning" : "Cảnh báo", p.TextSecondary),
                TestStatus.Failed => (isEnglish ? "Failed" : "Không đạt", p.Text),
                TestStatus.Skipped => (isEnglish ? "Skipped" : "Bỏ qua", p.Neutral),
                _ => ("—", p.Neutral)
            };
        }

        return status switch
        {
            TestStatus.Passed => (isEnglish ? "Passed" : "Đạt", VerdictBands.ColorGood),
            TestStatus.Warning => (isEnglish ? "Warning" : "Cảnh báo", VerdictBands.ColorFair),
            TestStatus.Failed => (isEnglish ? "Failed" : "Không đạt", VerdictBands.ColorBad),
            TestStatus.Skipped => (isEnglish ? "Skipped" : "Bỏ qua", "#9CA3AF"),
            _ => ("—", "#9CA3AF")
        };
    }
}
