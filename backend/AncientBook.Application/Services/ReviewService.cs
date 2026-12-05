using System;
using System.Data;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using AncientBook.Application.Common;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Common;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;

namespace AncientBook.Application.Services
{
    public class ReviewService : IReviewService
    {
        private readonly IReviewRepository _reviewRepository;
        private readonly IWorkflowDbContext _db;
        public ReviewService(IReviewRepository reviewRepository, IWorkflowDbContext db)
        { _reviewRepository = reviewRepository; _db = db; }

        public async Task<ReviewResponse> CreateReviewAsync(int userId, CreateReviewRequest request)
        {
            ValidateReview(request.Rating, request.Content, request.Title, request.ImageUrls);
            if (!request.OrderId.HasValue) throw new InvalidOperationException("Đánh giá phải gắn với một giao dịch thành công.");
            await using var tx = await _db.BeginWorkflowTransactionAsync();
            await WorkflowSupport.LockOrderAsync(_db, request.OrderId.Value);
            var order = await _db.Set<Order>().Include(o => o.OrderItems).FirstOrDefaultAsync(o => o.Id == request.OrderId)
                ?? throw new KeyNotFoundException("Không tìm thấy đơn hàng.");
            if (order.UserId != userId) throw new InvalidOperationException("Đơn hàng không thuộc về bạn.");
            var now = TimeZoneHelper.GetVietnamTime();
            var verifiedItem = order.OrderItems.Where(i => i.BookId == request.BookId &&
                (i.PurchaseType == PurchaseType.Physical && order.Status == OrderStatus.Completed && order.IsPaid && order.ReceiptConfirmedAt.HasValue ||
                 i.PurchaseType == PurchaseType.EBook && order.Status == OrderStatus.Completed && order.IsPaid ||
                 i.PurchaseType == PurchaseType.Rental && order.IsPaid && order.Status == OrderStatus.Completed &&
                 i.RentalStartDate.HasValue && i.RentalStartDate <= now))
                .OrderBy(i => i.PurchaseType).ThenBy(i => i.Id).FirstOrDefault();
            if (verifiedItem == null)
            {
                if (order.OrderItems.Any(i => i.BookId == request.BookId && i.PurchaseType == PurchaseType.Physical)
                    && order.Status == OrderStatus.Completed && order.IsPaid && !order.ReceiptConfirmedAt.HasValue)
                {
                    throw new InvalidOperationException("Vui lòng xác nhận đã nhận hàng trước khi đánh giá sản phẩm.");
                }
                throw new InvalidOperationException("Sách không thuộc giao dịch mua/thuê đã hoàn tất.");
            }
            if (await _db.Set<BookReview>().AnyAsync(r => r.UserId == userId && r.OrderId == request.OrderId && r.BookId == request.BookId))
                throw new InvalidOperationException("Sách này trong đơn hàng đã được đánh giá. Hãy chỉnh sửa đánh giá cũ.");
            if (verifiedItem.PurchaseType == PurchaseType.Rental
                && await _db.Set<BookReview>().AnyAsync(r => r.UserId == userId && r.BookId == request.BookId && r.VerifiedPurchaseType == PurchaseType.Rental))
                throw new InvalidOperationException("Bạn đã đánh giá sách thuê này rồi. Hãy chỉnh sửa đánh giá cũ.");
            await WorkflowSupport.LockBookAsync(_db, request.BookId);
            var book = await _db.Set<Book>().FirstOrDefaultAsync(b => b.Id == request.BookId)
                ?? throw new KeyNotFoundException("Không tìm thấy sách.");
            await WorkflowSupport.LockUserAsync(_db, userId);
            var user = await _db.Set<User>().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive)
                ?? throw new InvalidOperationException("Tài khoản không hoạt động.");
            var reward = await WorkflowSupport.IntSettingAsync(_db, "REVIEW_REWARD_POINTS", 10);
            var source = $"ReviewOrder:{order.Id}:Earn";
            bool alreadyAwardedOrder = await _db.Set<FPoints>().AnyAsync(p => p.SourceKey == source);
            var awardedPoints = alreadyAwardedOrder ? 0 : reward;
            var review = new BookReview
            {
                BookId = book.Id, UserId = userId, OrderId = order.Id, Rating = request.Rating,
                Title = request.Title, Content = request.Content!.Trim(), ImageUrls = request.ImageUrls,
                IsVerifiedPurchase = true, VerifiedPurchaseType = verifiedItem.PurchaseType,
                Status = ReviewStatus.Approved, IsPointsAwarded = awardedPoints > 0
            };
            _db.Set<BookReview>().Add(review);
            if (awardedPoints > 0)
            {
                user.FPoints = checked(user.FPoints + awardedPoints);
                _db.Set<FPoints>().Add(new FPoints { UserId = userId, OrderId = order.Id, PointUsed = -awardedPoints,
                    SourceKey = source, Description = $"Thưởng đánh giá sách #{book.Id}, đơn #{order.Id}" });
            }
            await _db.SaveChangesAsync();
            await RefreshRatingAsync(book);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            review.User = user; review.Book = book;
            var response = MapToResponse(review, book.Title);
            response.RewardPointsAwarded = awardedPoints;
            return response;
        }

