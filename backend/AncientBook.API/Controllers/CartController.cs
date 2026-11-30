using System.Security.Claims;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AncientBook.API.Controllers
{
    [ApiController]
    [Route("api/cart")]
    [Authorize(Roles = "Member")]
    public class CartController : ControllerBase
    {
        private readonly ICartService _cartService;

        public CartController(ICartService cartService)
        {
            _cartService = cartService;
        }

        private int? GetCurrentUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("UserId");
            return int.TryParse(raw, out var id) ? id : null;
        }

        [HttpPost("items")]
        public async Task<IActionResult> AddItemToCart([FromBody] AddToCartRequest request)
        {
            var currentUserId = GetCurrentUserId();
            if (!currentUserId.HasValue) return Unauthorized();
            if (request.UserId > 0 && request.UserId != currentUserId.Value) return Forbid();
            request.UserId = currentUserId.Value;

            try
            {
                await _cartService.AddItemToCartAsync(request);
                return Ok(new { message = "Đã thêm sản phẩm vào giỏ hàng thành công!" });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("{userId}")]
        public async Task<ActionResult<CartResponseDto>> GetCart(int userId)
        {
            var currentUserId = GetCurrentUserId();
            if (!currentUserId.HasValue) return Unauthorized();
            if (userId != currentUserId.Value) return Forbid();

            var cart = await _cartService.GetCartAsync(currentUserId.Value);
            return Ok(cart);
        }

        [HttpPut("items/{cartItemId}")]
        public async Task<IActionResult> UpdateCartItem(int cartItemId, [FromQuery] int userId, [FromBody] UpdateCartItemRequest request)
        {
            var currentUserId = GetCurrentUserId();
            if (!currentUserId.HasValue) return Unauthorized();
            if (userId > 0 && userId != currentUserId.Value) return Forbid();

            try
            {
                await _cartService.UpdateCartItemAsync(currentUserId.Value, cartItemId, request);
                return Ok(new { message = "Cập nhật giỏ hàng thành công!" });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("items/{cartItemId}")]
        public async Task<IActionResult> RemoveCartItem(int cartItemId, [FromQuery] int userId)
        {
            var currentUserId = GetCurrentUserId();
            if (!currentUserId.HasValue) return Unauthorized();
            if (userId > 0 && userId != currentUserId.Value) return Forbid();

            try
            {
                await _cartService.RemoveCartItemAsync(currentUserId.Value, cartItemId);
                return Ok(new { message = "Đã xóa sản phẩm khỏi giỏ hàng." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }
    }
}