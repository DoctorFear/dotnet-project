using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AncientBook.Application.Services
{
    public interface IPhysicalOrderService
    {
        Task<List<PhysicalOrderSummaryDto>> GetPhysicalOrdersAsync(
            string? status,
            string? searchKeyword,
            int? shipperId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? paymentMethod = null);
        Task<PagedPhysicalOrdersResponseDto> GetPagedPhysicalOrdersAsync(
            int pageIndex,
            int pageSize,
            string? status,
            string? searchKeyword = null,
            int? shipperId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? paymentMethod = null);
        Task<OrderTrackingDetailDto?> GetOrderTrackingAsync(int orderId, int? currentUserId = null, string? role = null);
        Task<bool> UpdateOrderStatusAsync(int orderId, string newStatus);
    }

    public class PhysicalOrderService : IPhysicalOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IUserRepository _userRepository;
        private readonly IBookRepository _bookRepository;
        private readonly IWorkflowDbContext _db;

        public PhysicalOrderService(
            IOrderRepository orderRepository,
            IUserRepository userRepository,
            IBookRepository bookRepository,
            IWorkflowDbContext db)
        {
            _orderRepository = orderRepository;
            _userRepository = userRepository;
            _bookRepository = bookRepository;
            _db = db;
        }

        public async Task<List<PhysicalOrderSummaryDto>> GetPhysicalOrdersAsync(
            string? status,
            string? searchKeyword,
            int? shipperId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? paymentMethod = null)
        {
            var orders = await _orderRepository.GetAllAsync();
            var users = await _userRepository.GetAllAsync();
            var userDict = users.ToDictionary(u => u.Id, u => u.FullName);

            // Chỉ lấy các đơn hàng có ít nhất 1 sản phẩm sách vật lý (loại bỏ đơn thuần E-Book/Thuê)
            var query = orders
                .Where(o => o.OrderItems != null && o.OrderItems.Any(i => i.PurchaseType == PurchaseType.Physical));

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(o => o.Status.ToString().Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            if (shipperId.HasValue)
            {
                query = query.Where(o => o.ShipperId == shipperId.Value);
            }

            if (fromDate.HasValue)
            {
                query = query.Where(o => o.OrderDate >= fromDate.Value.Date);
            }

            if (toDate.HasValue)
            {
                var endOfDay = toDate.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(o => o.OrderDate <= endOfDay);
            }

            if (!string.IsNullOrWhiteSpace(paymentMethod))
            {
                var pm = paymentMethod.Trim();
                query = query.Where(o => string.Equals(o.PaymentMethod, pm, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(searchKeyword))
            {
                var keyword = searchKeyword.Trim();
                query = query.Where(o =>
                    o.Id.ToString().Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    $"ORD-{o.Id:D8}".Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    o.ShippingAddress.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    (userDict.ContainsKey(o.UserId) && userDict[o.UserId].Contains(keyword, StringComparison.OrdinalIgnoreCase)));
            }

            return query.OrderByDescending(o => o.OrderDate)
                .Select(o => new PhysicalOrderSummaryDto
                {
                    OrderId = o.Id,
                    OrderCode = $"ORD-{o.Id:D8}",
                    CustomerName = userDict.ContainsKey(o.UserId) ? userDict[o.UserId] : "Khách hàng",
                    OrderDate = o.OrderDate,
                    FinalAmount = o.FinalAmount,
                    ShippingAddress = o.ShippingAddress,
                    Status = o.Status.ToString(),
                    PaymentMethod = o.PaymentMethod,
                    IsPaid = o.IsPaid,
                    ShipperId = o.ShipperId,
                    ShipperName = o.Shipper?.Name
                }).ToList();
        }

        public async Task<PagedPhysicalOrdersResponseDto> GetPagedPhysicalOrdersAsync(
            int pageIndex,
            int pageSize,
            string? status,
            string? searchKeyword = null,
            int? shipperId = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? paymentMethod = null)
        {
            if (pageIndex < 1) pageIndex = 1;
            if (pageSize < 1) pageSize = 10;

            var filtered = await GetPhysicalOrdersAsync(status, searchKeyword, shipperId, fromDate, toDate, paymentMethod);
            return new PagedPhysicalOrdersResponseDto
            {
                TotalCount = filtered.Count,
                PageIndex = pageIndex,
                PageSize = pageSize,
                Items = filtered.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList()
            };
        }

        public async Task<OrderTrackingDetailDto?> GetOrderTrackingAsync(int orderId, int? currentUserId = null, string? role = null)
        {
            var order = await _orderRepository.GetByIdAsync(orderId);
            if (order == null) return null;

            bool isMember = string.Equals(role, "Member", StringComparison.OrdinalIgnoreCase);
            if (isMember && order.UserId != currentUserId)
            {
                throw new UnauthorizedAccessException("Bạn không có quyền theo dõi đơn hàng này.");
            }

            // Nếu là đơn thuần E-Book (không có sách vật lý) thì không thuộc vận đơn vật lý
            var physicalItems = order.OrderItems.Where(i => i.PurchaseType == PurchaseType.Physical).ToList();
            if (!physicalItems.Any())
            {
                return null;
            }

            var books = await _bookRepository.GetAllAsync();
            var bookDict = books.ToDictionary(b => b.Id, b => b);

            var items = physicalItems.Select(i => new PhysicalOrderItemDto
            {
                BookId = i.BookId,
                BookTitle = bookDict.ContainsKey(i.BookId) ? bookDict[i.BookId].Title : string.Empty,
                CoverImg = bookDict.ContainsKey(i.BookId) ? (bookDict[i.BookId].CoverImg ?? string.Empty) : string.Empty,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList();

            var histories = await _db.Set<OrderStatusHistory>()
                .AsNoTracking()
                .Where(h => h.OrderId == order.Id)
                .OrderBy(h => h.ChangedAt)
                .ToListAsync();

            // UC25 BR02/BR03: Chỉ hiển thị thông tin liên hệ Shipper cho Khách hàng khi đơn đang ở trạng thái Đang giao (Shipping)
            bool canSeeShipperInfo = !isMember || order.Status == OrderStatus.Shipping;

            return new OrderTrackingDetailDto
            {
                OrderId = order.Id,
                OrderCode = $"ORD-{order.Id:D8}",
                OrderDate = order.OrderDate,
                Status = order.Status.ToString(),
                ShippingAddress = order.ShippingAddress,
                SubTotal = order.SubTotal,
                DiscountAmount = order.DiscountAmount,
                FinalAmount = order.FinalAmount,
                PaymentMethod = order.PaymentMethod,
                IsPaid = order.IsPaid,
                ShipperId = canSeeShipperInfo ? order.ShipperId : null,
                ShipperName = canSeeShipperInfo ? order.Shipper?.Name : null,
                ShipperPhone = canSeeShipperInfo ? order.Shipper?.Phone : null,
                Items = items,
                Timeline = BuildOrderTimeline(order, histories, includeActor: !isMember)
            };
        }

        public async Task<bool> UpdateOrderStatusAsync(int orderId, string newStatus)
        {
            var order = await _orderRepository.GetByIdAsync(orderId);
            if (order == null) return false;

            if (!Enum.TryParse<OrderStatus>(newStatus?.Trim(), ignoreCase: true, out var parsedStatus))
            {
                throw new InvalidOperationException($"Trạng thái đơn hàng '{newStatus}' không hợp lệ.");
            }

            order.Status = parsedStatus;
            if (parsedStatus == OrderStatus.Completed)
            {
                order.IsPaid = true;
            }

            _orderRepository.Update(order);
            await _orderRepository.SaveChangesAsync();
            return true;
        }

        private static List<OrderTimelineStepDto> BuildOrderTimeline(
            Order order,
            List<OrderStatusHistory> histories,
            bool includeActor)
        {
            var historyByStatus = histories
                .GroupBy(h => h.ToStatus)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ChangedAt).First());

            var standardSteps = new (OrderStatus Status, string Title, string Description)[]
            {
                (OrderStatus.Pending, "Chờ xác nhận", "Đơn hàng đã được tiếp nhận và đang chờ xác nhận."),
                (OrderStatus.Confirmed, "Đã xác nhận", "Đơn hàng đã được xác nhận, đang chuyển xuống kho."),
                (OrderStatus.Prepared, "Đã chuẩn bị xong", "Kho đã đóng gói xong và chờ bàn giao cho Shipper."),
                (OrderStatus.Shipping, "Đang giao hàng", "Shipper đang trên đường giao đơn hàng đến địa chỉ nhận."),
                (OrderStatus.Completed, "Hoàn thành", "Giao hàng và thanh toán thành công.")
            };

            var timeline = new List<OrderTimelineStepDto>();
            int currentOrderValue = (int)order.Status;

            foreach (var step in standardSteps)
            {
                int stepVal = (int)step.Status;
                historyByStatus.TryGetValue(step.Status, out var matchedHistory);

                bool isCompleted = order.Status == OrderStatus.Failed
                    ? (step.Status == OrderStatus.Pending || matchedHistory != null)
                    : currentOrderValue >= stepVal;
                bool isCurrent = order.Status == step.Status;

                DateTime? timestamp = matchedHistory?.ChangedAt
                    ?? (step.Status == OrderStatus.Pending
                        ? order.OrderDate
                        : (isCurrent ? (order.UpdatedAt ?? order.OrderDate) : null));

                timeline.Add(new OrderTimelineStepDto
                {
                    StepCode = step.Status.ToString(),
                    Title = step.Title,
                    Description = step.Description,
                    IsCompleted = isCompleted,
                    IsCurrent = isCurrent,
                    Timestamp = timestamp,
                    ChangedBy = includeActor ? matchedHistory?.ChangedBy : null
                });
            }

            if (order.Status == OrderStatus.Failed)
            {
                historyByStatus.TryGetValue(OrderStatus.Failed, out var failedHistory);
                timeline.Add(new OrderTimelineStepDto
                {
                    StepCode = OrderStatus.Failed.ToString(),
                    Title = "Đã hủy / Giao thất bại",
                    Description = !string.IsNullOrWhiteSpace(failedHistory?.Note)
                        ? failedHistory.Note
                        : "Đơn hàng đã bị hủy hoặc giao không thành công.",
                    IsCompleted = true,
                    IsCurrent = true,
                    Timestamp = failedHistory?.ChangedAt ?? order.UpdatedAt ?? order.OrderDate,
                    ChangedBy = includeActor ? failedHistory?.ChangedBy : null
                });
            }
            else if (order.Status == OrderStatus.ReturnRequested ||
                     order.Status == OrderStatus.ReturnApproved ||
                     order.Status == OrderStatus.Returned)
            {
                historyByStatus.TryGetValue(order.Status, out var returnHistory);
                timeline.Add(new OrderTimelineStepDto
                {
                    StepCode = order.Status.ToString(),
                    Title = order.Status switch
                    {
                        OrderStatus.ReturnRequested => "Chờ duyệt hoàn trả",
                        OrderStatus.ReturnApproved => "Đã duyệt hoàn trả - Chờ thu hồi",
                        OrderStatus.Returned => "Đã hoàn trả thành công",
                        _ => order.Status.ToString()
                    },
                    Description = !string.IsNullOrWhiteSpace(returnHistory?.Note)
                        ? returnHistory.Note
                        : "Tiến trình xử lý yêu cầu hoàn trả đơn hàng vật lý.",
                    IsCompleted = true,
                    IsCurrent = true,
                    Timestamp = returnHistory?.ChangedAt ?? order.UpdatedAt ?? order.OrderDate,
                    ChangedBy = includeActor ? returnHistory?.ChangedBy : null
                });
            }

            return timeline;
        }
    }
}
