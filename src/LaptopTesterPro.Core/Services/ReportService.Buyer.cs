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
    {
        // Buyer copies are shared with a third party — always mask, regardless of settings.
        report = ReportPrivacyHelper.ApplyMasking(report);

        var (verdictText, verdictColor) = BuyerVerdict(report);
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        var passRate = (int)Math.Round(CalculatePassRate(report));

        var rows = new StringBuilder();
        foreach (var result in report.TestResults)
        {
            var (badge, badgeColor) = BuyerStatusBadge(result.Status);
            rows.Append(
                $"<tr><td class=\"name\">{EscapeHtml(result.TestName)}</td>" +
                $"<td class=\"status\" style=\"color:{badgeColor}\">{badge}</td></tr>");
        }

        return $$"""
        <!DOCTYPE html>
        <html lang="{{(_localization.CurrentLanguage == "en" ? "en" : "vi")}}">
        <head>
        <meta charset="UTF-8">
        <meta name="viewport" content="width=device-width, initial-scale=1.0">
        <title>Tóm tắt cho người mua - {{EscapeHtml(report.System.Model)}}</title>
        <style>
            body { font-family: 'Segoe UI', Arial, sans-serif; max-width: 760px; margin: 0 auto; padding: 24px; color: #1f2937; }
            .brand { display: flex; align-items: center; gap: 12px; margin-bottom: 16px; }
            .brand img { width: 40px; height: 40px; border-radius: 10px; }
            .brand .name { font-size: 18px; font-weight: 700; color: #111827; }
            .brand .tag { font-size: 12px; color: #6b7280; }
            .verdict { border-radius: 12px; padding: 20px 24px; color: #fff; margin-bottom: 20px; }
            .verdict h1 { margin: 0 0 4px; font-size: 22px; }
            .verdict .rate { font-size: 14px; opacity: 0.9; }
            h2 { font-size: 15px; text-transform: uppercase; letter-spacing: 0.04em; color: #6b7280; margin: 24px 0 8px; }
            .specs div { padding: 6px 0; border-bottom: 1px solid #f0f0f0; display: flex; justify-content: space-between; }
            .specs .label { color: #6b7280; }
            table { width: 100%; border-collapse: collapse; margin-top: 4px; }
            td { padding: 8px 6px; border-bottom: 1px solid #f0f0f0; font-size: 14px; }
            td.status { text-align: right; font-weight: 600; white-space: nowrap; }
            .footer { margin-top: 24px; font-size: 12px; color: #9ca3af; }
            .summary { display: flex; gap: 16px; margin-top: 8px; font-size: 14px; }
            .summary span { font-weight: 600; }
        </style>
        </head>
        <body>
            <div class="brand">
                {{ReportHtmlLogoBlock(40)}}
                <div>
                    <div class="name">{{EscapeHtml(ReportBrandName("LaptopTester"))}}</div>
                    <div class="tag">{{EscapeHtml(ReportBrandSubtitle("Tóm tắt cho người mua", "Tóm tắt cho người mua"))}}</div>
                </div>
            </div>
            <div class="verdict" style="background:{{verdictColor}}">
                <h1>{{EscapeHtml(verdictText)}}</h1>
                <div class="rate">{{report.PassedTests}}/{{testedCount}} mục đã kiểm tra đạt ({{passRate}}%)</div>
            </div>

            <h2>Thông tin máy</h2>
            <div class="specs">
                <div><span class="label">Nhà sản xuất</span><span>{{EscapeHtml(report.System.Manufacturer)}}</span></div>
                <div><span class="label">Model</span><span>{{EscapeHtml(report.System.Model)}}</span></div>
                <div><span class="label">Hệ điều hành</span><span>{{EscapeHtml(report.System.OsVersion)}}</span></div>
                <div><span class="label">Số sê-ri</span><span>{{EscapeHtml(report.System.SerialNumber)}}</span></div>
            </div>

            <h2>Kết quả kiểm tra</h2>
            <div class="summary">
                <div>Đạt: <span style="color:{{VerdictBands.ColorGood}}">{{report.PassedTests}}</span></div>
                <div>Cảnh báo: <span style="color:#F59E0B">{{report.WarningTests}}</span></div>
                <div>Không đạt: <span style="color:#EF4444">{{report.FailedTests}}</span></div>
            </div>
            <table>
                {{rows}}
            </table>

            <div class="footer">
                Tạo lúc {{report.GeneratedAt:dd/MM/yyyy HH:mm}} bởi {{EscapeHtml(ReportFooterBrand)}}.
                Đây là bản tóm tắt để tham khảo khi mua bán; vui lòng kiểm tra thực tế trước khi quyết định.
            </div>
        </body>
        </html>
        """;
    }

    internal static (string Text, string Color) BuyerVerdict(FullTestReport report)
    {
        var testedCount = report.PassedTests + report.FailedTests + report.WarningTests;
        var completionRate = report.TotalTests > 0
            ? (double)testedCount / report.TotalTests * 100
            : 0;
        if (testedCount == 0 || completionRate < VerdictBands.InsufficientCompletionPercent)
            return ("Chưa có đủ dữ liệu kiểm tra", VerdictBands.ColorInsufficient);
        var hasFailedCritical = report.TestResults.Any(r =>
            r.Status == TestStatus.Failed && VerdictBands.IsCriticalTestName(r.TestName));
        if (hasFailedCritical)
            return ("Không nên mua — hạng mục tới hạn không đạt", VerdictBands.ColorBad);
        if (report.FailedTests > 0 || report.WarningTests > 0)
            return ("Khá tốt — có lưu ý nhỏ", VerdictBands.ColorFair);
        return ("Tốt — tất cả các mục đều đạt", VerdictBands.ColorGood);
    }

    private static (string Badge, string Color) BuyerStatusBadge(TestStatus status) => status switch
    {
        TestStatus.Passed => ("Đạt", VerdictBands.ColorGood),
        TestStatus.Warning => ("Cảnh báo", VerdictBands.ColorFair),
        TestStatus.Failed => ("Không đạt", VerdictBands.ColorBad),
        TestStatus.Skipped => ("Bỏ qua", "#9CA3AF"),
        _ => ("—", "#9CA3AF")
    };
}
