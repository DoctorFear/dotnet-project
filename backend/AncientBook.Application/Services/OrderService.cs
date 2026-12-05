using System;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Application.Common;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.Json;

namespace AncientBook.Application.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IInventoryRepository _inventoryRepository;
        private readonly IHmacSha256Hasher _hasher;
        private readonly HttpClient _httpClient;
        private readonly ILogger<OrderService> _logger;
        private readonly IWorkflowDbContext _workflow;
        private readonly IFPointService _loyalty;

        public OrderService(IOrderRepository orderRepository, IInventoryRepository inventoryRepository, IHmacSha256Hasher hasher, HttpClient httpClient, ILogger<OrderService> logger, IWorkflowDbContext workflow, IFPointService loyalty)
        {
            _orderRepository = orderRepository;
            _inventoryRepository = inventoryRepository;
            _hasher = hasher;
            _httpClient = httpClient;
            _logger = logger;
            _workflow = workflow;
            _loyalty = loyalty;
        }

        public async Task<bool> UpdateOrderStatusAsync(int orderId, OrderStatus newStatus, string? updatedBy = null)
        {
            await using var transaction = await _workflow.BeginWorkflowTransactionAsync();
            await _workflow.LockOrderAsync(orderId);
            var order = await _workflow.Set<Order>().Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId)
                ?? throw new KeyNotFoundException($"Không tìm thấy đơn hàng với ID: {orderId}");

            if (newStatus == OrderStatus.Failed)
            {
                if (order.Status == OrderStatus.Failed)
                    throw new InvalidOperationException("Đơn hàng đã ở trạng thái Thất bại.");

                var prevStatus = order.Status;
                var wasPaid = order.IsPaid;
                bool hasKeptPaidDigital = wasPaid && order.OrderItems.Any(i =>
                    i.PurchaseType == PurchaseType.Rental ||
                    (i.PurchaseType == PurchaseType.EBook && i.UnitPrice > 0));
                order.Status = OrderStatus.Failed;
                order.PayUrl = null;
                order.IsPaid = hasKeptPaidDigital;
                order.UpdatedAt = TimeZoneHelper.GetVietnamTime();
                order.UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? "Admin" : updatedBy;
                var failActorId = int.TryParse(updatedBy, out var parsedFailActorId) ? parsedFailActorId : (int?)null;

                if (prevStatus != OrderStatus.Returned)
                {
                    foreach (var item in order.OrderItems.Where(i => i.PurchaseType == PurchaseType.Physical))
                    {
                        await _inventoryRepository.IncreaseStockAsync(item.BookId, item.Quantity);
                    }
                }

                WorkflowSupport.StatusHistory(_workflow, order, prevStatus, order.UpdatedBy,
                    "Admin/Staff chuyển trạng thái đơn hàng sang Thất bại.");
                WorkflowSupport.Audit(_workflow, "OrderMarkedFailedByAdmin", "Order", orderId,
                    new { Status = prevStatus, IsPaid = wasPaid },
                    new { order.Status, order.IsPaid },
                    failActorId,
                    $"Admin/Staff chuyển đơn #{orderId} từ {prevStatus} sang Thất bại.");
                WorkflowSupport.Notify(_workflow,
                    $"Đơn #{orderId} đã được chuyển sang trạng thái Thất bại.",
                    orderId, order.UserId);
                await _workflow.SaveChangesAsync();
                await _loyalty.ReconcileOrderPointsAsync(orderId);
                await transaction.CommitAsync();
                _logger.LogInformation("Admin/Staff đã chuyển đơn hàng #{OrderId} từ {OldStatus} sang Thất bại.", orderId, prevStatus);
                return true;
            }

            if (order.Status == OrderStatus.ReturnApproved && newStatus == OrderStatus.Returned)
            {
                var prevStatus = order.Status;
                order.Status = OrderStatus.Returned;
                order.UpdatedAt = TimeZoneHelper.GetVietnamTime();
                order.UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? "Admin" : updatedBy;
                var returnActorId = int.TryParse(updatedBy, out var parsedReturnActorId) ? parsedReturnActorId : (int?)null;

                foreach (var item in order.OrderItems.Where(i => i.PurchaseType == PurchaseType.Physical))
                {
                    await _inventoryRepository.IncreaseStockAsync(item.BookId, item.Quantity);
                }

                WorkflowSupport.StatusHistory(_workflow, order, prevStatus, order.UpdatedBy,
                    "Admin/Staff xác nhận hoàn trả thành công.");
                WorkflowSupport.Audit(_workflow, "OrderReturnedByAdmin", "Order", orderId,
                    new { Status = prevStatus }, new { order.Status }, returnActorId,
                    $"Admin/Staff chuyển đơn #{orderId} từ Đã duyệt hoàn trả sang Hoàn trả thành công.");
                WorkflowSupport.Notify(_workflow,
                    $"Đơn #{orderId} đã hoàn trả thành công.",
                    orderId, order.UserId);
                await _workflow.SaveChangesAsync();
                await _loyalty.ReconcileOrderPointsAsync(orderId);
                await transaction.CommitAsync();
                _logger.LogInformation("Đã chuyển đơn hàng #{OrderId} sang Hoàn trả thành công.", orderId);
                return true;
            }

            bool hasPhysical = order.OrderItems.Any(item => item.PurchaseType == PurchaseType.Physical);

            if (order.Status != OrderStatus.Pending)
                throw new InvalidOperationException(
                    "Chức năng này chỉ cập nhật đơn đang ở trạng thái Chờ xác nhận.");

            if (hasPhysical && newStatus != OrderStatus.Confirmed)
                throw new InvalidOperationException(
                    "Đơn sách vật lý chỉ có thể chuyển từ Chờ xác nhận sang Đã xác nhận. Hãy dùng màn hình Đóng gói/Điều phối/Giao nhận cho các bước tiếp theo.");

            if (!hasPhysical && newStatus != OrderStatus.Completed)
                throw new InvalidOperationException(
                    "Đơn E-Book / Thuê sách chỉ có thể chuyển từ Chờ xác nhận sang Hoàn thành.");

            var previousStatus = order.Status;
            order.Status = newStatus;
            order.UpdatedAt = TimeZoneHelper.GetVietnamTime();
            order.UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? "Staff" : updatedBy;
            var actorId = int.TryParse(updatedBy, out var parsedActorId) ? parsedActorId : (int?)null;

            if (hasPhysical)
            {
                bool hasImmediateDigital = order.OrderItems.Any(i => i.PurchaseType == PurchaseType.Rental || (i.PurchaseType == PurchaseType.EBook && i.UnitPrice > 0));
                WorkflowSupport.StatusHistory(_workflow, order, previousStatus, order.UpdatedBy,
                    hasImmediateDigital
                        ? "Nhân viên xác nhận đơn; kích hoạt E-Book/Thuê đã mua vào tài khoản và chuyển sách vật lý sang hàng đợi UC35."
                        : "Nhân viên xác nhận đơn; chuyển sang hàng đợi UC35.");
                WorkflowSupport.Audit(_workflow, "OrderConfirmed", "Order", orderId,
                    new { Status = previousStatus }, new { order.Status, DigitalActivated = hasImmediateDigital }, actorId);
                WorkflowSupport.Notify(_workflow,
                    hasImmediateDigital
                        ? $"Đơn #{orderId} đã được xác nhận. Sách E-Book / Thuê đã mua được đưa vào Thư viện của bạn; sách vật lý đang chuyển sang khâu đóng gói."
                        : $"Đơn #{orderId} đã được xác nhận và chuyển sang khâu đóng gói.",
                    orderId, order.UserId);
                await _workflow.SaveChangesAsync();
                await transaction.CommitAsync();
                _logger.LogInformation("Đã xác nhận đơn hàng #{OrderId}; đơn chuyển sang hàng đợi đóng gói.", orderId);
            }
            else
            {
                if (!order.IsPaid) order.IsPaid = true;
                WorkflowSupport.StatusHistory(_workflow, order, previousStatus, order.UpdatedBy,
                    "Nhân viên xác nhận hoàn thành đơn E-Book / Thuê sách.");
                WorkflowSupport.Audit(_workflow, "DigitalOrderCompleted", "Order", orderId,
                    new { Status = previousStatus }, new { order.Status, order.IsPaid }, actorId);
                WorkflowSupport.Notify(_workflow, $"Đơn #{orderId} đã hoàn thành. Bạn có thể đọc sách trong Thư viện của tôi.",
                    orderId, order.UserId);
                await _workflow.SaveChangesAsync();
                await _loyalty.AwardCompletedOrderAsync(orderId);
                await transaction.CommitAsync();
                _logger.LogInformation("Đã hoàn thành đơn E-Book/Thuê #{OrderId}.", orderId);
            }
            return true;
        }

        public async Task<bool> CancelOrder(int orderId, int userId, string? bankAccount = null)
        {
            await using var transaction = await _workflow.BeginWorkflowTransactionAsync();
            await _workflow.LockOrderAsync(orderId);
            var order = await _orderRepository.GetByIdAsync(orderId);
            if (order == null)
            {
                throw new KeyNotFoundException($"Không tìm thấy đơn hàng với ID: {orderId}");
            }
            if (order.UserId != userId)
            {
                throw new UnauthorizedAccessException("Bạn không có quyền hủy đơn hàng này.");
            }

            // Chỉ cho hủy đơn trước khi chuẩn bị xong.
            if (order.Status != OrderStatus.Pending && order.Status != OrderStatus.Confirmed)
            {
                throw new InvalidOperationException($"Không thể hủy đơn hàng đã ở trạng thái hiện tại ({order.Status}).");
            }
            if (order.IsPaid && (order.OrderItems == null || !order.OrderItems.Any(i => i.PurchaseType == PurchaseType.Physical)))
            {
                throw new InvalidOperationException("Đơn hàng E-Book hoặc thuê sách đã thanh toán không thể hủy hoặc hoàn tiền.");
            }
            var trimmedBankAccount = bankAccount?.Trim();
            if (order.IsPaid && string.IsNullOrWhiteSpace(trimmedBankAccount))
            {
                throw new InvalidOperationException("Đơn hàng đã thanh toán, vui lòng nhập thông tin tài khoản ngân hàng để được hoàn tiền.");
            }

            var previousStatus = order.Status;
            var wasPaid = order.IsPaid;
            order.Status = OrderStatus.Failed;
            order.UpdatedAt = TimeZoneHelper.GetVietnamTime();
            order.UpdatedBy = userId.ToString();

            var restockedItems = new List<object>();
            int restockedCount = 0;

            // Hoàn sản phẩm
            if (previousStatus == OrderStatus.Pending || previousStatus == OrderStatus.Confirmed)
            {
                if (order.OrderItems != null)
                {
                    foreach (var item in order.OrderItems)
                    {
                        try
                        {
                            if (item.PurchaseType == PurchaseType.Physical)
                            {
                                await _inventoryRepository.IncreaseStockAsync(item.BookId, item.Quantity);
                                restockedCount += item.Quantity;
                                restockedItems.Add(new { item.BookId, item.Quantity });
                                _logger.LogInformation("Đã hoàn lại {Quantity} sản phẩm cho sách ID {BookId} do hủy đơn hàng #{OrderId}", item.Quantity, item.BookId, order.Id);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "LỖI: Không thể hoàn kho cho sách ID {BookId} khi hủy đơn hàng #{OrderId}", item.BookId, order.Id);
                            throw;
                        }
                    }
                }
            }

            bool hasKeptPaidDigital = wasPaid && order.OrderItems != null && order.OrderItems.Any(i =>
                i.PurchaseType == PurchaseType.Rental ||
                (i.PurchaseType == PurchaseType.EBook && i.UnitPrice > 0));

            if (order.IsPaid)
            {
                order.IsPaid = hasKeptPaidDigital;
            }
            else
            {
                _logger.LogInformation("Đơn hàng #{OrderId} CHƯA thanh toán.", orderId);
            }

            WorkflowSupport.Audit(_workflow, "OrderCancelled", "Order", orderId,
                new { Status = previousStatus, IsPaid = wasPaid },
                new { order.Status, order.IsPaid, RestockedItems = restockedItems, KeptPaidDigital = hasKeptPaidDigital, RefundBankAccount = trimmedBankAccount },
                userId,
                hasKeptPaidDigital
                    ? $"Khách hàng #{userId} hủy phần sách vật lý đơn #{orderId}; hoàn kho {restockedCount} cuốn, giữ nguyên E-Book và gói thuê đã thanh toán.{(wasPaid && !string.IsNullOrWhiteSpace(trimmedBankAccount) ? $" STK hoàn tiền: {trimmedBankAccount}" : string.Empty)}"
                    : $"Khách hàng #{userId} hủy đơn #{orderId}; hoàn kho {restockedCount} cuốn.{(wasPaid && !string.IsNullOrWhiteSpace(trimmedBankAccount) ? $" STK hoàn tiền: {trimmedBankAccount}" : string.Empty)}");
            if (wasPaid && !string.IsNullOrWhiteSpace(trimmedBankAccount))
            {
                WorkflowSupport.Notify(_workflow,
                    $"Khách hàng #{userId} đã hủy đơn #{orderId} (đã thanh toán) và cung cấp STK nhận hoàn tiền: {trimmedBankAccount}.",
                    orderId);
            }
            if (hasKeptPaidDigital)
            {
                WorkflowSupport.Notify(_workflow,
                    $"Đơn #{orderId} đã hủy phần sách vật lý. Sách thuê và E-Book đã thanh toán vẫn được giữ trong Thư viện của bạn.",
                    orderId, order.UserId);
            }
            await _workflow.SaveChangesAsync();

            await _orderRepository.UpdateAsync(order);
            await _loyalty.ReconcileOrderPointsAsync(orderId);
            await transaction.CommitAsync();
            _logger.LogInformation("Cập nhật trạng thái đơn hàng #{OrderId} thành công từ {OldStatus} sang {NewStatus}", orderId, previousStatus, order.Status);

            return true;
        }

        public async Task<bool> RequestRefundOrder(int orderId)
        {
            var order = await _orderRepository.GetByIdAsync(orderId);
            if (order == null)
            {
                throw new KeyNotFoundException($"Không tìm thấy đơn hàng với ID: {orderId}");
            }

            if (order.OrderItems == null || !order.OrderItems.Any(i => i.PurchaseType == PurchaseType.Physical))
            {
                throw new InvalidOperationException("Đơn hàng chỉ gồm E-Book hoặc thuê sách không được hoàn tiền sau khi thanh toán.");
            }
            if (order.Status != OrderStatus.Completed)
            {
                throw new InvalidOperationException($"Không thể hoàn đơn hàng đã ở trạng thái hiện tại ({order.Status}).");
            }
            if (order.ReceiptConfirmedAt.HasValue)
            {
                throw new InvalidOperationException("Bạn đã xác nhận nhận hàng và kết thúc quyền đổi trả/hoàn tiền của đơn này.");
            }

            var previousStatus = order.Status;
            order.Status = OrderStatus.ReturnRequested;
            order.UpdatedAt = TimeZoneHelper.GetVietnamTime();

            await _orderRepository.UpdateAsync(order);
            _logger.LogInformation("Cập nhật trạng thái đơn hàng #{OrderId} thành công từ {OldStatus} sang {NewStatus}", orderId, previousStatus, order.Status);

            return true;
        }

        public async Task<bool> ApproveReturnOrderAsync(int orderId, string adminUser)
        {
            await using var tx = await _workflow.BeginWorkflowTransactionAsync();
            await _workflow.LockOrderAsync(orderId);
            var order = await _workflow.Set<Order>().FirstOrDefaultAsync(o => o.Id == orderId)
                ?? throw new KeyNotFoundException($"Không tìm thấy đơn hàng với ID: {orderId}");
            if (order.Status != OrderStatus.ReturnRequested)
                throw new InvalidOperationException("Đơn hàng này không nằm trong trạng thái chờ duyệt hoàn trả.");

            var previousStatus = order.Status;
            order.Status = OrderStatus.ReturnApproved;
            order.UpdatedAt = TimeZoneHelper.GetVietnamTime();
            order.UpdatedBy = adminUser;
            WorkflowSupport.StatusHistory(_workflow, order, previousStatus, adminUser,
                "Yêu cầu hoàn trả đã được duyệt; chờ điều phối Shipper thu hồi.");
            var actorId = int.TryParse(adminUser, out var parsedActorId) ? parsedActorId : (int?)null;
            WorkflowSupport.Audit(_workflow, "ReturnApproved", "Order", orderId,
                new { Status = previousStatus }, new { order.Status }, actorId,
                "Chấp thuận hoàn trả; chưa hoàn kho/hoàn tiền cho đến khi thu hồi thành công.");
            WorkflowSupport.Notify(_workflow,
                $"Yêu cầu hoàn trả đơn #{orderId} đã được duyệt. Shipper sẽ được điều phối đến thu hồi sách.",
                orderId, order.UserId);
            await _workflow.SaveChangesAsync();
            await _loyalty.ReconcileOrderPointsAsync(orderId);
            await tx.CommitAsync();
            _logger.LogInformation("Nhân viên {Actor} đã duyệt hoàn trả đơn #{OrderId}; chờ thu hồi.", adminUser, orderId);
            return true;
        }

        public async Task<bool> RejectReturnOrderAsync(int orderId, string adminUser, string? reason = null)
        {
            await using var tx = await _workflow.BeginWorkflowTransactionAsync();
            await _workflow.LockOrderAsync(orderId);
            var order = await _workflow.Set<Order>().FirstOrDefaultAsync(o => o.Id == orderId)
                ?? throw new KeyNotFoundException($"Không tìm thấy đơn hàng với ID: {orderId}");
            if (order.Status != OrderStatus.ReturnRequested)
                throw new InvalidOperationException("Đơn hàng này không nằm trong trạng thái chờ duyệt hoàn trả.");

            var previousStatus = order.Status;
            order.Status = OrderStatus.Completed;
            order.UpdatedAt = TimeZoneHelper.GetVietnamTime();
            order.UpdatedBy = adminUser;
            var note = string.IsNullOrWhiteSpace(reason)
                ? "Từ chối yêu cầu hoàn trả (không hoàn trả sản phẩm)."
                : reason.Trim();
            WorkflowSupport.StatusHistory(_workflow, order, previousStatus, adminUser, note);
            var actorId = int.TryParse(adminUser, out var parsedActorId) ? parsedActorId : (int?)null;
            WorkflowSupport.Audit(_workflow, "ReturnRejected", "Order", orderId,
                new { Status = previousStatus }, new { order.Status }, actorId, note);
            WorkflowSupport.Notify(_workflow,
                $"Yêu cầu hoàn trả đơn #{orderId} không được chấp thuận ({note}).",
                orderId, order.UserId);
            await _workflow.SaveChangesAsync();
            await _loyalty.ReconcileOrderPointsAsync(orderId);
            await tx.CommitAsync();
            _logger.LogInformation("Nhân viên {Actor} đã từ chối hoàn trả đơn #{OrderId}.", adminUser, orderId);
            return true;
        }
        
        // Kiểm tra và phân trang danh sách đơn hàng.
        public async Task<PagedResult<OrderResponseDto>> GetPagedOrdersAsync(GetOrdersQuery query)
        {
            if (query.PageNumber < 1) query.PageNumber = 1;
            if (query.PageSize < 1) query.PageSize = 10;
            if (query.PageSize > 100) query.PageSize = 100;

            // Kiểm tra điều kiện lọc đơn hàng.
            query.BookTitle = query.BookTitle?.Trim();
            query.OrderType = query.OrderType?.Trim().ToLower();
            query.StatusGroup = query.StatusGroup?.Trim().ToLower();
            query.SortBy = query.SortBy?.Trim().ToLower();

            if (query.BookTitle?.Length > 200)
            {
                throw new ArgumentException("Tên sách tìm kiếm không được vượt quá 200 ký tự.");
            }
            if (query.FromDate.HasValue && query.ToDate.HasValue && query.FromDate.Value.Date > query.ToDate.Value.Date)
            {
                throw new ArgumentException("Ngày bắt đầu không được lớn hơn ngày kết thúc.");
            }
            if (!string.IsNullOrEmpty(query.OrderType) && !new[] { "all", "physical", "ebook", "rental", "online", "mixed" }.Contains(query.OrderType))
            {
                throw new ArgumentException("Loại đơn hàng không hợp lệ.");
            }
            if (!string.IsNullOrEmpty(query.StatusGroup) && !new[] { "all", "preparing", "shipping", "completed", "failed", "returns" }.Contains(query.StatusGroup))
            {
                throw new ArgumentException("Nhóm trạng thái đơn hàng không hợp lệ.");
            }
            if (!string.IsNullOrEmpty(query.SortBy) && !new[] { "newest", "oldest", "price_asc", "price_desc" }.Contains(query.SortBy))
            {
                throw new ArgumentException("Thứ tự sắp xếp đơn hàng không hợp lệ.");
            }

            // var (items, totalCount) = await _orderRepository.GetPagedOrdersAsync(query.PageNumber, query.PageSize, query.Status?.ToString(), query.UserId, query.SearchKeyword);
            var (items, totalCount) = await _orderRepository.GetPagedOrdersAsync(query);

            return new PagedResult<OrderResponseDto>
            (
                items,
                totalCount,
                query.PageNumber,
                query.PageSize
            );
        }

        public async Task<OrderResponseDto?> GetOrderByIdAsync(int orderId)
        {
            return await _orderRepository.GetOrderDtoByIdAsync(orderId);
        }
    }
}
