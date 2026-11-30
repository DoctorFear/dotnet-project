using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;

namespace AncientBook.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin,Staff")]
    public class SystemSettingsController : ControllerBase
    {
        private readonly ISystemSettingService _settingService;

        public SystemSettingsController(ISystemSettingService settingService)
        {
            _settingService = settingService;
        }

        // Lấy cấu hình cài đặt vận hành hiện tại (Admin & Staff xem).
        [HttpGet]
        public async Task<IActionResult> GetSettings()
        {
            var result = await _settingService.GetSettingsAsync();
            return Ok(result);
        }

        // Cập nhật các tham số cài đặt hệ thống (Chỉ Admin).
        [HttpPut]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateSettings([FromBody] SystemSettingsDto dto)
        {
            try
            {
                var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
                await _settingService.UpdateSettingsAsync(dto, userId, HttpContext.Connection.RemoteIpAddress?.ToString());
                return Ok(new { message = "Cập nhật cấu hình cài đặt chung thành công!" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        // Khôi phục các tham số cài đặt về mặc định (Chỉ Admin).
        [HttpPost("restore-default")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> RestoreDefault()
        {
            try
            {
                var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
                await _settingService.RestoreDefaultSettingsAsync(userId, HttpContext.Connection.RemoteIpAddress?.ToString());
                return Ok(new { message = "Đã khôi phục cài đặt về giá trị mặc định!" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}
