using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AncientBook.Application.Interfaces;
using AncientBook.Application.DTOs;
using AncientBook.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AncientBook.Domain.Entities;

namespace AncientBook.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;
        private readonly IOrderInvoicePdfExporter _invoicePdfExporter;

        public OrderController(IOrderService orderService, IOrderInvoicePdfExporter invoicePdfExporter)
        {
            _orderService = orderService;
            _invoicePdfExporter = invoicePdfExporter;
        }

        [HttpPost("{id}/cancel")]
        [Authorize(Roles = "Member")]
        public async Task<IActionResult> CancelOrder(int id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] CancelOrderRequest? request = null)
        {
            try
            {
                var userIdClaim = User.FindFirst("UserId")?.Value
                    ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(userIdClaim, out var userId))
                    return Unauthorized(new { message = "Không xác định được người dùng." });
                var result = await _orderService.CancelOrder(id, userId, request?.BankAccount);
                if (result)
                {
                    return Ok(new { message = $"Đã gửi yêu cầu hủy hoặc hủy thành công đơn hàng #{id}." });
                }
                return BadRequest(new { message = "Không thể hủy đơn hàng." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Đã xảy ra lỗi hệ thống.", details = ex.Message });
            }
        }

        [HttpPost("{id}/request-refund")]
        [Authorize(Roles = "Member")]
        public async Task<IActionResult> RequestRefund(int id)
        {
            try
            {
                var result = await _orderService.RequestRefundOrder(id);
                if (result)
                {
                    return Ok(new { message = $"Đã gửi yêu cầu hoàn trả thành công cho đơn hàng #{id}." });
                }
                return BadRequest(new { message = "Không thể yêu cầu hoàn trả đơn hàng này." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Đã xảy ra lỗi hệ thống.", details = ex.Message });
            }
        }

        [HttpPut("{id}/status")]
        [Authorize(Roles = "Staff")]
        public async Task<IActionResult> UpdateOrderStatus(int id, [FromBody] UpdateOrderStatusRequest request)
        {
            if (request == null)
            {
                return BadRequest(new { message = "Dữ liệu yêu cầu không hợp lệ." });
            }

            try
            {
                string adminName = User.FindFirst("UserId")?.Value
                    ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? User.Identity?.Name ?? "SystemAdmin";

                var result = await _orderService.UpdateOrderStatusAsync(id, request.NewStatus, adminName);
                if (result)
                {
                    return Ok(new { message = $"Cập nhật trạng thái đơn hàng #{id} thành {request.NewStatus} thành công." });
                }
                return BadRequest(new { message = "Cập nhật trạng thái thất bại." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Đã xảy ra lỗi hệ thống.", details = ex.Message });
            }
        }

        [HttpPut("{id}/approve-refund")]
        [Authorize(Roles = "Staff")]
        public async Task<IActionResult> ApproveReturnOrderAsync(int id)
        {
            try
            {
                string adminName = User.FindFirst("UserId")?.Value
                    ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? User.Identity?.Name ?? "SystemAdmin";

                var result = await _orderService.ApproveReturnOrderAsync(id, adminName);
                
                if (result)
                {
                    return Ok(new { message = $"Đã chấp nhận yêu cầu hoàn trả thành công cho đơn hàng #{id}." });
                }
                return BadRequest(new { message = "Không thể chấp nhận yêu cầu hoàn trả đơn hàng này." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Đã xảy ra lỗi hệ thống.", details = ex.Message });
            }
        }

        [HttpPut("{id}/reject-refund")]
        [Authorize(Roles = "Admin,Staff")]
        public async Task<IActionResult> RejectReturnOrderAsync(int id)
        {
            try
            {
                string adminName = User.FindFirst("UserId")?.Value
                    ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? User.Identity?.Name ?? "SystemAdmin";

                var result = await _orderService.RejectReturnOrderAsync(id, adminName);
                if (result)
                {
                    return Ok(new { message = $"Đã từ chối hoàn trả (không hoàn trả sản phẩm) cho đơn hàng #{id}." });
                }
                return BadRequest(new { message = "Không thể từ chối yêu cầu hoàn trả đơn hàng này." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Đã xảy ra lỗi hệ thống.", details = ex.Message });
            }
        }

        // Lấy danh sách đơn hàng theo điều kiện.
        [HttpGet]
        [Authorize(Roles = "Member,Staff")]
        public async Task<IActionResult> GetPagedOrders([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10, [FromQuery] int? userId = null, [FromQuery] OrderStatus? status = null, [FromQuery] string? searchKeyword = null,
            [FromQuery] string? bookTitle = null, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null,
            [FromQuery] string? orderType = null, [FromQuery] string? statusGroup = null, [FromQuery] string? sortBy = null)
        
        {
            try
            {
                var currentUserIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
                var userRoleClaim = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

                if (string.IsNullOrEmpty(currentUserIdClaim) || !int.TryParse(currentUserIdClaim, out int currentUserId))
                {
                    return Unauthorized(new { message = "Không thể xác thực thông tin người dùng." });
                }

                bool isAdmin = userRoleClaim == "Admin" || userRoleClaim == "Staff";

                if (!isAdmin)
                {
                    userId = currentUserId;
                    searchKeyword = null;
                }
                
                var query = new GetOrdersQuery
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    UserId = userId,
                    Status = status,
                    SearchKeyword = searchKeyword,
                    BookTitle = bookTitle,
                    FromDate = fromDate,
                    ToDate = toDate,
                    OrderType = orderType,
                    StatusGroup = statusGroup,
                    SortBy = sortBy
                };

                var result = await _orderService.GetPagedOrdersAsync(query);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Đã xảy ra lỗi hệ thống.", details = ex.Message });
            }
        }

        [HttpGet("{id}")]
        [Authorize(Roles = "Member,Staff")]
        public async Task<IActionResult> GetOrderById(int id)
        {
            try
            {
                var currentUserIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? 
                                        User.FindFirst("sub")?.Value;
                var userRoleClaim = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

                if (string.IsNullOrEmpty(currentUserIdClaim) || !int.TryParse(currentUserIdClaim, out int currentUserId))
                {
                    return Unauthorized(new { message = "Không thể xác thực thông tin người dùng." });
                }

                var order = await _orderService.GetOrderByIdAsync(id);
                if (order == null)
                {
                    return NotFound(new { message = $"Không tìm thấy đơn hàng #{id}." });
                }

                bool isAdmin = userRoleClaim == "Admin" || userRoleClaim == "Staff";
                if (!isAdmin && order.User?.Id != currentUserId)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bạn không có quyền truy cập xem đơn hàng này." });
                }

                return Ok(order);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Đã xảy ra lỗi hệ thống.", details = ex.Message });
            }
        }

        // Kết xuất hóa đơn bán hàng PDF cho đơn hàng theo quyền sở hữu
        [HttpGet("{id}/invoice-pdf")]
        [Authorize(Roles = "Member,Staff")]
        public async Task<IActionResult> ExportInvoicePdf(int id)
        {
            try
            {
                var currentUserIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? User.FindFirst("sub")?.Value;
                var userRoleClaim = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

                if (string.IsNullOrEmpty(currentUserIdClaim) || !int.TryParse(currentUserIdClaim, out int currentUserId))
                {
                    return Unauthorized(new { message = "Không thể xác thực thông tin người dùng." });
                }

                var order = await _orderService.GetOrderByIdAsync(id);
                if (order == null)
                {
                    return NotFound(new { message = $"Không tìm thấy đơn hàng #{id}." });
                }

                bool isStaffOrAdmin = userRoleClaim == "Admin" || userRoleClaim == "Staff";
                if (!isStaffOrAdmin && order.User?.Id != currentUserId)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bạn không có quyền truy cập xem đơn hàng này." });
                }

                var pdfBytes = _invoicePdfExporter.Export(order);
                return File(pdfBytes, "application/pdf", $"HoaDon_AncientBook_{order.Id}.pdf");
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Không thể tạo tệp hóa đơn PDF.", details = ex.Message });
            }
        }
    }
}
