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
    public sealed record ShipperAssignmentResult(bool Success, bool Reassigned, bool Unchanged, string Message);

    public interface IShipperService
    {
        Task<List<ShipperDto>> GetAllShippersAsync(string? status = null, string? area = null);
        Task<ShipperDto?> GetShipperByIdAsync(int id);
        Task<List<PhysicalOrderSummaryDto>> GetOrdersByShipperAsync(int shipperId);
        Task<ShipperAssignmentResult> AssignOrderToShipperAsync(AssignShipperDto dto, int? actorUserId = null);
        Task<bool> UnassignOrderAsync(int orderId, int? actorUserId = null);
        Task<bool> CreateShipperAsync(ShipperDto dto);
        Task<bool> UpdateShipperAsync(int id, ShipperDto dto);
        Task<bool> UpdateShipperStatusAsync(int id, string status);
    }

    public class ShipperService : IShipperService
    {
        private readonly IShipperRepository _shipperRepository;
        private readonly IOrderRepository _orderRepository;
        private readonly IUserRepository _userRepository;
        private readonly IWorkflowDbContext _db;

        public ShipperService(
            IShipperRepository shipperRepository,
            IOrderRepository orderRepository,
            IUserRepository userRepository,
            IWorkflowDbContext db)
        {
            _shipperRepository = shipperRepository;
            _orderRepository = orderRepository;
            _userRepository = userRepository;
            _db = db;
        }

        public async Task<List<ShipperDto>> GetAllShippersAsync(string? status = null, string? area = null)
        {
            await EnsureShipperUsersSyncedAsync();

            var shippers = await _shipperRepository.GetByFilterAsync(status, area);
            var allOrders = await _orderRepository.GetAllAsync();

            return shippers.Select(s => new ShipperDto
            {
                Id = s.Id,
                Name = s.Name,
                Phone = s.Phone,
                Area = s.Area,
                Status = s.Status,
                MaxConcurrentOrders = s.MaxConcurrentOrders,
                ActiveOrdersCount = CountActiveOrdersForShipper(allOrders, s.Id)
            }).ToList();
        }

        /// <summary>
        /// Tự động đồng bộ các tài khoản User có Role == UserRole.Shipper từ DatabaseSeeder sang bảng Shippers
        /// </summary>
        private async Task EnsureShipperUsersSyncedAsync()
        {
            var users = await _userRepository.GetAllAsync();
            var shipperUsers = users.Where(u => u.Role == UserRole.Shipper).ToList();
            if (!shipperUsers.Any()) return;

            var existingShippers = await _shipperRepository.GetAllAsync();
            bool added = false;

            foreach (var su in shipperUsers)
            {
                bool exists = existingShippers.Any(s =>
                    (!string.IsNullOrWhiteSpace(su.PhoneNumber) && s.Phone == su.PhoneNumber) ||
                    string.Equals(s.Name, su.FullName, StringComparison.OrdinalIgnoreCase));

                if (!exists)
                {
                    await _shipperRepository.AddAsync(new Shipper
                    {
                        UserId = su.Id,
                        Name = su.FullName,
                        Phone = su.PhoneNumber ?? string.Empty,
                        Area = "TP. Hồ Chí Minh",
                        Status = su.IsActive ? "Active" : "Off",
                        MaxConcurrentOrders = 5
                    });
                    added = true;
                }
            }

            if (added)
            {
                await _shipperRepository.SaveChangesAsync();
            }
        }

        public async Task<ShipperDto?> GetShipperByIdAsync(int id)
        {
            var shipper = await _shipperRepository.GetByIdAsync(id);
            if (shipper == null) return null;

            var orders = await _orderRepository.GetByShipperIdAsync(id);
            return new ShipperDto
            {
                Id = shipper.Id,
                Name = shipper.Name,
                Phone = shipper.Phone,
                Area = shipper.Area,
                Status = shipper.Status,
                MaxConcurrentOrders = shipper.MaxConcurrentOrders,
                ActiveOrdersCount = orders.Count(IsOrderActiveWithShipper)
            };
        }

        public async Task<List<PhysicalOrderSummaryDto>> GetOrdersByShipperAsync(int shipperId)
        {
            var orders = await _orderRepository.GetByShipperIdAsync(shipperId);
            var shipper = await _shipperRepository.GetByIdAsync(shipperId);
            var users = await _userRepository.GetAllAsync();
            var userDict = users.ToDictionary(u => u.Id, u => u.FullName);

            return orders
                .Where(IsOrderActiveWithShipper)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new PhysicalOrderSummaryDto
                {
                    OrderId = o.Id,
                    OrderCode = $"ORD-{o.Id:D8}",
                    CustomerName = userDict.ContainsKey(o.UserId) ? userDict[o.UserId] : "Khách hàng",
                    OrderDate = o.OrderDate,
                    FinalAmount = o.FinalAmount,
                    ShippingAddress = o.ShippingAddress,
                    Status = o.Status.ToString(),
                    IsPaid = o.IsPaid,
                    ShipperId = o.ShipperId,
                    ShipperName = shipper?.Name
                }).ToList();
        }

        public async Task<ShipperAssignmentResult> AssignOrderToShipperAsync(AssignShipperDto dto, int? actorUserId = null)
        {
            await using var transaction = await _db.BeginWorkflowTransactionAsync();
            await WorkflowSupport.LockOrderAsync(_db, dto.OrderId);
            await WorkflowSupport.LockShipperAsync(_db, dto.ShipperId);
            var order = await _db.Set<Order>().FirstOrDefaultAsync(item => item.Id == dto.OrderId);
            var shipper = await _db.Set<Shipper>().FirstOrDefaultAsync(item => item.Id == dto.ShipperId);
            if (order == null || shipper == null)
                return new ShipperAssignmentResult(false, false, false, "Không tìm thấy Đơn hàng hoặc Shipper.");

            if (!string.Equals(shipper.Status, "Active", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Shipper {shipper.Name} hiện đang ở trạng thái '{shipper.Status}', không thể nhận đơn mới.");
            if (shipper.UserId.HasValue)
            {
                var shipperUser = await _db.Set<User>().AsNoTracking().FirstOrDefaultAsync(u => u.Id == shipper.UserId.Value);
                if (shipperUser != null && (!shipperUser.IsActive || shipperUser.Role != UserRole.Shipper))
                    throw new InvalidOperationException($"Tài khoản của Shipper {shipper.Name} hiện đang bị khóa hoặc không còn vai trò Shipper.");
            }
            if (order.Status is not (OrderStatus.Prepared or OrderStatus.ReturnApproved))
                throw new InvalidOperationException(
                    "Chỉ phân công đơn đã đóng gói xong hoặc đơn hoàn trả đã được duyệt.");
            if (order.ShipperId == dto.ShipperId)
            {
                await transaction.CommitAsync();
                return new ShipperAssignmentResult(true, false, true,
                    $"Đơn hàng #{order.Id} hiện đã được giao cho Shipper {shipper.Name}.");
            }

            var previousShipperId = order.ShipperId;
            string? previousShipperName = null;
            if (previousShipperId.HasValue)
            {
                await WorkflowSupport.LockShipperAsync(_db, previousShipperId.Value);
                previousShipperName = await _db.Set<Shipper>().AsNoTracking()
                    .Where(s => s.Id == previousShipperId.Value)
                    .Select(s => s.Name)
                    .FirstOrDefaultAsync();
            }

            var activeCount = await _db.Set<Order>().CountAsync(item => item.ShipperId == dto.ShipperId
                && (item.Status == OrderStatus.Prepared || item.Status == OrderStatus.Shipping || item.Status == OrderStatus.ReturnApproved));
            if (activeCount >= shipper.MaxConcurrentOrders)
                throw new InvalidOperationException($"Shipper {shipper.Name} đã đạt giới hạn nhận {shipper.MaxConcurrentOrders} đơn hàng cùng lúc.");

            order.ShipperId = dto.ShipperId;
            order.UpdatedBy = actorUserId.HasValue ? $"Staff:{actorUserId}" : "Staff";
            var isReassigned = previousShipperId.HasValue;
            var actionName = isReassigned ? "ShipperReassigned" : "ShipperAssigned";
            var notificationMessage = isReassigned
                ? $"Đơn #{order.Id} đã được đổi Shipper từ {previousShipperName ?? $"#{previousShipperId}"} sang {shipper.Name}."
                : $"Đơn #{order.Id} đã được giao cho Shipper {shipper.Name}.";
            WorkflowSupport.Audit(_db, actionName, "Order", order.Id,
                new { ShipperId = previousShipperId, order.Status },
                new { order.ShipperId, ShipperName = shipper.Name, order.Status, Reason = dto.Reason?.Trim() }, actorUserId);
            WorkflowSupport.Notify(_db, notificationMessage, order.Id);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            var responseMessage = isReassigned
                ? $"Đã đổi Shipper đơn hàng #{order.Id} sang {shipper.Name} thành công."
                : $"Đã giao đơn hàng #{order.Id} cho Shipper {shipper.Name} thành công.";
            return new ShipperAssignmentResult(true, isReassigned, false, responseMessage);
        }

        public async Task<bool> UnassignOrderAsync(int orderId, int? actorUserId = null)
        {
            await using var transaction = await _db.BeginWorkflowTransactionAsync();
            await WorkflowSupport.LockOrderAsync(_db, orderId);
            var order = await _db.Set<Order>().FirstOrDefaultAsync(item => item.Id == orderId);
            if (order == null) return false;
            if (order.Status is not (OrderStatus.Prepared or OrderStatus.ReturnApproved))
                throw new InvalidOperationException("Chỉ hủy phân công trước khi Shipper bắt đầu giao/thu hồi.");
            if (!order.ShipperId.HasValue)
            {
                await transaction.CommitAsync();
                return true;
            }

            var previousShipperId = order.ShipperId.Value;
            await WorkflowSupport.LockShipperAsync(_db, previousShipperId);
            order.ShipperId = null;
            order.UpdatedBy = actorUserId.HasValue ? $"Staff:{actorUserId}" : "Staff";
            WorkflowSupport.Audit(_db, "ShipperUnassigned", "Order", order.Id,
                new { ShipperId = previousShipperId, order.Status },
                new { ShipperId = (int?)null, order.Status }, actorUserId);
            WorkflowSupport.Notify(_db, $"Đơn #{order.Id} đã hủy phân công Shipper.", order.Id);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }

        public async Task<bool> CreateShipperAsync(ShipperDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Phone))
            {
                return false;
            }

            var shipper = new Shipper
            {
                Name = dto.Name.Trim(),
                Phone = dto.Phone.Trim(),
                Area = dto.Area?.Trim() ?? string.Empty,
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "Active" : dto.Status.Trim(),
                MaxConcurrentOrders = dto.MaxConcurrentOrders > 0 ? dto.MaxConcurrentOrders : 5
            };

            await _shipperRepository.AddAsync(shipper);
            await _shipperRepository.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateShipperAsync(int id, ShipperDto dto)
        {
            var shipper = await _shipperRepository.GetByIdAsync(id);
            if (shipper == null) return false;

            if (!string.IsNullOrWhiteSpace(dto.Name))
                shipper.Name = dto.Name.Trim();

            if (!string.IsNullOrWhiteSpace(dto.Phone))
                shipper.Phone = dto.Phone.Trim();

            if (dto.Area != null)
                shipper.Area = dto.Area.Trim();

            if (!string.IsNullOrWhiteSpace(dto.Status))
                shipper.Status = dto.Status.Trim();

            if (dto.MaxConcurrentOrders > 0)
                shipper.MaxConcurrentOrders = dto.MaxConcurrentOrders;

            _shipperRepository.Update(shipper);
            await _shipperRepository.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateShipperStatusAsync(int id, string status)
        {
            var shipper = await _shipperRepository.GetByIdAsync(id);
            if (shipper == null || string.IsNullOrWhiteSpace(status)) return false;

            shipper.Status = status.Trim();
            _shipperRepository.Update(shipper);
            await _shipperRepository.SaveChangesAsync();
            return true;
        }

        private static int CountActiveOrdersForShipper(IEnumerable<Order> orders, int shipperId)
        {
            return orders.Count(o => o.ShipperId == shipperId && IsOrderActiveWithShipper(o));
        }

        private static bool IsOrderActiveWithShipper(Order order)
        {
            return order.Status is OrderStatus.Prepared
                or OrderStatus.Shipping
                or OrderStatus.ReturnApproved;
        }
    }
}
