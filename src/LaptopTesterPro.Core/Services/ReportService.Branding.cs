using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    private byte[]? ReportLogoBytes => ReportBranding.LogoPngBytes;

    private float ReportLogoWidth => 40;

    private string ReportHtmlLogoBlock(int heightPx = 40) =>
        ReportBranding.HtmlLogoBlock(heightPx);

    private string ReportBrandName(string fallback) => fallback;

    private string ReportBrandSubtitle(string reportTitle, string fallback) => fallback;

    private void AddPdfBranding(ColumnDescriptor column, string reportTitle, string fallbackSubtitle, ReportPalette? palette = null)
    {
        var p = palette ?? ReportPalette.Color;
        column.Item().Text(reportTitle).FontSize(18).Bold().FontColor(p.Text);
        column.Item().Text(fallbackSubtitle).FontSize(10).FontColor(p.TextMuted);
    }

    private string ReportFooterBrand => $"LaptopTester by {OfficialSources.AuthorName}";

    private static DocumentMetadata CreatePdfMetadata(string title) => new()
    {
        Title = title,
        Author = OfficialSources.AuthorName,
        Creator = $"LaptopTester ({OfficialSources.GitHubDisplay})"
    };

    private string BuildHtmlFooterLinks(string middleText, ReportPalette palette) =>
        $"<a href=\"{EscapeHtml(OfficialSources.GitHubUrl)}\" target=\"_blank\" rel=\"noopener noreferrer\" " +
        $"style=\"color:{palette.TextSecondary};text-decoration:underline\">{EscapeHtml(ReportFooterBrand)}</a>" +
        $" • {EscapeHtml(middleText)} • " +
        $"<a href=\"{EscapeHtml(OfficialSources.FacebookUrl)}\" target=\"_blank\" rel=\"noopener noreferrer\" " +
        $"style=\"color:{palette.TextMuted};text-decoration:underline\">{EscapeHtml(OfficialSources.FacebookDisplay)}</a>";

    private void RenderPdfFooterLinks(IContainer container, string middleText, int currentPageLabelPrefixLength, string pageLabel, ReportPalette palette)
    {
        container.PaddingTop(10).BorderTop(1).BorderColor(palette.Border).PaddingTop(8).Row(row =>
        {
            row.RelativeItem().Text(t =>
            {
                t.Hyperlink(ReportFooterBrand, OfficialSources.GitHubUrl)
                    .FontSize(8).FontColor(palette.TextSecondary).Underline();
                t.Span($" • {middleText} • ").FontSize(8).FontColor(palette.TextMuted);
                t.Hyperlink(OfficialSources.FacebookDisplay, OfficialSources.FacebookUrl)
                    .FontSize(8).FontColor(palette.TextMuted).Underline();
            });
            row.ConstantItem(80).AlignRight().Text(x =>
            {
                x.Span(pageLabel + " ").FontSize(8).FontColor(palette.TextMuted);
                x.CurrentPageNumber().FontSize(8).FontColor(palette.TextMuted);
                x.Span("/").FontSize(8).FontColor(palette.TextMuted);
                x.TotalPages().FontSize(8).FontColor(palette.TextMuted);
            });
        });
    }
}
