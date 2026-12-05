using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

        // Lấy ngưỡng cảnh báo chung từ cấu hình hệ thống
        private async Task<int> GetLowStockThresholdAsync()
        {
            var setting = await _context.SystemSettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SettingKey == "LOW_STOCK_THRESHOLD");
            return setting != null && int.TryParse(setting.SettingValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val) && val > 0 ? val : 5;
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
                var inv = await _context.Inventories.FirstOrDefaultAsync(i => i.BookId == bookId);
                var book = await _context.Books.FirstOrDefaultAsync(b => b.Id == bookId);
                int threshold = await GetLowStockThresholdAsync();

                int newStock = inv?.QuantityOnHand ?? (book != null && book.StockCount >= quantity ? book.StockCount - quantity : 0);

                if (inv != null && inv.ReorderLevel != threshold)
                {
                    inv.ReorderLevel = threshold;
                }

                if (book != null)
                {
                    book.StockCount = newStock;
                    book.StockStatus = newStock <= 0
                        ? StockStatus.OutOfStock
                        : newStock <= threshold ? StockStatus.LowStock : StockStatus.InStock;
                    book.UpdatedAt = now;
                }

                // Tự động tạo hoặc cập nhật cảnh báo tồn kho cho sách giấy đang kinh doanh khi chạm ngưỡng chung
                if (book != null && book.IsPhysicalAvailable && book.Status != BookStatus.Stopped && newStock <= threshold)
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
            int threshold = await GetLowStockThresholdAsync();

            int rowsAffected = await _context.Inventories
                .Where(i => i.BookId == bookId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.QuantityOnHand, i => i.QuantityOnHand + quantity)
                    .SetProperty(i => i.ReorderLevel, threshold)
                    .SetProperty(i => i.LastUpdated, now)
                );

            await _context.Books
                .Where(b => b.Id == bookId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.StockCount, b => b.StockCount + quantity)
                    .SetProperty(b => b.StockStatus, b =>
                        (b.StockCount + quantity) <= 0
                            ? StockStatus.OutOfStock
                            : (b.StockCount + quantity) <= threshold ? StockStatus.LowStock : StockStatus.InStock)
                    .SetProperty(b => b.UpdatedAt, now)
                );

            return rowsAffected > 0;
        }
    }
}