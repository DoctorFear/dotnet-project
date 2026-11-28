using System;

namespace AncientBook.Application.DTOs
{
    public class LibraryBookDto
    {
        public int BookId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string CoverImg { get; set; } = string.Empty;
        public string Type { get; set; } = "rented";
        public bool IsExpired { get; set; }
        public DateTime? RentalExpiresAt { get; set; }
        public int RemainingDays { get; set; }
        public int RemainingHours { get; set; }
        public int LastReadPage { get; set; }
        public int TotalPages { get; set; }
        public int LastReadProgress { get; set; }
        public DateTime? LastReadAt { get; set; }
        public DateTime PurchasedAt { get; set; }
        public bool HasPublishedEbook { get; set; }
        public bool CanRenew { get; set; }
        public string? RenewBlockedReason { get; set; }
        public decimal WeeklyRentalPrice { get; set; }
        public decimal MonthlyRentalPrice { get; set; }
        public decimal YearlyRentalPrice { get; set; }
    }

    public class LibraryAccessDto
    {
        public bool HasAccess { get; set; }
        public bool IsExpired { get; set; }
        public string? AccessType { get; set; }
        public DateTime? RentalExpiresAt { get; set; }
        public int LastReadPage { get; set; }
        public int TotalPages { get; set; }
        public string Message { get; set; } = string.Empty;
        public LibraryBookDto? Book { get; set; }
    }

    public class UpdateReadingProgressDto
    {
        public int LastReadPage { get; set; }
        public int TotalPages { get; set; }
    }
}
