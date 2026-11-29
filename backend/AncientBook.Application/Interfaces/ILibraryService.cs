using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;

namespace AncientBook.Application.Interfaces
{
    public interface ILibraryService
    {
        // Lấy danh sách sách thuộc tủ sách cá nhân của thành viên
        Task<List<LibraryBookDto>> GetUserLibraryAsync(int userId, CancellationToken ct = default);

        // Kiểm tra quyền đọc E-Book thực tế của thành viên trên server
        Task<LibraryAccessDto> CheckBookAccessAsync(int userId, int bookId, CancellationToken ct = default);

        // Cập nhật và đồng bộ tiến trình trang đọc lên cơ sở dữ liệu
        Task<LibraryBookDto?> SaveReadingProgressAsync(
            int userId,
            int bookId,
            UpdateReadingProgressDto dto,
            CancellationToken ct = default);
    }
}
