using System;
using System.Linq;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AncientBook.Infrastructure.Repositories;

// Trình kết xuất Báo cáo thống kê & tồn kho PDF
public class ReportPdfExporter : IReportPdfExporter
{
    public byte[] Export(DashboardReportDto report) => Document.Create(document =>
    {
        var typeLabel = report.PurchaseType switch
        {
            "physical" => "Sách giấy",
            "rental" => "Thuê đọc",
            "ebook" => "E-Book",
            _ => "Tất cả"
        };
        var scopeLabel = report.DetailedExport
            ? "Báo cáo chi tiết toàn diện"
            : "Báo cáo tổng quan KPI";
        var periodText = $"{report.FromDate:dd/MM/yyyy} – {report.ToDate:dd/MM/yyyy}";
        var totalQuantity = report.PhysicalQuantity + report.EBookQuantity + report.RentalQuantity;

        document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(0);
            page.DefaultTextStyle(text => text
                .FontFamily(PdfStyleHelper.BodyFonts)
                .FontSize(9.5f)
                .FontColor(PdfStyleHelper.Ink));

            // Header trang 1 hiển thị đầy đủ; trang 2 trở đi dùng thanh thu gọn
            page.Header().Column(headerCol =>
            {
                headerCol.Item().ShowOnce().Background(PdfStyleHelper.PrimaryBlue)
                    .PaddingHorizontal(30).PaddingVertical(18).Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text("Ancient Book")
                                .FontFamily(PdfStyleHelper.BrandFonts)
                                .FontSize(20)
                                .Bold()
                                .FontColor(Colors.White);
                            col.Item().PaddingTop(2).Text("Báo cáo thống kê")
                                .FontSize(9.5f)
                                .FontColor(PdfStyleHelper.SubtitleLight);
                        });

                        row.ConstantItem(195).AlignRight().AlignMiddle().Column(col =>
                        {
                            col.Item().AlignRight().Text("Kỳ báo cáo")
                                .FontSize(8.5f)
                                .FontColor(PdfStyleHelper.SubtitleLight);
                            col.Item().AlignRight().PaddingTop(2).Text(periodText)
                                .FontSize(12)
                                .Bold()
                                .FontColor(Colors.White);
                        });
                    });

