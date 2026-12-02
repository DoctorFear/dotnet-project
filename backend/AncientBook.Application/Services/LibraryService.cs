using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Common;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AncientBook.Application.Services
{
    public class LibraryService : ILibraryService
    {
        private readonly IWorkflowDbContext _db;

        public LibraryService(IWorkflowDbContext db)
        {
            _db = db;
        }

        // Lấy toàn bộ sách E-Book và Thuê đọc hợp lệ trong tủ sách cá nhân
        public async Task<List<LibraryBookDto>> GetUserLibraryAsync(int userId, CancellationToken ct = default)
        {
            var books = await BuildLibraryDtosAsync(userId, null, ct);

            return books
                .OrderByDescending(b => b.LastReadAt ?? DateTime.MinValue)
                .ThenByDescending(b => b.PurchasedAt)
                .ToList();
        }

        // Kiểm tra quyền truy cập sách theo thời gian Việt Nam hiện tại trên server
        public async Task<LibraryAccessDto> CheckBookAccessAsync(int userId, int bookId, CancellationToken ct = default)
        {
            var books = await BuildLibraryDtosAsync(userId, bookId, ct);
            var bookDto = books.FirstOrDefault();

            if (bookDto == null)
            {
                return new LibraryAccessDto
                {
                    HasAccess = false,
                    IsExpired = false,
                    AccessType = null,
                    RentalExpiresAt = null,
                    LastReadPage = 0,
                    TotalPages = 0,
                    Message = "Bạn chưa sở hữu hoặc chưa hoàn tất thanh toán gói đọc cuốn sách này.",
                    Book = null
                };
            }

            if (bookDto.IsExpired)
            {
                return new LibraryAccessDto
                {
                    HasAccess = false,
                    IsExpired = true,
                    AccessType = "rented",
                    RentalExpiresAt = bookDto.RentalExpiresAt,
                    LastReadPage = bookDto.LastReadPage,
                    TotalPages = bookDto.TotalPages,
                    Message = "Gói thuê cuốn sách này của bạn đã kết thúc. Vui lòng Gia hạn thuê để tiếp tục đọc tác phẩm!",
                    Book = bookDto
                };
            }

            return new LibraryAccessDto
            {
                HasAccess = true,
                IsExpired = false,
                AccessType = bookDto.Type,
                RentalExpiresAt = bookDto.RentalExpiresAt,
                LastReadPage = bookDto.LastReadPage,
                TotalPages = bookDto.TotalPages,
                Message = "Hợp lệ.",
                Book = bookDto
            };
        }

        // Lưu tiến trình trang đọc sau khi đã xác thực quyền truy cập hợp lệ
        public async Task<LibraryBookDto?> SaveReadingProgressAsync(
            int userId,
            int bookId,
            UpdateReadingProgressDto dto,
            CancellationToken ct = default)
        {
            var access = await CheckBookAccessAsync(userId, bookId, ct);
            if (!access.HasAccess)
            {
                throw new UnauthorizedAccessException(access.Message);
            }

            var safeTotalPages = Math.Max(1, dto.TotalPages);
            var safeLastReadPage = Math.Clamp(dto.LastReadPage, 1, safeTotalPages);
            var now = TimeZoneHelper.GetVietnamTime();

            var progress = await _db.Set<UserReadingProgress>()
                .FirstOrDefaultAsync(p => p.UserId == userId && p.BookId == bookId, ct);

            if (progress == null)
            {
                progress = new UserReadingProgress
                {
                    UserId = userId,
                    BookId = bookId,
                    LastReadPage = safeLastReadPage,
                    TotalPages = safeTotalPages,
                    LastReadAt = now
                };
                _db.Set<UserReadingProgress>().Add(progress);
            }
            else
            {
                progress.LastReadPage = safeLastReadPage;
                progress.TotalPages = safeTotalPages;
                progress.LastReadAt = now;
            }

            await _db.SaveChangesAsync(ct);

            var updated = await BuildLibraryDtosAsync(userId, bookId, ct);
            return updated.FirstOrDefault();
        }

        // Tổng hợp dữ liệu tủ sách dùng chung cho cả danh sách và kiểm tra quyền đọc
        private async Task<List<LibraryBookDto>> BuildLibraryDtosAsync(
            int userId,
            int? targetBookId,
            CancellationToken ct)
        {
            var itemsQuery = _db.Set<OrderItem>()
                .AsNoTracking()
                .Include(i => i.Book)
                .Include(i => i.Order)
                .Where(i =>
                    i.Order != null &&
                    i.Order.UserId == userId &&
                    (i.PurchaseType == PurchaseType.EBook || i.PurchaseType == PurchaseType.Rental) &&
                    ((i.PurchaseType == PurchaseType.EBook && i.UnitPrice == 0 && i.Order.OrderItems.Any(p => p.PurchaseType == PurchaseType.Physical))
                        ? (i.Order.Status == OrderStatus.Completed && i.Order.IsPaid && i.Order.ReceiptConfirmedAt != null)
                        : (i.Order.Status == OrderStatus.Confirmed ||
                           i.Order.Status == OrderStatus.Prepared ||
                           i.Order.Status == OrderStatus.Shipping ||
                           (i.Order.Status == OrderStatus.Completed && i.Order.IsPaid) ||
                           (i.Order.IsPaid && (i.Order.Status == OrderStatus.ReturnRequested ||
                                               i.Order.Status == OrderStatus.ReturnApproved ||
                                               i.Order.Status == OrderStatus.Returned ||
                                               i.Order.Status == OrderStatus.Failed)))));

            if (targetBookId.HasValue)
            {
                itemsQuery = itemsQuery.Where(i => i.BookId == targetBookId.Value);
            }

            var eligibleItems = await itemsQuery.ToListAsync(ct);
            if (eligibleItems.Count == 0)
            {
                return new List<LibraryBookDto>();
            }

            var bookIds = eligibleItems.Select(i => i.BookId).Distinct().ToList();

            var publishedEditions = await _db.Set<EbookEdition>()
                .AsNoTracking()
                .Where(e => bookIds.Contains(e.BookId) && e.Status == EditionPublishStatus.Published)
                .GroupBy(e => e.BookId)
                .Select(g => new
                {
                    BookId = g.Key,
                    TotalPages = g.OrderByDescending(e => e.PublishedAt ?? e.CreatedAt)
                        .Select(e => e.TotalPages)
                        .FirstOrDefault()
                })
                .ToListAsync(ct);

            var editionMap = publishedEditions.ToDictionary(e => e.BookId, e => e.TotalPages);

            var progresses = await _db.Set<UserReadingProgress>()
                .AsNoTracking()
                .Where(p => p.UserId == userId && bookIds.Contains(p.BookId))
                .ToListAsync(ct);

            var progressMap = progresses.ToDictionary(p => p.BookId);
            var now = TimeZoneHelper.GetVietnamTime();
            var result = new List<LibraryBookDto>();

            foreach (var group in eligibleItems.GroupBy(i => i.BookId))
            {
                var book = group.Select(i => i.Book).FirstOrDefault(b => b != null);
                if (book == null)
                {
                    continue;
                }

                // Mua vĩnh viễn luôn được ưu tiên hơn các gói thuê trước đó
                bool isOwned = group.Any(i => i.PurchaseType == PurchaseType.EBook);
                DateTime? rentalExpiresAt = null;
                bool isExpired = false;
                int remainingDays = 0;
                int remainingHours = 0;

                if (!isOwned)
                {
                    rentalExpiresAt = group
                        .Where(i => i.PurchaseType == PurchaseType.Rental)
                        .Max(i => i.RentalEndDate);

                    isExpired = !rentalExpiresAt.HasValue || rentalExpiresAt.Value <= now;
                    if (!isExpired && rentalExpiresAt.HasValue)
                    {
                        var remainingSpan = rentalExpiresAt.Value - now;
                        remainingHours = Math.Max(1, (int)Math.Ceiling(remainingSpan.TotalHours));
                        remainingDays = Math.Max(1, (int)Math.Ceiling(remainingSpan.TotalDays));
                    }
                }

                bool hasPublishedEbook = editionMap.TryGetValue(group.Key, out var editionTotalPages);
                progressMap.TryGetValue(group.Key, out var progress);

                int fallbackPages = editionTotalPages > 0 ? editionTotalPages : (book.Pages ?? 0);
                int effectiveTotalPages = progress != null && progress.TotalPages > 0
                    ? progress.TotalPages
                    : fallbackPages;

                int lastReadPage = progress?.LastReadPage ?? 0;
                int lastReadProgress = effectiveTotalPages > 0 && lastReadPage > 0
                    ? Math.Clamp((int)Math.Round(lastReadPage * 100.0 / effectiveTotalPages), 0, 100)
                    : 0;

                var (canRenew, renewBlockedReason) = EvaluateRenewalEligibility(book, hasPublishedEbook);

                result.Add(new LibraryBookDto
                {
                    BookId = group.Key,
                    Title = book.Title,
                    Author = book.Author,
                    CoverImg = book.CoverImg,
                    Type = isOwned ? "owned" : "rented",
                    IsExpired = isExpired,
                    RentalExpiresAt = rentalExpiresAt,
                    RemainingDays = remainingDays,
                    RemainingHours = remainingHours,
                    LastReadPage = lastReadPage,
                    TotalPages = effectiveTotalPages,
                    LastReadProgress = lastReadProgress,
                    LastReadAt = progress?.LastReadAt,
                    PurchasedAt = group.Max(i => i.Order?.OrderDate ?? DateTime.MinValue),
                    HasPublishedEbook = hasPublishedEbook,
                    CanRenew = canRenew,
                    RenewBlockedReason = renewBlockedReason,
                    WeeklyRentalPrice = book.WeeklyRentalPrice,
                    MonthlyRentalPrice = book.MonthlyRentalPrice,
                    YearlyRentalPrice = book.YearlyRentalPrice
                });
            }

            return result;
        }

        // Kiểm tra sách có đủ điều kiện gia hạn gói thuê tại thời điểm hiện tại hay không
        private static (bool CanRenew, string? Reason) EvaluateRenewalEligibility(
            Book book,
            bool hasPublishedEbook)
        {
            if (book.Status != BookStatus.Selling)
            {
                return (false, "Sách hiện ngừng kinh doanh hoặc chưa mở bán.");
            }

            if (!book.IsRentalAvailable)
            {
                return (false, "Sách hiện không hỗ trợ hình thức thuê đọc.");
            }

            if (!hasPublishedEbook)
            {
                return (false, "Sách chưa có ấn bản điện tử được phát hành.");
            }

            if (book.WeeklyRentalPrice <= 0 &&
                book.MonthlyRentalPrice <= 0 &&
                book.YearlyRentalPrice <= 0)
            {
                return (false, "Sách chưa thiết lập bảng giá thuê hợp lệ.");
            }

            return (true, null);
        }
    }
}
