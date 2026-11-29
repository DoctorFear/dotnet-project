using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AncientBook.API.Controllers
{
    [ApiController]
    [Route("api/library")]
    [Authorize(Roles = "Member")]
    public class LibraryController : ControllerBase
    {
        private readonly ILibraryService _libraryService;

        public LibraryController(ILibraryService libraryService)
        {
            _libraryService = libraryService;
        }

        private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // Lấy danh sách sách thuộc tủ sách cá nhân (không ghi Audit Log theo BR04)
        [HttpGet]
        public async Task<IActionResult> GetMyLibrary(CancellationToken ct)
        {
            var books = await _libraryService.GetUserLibraryAsync(UserId, ct);
            return Ok(books);
        }

        // Kiểm tra quyền đọc E-Book của thành viên trước khi mở trình đọc
        [HttpGet("{bookId:int}/access")]
        public async Task<IActionResult> CheckBookAccess([FromRoute] int bookId, CancellationToken ct)
        {
            var access = await _libraryService.CheckBookAccessAsync(UserId, bookId, ct);
            return Ok(access);
        }

        // Đồng bộ trang đang đọc của thành viên vào cơ sở dữ liệu
        [HttpPut("{bookId:int}/progress")]
        public async Task<IActionResult> SaveReadingProgress(
            [FromRoute] int bookId,
            [FromBody] UpdateReadingProgressDto dto,
            CancellationToken ct)
        {
            try
            {
                var updated = await _libraryService.SaveReadingProgressAsync(UserId, bookId, dto, ct);
                return Ok(updated);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
            }
        }
    }
}
