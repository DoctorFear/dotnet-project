using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using AncientBook.Application.Common;

namespace AncientBook.Application.Interfaces
{
    public interface IOrderService
    {
        Task<bool> UpdateOrderStatusAsync(int orderId, OrderStatus newStatus, string? updatedBy = null);
        Task<bool> CancelOrder(int orderId, int userId, string? bankAccount = null);
        Task<bool> RequestRefundOrder(int orderId);
        Task<PagedResult<OrderResponseDto>> GetPagedOrdersAsync(GetOrdersQuery query);
        Task<bool> ApproveReturnOrderAsync(int orderId, string adminUser);
        Task<bool> RejectReturnOrderAsync(int orderId, string adminUser, string? reason = null);
        Task<OrderResponseDto?> GetOrderByIdAsync(int orderId);
    }
}