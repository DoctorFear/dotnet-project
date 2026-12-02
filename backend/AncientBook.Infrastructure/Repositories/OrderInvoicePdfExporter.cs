using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AncientBook.Infrastructure.Repositories;

// Cung cấp bảng màu, font tiếng Việt và component dùng chung cho các trình xuất PDF
internal static class PdfStyleHelper
{
    internal const string PrimaryBlue = "#0B409C";
    internal const string DarkNavy = "#0D226B";
    internal const string Ink = "#071233";
    internal const string Muted = "#5B6E99";
    internal const string AliceBg = "#F2F7FF";
    internal const string Hairline = "#DCE6F7";
    internal const string SubtitleLight = "#DBEAFE";

    internal const string SuccessBg = "#ECFDF5";
    internal const string SuccessText = "#15803D";
    internal const string WarningBg = "#FEF3C7";
    internal const string WarningText = "#B45309";
    internal const string DangerBg = "#FEF2F2";
    internal const string DangerText = "#D93838";
    internal const string InfoBg = "#DBEAFE";
    internal const string InfoText = "#0B409C";
    internal const string ReturnedBg = "#EFEDFF";
    internal const string ReturnedText = "#5140B8";

    internal static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    internal static readonly string[] BodyFonts = OperatingSystem.IsWindows()
        ? ["Segoe UI", "Arial", "DejaVu Sans"]
        : ["DejaVu Sans", "Liberation Sans", "Lato"];

    internal static readonly string[] BrandFonts = OperatingSystem.IsWindows()
        ? ["Georgia", "Times New Roman", "DejaVu Serif"]
        : ["DejaVu Serif", "Georgia", "Lato"];

    internal static string Money(decimal value) => $"{value.ToString("N0", ViCulture)} đ";

    // Quy đổi mốc thời gian UTC về giờ Việt Nam khi hiển thị trên chứng từ
    internal static DateTime ToVietnamTime(DateTime value)
    {
        if (value.Kind == DateTimeKind.Utc)
        {
            var tzId = OperatingSystem.IsWindows() ? "SE Asia Standard Time" : "Asia/Ho_Chi_Minh";
            var tz = TimeZoneInfo.FindSystemTimeZoneById(tzId);
            return TimeZoneInfo.ConvertTimeFromUtc(value, tz);
        }
        return value;
    }

    // Vẽ nhãn trạng thái bo tròn thống nhất giữa Hóa đơn và Báo cáo
    internal static void PillBadge(IContainer container, string text, string bgHex, string textHex)
    {
        container
            .Background(bgHex)
            .CornerRadius(10)
            .PaddingVertical(2.5f)
            .PaddingHorizontal(9)
            .Text(text)
            .FontSize(8.5f)
            .SemiBold()
            .FontColor(textHex);
    }

    internal static void TableHeaderCell(IContainer container, string text, bool alignRight = false, bool alignCenter = false)
    {
        var styled = container
            .Background(AliceBg)
            .BorderBottom(0.8f)
            .BorderColor(Hairline)
            .PaddingVertical(7)
            .PaddingHorizontal(6);

        if (alignRight) styled = styled.AlignRight();
        else if (alignCenter) styled = styled.AlignCenter();

        styled.Text(text).FontSize(8.5f).SemiBold().FontColor(PrimaryBlue);
    }

    internal static void TableBodyCell(IContainer container, Action<IContainer> buildContent, bool isEvenRow = false)
    {
        var cell = container
            .Background(isEvenRow ? "#FAFBFD" : "#FFFFFF")
            .BorderBottom(0.6f)
            .BorderColor(Hairline)
            .PaddingVertical(7)
            .PaddingHorizontal(6)
            .AlignMiddle();

        buildContent(cell);
    }
}

