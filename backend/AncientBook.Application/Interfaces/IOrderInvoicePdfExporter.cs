using AncientBook.Application.DTOs;

namespace AncientBook.Application.Interfaces;

// Hợp đồng kết xuất hóa đơn bán hàng PDF cho đơn hàng
public interface IOrderInvoicePdfExporter
{
    byte[] Export(OrderResponseDto order);
}
