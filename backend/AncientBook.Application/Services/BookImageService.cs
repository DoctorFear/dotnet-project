using AncientBook.Application.Interfaces;
using Microsoft.AspNetCore.Http;

namespace AncientBook.Application.Services;

public class BookImageService(IFileStorageService storage) : IBookImageService
{
    private const long MaxImageBytes = 5 * 1024 * 1024;

    // Kiểm tra dung lượng tối đa 5 MB, định dạng và magic bytes của ảnh sách.
    public async Task<string> UploadAsync(IFormFile file)
    {
        if (file == null || file.Length == 0 || file.Length > MaxImageBytes)
        {
            throw new ArgumentException("Ảnh phải có dung lượng từ 1 byte đến 5 MB.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
        {
            throw new ArgumentException("Chỉ hỗ trợ ảnh JPG, PNG hoặc WebP.");
        }

        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var count = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);

        var isPng = count >= 8
            && header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var isJpeg = count >= 3
            && header[0] == 255
            && header[1] == 216
            && header[2] == 255;
        var isWebp = count == 12
            && header[0] == (byte)'R'
            && header[1] == (byte)'I'
            && header[2] == (byte)'F'
            && header[3] == (byte)'F'
            && header[8] == (byte)'W'
            && header[9] == (byte)'E'
            && header[10] == (byte)'B'
            && header[11] == (byte)'P';

        if (!isPng && !isJpeg && !isWebp)
        {
            throw new ArgumentException("Nội dung tệp không phải ảnh JPG, PNG hoặc WebP hợp lệ.");
        }

        return await storage.SaveFileAsync(file, "books");
    }
}
