using System;
using System.Security.Claims;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AncientBook.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PhysicalOrdersController : ControllerBase
    {
        private readonly IPhysicalOrderService _physicalOrderService;

        public PhysicalOrdersController(IPhysicalOrderService physicalOrderService)
        {
            _physicalOrderService = physicalOrderService;
        }

        [HttpGet]
        [Authorize(Roles = "Staff")]
        public async Task<IActionResult> GetPhysicalOrders(
            [FromQuery] string? status = null,
            [FromQuery] string? searchKeyword = null,
            [FromQuery] int? shipperId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] string? paymentMethod = null)
        {
            var result = await _physicalOrderService.GetPhysicalOrdersAsync(status, searchKeyword, shipperId, fromDate, toDate, paymentMethod);
            return Ok(result);
        }

        [HttpGet("paged")]
        [Authorize(Roles = "Staff")]
        public async Task<IActionResult> GetPagedPhysicalOrders(
            [FromQuery] int pageIndex = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? status = null,
            [FromQuery] string? searchKeyword = null,
            [FromQuery] int? shipperId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] string? paymentMethod = null)
        {
            var result = await _physicalOrderService.GetPagedPhysicalOrdersAsync(
                pageIndex, pageSize, status, searchKeyword, shipperId, fromDate, toDate, paymentMethod);
            return Ok(result);
        }

        [HttpGet("{orderId}/tracking")]
        [Authorize(Roles = "Member,Staff")]
        public async Task<IActionResult> GetOrderTracking(int orderId)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("UserId")?.Value;
            int? currentUserId = int.TryParse(userIdClaim, out var parsedId) ? parsedId : null;
            var role = User.FindFirst(ClaimTypes.Role)?.Value;

            try
            {
                var tracking = await _physicalOrderService.GetOrderTrackingAsync(orderId, currentUserId, role);
                if (tracking == null)
                {
                    return NotFound(new { message = $"Không tìm thấy vận đơn vật lý #{orderId}." });
                }
                return Ok(tracking);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { message = ex.Message });
            }
        }

        [HttpPut("{orderId}/status")]
        [Authorize(Roles = "Staff")]
        public IActionResult UpdateOrderStatus(int orderId, [FromBody] UpdatePhysicalOrderStatusDto dto)
        {
            return Conflict(new
            {
                message = "Không cập nhật trạng thái qua API chung. Hãy dùng đúng quy trình Xác nhận đơn, Đóng gói hoặc Giao nhận để giữ checklist, COD và Audit Log."
            });
        }
    }
}
