using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Common;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using AncientBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AncientBook.Infrastructure.Repositories
{
    public class InventoryRepository : IInventoryRepository
    {
        private readonly ApplicationDbContext _context;

        public InventoryRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Inventory?> GetByBookIdAsync(int bookId)
        {
            return await _context.Inventories.FirstOrDefaultAsync(i => i.BookId == bookId);
        }

        public async Task<List<Inventory>> GetAllAsync()
        {
            return await _context.Inventories.AsNoTracking().ToListAsync();
        }

        public async Task AddAsync(Inventory inventory)
        {
            await _context.Inventories.AddAsync(inventory);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Inventory inventory)
        {
            _context.Inventories.Update(inventory);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> DecreaseStockAsync(int bookId, int quantity)
        {
            var now = TimeZoneHelper.GetVietnamTime();
            int rowsAffected = await _context.Inventories
                .Where(i => i.BookId == bookId && i.QuantityOnHand >= quantity)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.QuantityOnHand, i => i.QuantityOnHand - quantity)
                    .SetProperty(i => i.LastUpdated, now)
                );

            if (rowsAffected > 0)
            {
                var inv = await _context.Inventories.AsNoTracking().FirstOrDefaultAsync(i => i.BookId == bookId);
                var book = await _context.Books.FirstOrDefaultAsync(b => b.Id == bookId);

                int newStock = inv?.QuantityOnHand ?? (book != null && book.StockCount >= quantity ? book.StockCount - quantity : 0);

                if (book != null)
                {
                    var oldStatus = book.Status;
                    book.StockCount = newStock;
                    book.StockStatus = newStock <= 0 ? StockStatus.OutOfStock : StockStatus.InStock;
                    book.UpdatedAt = now;

                    // UC34 BR03 & BR04: Tự động chuyển Tạm ngưng bán khi tồn kho về 0 & ghi Audit Log (Actor = System)
                    if (newStock <= 0 && oldStatus == BookStatus.Selling)
                    {
                        book.Status = BookStatus.Stopped;
                        _context.AuditLogs.Add(new AuditLog
                        {
                            UserId = null,
                            Action = "AutoStopSellingOutOfStock",
                            Module = "INVENTORY",
                            EntityName = "Book",
                            RecordId = book.Id.ToString(),
                            OldValues = JsonSerializer.Serialize(new { Status = oldStatus.ToString(), Stock = newStock + quantity }),
                            NewValues = JsonSerializer.Serialize(new { Status = BookStatus.Stopped.ToString(), Stock = newStock }),
                            Details = $"Hệ thống tự động chuyển sách '{book.Title}' (#{book.Id}) sang Tạm ngưng bán do tồn kho về 0.",
                            Timestamp = now
                        });
                    }
                }

                // UC34: Tự động tạo / cập nhật cảnh báo tồn kho theo ngưỡng LOW_STOCK_THRESHOLD
                var setting = await _context.SystemSettings.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.SettingKey == "LOW_STOCK_THRESHOLD");
                int defaultThreshold = setting != null && int.TryParse(setting.SettingValue, out var val) && val > 0 ? val : 5;
                int threshold = inv != null && inv.ReorderLevel > 0 ? inv.ReorderLevel : defaultThreshold;

                if (newStock <= threshold)
                {
                    string alertStatus = newStock <= 0 ? "OutOfStock" : "LowStock";
                    var existingAlert = await _context.StockAlerts
                        .FirstOrDefaultAsync(a => a.BookId == bookId && !a.IsResolved);

                    if (existingAlert == null)
                    {
                        _context.StockAlerts.Add(new StockAlert
                        {
                            BookId = bookId,
                            CurrentStock = newStock,
                            MinThreshold = threshold,
                            Status = alertStatus,
                            IsResolved = false,
                            CreatedAt = now
                        });
                    }
                    else
                    {
                        existingAlert.CurrentStock = newStock;
                        existingAlert.MinThreshold = threshold;
                        existingAlert.Status = alertStatus;
                    }
                }

                await _context.SaveChangesAsync();
            }

            return rowsAffected > 0;
        }

        public async Task<bool> IncreaseStockAsync(int bookId, int quantity)
        {
            var now = TimeZoneHelper.GetVietnamTime();
            int rowsAffected = await _context.Inventories
                .Where(i => i.BookId == bookId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.QuantityOnHand, i => i.QuantityOnHand + quantity)
                    .SetProperty(i => i.LastUpdated, now)
                );

            // UC33 EP1: Tự động mở bán lại sách nếu trước đó bị Tạm ngưng bán (Stopped) do hết hàng
            await _context.Books
                .Where(b => b.Id == bookId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.StockCount, b => b.StockCount + quantity)
                    .SetProperty(b => b.StockStatus, b => (b.StockCount + quantity) > 0 ? StockStatus.InStock : StockStatus.OutOfStock)
                    .SetProperty(b => b.Status, b => (b.Status == BookStatus.Stopped && (b.StockCount + quantity) > 0) ? BookStatus.Selling : b.Status)
                    .SetProperty(b => b.UpdatedAt, now)
                );

            return rowsAffected > 0;
        }
    }
}