                headerCol.Item().SkipOnce().Background(PdfStyleHelper.PrimaryBlue)
                    .PaddingHorizontal(30).PaddingVertical(11).Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().Text("Ancient Book")
                            .FontFamily(PdfStyleHelper.BrandFonts)
                            .FontSize(15)
                            .Bold()
                            .FontColor(Colors.White);
                        row.AutoItem().AlignMiddle().Text($"Báo cáo thống kê · {periodText}")
                            .FontSize(9)
                            .FontColor(PdfStyleHelper.SubtitleLight);
                    });
            });

            page.Content().PaddingHorizontal(30).PaddingTop(16).PaddingBottom(12).Column(column =>
            {
                column.Spacing(14);

                // Khối thông tin phát hành báo cáo
                column.Item().BorderBottom(0.9f).BorderColor(PdfStyleHelper.PrimaryBlue).PaddingBottom(10).Column(meta =>
                {
                    meta.Spacing(3);
                    MetaRow(meta, "Xuất lúc", $"{report.GeneratedAt:HH:mm, dd/MM/yyyy} (giờ Việt Nam)");
                    MetaRow(meta, "Người xuất", string.IsNullOrWhiteSpace(report.ExportedBy) ? "Quản trị viên" : report.ExportedBy);
                    MetaRow(meta, "Phạm vi", scopeLabel);
                    MetaRow(meta, "Bộ lọc", $"Thể loại: {report.Category ?? "Tất cả"} · NXB: {report.Publisher ?? "Tất cả"} · Hình thức: {typeLabel}");
                    MetaRow(meta, "Cách tính", "Doanh thu thực thu sau giảm giá của đơn đã thanh toán và hoàn thành, theo ngày đặt đơn.");
                });

                // Phần 1: Tóm tắt kỳ báo cáo
                column.Item().Column(section =>
                {
                    section.Spacing(6);
                    SectionTitle(section, "Tóm tắt kỳ báo cáo");
                    section.Item().BorderTop(1.1f).BorderColor(PdfStyleHelper.PrimaryBlue).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.1f);
                            c.RelativeColumn(1f);
                            c.ConstantColumn(18);
                            c.RelativeColumn(1.1f);
                            c.RelativeColumn(1f);
                        });

                        KpiRow(table,
                            "Tổng doanh thu", PdfStyleHelper.Money(report.TotalRevenue), true,
                            "Tổng số đầu sách", report.TotalBooks.ToString("N0", PdfStyleHelper.ViCulture), false);
                        KpiRow(table,
                            "Đơn hoàn thành", $"{report.CompletedOrders.ToString("N0", PdfStyleHelper.ViCulture)} đơn", false,
                            "Đang kinh doanh", $"{report.TotalSellingBooks.ToString("N0", PdfStyleHelper.ViCulture)} đầu sách", false);
                        KpiRow(table,
                            "SL bán & thuê", $"{totalQuantity.ToString("N0", PdfStyleHelper.ViCulture)} ấn bản", false,
                            "Cảnh báo tồn kho", $"{report.TotalLowStockBooks} đầu sách (≤ {report.LowStockThreshold})", false);
                    });
                });

                // Phần 2: Doanh thu theo hình thức
                column.Item().Column(section =>
                {
                    section.Spacing(6);
                    SectionTitle(section, "Doanh thu theo hình thức");
                    section.Item().BorderTop(1.1f).BorderColor(PdfStyleHelper.PrimaryBlue).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2.1f);
                            c.ConstantColumn(86);
                            c.ConstantColumn(116);
                            c.ConstantColumn(68);
                        });

                        table.Header(h =>
                        {
                            PdfStyleHelper.TableHeaderCell(h.Cell(), "Hình thức");
                            PdfStyleHelper.TableHeaderCell(h.Cell(), "Số lượng", alignRight: true);
                            PdfStyleHelper.TableHeaderCell(h.Cell(), "Doanh thu", alignRight: true);
                            PdfStyleHelper.TableHeaderCell(h.Cell(), "Tỷ trọng", alignRight: true);
                        });

                        RevenueFormatRow(table, "Sách giấy", $"{report.PhysicalQuantity:N0} cuốn", report.PhysicalRevenue, report.TotalRevenue, false);
                        RevenueFormatRow(table, "E-Book vĩnh viễn", $"{report.EBookQuantity:N0} bản", report.EBookRevenue, report.TotalRevenue, true);
                        RevenueFormatRow(table, "Thuê đọc", $"{report.RentalQuantity:N0} lượt", report.RentalRevenue, report.TotalRevenue, false);

                        SummaryCell(table.Cell(), "Tổng", alignRight: false, highlight: false);
                        SummaryCell(table.Cell(), $"{totalQuantity:N0}", alignRight: true, highlight: false);
                        SummaryCell(table.Cell(), PdfStyleHelper.Money(report.TotalRevenue), alignRight: true, highlight: true);
                        SummaryCell(table.Cell(), report.TotalRevenue > 0 ? "100%" : "0%", alignRight: true, highlight: false);
                    });
                });

                // Phần 3: Top 10 sách theo số lượng bán và thuê
                column.Item().Column(section =>
                {
                    section.Spacing(6);
                    SectionTitle(section, "Top 10 sách theo số lượng bán và thuê");
                    if (report.TopBooks.Count == 0)
                    {
                        section.Item().Background(PdfStyleHelper.AliceBg).Padding(10)
                            .Text("Không có giao dịch phát sinh trong kỳ báo cáo.")
                            .FontSize(9).FontColor(PdfStyleHelper.Muted);
                    }
                    else
                    {
                        section.Item().BorderTop(1.1f).BorderColor(PdfStyleHelper.PrimaryBlue).Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(24);
                                c.RelativeColumn(2.6f);
                                c.ConstantColumn(44);
                                c.ConstantColumn(50);
                                c.ConstantColumn(44);
                                c.ConstantColumn(96);
                            });

                            table.Header(h =>
                            {
                                PdfStyleHelper.TableHeaderCell(h.Cell(), "#");
                                PdfStyleHelper.TableHeaderCell(h.Cell(), "Tên sách");
                                PdfStyleHelper.TableHeaderCell(h.Cell(), "Giấy", alignRight: true);
                                PdfStyleHelper.TableHeaderCell(h.Cell(), "E-Book", alignRight: true);
                                PdfStyleHelper.TableHeaderCell(h.Cell(), "Thuê", alignRight: true);
                                PdfStyleHelper.TableHeaderCell(h.Cell(), "Doanh thu", alignRight: true);
                            });

                            for (var i = 0; i < report.TopBooks.Count; i++)
                            {
                                var book = report.TopBooks[i];
                                var isEven = i % 2 == 1;
                                PdfStyleHelper.TableBodyCell(table.Cell(), c => c.Text((i + 1).ToString()).FontSize(9).FontColor(PdfStyleHelper.Muted), isEven);
                                PdfStyleHelper.TableBodyCell(table.Cell(), c => c.Text(book.Title).FontSize(9.2f), isEven);
                                PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(book.SoldQuantity.ToString()).FontSize(9), isEven);
                                PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(book.EBookQuantity.ToString()).FontSize(9), isEven);
                                PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(book.RentalQuantity.ToString()).FontSize(9), isEven);
                                PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(PdfStyleHelper.Money(book.TotalAmount)).FontSize(9.2f).SemiBold(), isEven);
                            }
                        });
                    }
                });

                if (report.DetailedExport)
                {
                    ComposeDetails(column, report);
                }
            });

            page.Footer().PaddingHorizontal(30).PaddingBottom(16).PaddingTop(6).Column(footer =>
            {
                footer.Spacing(6);
                footer.Item().LineHorizontal(0.7f).LineColor(PdfStyleHelper.Hairline);
                footer.Item().Row(row =>
                {
                    row.RelativeItem().Text("Ancient Book · Thống kê và báo cáo")
                        .FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                    row.AutoItem().AlignRight().Text(text =>
                    {
                        text.Span("Trang ").FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                        text.CurrentPageNumber().FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                        text.Span(" / ").FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                        text.TotalPages().FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                    });
                });
            });
        });
    }).GeneratePdf();

    private static void MetaRow(ColumnDescriptor column, string label, string value)
    {
        column.Item().Row(row =>
        {
            row.ConstantItem(74).Text(label).FontSize(8.8f).FontColor(PdfStyleHelper.Muted);
            row.RelativeItem().Text(value).FontSize(8.8f).FontColor(PdfStyleHelper.Ink);
        });
    }

    private static void SectionTitle(ColumnDescriptor column, string title)
    {
        column.Item().Text(title)
            .FontSize(11.5f)
            .SemiBold()
            .FontColor(PdfStyleHelper.PrimaryBlue);
    }

    private static void KpiRow(
        TableDescriptor table,
        string leftLabel, string leftValue, bool highlightLeft,
        string rightLabel, string rightValue, bool highlightRight)
    {
        table.Cell().BorderBottom(0.6f).BorderColor(PdfStyleHelper.Hairline).PaddingVertical(6.5f)
            .Text(leftLabel).FontSize(9).FontColor(PdfStyleHelper.Muted);
        table.Cell().BorderBottom(0.6f).BorderColor(PdfStyleHelper.Hairline).PaddingVertical(6.5f).AlignRight()
            .Text(leftValue)
            .FontSize(highlightLeft ? 11f : 9.5f)
            .Bold()
            .FontColor(highlightLeft ? PdfStyleHelper.PrimaryBlue : PdfStyleHelper.Ink);

        table.Cell();

        table.Cell().BorderBottom(0.6f).BorderColor(PdfStyleHelper.Hairline).PaddingVertical(6.5f)
            .Text(rightLabel).FontSize(9).FontColor(PdfStyleHelper.Muted);
        table.Cell().BorderBottom(0.6f).BorderColor(PdfStyleHelper.Hairline).PaddingVertical(6.5f).AlignRight()
            .Text(rightValue)
            .FontSize(highlightRight ? 11f : 9.5f)
            .Bold()
            .FontColor(highlightRight ? PdfStyleHelper.PrimaryBlue : PdfStyleHelper.Ink);
    }

    private static void RevenueFormatRow(TableDescriptor table, string label, string qtyText, decimal revenue, decimal totalRevenue, bool isEven)
    {
        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.Text(label).FontSize(9.2f), isEven);
        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(qtyText).FontSize(9.2f), isEven);
        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(PdfStyleHelper.Money(revenue)).FontSize(9.2f), isEven);
        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(PercentText(revenue, totalRevenue)).FontSize(9.2f), isEven);
    }

    private static void SummaryCell(IContainer container, string text, bool alignRight, bool highlight)
    {
        var styled = container
            .Background(PdfStyleHelper.AliceBg)
            .BorderTop(0.9f)
            .BorderBottom(0.8f)
            .BorderColor(PdfStyleHelper.PrimaryBlue)
            .PaddingVertical(7)
            .PaddingHorizontal(6);

        if (alignRight) styled = styled.AlignRight();

        styled.Text(text)
            .FontSize(9.5f)
            .Bold()
            .FontColor(highlight ? PdfStyleHelper.PrimaryBlue : PdfStyleHelper.Ink);
    }

    private static string PercentText(decimal part, decimal total)
    {
        if (total <= 0) return "0%";
        return $"{Math.Round(part * 100m / total, 0, MidpointRounding.AwayFromZero)}%";
    }

    private static void ComposeDetails(ColumnDescriptor column, DashboardReportDto report)
    {
        // Phần 4: Doanh thu theo ngày
        column.Item().Column(section =>
        {
            section.Spacing(6);
            SectionTitle(section, "Doanh thu theo ngày");
            section.Item().BorderTop(1.1f).BorderColor(PdfStyleHelper.PrimaryBlue).Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(72);
                    c.RelativeColumn();
                    c.RelativeColumn();
                    c.RelativeColumn();
                    c.RelativeColumn();
                    c.ConstantColumn(38);
                });

                table.Header(h =>
                {
                    PdfStyleHelper.TableHeaderCell(h.Cell(), "Ngày");
                    PdfStyleHelper.TableHeaderCell(h.Cell(), "Sách giấy", alignRight: true);
                    PdfStyleHelper.TableHeaderCell(h.Cell(), "E-Book", alignRight: true);
                    PdfStyleHelper.TableHeaderCell(h.Cell(), "Thuê đọc", alignRight: true);
                    PdfStyleHelper.TableHeaderCell(h.Cell(), "Tổng", alignRight: true);
                    PdfStyleHelper.TableHeaderCell(h.Cell(), "Đơn", alignRight: true);
                });

                for (var i = 0; i < report.RevenueTrend.Count; i++)
                {
                    var day = report.RevenueTrend[i];
                    var isEven = i % 2 == 1;
                    PdfStyleHelper.TableBodyCell(table.Cell(), c => c.Text(day.Date.ToString("dd/MM/yyyy")).FontSize(8.8f), isEven);
                    PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(PdfStyleHelper.Money(day.PhysicalRevenue)).FontSize(8.8f), isEven);
                    PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(PdfStyleHelper.Money(day.EBookRevenue)).FontSize(8.8f), isEven);
                    PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(PdfStyleHelper.Money(day.RentalRevenue)).FontSize(8.8f), isEven);
                    PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(PdfStyleHelper.Money(day.Revenue)).FontSize(8.8f).SemiBold(), isEven);
                    PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(day.CompletedOrders.ToString()).FontSize(8.8f), isEven);
                }

                SummaryCell(table.Cell(), "Tổng kỳ", alignRight: false, highlight: false);
                SummaryCell(table.Cell(), PdfStyleHelper.Money(report.RevenueTrend.Sum(d => d.PhysicalRevenue)), alignRight: true, highlight: false);
                SummaryCell(table.Cell(), PdfStyleHelper.Money(report.RevenueTrend.Sum(d => d.EBookRevenue)), alignRight: true, highlight: false);
                SummaryCell(table.Cell(), PdfStyleHelper.Money(report.RevenueTrend.Sum(d => d.RentalRevenue)), alignRight: true, highlight: false);
                SummaryCell(table.Cell(), PdfStyleHelper.Money(report.TotalRevenue), alignRight: true, highlight: true);
                SummaryCell(table.Cell(), report.CompletedOrders.ToString(), alignRight: true, highlight: false);
            });
        });

        // Ngắt trang sang bảng cảnh báo tồn kho cho gọn mắt
        column.Item().PageBreak();

        // Phần 5: Sách giấy tại ngưỡng cảnh báo tồn kho
        column.Item().Column(section =>
        {
            section.Spacing(8);
            SectionTitle(section, "Sách giấy tại ngưỡng cảnh báo tồn kho");
            section.Item().Text($"Tồn kho tại {report.GeneratedAt:HH:mm, dd/MM/yyyy}. Có {report.ExportInventory.Count} đầu sách giấy còn tối đa {report.LowStockThreshold} cuốn (gồm hết hàng), không phụ thuộc kỳ doanh thu hoặc hình thức mua.")
                .FontSize(9)
                .FontColor(PdfStyleHelper.Muted);

            if (report.ExportInventory.Count == 0)
            {
                section.Item().Background(PdfStyleHelper.AliceBg).Padding(10)
                    .Text("Không có đầu sách giấy nào dưới ngưỡng cảnh báo tồn kho.")
                    .FontSize(9).FontColor(PdfStyleHelper.Muted);
            }
            else
            {
                section.Item().BorderTop(1.1f).BorderColor(PdfStyleHelper.PrimaryBlue).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(2.4f);
                        c.ConstantColumn(126);
                        c.ConstantColumn(44);
                        c.ConstantColumn(86);
                    });

                    table.Header(h =>
                    {
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "Tên sách");
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "ISBN");
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "Tồn", alignRight: true);
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "Tình trạng", alignCenter: true);
                    });

                    for (var i = 0; i < report.ExportInventory.Count; i++)
                    {
                        var book = report.ExportInventory[i];
                        var isEven = i % 2 == 1;
                        var isOut = book.StockCount <= 0;

                        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.Text(book.Title).FontSize(9.2f), isEven);
                        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.Text(book.Isbn).FontSize(9), isEven);
                        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignRight().Text(book.StockCount.ToString()).FontSize(9.2f).Bold(), isEven);
                        PdfStyleHelper.TableBodyCell(table.Cell(), c => c.AlignCenter().Element(badge =>
                            PdfStyleHelper.PillBadge(
                                badge,
                                isOut ? "Hết hàng" : "Sắp hết",
                                isOut ? PdfStyleHelper.DangerBg : PdfStyleHelper.WarningBg,
                                isOut ? PdfStyleHelper.DangerText : PdfStyleHelper.WarningText)),
                            isEven);
                    }
                });
            }
        });
    }
}
