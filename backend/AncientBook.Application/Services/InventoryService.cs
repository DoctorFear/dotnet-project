using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Common;
using AncientBook.Domain.Entities;

namespace AncientBook.Application.Services
{
    public interface IInventoryService
    {
        Task<List<InventoryStockDto>> GetAllInventoryStocksAsync();
        Task<List<StockAlertDto>> CheckAndGenerateStockAlertsAsync();
        Task<List<StockAlertDto>> GetActiveAlertsAsync();
        Task<bool> ResolveAlertAsync(int alertId);
        Task<List<StockMovementDto>> GetStockMovementsAsync(int? bookId = null, string? movementType = null);
    }

    public class InventoryService : IInventoryService
    {
        private readonly IStockAlertRepository _stockAlertRepository;
        private readonly IInventoryRepository _inventoryRepository;
        private readonly ISystemSettingRepository _systemSettingRepository;
        private readonly IBookRepository _bookRepository;
        private readonly IStockMovementRepository _stockMovementRepository;

        public InventoryService(
            IStockAlertRepository stockAlertRepository,
            IInventoryRepository inventoryRepository,
            ISystemSettingRepository systemSettingRepository,
            IBookRepository bookRepository,
            IStockMovementRepository stockMovementRepository)
        {
            _stockAlertRepository = stockAlertRepository;
            _inventoryRepository = inventoryRepository;
            _systemSettingRepository = systemSettingRepository;
            _bookRepository = bookRepository;
            _stockMovementRepository = stockMovementRepository;
        }

        public async Task<List<InventoryStockDto>> GetAllInventoryStocksAsync()
        {
            int defaultThreshold = await StockWarningPolicy.GetThresholdAsync(_systemSettingRepository);

            var books = await _bookRepository.GetAllAsync();
            var inventories = await _inventoryRepository.GetAllAsync();
            var invDict = inventories.ToDictionary(i => i.BookId, i => i);

            return books
                .Where(StockWarningPolicy.IsEligibleForStockWarning)
                .OrderBy(b => b.Id)
                .Select(b =>
                {
                    invDict.TryGetValue(b.Id, out var inv);
                    return new InventoryStockDto
                    {
                        BookId = b.Id,
                        BookTitle = b.Title,
                        Isbn = b.Isbn,
                        PhysicalPrice = b.PhysicalPrice,
                        QuantityOnHand = inv?.QuantityOnHand ?? b.StockCount,
                        ReorderLevel = defaultThreshold,
                        LastUpdated = inv?.LastUpdated ?? b.UpdatedAt ?? b.CreatedAt
                    };
                })
                .ToList();
        }