// Trình kết xuất Hóa đơn bán hàng PDF cho đơn hàng
public class OrderInvoicePdfExporter : IOrderInvoicePdfExporter
{
    public byte[] Export(OrderResponseDto order) => Document.Create(document =>
    {
        var hasPhysical = order.OrderItems.Any(i => i.PurchaseType == PurchaseType.Physical);
        var hasDigital = order.OrderItems.Any(i => i.PurchaseType == PurchaseType.EBook || i.PurchaseType == PurchaseType.Rental);
        var totalQuantity = order.OrderItems.Sum(i => Math.Max(1, i.Quantity));
        var subTotal = order.SubTotal > 0 ? order.SubTotal : order.FinalAmount;
        var generatedAt = TimeZoneHelper.GetVietnamTime();

        document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(0);
            page.DefaultTextStyle(text => text
                .FontFamily(PdfStyleHelper.BodyFonts)
                .FontSize(9.5f)
                .FontColor(PdfStyleHelper.Ink));

            page.Header().Background(PdfStyleHelper.PrimaryBlue).PaddingHorizontal(32).PaddingVertical(20).Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("Ancient Book")
                        .FontFamily(PdfStyleHelper.BrandFonts)
                        .FontSize(20)
                        .Bold()
                        .FontColor(Colors.White);
                    col.Item().PaddingTop(2).Text("Nhà sách trực tuyến")
                        .FontSize(9.5f)
                        .FontColor(PdfStyleHelper.SubtitleLight);
                });