        public async Task<ReviewResponse> UpdateReviewAsync(int userId, UpdateReviewRequest request)
        {
            ValidateReview(request.Rating, request.Content, request.Title, request.ImageUrls);
            await using var tx = await _db.BeginWorkflowTransactionAsync();
            var original = await _db.Set<BookReview>().AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.ReviewId)
                ?? throw new KeyNotFoundException("Không tìm thấy đánh giá.");
            await WorkflowSupport.LockBookAsync(_db, original.BookId);
            var review = await _db.Set<BookReview>().Include(r => r.User).FirstAsync(r => r.Id == request.ReviewId);
            if (review.UserId != userId) throw new InvalidOperationException("Bạn không có quyền sửa đánh giá này.");
            if (review.Status == ReviewStatus.Hidden) throw new InvalidOperationException("Đánh giá đã bị xóa.");
            if (TimeZoneHelper.GetVietnamTime() > review.CreatedAt.AddDays(30))
                throw new InvalidOperationException("Chỉ được sửa đánh giá trong vòng 30 ngày.");
            review.Rating = request.Rating; review.Content = request.Content!.Trim();
            review.Title = request.Title; review.ImageUrls = request.ImageUrls;
            await _db.SaveChangesAsync();
            var book = await _db.Set<Book>().FirstAsync(b => b.Id == review.BookId);
            await RefreshRatingAsync(book);
            await _db.SaveChangesAsync(); await tx.CommitAsync();
            return MapToResponse(review, book.Title);
        }

        public async Task<bool> DeleteReviewAsync(int userId, int reviewId)
        {
            await using var tx = await _db.BeginWorkflowTransactionAsync();
            var original = await _db.Set<BookReview>().AsNoTracking().FirstOrDefaultAsync(r => r.Id == reviewId)
                ?? throw new KeyNotFoundException("Không tìm thấy đánh giá.");
            await WorkflowSupport.LockBookAsync(_db, original.BookId);
            var review = await _db.Set<BookReview>().FirstAsync(r => r.Id == reviewId);
            if (review.UserId != userId) throw new InvalidOperationException("Bạn không có quyền xóa đánh giá này.");
            // Giữ bản ghi đánh giá để ngăn xóa rồi tạo lại nhằm nhận thêm điểm.
            review.Status = ReviewStatus.Hidden;
            await _db.SaveChangesAsync();
            var book = await _db.Set<Book>().FirstAsync(b => b.Id == review.BookId);
            await RefreshRatingAsync(book);
            await _db.SaveChangesAsync(); await tx.CommitAsync();
            return true;
        }

        private async Task RefreshRatingAsync(Book book)
        {
            var ratings = _db.Set<BookReview>().Where(r => r.BookId == book.Id && r.Status == ReviewStatus.Approved);
            book.ReviewsCount = await ratings.CountAsync();
            var average = await ratings.AverageAsync(r => (double?)r.Rating) ?? 0;
            book.Rating = Math.Round(average, 1, MidpointRounding.AwayFromZero);
        }

        private static void ValidateReview(int rating, string? content, string? title, string? images)
        {
            var normalizedContent = content?.Trim();
            if (rating < 1 || rating > 5)
                throw new InvalidOperationException("Vui lòng chọn số sao từ 1 đến 5.");
            if (string.IsNullOrWhiteSpace(normalizedContent) || normalizedContent.Length < 10)
                throw new InvalidOperationException("Nội dung đánh giá phải có ít nhất 10 ký tự.");
            if (normalizedContent.Length > 4000 || title?.Length > 200 || images?.Length > 2000)
                throw new InvalidOperationException("Nội dung đánh giá hoặc ảnh vượt độ dài cho phép.");
        }

        public async Task<PagedResult<ReviewResponse>> GetByBookAsync(int bookId, BookReviewQuery query)
        {
            if (query.PageNumber < 1) query.PageNumber = 1;
            if (query.PageSize < 1) query.PageSize = 10;
            if (query.PageSize > 100) query.PageSize = 100;

            var (items, totalCount) = await _reviewRepository.GetByBookAsync(
                bookId, query.PageNumber, query.PageSize, query.RatingFilter, query.VerifiedOnly);

            var result = items.Select(r => MapToResponse(r, null)).ToList();
            return new PagedResult<ReviewResponse>(result, totalCount, query.PageNumber, query.PageSize);
        }

        public async Task<PagedResult<ReviewResponse>> GetMyReviewsAsync(
            int userId, int pageNumber, int pageSize, int? bookId = null)
        {
            if (pageNumber < 1) pageNumber = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var (items, totalCount) = await _reviewRepository.GetByUserAsync(
                userId, pageNumber, pageSize, bookId);

            var result = items.Select(r => MapToResponse(r, r.Book?.Title)).ToList();
            return new PagedResult<ReviewResponse>(result, totalCount, pageNumber, pageSize);
        }

        public async Task<PagedResult<ReviewEligibleOrderDto>> GetEligibleOrdersAsync(int userId, int pageNumber, int pageSize, int? bookId = null)
        {
            pageNumber = Math.Max(1, pageNumber);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var now = TimeZoneHelper.GetVietnamTime();
            var query = _db.Set<Order>().AsNoTracking().Where(o => o.UserId == userId
                && o.Status == OrderStatus.Completed && o.IsPaid
                && o.OrderItems.Any(i =>
                    (!bookId.HasValue || i.BookId == bookId.Value)
                    && !_db.Set<BookReview>().Any(r => r.UserId == userId && r.OrderId == o.Id && r.BookId == i.BookId)
                    && (i.PurchaseType == PurchaseType.Physical && o.ReceiptConfirmedAt.HasValue
                        || i.PurchaseType == PurchaseType.EBook
                        || i.PurchaseType == PurchaseType.Rental && i.RentalStartDate <= now
                            && !_db.Set<BookReview>().Any(r => r.UserId == userId && r.BookId == i.BookId && r.VerifiedPurchaseType == PurchaseType.Rental))));
            var count = await query.CountAsync();
            var items = await query.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id)
                .Skip((pageNumber - 1) * pageSize).Take(pageSize).Select(o => new ReviewEligibleOrderDto
                {
                    OrderId = o.Id, OrderDate = o.OrderDate,
                    Books = o.OrderItems.Where(i => (!bookId.HasValue || i.BookId == bookId.Value)
                        && !_db.Set<BookReview>().Any(r => r.UserId == userId && r.OrderId == o.Id && r.BookId == i.BookId)
                        && (i.PurchaseType == PurchaseType.Physical && o.ReceiptConfirmedAt.HasValue
                            || i.PurchaseType == PurchaseType.EBook
                            || i.PurchaseType == PurchaseType.Rental && i.RentalStartDate <= now
                                && !_db.Set<BookReview>().Any(r => r.UserId == userId && r.BookId == i.BookId && r.VerifiedPurchaseType == PurchaseType.Rental)))
                        .Select(i => new ReviewEligibleBookDto { BookId = i.BookId, Title = i.Book!.Title,
                            CoverImg = i.Book.CoverImg, PurchaseType = i.PurchaseType }).ToList()
                }).ToListAsync();
            // Loại bỏ sách trùng lặp trong cùng một đơn hàng (ví dụ: mua sách giấy được tặng kèm e-book)
            foreach (var item in items)
            {
                item.Books = item.Books
                    .GroupBy(b => b.BookId)
                    .Select(g => g.OrderBy(b => b.PurchaseType).First())
                    .ToList();
            }
            return new(items, count, pageNumber, pageSize);
        }

        public async Task<BookReviewSummaryResponse> GetBookSummaryAsync(int bookId)
        {
            var (avgRating, totalCount) = await _reviewRepository.CalculateBookRatingAsync(bookId);
            var breakdown = await _reviewRepository.GetRatingBreakdownAsync(bookId);

            return new BookReviewSummaryResponse
            {
                BookId = bookId,
                AverageRating = Math.Round(avgRating, 1, MidpointRounding.AwayFromZero),
                TotalReviews = totalCount,
                RatingBreakdown = breakdown
            };
        }

        private ReviewResponse MapToResponse(BookReview review, string? bookTitle)
        {
            return new ReviewResponse
            {
                Id = review.Id,
                OrderId = review.OrderId,
                BookId = review.BookId,
                BookTitle = bookTitle ?? review.Book?.Title ?? "N/A",
                UserId = review.UserId,
                UserFullName = review.User?.FullName ?? "N/A",
                Rating = review.Rating,
                Title = review.Title,
                Content = review.Content,
                ImageUrls = review.ImageUrls,
                IsVerifiedPurchase = review.IsVerifiedPurchase,
                PurchaseType = review.IsVerifiedPurchase ? review.VerifiedPurchaseType : null,
                VerificationLabel = !review.IsVerifiedPurchase ? null : review.VerifiedPurchaseType switch
                {
                    PurchaseType.Physical => "Đã mua hàng",
                    PurchaseType.Rental => "Đã thuê E-Book",
                    PurchaseType.EBook => "Đã mua E-Book",
                    _ => null
                },
                Status = review.Status,
                HelpfulCount = review.HelpfulCount,
                CreatedAt = review.CreatedAt
            };
        }
    }
}
