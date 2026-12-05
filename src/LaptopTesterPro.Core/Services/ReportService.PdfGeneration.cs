using System.Text;
using System.Text.Json;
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
        RamInfo? ramInfo = null)
    {
        var passRate = CalculatePassRate(report);
        var overallStatus = GetOverallStatus(report, passRate);
        // Snapshot list once — avoid re-enumeration during layout
        var tests = report.TestResults ?? new List<TestResult>();

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Segoe UI").FontColor(ReportColors.Text));
                
                page.Header().Element(c => PdfHeader(c, report));
                page.Content().Element(c => PdfContent(c, report, overallStatus, passRate, notes, tests, cpuInfo, ramInfo));
                page.Footer().Element(c => PdfFooter(c, report));
            });
        }).GeneratePdf(outputPath);
    }

    private void PdfHeader(IContainer container, FullTestReport report)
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
                AddPdfBranding(col, _localization.Get("report.reporttitle"), "LaptopTester");
            });
            row.ConstantItem(150).AlignRight().Column(col =>
            {
                col.Item().Text(report.GeneratedAt.ToString("dd/MM/yyyy HH:mm")).FontSize(10).AlignRight();
                col.Item().Text($"S/N: {report.System.SerialNumber}").FontSize(9).FontColor(ReportColors.TextMuted).AlignRight();
            });
        });
    }

    private void PdfContent(
        IContainer container,
        FullTestReport report,
        string overallStatus,
        double passRate,
        string? notes,
        List<TestResult>? testsOverride = null,
        CpuInfo? cpuInfo = null,
        RamInfo? ramInfo = null)
    {
        var tests = testsOverride ?? report.TestResults;
        container.PaddingTop(15).Column(column =>
        {
            // Device Info Section
            column.Item().PaddingBottom(15).Column(info =>
            {
                info.Item().Text(_localization.Get("report.export.deviceInfo")).FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                info.Item().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn();
                        cols.RelativeColumn();
                    });
                    
                    table.Cell().Padding(4).Text(t => { t.Span(_localization.Get("report.export.manufacturer") + ": ").FontColor(ReportColors.TextMuted); t.Span(report.System.Manufacturer).Bold(); });
                    table.Cell().Padding(4).Text(t => { t.Span("Model: ").FontColor(ReportColors.TextMuted); t.Span(report.System.Model).Bold(); });
                    table.Cell().Padding(4).Text(t => { t.Span("BIOS: ").FontColor(ReportColors.TextMuted); t.Span(report.System.BiosVersion); });
                    table.Cell().Padding(4).Text(t => { t.Span("OS: ").FontColor(ReportColors.TextMuted); t.Span(report.System.OsVersion); });
                    if (cpuInfo != null)
                        table.Cell().Padding(4).Text(t => { t.Span("CPU: ").FontColor(ReportColors.TextMuted); t.Span(cpuInfo.Name).Bold(); });
                    if (ramInfo != null)
                        table.Cell().Padding(4).Text(t =>
                        {
                            t.Span("RAM: ").FontColor(ReportColors.TextMuted);
                            t.Span(FormatRamSummary(ramInfo)).Bold();
                        });
                });
            });

            // Summary Section
            column.Item().PaddingBottom(15).Border(1).BorderColor(ReportColors.Border).Column(summary =>
            {
                summary.Item().Background(ReportColors.Background).Padding(12).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text(_localization.Get("report.export.summary")).FontSize(11).Bold();
                        c.Item().PaddingTop(4).Text(string.Format(_localization.Get("report.export.passRate"), $"{passRate:F0}")).FontSize(14).Bold()
                            .FontColor(passRate >= VerdictBands.GoodMin ? ReportColors.Success : passRate >= VerdictBands.PoorMin ? ReportColors.Warning : ReportColors.Error);
                    });
                    row.ConstantItem(200).AlignRight().Column(c =>
                    {
                        c.Item().Text(overallStatus).FontSize(16).Bold()
                            .FontColor(GetOverallStatusColor(report, passRate));
                    });
                });
                
                summary.Item().Padding(12).Row(row =>
                {
                    row.RelativeItem().Text(t =>
                    {
                        t.Span($"{_localization.Get("report.total")}: {report.TotalTests}").Bold();
                        t.Span("  |  ").FontColor(ReportColors.TextMuted);
                        t.Span($"✓ {_localization.Get("report.passed")}: {report.PassedTests}").FontColor(ReportColors.Success);
                        t.Span("  |  ").FontColor(ReportColors.TextMuted);
                        t.Span($"⚠ {_localization.Get("report.warning")}: {report.WarningTests}").FontColor(ReportColors.Warning);
                        t.Span("  |  ").FontColor(ReportColors.TextMuted);
                        t.Span($"✗ {_localization.Get("report.failed")}: {report.FailedTests}").FontColor(ReportColors.Error);
                        t.Span("  |  ").FontColor(ReportColors.TextMuted);
                        t.Span($"– {_localization.Get("evaluation.skipped")}: {tests.Count(result => result.Status == TestStatus.Skipped)}").FontColor(ReportColors.TextMuted);
                    });
                });
            });

            // Test Results Table
            column.Item().Text(_localization.Get("report.export.details").ToUpperInvariant()).FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
            column.Item().PaddingTop(8).Element(c => PdfTestTable(c, tests));

            // Notes Section
            if (!string.IsNullOrWhiteSpace(notes))
            {
                column.Item().PaddingTop(20).Column(notesCol =>
                {
                    notesCol.Item().Text(_localization.Get("report.notes").ToUpperInvariant()).FontSize(11).Bold().FontColor(ReportColors.TextSecondary);
                    notesCol.Item().PaddingTop(8).Border(1).BorderColor(ReportColors.Border)
                        .Background(ReportColors.Background).Padding(10)
                        .Text(notes).FontSize(9).LineHeight(1.5f);
                });
            }
        });
    }

    private void PdfTestTable(IContainer container, List<TestResult> tests)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(25);      // #
                columns.RelativeColumn(2.5f);    // Tên bài test
                columns.RelativeColumn(1.2f);    // Kết quả
                columns.RelativeColumn(3.5f);    // Chi tiết
            });

            // Header
            table.Header(header =>
            {
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text("#").Bold().FontSize(9);
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text(_localization.Get("report.test")).Bold().FontSize(9);
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text(_localization.Get("report.result")).Bold().FontSize(9);
                header.Cell().Background(ReportColors.Background).Border(1).BorderColor(ReportColors.Border)
                    .Padding(6).Text(_localization.Get("report.details")).Bold().FontSize(9);
            });

            // Rows — truncate long messages (shop sessions can have huge SMART dumps)
            int index = 1;
            foreach (var result in tests)
            {
                var statusColor = GetStatusColor(result.Status);
                var statusIcon = GetStatusIcon(result.Status);
                var statusText = GetStatusTextVi(result.Status);
                var testName = GetLocalizedTestName(result.TestName);
                var detail = TruncateForPdf(result.Message);
                
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text(index.ToString()).FontSize(9).FontColor(ReportColors.TextMuted);
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text(testName).FontSize(9);
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text($"{statusIcon} {statusText}").FontSize(9).FontColor(statusColor);
                table.Cell().Border(1).BorderColor(ReportColors.Border).Padding(6)
                    .Text(detail).FontSize(9).FontColor(ReportColors.TextSecondary);
                
                index++;
            }
        });
    }

    private void PdfFooter(IContainer container, FullTestReport report)
    {
        container.PaddingTop(10).BorderTop(1).BorderColor(ReportColors.Border).PaddingTop(8).Row(row =>
        {
            var generatedLabel = _localization.CurrentLanguage == "en" ? "Report generated" : "Báo cáo tạo lúc";
            var pageLabel = _localization.CurrentLanguage == "en" ? "Page" : "Trang";
            row.RelativeItem().Text($"{ReportFooterBrand} • {generatedLabel} {report.GeneratedAt:dd/MM/yyyy HH:mm}")
                .FontSize(8).FontColor(ReportColors.TextMuted);
            row.ConstantItem(80).AlignRight().Text(x =>
            {
                x.Span(pageLabel + " ").FontSize(8).FontColor(ReportColors.TextMuted);
                x.CurrentPageNumber().FontSize(8).FontColor(ReportColors.TextMuted);
                x.Span("/").FontSize(8).FontColor(ReportColors.TextMuted);
                x.TotalPages().FontSize(8).FontColor(ReportColors.TextMuted);
            });
        });
    }
}