        public async Task<List<StockAlertDto>> CheckAndGenerateStockAlertsAsync()
        {
            int threshold = await StockWarningPolicy.GetThresholdAsync(_systemSettingRepository);
            var now = TimeZoneHelper.GetVietnamTime();

            var books = await _bookRepository.GetAllAsync();
            var bookDict = books.ToDictionary(b => b.Id, b => b);
            var inventories = await _inventoryRepository.GetAllAsync();
            var invDict = inventories.ToDictionary(i => i.BookId, i => i);

            var allAlerts = await _stockAlertRepository.GetAllAsync();
            var activeAlertsByBook = allAlerts
                .Where(a => !a.IsResolved)
                .GroupBy(a => a.BookId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var latestAlertByBook = allAlerts
                .GroupBy(a => a.BookId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.Id).First());

            var alertsToCreate = new List<StockAlert>();
            bool hasUpdates = false;

            foreach (var book in books)
            {
                activeAlertsByBook.TryGetValue(book.Id, out var activeAlerts);

                if (!StockWarningPolicy.IsEligibleForStockWarning(book))
                {
                    if (activeAlerts != null)
                    {
                        foreach (var alert in activeAlerts)
                        {
                            alert.IsResolved = true;
                            _stockAlertRepository.Update(alert);
                            hasUpdates = true;
                        }
                    }
                    continue;
                }

                if (!invDict.TryGetValue(book.Id, out var inv))
                {
                    inv = new Inventory
                    {
                        BookId = book.Id,
                        QuantityOnHand = book.StockCount,
                        ReorderLevel = threshold,
                        LastUpdated = now
                    };
                    await _inventoryRepository.AddAsync(inv);
                    invDict[book.Id] = inv;
                }
                else if (inv.ReorderLevel != threshold)
                {
                    inv.ReorderLevel = threshold;
                    inv.LastUpdated = now;
                    await _inventoryRepository.UpdateAsync(inv);
                }

                int currentStock = inv.QuantityOnHand;
                if (currentStock <= threshold)
                {
                    string alertStatus = currentStock <= 0 ? "OutOfStock" : "LowStock";
                    if (activeAlerts != null && activeAlerts.Count > 0)
                    {
                        var primary = activeAlerts[0];
                        if (primary.CurrentStock != currentStock || primary.MinThreshold != threshold || primary.Status != alertStatus)
                        {
                            primary.CurrentStock = currentStock;
                            primary.MinThreshold = threshold;
                            primary.Status = alertStatus;
                            _stockAlertRepository.Update(primary);
                            hasUpdates = true;
                        }

                        // Đóng các cảnh báo trùng nếu trước đó có nhiều bản ghi cùng lúc
                        for (int i = 1; i < activeAlerts.Count; i++)
                        {
                            activeAlerts[i].IsResolved = true;
                            _stockAlertRepository.Update(activeAlerts[i]);
                            hasUpdates = true;
                        }
                    }
                    else
                    {
                        // Không tự mở lại cảnh báo đã đánh dấu xử lý nếu tồn kho và ngưỡng chưa thay đổi
                        latestAlertByBook.TryGetValue(book.Id, out var latestAlert);
                        bool alreadyResolvedAtSameState = latestAlert != null
                            && latestAlert.IsResolved
                            && latestAlert.CurrentStock == currentStock
                            && latestAlert.MinThreshold == threshold;

                        if (!alreadyResolvedAtSameState)
                        {
                            alertsToCreate.Add(new StockAlert
                            {
                                BookId = book.Id,
                                CurrentStock = currentStock,
                                MinThreshold = threshold,
                                Status = alertStatus,
                                IsResolved = false,
                                CreatedAt = now
                            });
                        }
                    }
                }
                else if (activeAlerts != null)
                {
                    foreach (var alert in activeAlerts)
                    {
                        alert.CurrentStock = currentStock;
                        alert.MinThreshold = threshold;
                        alert.IsResolved = true;
                        _stockAlertRepository.Update(alert);
                        hasUpdates = true;
                    }
                }
            }

            // Đóng các cảnh báo mồ côi nếu sách không còn tồn tại trong danh mục
            foreach (var kvp in activeAlertsByBook)
            {
                if (!bookDict.ContainsKey(kvp.Key))
                {
                    foreach (var alert in kvp.Value)
                    {
                        alert.IsResolved = true;
                        _stockAlertRepository.Update(alert);
                        hasUpdates = true;
                    }
                }
            }

            if (alertsToCreate.Any())
            {
                await _stockAlertRepository.AddRangeAsync(alertsToCreate);
                hasUpdates = true;
            }

            if (hasUpdates)
            {
                await _stockAlertRepository.SaveChangesAsync();
            }

            return await BuildActiveAlertDtosAsync();
        }

        public Task<List<StockAlertDto>> GetActiveAlertsAsync() => CheckAndGenerateStockAlertsAsync();

        private async Task<List<StockAlertDto>> BuildActiveAlertDtosAsync()
        {
            var alerts = await _stockAlertRepository.GetActiveAlertsAsync();
            var books = await _bookRepository.GetAllAsync();
            var bookDict = books.ToDictionary(b => b.Id, b => b);

            return alerts
                .Where(a => bookDict.TryGetValue(a.BookId, out var book) && StockWarningPolicy.IsEligibleForStockWarning(book))
                .Select(a =>
                {
                    var book = bookDict[a.BookId];
                    return new StockAlertDto
                    {
                        Id = a.Id,
                        BookId = a.BookId,
                        BookTitle = book.Title,
                        Isbn = book.Isbn,
                        CurrentStock = a.CurrentStock,
                        MinThreshold = a.MinThreshold,
                        Status = a.Status,
                        IsResolved = a.IsResolved,
                        CreatedAt = a.CreatedAt
                    };
                })
                .ToList();
        }

        public async Task<bool> ResolveAlertAsync(int alertId)
        {
            var alert = await _stockAlertRepository.GetByIdAsync(alertId);
            if (alert == null) return false;

            alert.IsResolved = true;
            _stockAlertRepository.Update(alert);
            await _stockAlertRepository.SaveChangesAsync();
            return true;
        }

        public async Task<List<StockMovementDto>> GetStockMovementsAsync(int? bookId = null, string? movementType = null)
        {
            var movements = await _stockMovementRepository.GetAllAsync(bookId, movementType);
            var books = await _bookRepository.GetAllAsync();
            var bookDict = books.ToDictionary(b => b.Id, b => b);

            return movements.Select(m => new StockMovementDto
            {
                Id = m.Id,
                BookId = m.BookId,
                BookTitle = bookDict.ContainsKey(m.BookId) ? bookDict[m.BookId].Title : string.Empty,
                Isbn = bookDict.ContainsKey(m.BookId) ? bookDict[m.BookId].Isbn : string.Empty,
                MovementType = m.MovementType,
                QuantityChange = m.QuantityChange,
                StockBefore = m.StockBefore,
                StockAfter = m.StockAfter,
                Reason = m.Reason,
                CreatedAt = m.CreatedAt,
                CreatedBy = m.CreatedBy
            }).ToList();
        }
    }
}
