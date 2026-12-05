using QuestPDF.Fluent;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    private byte[]? ReportLogoBytes => ReportBranding.LogoPngBytes;

    private float ReportLogoWidth => 40;

    private string ReportHtmlLogoBlock(int heightPx = 40) =>
        ReportBranding.HtmlLogoBlock(heightPx);

    private string ReportBrandName(string fallback) => fallback;

    private string ReportBrandSubtitle(string reportTitle, string fallback) => fallback;

    private void AddPdfBranding(QuestPDF.Fluent.ColumnDescriptor column, string reportTitle, string fallbackSubtitle)
    {
        column.Item().Text(reportTitle).FontSize(18).Bold();
        column.Item().Text(fallbackSubtitle).FontSize(10).FontColor(ReportColors.TextMuted);
    }

    private string ReportFooterBrand => "LaptopTester";
}
