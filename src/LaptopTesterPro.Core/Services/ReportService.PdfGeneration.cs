using LaptopTesterPro.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LaptopTesterPro.Core.Services;

public partial class ReportService
{
    private const int PdfDetailMaxChars = 220;

    private static string TruncateForPdf(string? message)
    {
        if (string.IsNullOrEmpty(message)) return "—";
        var t = message.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (t.Length <= PdfDetailMaxChars) return t;
        return t[..(PdfDetailMaxChars - 1)] + "…";
    }

    private void GeneratePdfDocument(
        FullTestReport report,
        string outputPath,
        string? notes = null,
        bool watermark = false,
        CpuInfo? cpuInfo = null,
        RamInfo? ramInfo = null,
        bool blackAndWhite = false)
    {
        var palette = ReportPalette.Get(blackAndWhite);
        var passRate = CalculatePassRate(report);
        var overallStatus = GetOverallStatus(report, passRate);
        // Snapshot list once — avoid re-enumeration during layout
        var tests = report.TestResults ?? new List<TestResult>();
        var title = _localization.Get("report.reporttitle");

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily(PdfFontFamily).FontColor(palette.Text));

                page.Header().Element(c => PdfHeader(c, report, palette));
                page.Content().Element(c => PdfContent(c, report, overallStatus, passRate, notes, tests, cpuInfo, ramInfo, palette));
                page.Footer().Element(c => PdfFooter(c, report, palette));
            });
        })
        .WithMetadata(CreatePdfMetadata(title))
        .GeneratePdf(outputPath);
    }

    private void PdfHeader(IContainer container, FullTestReport report, ReportPalette palette)
    {
        container.PaddingBottom(20).BorderBottom(2).BorderColor(palette.Text).Row(row =>
        {
            var logo = ReportLogoBytes;
            if (logo is { Length: > 0 })
            {
                row.ConstantItem(ReportLogoWidth).Height(40).AlignMiddle().Image(logo).FitArea();
                row.ConstantItem(12);
            }

            row.RelativeItem().AlignMiddle().Column(col =>
            {
                AddPdfBranding(col, _localization.Get("report.reporttitle"), "LaptopTester", palette);
            });
            row.ConstantItem(150).AlignRight().Column(col =>
            {
                col.Item().Text(report.GeneratedAt.ToString("dd/MM/yyyy HH:mm")).FontSize(10).FontColor(palette.Text).AlignRight();
                col.Item().Text($"S/N: {report.System.SerialNumber}").FontSize(9).FontColor(palette.TextMuted).AlignRight();
            });
        });
    }

    private void PdfContent(
        IContainer container,
        FullTestReport report,
        string overallStatus,
        double passRate,
        string? notes,
        List<TestResult>? testsOverride,
        CpuInfo? cpuInfo,
        RamInfo? ramInfo,
        ReportPalette palette)
    {
        var tests = testsOverride ?? report.TestResults;
        var passRateColor = passRate >= VerdictBands.GoodMin
            ? palette.Success
            : passRate >= VerdictBands.PoorMin
                ? palette.Warning
                : palette.Error;

        container.PaddingTop(15).Column(column =>
        {
            // Device Info Section
            column.Item().PaddingBottom(15).Column(info =>
            {
                info.Item().Text(_localization.Get("report.export.deviceInfo")).FontSize(11).Bold().FontColor(palette.TextSecondary);
                info.Item().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn();
                        cols.RelativeColumn();
                    });

                    table.Cell().Padding(4).Text(t => { t.Span(_localization.Get("report.export.manufacturer") + ": ").FontColor(palette.TextMuted); t.Span(report.System.Manufacturer).Bold(); });
                    table.Cell().Padding(4).Text(t => { t.Span("Model: ").FontColor(palette.TextMuted); t.Span(report.System.Model).Bold(); });
                    table.Cell().Padding(4).Text(t => { t.Span("BIOS: ").FontColor(palette.TextMuted); t.Span(report.System.BiosVersion); });
                    table.Cell().Padding(4).Text(t => { t.Span("OS: ").FontColor(palette.TextMuted); t.Span(report.System.OsVersion); });
                    if (cpuInfo != null)
                        table.Cell().Padding(4).Text(t => { t.Span("CPU: ").FontColor(palette.TextMuted); t.Span(cpuInfo.Name).Bold(); });
                    if (ramInfo != null)
                        table.Cell().Padding(4).Text(t =>
                        {
                            t.Span("RAM: ").FontColor(palette.TextMuted);
                            t.Span(FormatRamSummary(ramInfo)).Bold();
                        });
                });
            });

            // Summary Section
            column.Item().PaddingBottom(15).Border(1).BorderColor(palette.Border).Column(summary =>
            {
                summary.Item().Background(palette.Background).Padding(12).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text(_localization.Get("report.export.summary")).FontSize(11).Bold();
                        c.Item().PaddingTop(4).Text(string.Format(_localization.Get("report.export.passRate"), $"{passRate:F0}")).FontSize(14).Bold()
                            .FontColor(passRateColor);
                    });
                    row.ConstantItem(200).AlignRight().Column(c =>
                    {
                        c.Item().Text(overallStatus).FontSize(16).Bold()
                            .FontColor(GetOverallStatusColor(report, passRate, palette));
                    });
                });

                summary.Item().Padding(12).Row(row =>
                {
                    row.RelativeItem().Text(t =>
                    {
                        t.Span($"{_localization.Get("report.total")}: {report.TotalTests}").Bold();
                        t.Span("  |  ").FontColor(palette.TextMuted);
                        t.Span($"✓ {_localization.Get("report.passed")}: {report.PassedTests}").FontColor(palette.Success);
                        t.Span("  |  ").FontColor(palette.TextMuted);
                        t.Span($"⚠ {_localization.Get("report.warning")}: {report.WarningTests}").FontColor(palette.Warning);
                        t.Span("  |  ").FontColor(palette.TextMuted);
                        t.Span($"✗ {_localization.Get("report.failed")}: {report.FailedTests}").FontColor(palette.Error);
                        t.Span("  |  ").FontColor(palette.TextMuted);
                        t.Span($"– {_localization.Get("evaluation.skipped")}: {tests.Count(result => result.Status == TestStatus.Skipped)}").FontColor(palette.TextMuted);
                    });
                });
            });

            // Test Results Table
            column.Item().Text(_localization.Get("report.export.details").ToUpperInvariant()).FontSize(11).Bold().FontColor(palette.TextSecondary);
            column.Item().PaddingTop(8).Element(c => PdfTestTable(c, tests, palette));

            // Cross-Check Verification Section
            if (report.CrossCheckFindings is { Count: > 0 } ccFindings)
            {
                var ccTitle = _localization.Get("crossCheck.sectionTitle");
                if (string.IsNullOrEmpty(ccTitle) || ccTitle == "crossCheck.sectionTitle")
                    ccTitle = _localization.CurrentLanguage == "en" ? "Cross-Check Verification" : "Kiểm chứng chéo giữa các bài test";
                column.Item().PaddingTop(16).Column(ccCol =>
                {
                    ccCol.Item().Text(ccTitle.ToUpperInvariant()).FontSize(11).Bold().FontColor(palette.TextSecondary);
                    ccCol.Item().PaddingTop(6).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(44);
                            columns.RelativeColumn(2.2f);
                            columns.RelativeColumn(3.8f);
                        });
                        foreach (var f in ccFindings)
                        {
                            var (ftitle, fexp) = CrossTestVerificationEngine.FormatFindingText(f, key => _localization.Get(key));
                            var color = f.Severity switch
                            {
                                CrossTestFindingSeverity.Verified => palette.Success,
                                CrossTestFindingSeverity.CorroboratedFailure => palette.Error,
                                _ => palette.Warning
                            };
                            table.Cell().Border(1).BorderColor(palette.Border).Padding(5)
                                .Text(f.RuleId).FontSize(8).Bold().FontColor(palette.TextMuted);
                            table.Cell().Border(1).BorderColor(palette.Border).Padding(5)
                                .Text(TruncateForPdf(ftitle)).FontSize(8).SemiBold().FontColor(color);
                            table.Cell().Border(1).BorderColor(palette.Border).Padding(5)
                                .Text(TruncateForPdf(fexp)).FontSize(8).FontColor(palette.TextSecondary);
                        }
                    });
                });
            }

            // Notes Section
            if (!string.IsNullOrWhiteSpace(notes))
            {
                column.Item().PaddingTop(20).Column(notesCol =>
                {
                    notesCol.Item().Text(_localization.Get("report.notes").ToUpperInvariant()).FontSize(11).Bold().FontColor(palette.TextSecondary);
                    notesCol.Item().PaddingTop(8).Border(1).BorderColor(palette.Border)
                        .Background(palette.Background).Padding(10)
                        .Text(notes).FontSize(9).LineHeight(1.5f);
                });
            }
        });
    }

    private void PdfTestTable(IContainer container, List<TestResult> tests, ReportPalette palette)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(25);      // #
                columns.RelativeColumn(2.5f);    // Test name
                columns.RelativeColumn(1.2f);    // Result
                columns.RelativeColumn(3.5f);    // Details
            });

            // Header
            table.Header(header =>
            {
                header.Cell().Background(palette.Background).Border(1).BorderColor(palette.Border)
                    .Padding(6).Text("#").Bold().FontSize(9);
                header.Cell().Background(palette.Background).Border(1).BorderColor(palette.Border)
                    .Padding(6).Text(_localization.Get("report.test")).Bold().FontSize(9);
                header.Cell().Background(palette.Background).Border(1).BorderColor(palette.Border)
                    .Padding(6).Text(_localization.Get("report.result")).Bold().FontSize(9);
                header.Cell().Background(palette.Background).Border(1).BorderColor(palette.Border)
                    .Padding(6).Text(_localization.Get("report.details")).Bold().FontSize(9);
            });

            // Rows — truncate long messages (shop sessions can have huge SMART dumps)
            int index = 1;
            foreach (var result in tests)
            {
                var statusColor = GetStatusColor(result.Status, palette);
                var statusIcon = GetStatusIcon(result.Status);
                var statusText = GetStatusTextVi(result.Status);
                var testName = GetLocalizedTestName(result.TestName);
                var detail = TruncateForPdf(result.Message);

                table.Cell().Border(1).BorderColor(palette.Border).Padding(6)
                    .Text(index.ToString()).FontSize(9).FontColor(palette.TextMuted);
                table.Cell().Border(1).BorderColor(palette.Border).Padding(6)
                    .Text(testName).FontSize(9);
                table.Cell().Border(1).BorderColor(palette.Border).Padding(6)
                    .Text($"{statusIcon} {statusText}").FontSize(9).FontColor(statusColor);
                table.Cell().Border(1).BorderColor(palette.Border).Padding(6)
                    .Text(detail).FontSize(9).FontColor(palette.TextSecondary);

                index++;
            }
        });
    }

    private void PdfFooter(IContainer container, FullTestReport report, ReportPalette palette)
    {
        var generatedLabel = _localization.CurrentLanguage == "en" ? "Report generated" : "Báo cáo tạo lúc";
        var pageLabel = _localization.CurrentLanguage == "en" ? "Page" : "Trang";
        RenderPdfFooterLinks(
            container,
            $"{generatedLabel} {report.GeneratedAt:dd/MM/yyyy HH:mm}",
            pageLabel.Length,
            pageLabel,
            palette);
    }
}
