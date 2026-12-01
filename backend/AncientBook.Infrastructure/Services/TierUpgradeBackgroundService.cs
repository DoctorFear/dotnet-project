using AncientBook.Application.Interfaces;
using AncientBook.Domain.Enums;
using AncientBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace AncientBook.Infrastructure.Services;

public class TierUpgradeBackgroundService(IServiceScopeFactory scopes, ILogger<TierUpgradeBackgroundService> logger) : BackgroundService
{
    private const int BatchSize = 100;
    private int lastOrderId;
    private int lastUserId;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await ReconcileBatchAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex) { logger.LogError(ex, "Lỗi đối soát điểm/hạng; sẽ thử lại."); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task ReconcileBatchAsync(CancellationToken stoppingToken)
    {
        List<int> orderIds;
        List<int> userIds;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                orderIds = await db.Orders.AsNoTracking().Where(o => o.Id > lastOrderId && (o.IsPaid &&
                    (o.Status == OrderStatus.Completed && !db.FPoints.Any(p => p.SourceKey == "Order:" + o.Id + ":Earn") ||
                     (o.Status == OrderStatus.Pending || o.Status == OrderStatus.Confirmed) &&
                     o.OrderItems.Any() && !o.OrderItems.Any(i => i.PurchaseType == PurchaseType.Physical))
                     || db.FPoints.Any(p => p.OrderId == o.Id && p.Status == PointStatus.Pending)
                     || (o.Status == OrderStatus.Failed || o.Status == OrderStatus.Returned)
                        && db.FPoints.Any(p => p.SourceKey == "Order:" + o.Id + ":Redeem")
                        && !db.FPoints.Any(p => p.SourceKey == "Order:" + o.Id + ":RedeemRefund")
                     || o.Status == OrderStatus.Completed && o.IsPaid
                        && db.FPoints.Any(p => p.OrderId == o.Id && p.Status == PointStatus.Cancelled)
                        && db.OrderStatusHistories.Any(h => h.OrderId == o.Id && h.ToStatus == OrderStatus.Completed
                            && (h.FromStatus == OrderStatus.ReturnRequested || h.FromStatus == OrderStatus.ReturnApproved))))
                    .OrderBy(o => o.Id).Select(o => o.Id).Take(BatchSize).ToListAsync(stoppingToken);
                userIds = await db.Users.AsNoTracking().Where(u => u.Id > lastUserId && u.IsActive && u.Role == UserRole.Member &&
                    (u.TotalSpent > 0 || db.Orders.Any(o => o.UserId == u.Id && o.Status == OrderStatus.Completed && o.IsPaid)))
                    .OrderBy(u => u.Id).Select(u => u.Id).Take(BatchSize).ToListAsync(stoppingToken);
                break;
            }
            catch (Exception ex) when (attempt < 2 && !stoppingToken.IsCancellationRequested &&
                IsReadTimeout(ex))
            {
                logger.LogWarning("SQL timeout khi đọc danh sách đối soát; thử lại {Attempt}/2.", attempt + 1);
                await Task.Delay(TimeSpan.FromSeconds(attempt + 1), stoppingToken);
            }
        }
        lastOrderId = orderIds.Count == BatchSize ? orderIds[^1] : 0;
        lastUserId = userIds.Count == BatchSize ? userIds[^1] : 0;
        foreach (var orderId in orderIds)
        {
            stoppingToken.ThrowIfCancellationRequested();
            using var scope = scopes.CreateScope();
            try
            {
                var loyalty = scope.ServiceProvider.GetRequiredService<IFPointService>();
                await loyalty.ProcessPaidDigitalOrderAsync(orderId);
                await loyalty.ReconcileOrderPointsAsync(orderId);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
            catch (Exception ex) { logger.LogWarning(ex, "Chưa thể đối soát điểm đơn #{OrderId}; sẽ thử lại.", orderId); }
        }
        foreach (var userId in userIds)
        {
            stoppingToken.ThrowIfCancellationRequested();
            using var scope = scopes.CreateScope();
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    await scope.ServiceProvider.GetRequiredService<IFPointService>()
                        .AutoUpgradeTierAsync(userId, 0, 0);
                    break;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                catch (Exception ex) when (attempt < 3)
                {
                    logger.LogWarning(ex,
                        "Đối soát hạng tài khoản #{UserId} lỗi; retry {Attempt}/3.", userId, attempt);
                    await Task.Delay(TimeSpan.FromSeconds(attempt), stoppingToken);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex,
                        "SystemErrorLog: đối soát hạng tài khoản #{UserId} thất bại sau 3 lần; worker sẽ thử lại ở chu kỳ sau.",
                        userId);
                }
            }
        }
    }

    private static bool IsReadTimeout(Exception ex) => ex is TimeoutException or NpgsqlException { IsTransient: true } ||
        ex is NpgsqlException { InnerException: TimeoutException } ||
        ex is InvalidOperationException { InnerException: not null } && IsReadTimeout(ex.InnerException);
}