                row.ConstantItem(180).AlignRight().AlignMiddle().Column(col =>
                {
                    col.Item().AlignRight().Text("HÓA ĐƠN BÁN HÀNG")
                        .FontSize(8.5f)
                        .SemiBold()
                        .FontColor(PdfStyleHelper.SubtitleLight);
                    col.Item().AlignRight().PaddingTop(2).Text($"#{order.Id}")
                        .FontSize(20)
                        .Bold()
                        .FontColor(Colors.White);
                });
            });

            page.Content().PaddingHorizontal(32).PaddingTop(20).PaddingBottom(14).Column(column =>
            {
                column.Spacing(16);

                // Khối 3 cột thông tin Người nhận, Ngày đặt/Trạng thái, Thanh toán
                column.Item().Row(row =>
                {
                    row.Spacing(16);

                    row.RelativeItem(1.3f).Column(col =>
                    {
                        col.Spacing(3);
                        col.Item().Text("Người nhận").FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                        col.Item().Text(string.IsNullOrWhiteSpace(order.User?.FullName) ? "Khách hàng" : order.User.FullName)
                            .FontSize(10).Bold().FontColor(PdfStyleHelper.Ink);
                        if (!string.IsNullOrWhiteSpace(order.User?.PhoneNumber))
                            col.Item().Text(order.User.PhoneNumber).FontSize(9.5f);
                        if (!string.IsNullOrWhiteSpace(order.User?.Email))
                            col.Item().Text(order.User.Email).FontSize(8.5f).FontColor(PdfStyleHelper.Muted);

                        var shippingLine = hasPhysical
                            ? (string.IsNullOrWhiteSpace(order.ShippingAddress) ? "Chưa cập nhật địa chỉ giao hàng" : order.ShippingAddress)
                            : "Đơn sách điện tử, không giao hàng";
                        col.Item().PaddingTop(1).Text(shippingLine).FontSize(8.8f).FontColor(PdfStyleHelper.Muted);
                    });

                    row.RelativeItem(1f).Column(col =>
                    {
                        col.Spacing(3);
                        col.Item().Text("Ngày đặt").FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                        col.Item().Text(PdfStyleHelper.ToVietnamTime(order.OrderDate).ToString("HH:mm, dd/MM/yyyy"))
                            .FontSize(9.5f).SemiBold();

                        if (order.CompletedAt.HasValue)
                        {
                            col.Item().Text($"Hoàn thành: {PdfStyleHelper.ToVietnamTime(order.CompletedAt.Value):HH:mm, dd/MM/yyyy}")
                                .FontSize(8.2f).FontColor(PdfStyleHelper.Muted);
                        }

                        col.Item().PaddingTop(5).Text("Trạng thái").FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                        var (statusText, statusBg, statusColor) = ResolveStatusStyle(order.Status);
                        col.Item().AlignLeft().Element(badge => PdfStyleHelper.PillBadge(badge, statusText, statusBg, statusColor));
                    });

                    row.RelativeItem(1f).Column(col =>
                    {
                        col.Spacing(3);
                        col.Item().Text("Thanh toán").FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                        col.Item().Text(ResolvePaymentLabel(order.PaymentMethod))
                            .FontSize(9.5f).SemiBold();

                        var (payHint, payHintColor) = ResolvePaymentHint(order, hasPhysical);
                        col.Item().Text(payHint).FontSize(8.5f).FontColor(payHintColor);
                    });
                });

                // Bảng chi tiết sản phẩm trong đơn hàng
                column.Item().BorderTop(1.2f).BorderColor(PdfStyleHelper.PrimaryBlue).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(22);
                        c.RelativeColumn(2.4f);
                        c.ConstantColumn(76);
                        c.ConstantColumn(88);
                        c.ConstantColumn(74);
                        c.ConstantColumn(86);
                    });

                    table.Header(h =>
                    {
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "#");
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "Sản phẩm");
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "Hình thức");
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "SL / Thời hạn");
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "Đơn giá", alignRight: true);
                        PdfStyleHelper.TableHeaderCell(h.Cell(), "Thành tiền", alignRight: true);
                    });

                    for (var index = 0; index < order.OrderItems.Count; index++)
                    {
                        var item = order.OrderItems[index];
                        var isEven = index % 2 == 1;
                        var isBonusEbook = item.PurchaseType == PurchaseType.EBook && item.UnitPrice == 0;
                        var lineTotal = item.UnitPrice * Math.Max(1, item.Quantity);

                        PdfStyleHelper.TableBodyCell(table.Cell(), cell =>
                            cell.Text((index + 1).ToString()).FontSize(9).FontColor(PdfStyleHelper.Muted), isEven);

                        PdfStyleHelper.TableBodyCell(table.Cell(), cell => cell.Column(info =>
                        {
                            info.Spacing(2);
                            info.Item().Text(item.Book?.Title ?? $"Sách #{item.BookId}").FontSize(9.5f).SemiBold();
                            if (!string.IsNullOrWhiteSpace(item.Book?.Author))
                                info.Item().Text(item.Book.Author).FontSize(8.3f).FontColor(PdfStyleHelper.Muted);
                        }), isEven);

                        PdfStyleHelper.TableBodyCell(table.Cell(), cell =>
                            cell.Text(ResolveFormatLabel(item)).FontSize(9), isEven);

                        PdfStyleHelper.TableBodyCell(table.Cell(), cell => cell.Column(meta =>
                        {
                            meta.Spacing(1.5f);
                            meta.Item().Text(ResolveDurationOrQty(item)).FontSize(9);
                            if (item.PurchaseType == PurchaseType.Rental && item.RentalEndDate.HasValue)
                            {
                                meta.Item().Text($"HSD: {PdfStyleHelper.ToVietnamTime(item.RentalEndDate.Value):dd/MM/yyyy}")
                                    .FontSize(7.8f).FontColor(PdfStyleHelper.Muted);
                            }
                        }), isEven);

                        PdfStyleHelper.TableBodyCell(table.Cell(), cell =>
                            cell.AlignRight().Text(PdfStyleHelper.Money(item.UnitPrice)).FontSize(9), isEven);

                        PdfStyleHelper.TableBodyCell(table.Cell(), cell =>
                        {
                            if (isBonusEbook)
                                cell.AlignRight().Text("0 đ (Tặng kèm)").FontSize(8.5f).SemiBold().FontColor(PdfStyleHelper.SuccessText);
                            else
                                cell.AlignRight().Text(PdfStyleHelper.Money(lineTotal)).FontSize(9.5f).SemiBold();
                        }, isEven);
                    }
                });

                // Khối ghi chú bên trái và bảng tổng tiền bên phải
                column.Item().Row(row =>
                {
                    row.Spacing(20);

                    row.RelativeItem().Column(notes =>
                    {
                        notes.Spacing(4);
                        notes.Item().Text($"{order.OrderItems.Count} sản phẩm ({totalQuantity} cuốn/bản).")
                            .FontSize(8.8f).FontColor(PdfStyleHelper.Muted);

                        if (hasDigital)
                        {
                            notes.Item().Text("Sách điện tử được kích hoạt trong Tủ sách cá nhân sau khi đơn hoàn tất thanh toán.")
                                .FontSize(8.8f).FontColor(PdfStyleHelper.Muted);
                        }

                        if (order.RewardPoints > 0 && order.IsPaid && !string.Equals(order.PointStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                        {
                            var pointState = string.Equals(order.PointStatus, "Pending", StringComparison.OrdinalIgnoreCase)
                                ? "chờ duyệt"
                                : "đã vào ví";
                            notes.Item().Text($"Điểm thưởng F-Point: +{order.RewardPoints.ToString("N0", PdfStyleHelper.ViCulture)} điểm ({pointState}).")
                                .FontSize(8.8f).FontColor(PdfStyleHelper.PrimaryBlue);
                        }

                        if (order.DiscountAmount > 0)
                        {
                            notes.Item().Text("Đã áp dụng giảm trừ bằng điểm thưởng F-Point.")
                                .FontSize(8.8f).FontColor(PdfStyleHelper.Muted);
                        }

                        if (order.Status == OrderStatus.Failed && !string.IsNullOrWhiteSpace(order.FailureReason))
                        {
                            notes.Item().Text($"Lý do hủy/thất bại: {order.FailureReason}")
                                .FontSize(8.8f).FontColor(PdfStyleHelper.DangerText);
                        }
                    });

                    row.ConstantItem(225).Column(totals =>
                    {
                        totals.Spacing(6);

                        totals.Item().PaddingHorizontal(8).Row(r =>
                        {
                            r.RelativeItem().Text("Tạm tính").FontSize(9.5f).FontColor(PdfStyleHelper.Muted);
                            r.AutoItem().AlignRight().Text(PdfStyleHelper.Money(subTotal)).FontSize(9.5f);
                        });

                        totals.Item().PaddingHorizontal(8).Row(r =>
                        {
                            r.RelativeItem().Text("Giảm giá").FontSize(9.5f).FontColor(PdfStyleHelper.Muted);
                            var discountText = order.DiscountAmount > 0
                                ? $"-{PdfStyleHelper.Money(order.DiscountAmount)}"
                                : "0 đ";
                            r.AutoItem().AlignRight().Text(discountText).FontSize(9.5f);
                        });

                        totals.Item()
                            .BorderTop(1.2f)
                            .BorderColor(PdfStyleHelper.PrimaryBlue)
                            .Background(PdfStyleHelper.AliceBg)
                            .PaddingVertical(9)
                            .PaddingHorizontal(10)
                            .Row(r =>
                            {
                                r.RelativeItem().AlignMiddle().Text("Tổng thanh toán")
                                    .FontSize(10).SemiBold().FontColor(PdfStyleHelper.Ink);
                                r.AutoItem().AlignRight().AlignMiddle().Text(PdfStyleHelper.Money(order.FinalAmount))
                                    .FontSize(13).Bold().FontColor(PdfStyleHelper.PrimaryBlue);
                            });
                    });
                });
            });

            page.Footer().PaddingHorizontal(32).PaddingBottom(20).Column(footer =>
            {
                footer.Spacing(8);
                footer.Item().LineHorizontal(0.8f).LineColor("#CBD5E1").LineDashPattern(new float[] { 4, 3 });
                footer.Item().Row(row =>
                {
                    row.RelativeItem().Text("Cảm ơn bạn đã mua sắm tại Ancient Book.")
                        .FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                    row.AutoItem().AlignRight().Text($"Hóa đơn tạo tự động từ hệ thống · {generatedAt:HH:mm, dd/MM/yyyy}")
                        .FontSize(8.5f).FontColor(PdfStyleHelper.Muted);
                });
            });
        });
    }).GeneratePdf();

    private static (string Label, string Bg, string Text) ResolveStatusStyle(OrderStatus status) => status switch
    {
        OrderStatus.Pending => ("Chờ xác nhận", PdfStyleHelper.WarningBg, PdfStyleHelper.WarningText),
        OrderStatus.Confirmed => ("Đã xác nhận", PdfStyleHelper.InfoBg, PdfStyleHelper.InfoText),
        OrderStatus.Prepared => ("Đã chuẩn bị xong", PdfStyleHelper.InfoBg, PdfStyleHelper.InfoText),
        OrderStatus.Shipping => ("Đang giao", PdfStyleHelper.InfoBg, PdfStyleHelper.InfoText),
        OrderStatus.Completed => ("Hoàn thành", PdfStyleHelper.SuccessBg, PdfStyleHelper.SuccessText),
        OrderStatus.Failed => ("Đã hủy / Thất bại", PdfStyleHelper.DangerBg, PdfStyleHelper.DangerText),
        OrderStatus.ReturnRequested => ("Chờ duyệt hoàn trả", PdfStyleHelper.WarningBg, PdfStyleHelper.WarningText),
        OrderStatus.ReturnApproved => ("Đã duyệt hoàn trả", PdfStyleHelper.InfoBg, PdfStyleHelper.InfoText),
        OrderStatus.Returned => ("Hoàn trả thành công", PdfStyleHelper.ReturnedBg, PdfStyleHelper.ReturnedText),
        _ => (status.ToString(), PdfStyleHelper.AliceBg, PdfStyleHelper.Muted)
    };

    private static string ResolvePaymentLabel(string? paymentMethod)
    {
        if (string.Equals(paymentMethod, "COD", StringComparison.OrdinalIgnoreCase))
            return "Tiền mặt (COD)";
        if (string.Equals(paymentMethod, "SePay", StringComparison.OrdinalIgnoreCase))
            return "Chuyển khoản (SePay)";
        return string.IsNullOrWhiteSpace(paymentMethod) ? "Chưa cập nhật" : paymentMethod.Trim();
    }

    private static (string Hint, string Color) ResolvePaymentHint(OrderResponseDto order, bool hasPhysical)
    {
        if (order.IsPaid)
            return ("Đã thanh toán", PdfStyleHelper.SuccessText);
        if (hasPhysical && string.Equals(order.PaymentMethod, "COD", StringComparison.OrdinalIgnoreCase))
            return ("Trả cho shipper khi nhận hàng", PdfStyleHelper.Muted);
        return ("Chưa thanh toán", PdfStyleHelper.WarningText);
    }

    private static string ResolveFormatLabel(OrderItemResponseDto item) => item.PurchaseType switch
    {
        PurchaseType.EBook => "Mua E-Book",
        PurchaseType.Rental => "Thuê E-Book",
        _ => "Sách vật lý"
    };

    private static string ResolveDurationOrQty(OrderItemResponseDto item)
    {
        if (item.PurchaseType == PurchaseType.EBook) return "Vĩnh viễn";
        if (item.PurchaseType == PurchaseType.Rental)
        {
            return item.RentalDuration switch
            {
                RentalDurationType.Weekly => "1 tuần (7 ngày)",
                RentalDurationType.Monthly => "1 tháng",
                RentalDurationType.Yearly => "1 năm",
                _ => "Gói thuê"
            };
        }
        return $"x{Math.Max(1, item.Quantity)}";
    }
}
