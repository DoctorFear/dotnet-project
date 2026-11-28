using System;

namespace AncientBook.Domain.Entities
{
    // Lưu tiến trình trang đọc E-Book của từng độc giả theo từng đầu sách
    public class UserReadingProgress
    {
        public int UserId { get; set; }
        public int BookId { get; set; }
        public int LastReadPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public DateTime LastReadAt { get; set; }

        public Book? Book { get; set; }
    }
}
