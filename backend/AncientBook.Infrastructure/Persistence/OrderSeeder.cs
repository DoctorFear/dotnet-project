using AncientBook.Application.Interfaces;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AncientBook.Infrastructure.Persistence;

public static class OrderSeeder
{
    private const string SeedPrefix = "OrderSeeder:v5:";
    private const int ScenarioOffset = 3000;

    // Tạo đủ tình huống lịch sử cho member_an, không ghi đè đơn hoặc số dư đã có.
    public static async Task SeedAsync(ApplicationDbContext db, IPasswordHasher passwordHasher)
    {
        await using var tx = await db.BeginWorkflowTransactionAsync();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == "member_an");
        if (user == null)
        {
            user = new User { Username = "member_an", Email = "member_an@ancientbook.com", FullName = "Nguyễn Văn An",
                PhoneNumber = "0903000001", Role = UserRole.Member, IsActive = true,
                PasswordHash = passwordHasher.HashPassword("Password@123"), CreatedBy = "OrderSeeder" };
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }
        if (user.Role != UserRole.Member) throw new InvalidOperationException("member_an phải là tài khoản Member.");
        await db.LockUserAsync(user.Id);
        var books = await db.Books.AsNoTracking().Where(b => b.Status == BookStatus.Selling && b.IsPhysicalAvailable && b.StockCount > 0)
            .OrderBy(b => b.Id).ToListAsync();
        if (books.Count < 3) { await tx.CommitAsync(); return; }
        var ebookBooks = await db.Books.AsNoTracking().Where(b => b.Status == BookStatus.Selling && b.IsEBookAvailable)
            .OrderBy(b => b.Id).ToListAsync();
        var editionFormats = await db.EbookEditions.AsNoTracking()
            .Where(e => e.Status == EditionPublishStatus.Published)
            .GroupBy(e => e.BookId)
            .ToDictionaryAsync(g => g.Key, g => g.OrderBy(e => e.Id).First().Format);
        var pdfEbookBooks = ebookBooks.Where(b => editionFormats.TryGetValue(b.Id, out var f) && f == EbookFormat.Pdf).ToList();
        var epubEbookBooks = ebookBooks.Where(b => editionFormats.TryGetValue(b.Id, out var f) && f == EbookFormat.Epub).ToList();
        var shippers = await db.Shippers.AsNoTracking().Where(s => s.Status == "Active")
            .OrderBy(s => s.Id).ToListAsync();
        var scenarios = new (int Code, string Format, int ItemCount, bool Old, bool Reviewed)[]
        {
            (0, "physical", 1, false, false),
            (1, "physical", 1, false, false),
            (2, "mixed", 2, false, false),
            (3, "ebook-pdf", 1, false, false),
            (23, "ebook-epub", 1, false, false),
            (4, "physical", 1, false, false),
            (6, "physical", 1, false, false),
            (9, "physical", 1, false, false),
            (10, "physical", 1, false, false),
            (11, "physical", 1, false, false),
            (12, "physical", 1, false, true),
            (13, "mixed", 2, true, true),
            (14, "online-rental", 1, false, false),
            (15, "online-rental", 1, true, false)
        };
        var expectedKeys = scenarios.Select(s => SeedPrefix + (ScenarioOffset + s.Code)).ToArray();
        var seeded = await db.Orders.Where(o => o.UserId == user.Id && o.CreatedBy != null && o.CreatedBy.StartsWith("OrderSeeder:v")).ToListAsync();
        var stale = seeded.Where(o => !expectedKeys.Contains(o.CreatedBy)).ToList();
        if (stale.Count > 0)
        {
            var ids = stale.Select(o => o.Id).ToArray();
            var reviews = await db.BookReviews.Where(r => r.OrderId.HasValue && ids.Contains(r.OrderId.Value)).ToListAsync();
            var points = await db.FPoints.Where(p => p.OrderId.HasValue && ids.Contains(p.OrderId.Value)).ToListAsync();
            var refunds = await db.Refunds.Where(r => ids.Contains(r.OrderId)).ToListAsync();
            if (reviews.Any(r => r.CreatedBy != "OrderSeeder") || points.Any(p => p.CreatedBy != "OrderSeeder") || refunds.Any(r => r.CreatedBy != "OrderSeeder"))
                throw new InvalidOperationException("Đơn seed cũ đã có giao dịch thực tế, cần kiểm tra trước khi thay bộ dữ liệu.");
            // Chỉ thay bộ đơn do OrderSeeder tạo cho member_an, giữ nguyên các đơn khác.
            var staleEarned = points.Where(p => p.Status == PointStatus.Available && p.PointUsed < 0).Sum(p => -p.PointUsed);
            if (staleEarned > 0) user.FPoints = Math.Max(0, user.FPoints - staleEarned);
            db.BookReviews.RemoveRange(reviews);
            db.FPoints.RemoveRange(points);
            db.Refunds.RemoveRange(refunds);
            await db.SaveChangesAsync();
            db.Orders.RemoveRange(stale);
            await db.SaveChangesAsync();
        }
        var existing = seeded.Except(stale).Select(o => o.CreatedBy!).ToList();
        var now = TimeZoneHelper.GetVietnamTime();
        var returnSetting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.SettingKey == "MAX_RETURN_DAYS");
        var returnDays = int.TryParse(returnSetting?.SettingValue, out var days) && days > 0 ? days : 3;
        var activeTiers = await db.MembershipTiers.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.DisplayOrder).ToListAsync();
        var currentTier = activeTiers.FirstOrDefault(t => t.Id == user.MembershipTierId) ?? activeTiers.FirstOrDefault();
        var tierSuffix = currentTier?.TierName switch { "Đồng" => "BRONZE", "Bạc" => "SILVER", "Vàng" => "GOLD", _ => null };
        var rateSetting = tierSuffix == null ? null : await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.SettingKey == $"POINT_RATE_{tierSuffix}");
        var pointRate = rateSetting != null && int.TryParse(rateSetting.SettingValue, out var parsedRate) && parsedRate >= 0 ? parsedRate : (currentTier?.PointRate ?? 5);
        // Tạo đơn từ cũ đến mới để mã tự tăng đồng bộ với ngày đặt.
        var ordered = scenarios.OrderByDescending(s => s.Old).ThenBy(s => s.Code * 17 % 31).ThenBy(s => s.Code).ToArray();
        for (var index = 0; index < ordered.Length; index++)
        {
            var sample = ordered[index];
            var key = SeedPrefix + (ScenarioOffset + sample.Code);
            if (existing.Contains(key)) continue;
            var scenario = sample.Code % 20;
            var book = books[index % books.Count];
            var mixed = sample.Format == "mixed";
            var isFixedPdfEbook = sample.Format == "ebook-pdf";
            var isFixedEpubEbook = sample.Format == "ebook-epub";
            var isFixedRental = sample.Format == "online-rental";
            var online = sample.Format == "online" || isFixedPdfEbook || isFixedEpubEbook || isFixedRental;
            var state = scenario switch
            {
                0 or 2 => OrderStatus.Pending,
                3 => OrderStatus.Completed,
                1 => OrderStatus.Confirmed,
                4 or 5 => OrderStatus.Prepared,
                6 or 7 => OrderStatus.Shipping,
                9 or 16 => OrderStatus.Failed,
                10 => OrderStatus.ReturnRequested,
                11 => OrderStatus.ReturnApproved,
                12 => OrderStatus.Returned,
                _ => OrderStatus.Completed
            };
            var orderDate = sample.Old ? now.AddDays(-Math.Max(returnDays + 7, 40)).AddHours(index)
                : now.AddHours(-60).AddMinutes(index * 90);
            var completed = online ? orderDate.AddMinutes(5) : orderDate.AddHours(6);
            var hasReturn = scenario is 10 or 11 or 12 or 18 or 19;
            var isOnlinePayment = online || mixed || index % 2 == 0;
            var paymentMethod = isOnlinePayment ? "MoMo" : "COD";
            var hasPaidDigital = online || mixed;
            var isPaid = isOnlinePayment
                ? state switch
                {
                    OrderStatus.Pending => false,
                    OrderStatus.Failed => false,
                    OrderStatus.Returned => hasPaidDigital,
                    _ => true
                }
                : state is OrderStatus.Completed or OrderStatus.ReturnRequested or OrderStatus.ReturnApproved;
            int? assignedShipperId = null;
            if (!online && shippers.Count > 0)
            {
                var candidateShipperId = shippers[index % shippers.Count].Id;
                assignedShipperId = state switch
                {
                    OrderStatus.Shipping => candidateShipperId,
                    OrderStatus.Prepared => index % 2 == 0 ? candidateShipperId : null,
                    OrderStatus.Completed => candidateShipperId,
                    OrderStatus.Failed when scenario == 16 => candidateShipperId,
                    OrderStatus.Returned => candidateShipperId,
                    _ => null // Pending, Confirmed, cancelled Failed, ReturnRequested, ReturnApproved để trống Shipper
                };
            }
            var order = new Order
            {
                UserId = user.Id, Status = state, IsPaid = isPaid,
                PaymentMethod = paymentMethod,
                ShipperId = assignedShipperId,
                ShippingAddress = online ? string.Empty : "28 Nguyễn Văn Cừ, Phường Chợ Quán, TP. Hồ Chí Minh",
                OrderDate = orderDate, CreatedAt = orderDate,
                UpdatedAt = state == OrderStatus.Pending ? orderDate : completed, CreatedBy = key
            };
            // Phân bố đơn sách vật lý, mua E-Book và gói thuê tuần, tháng, năm.
            var hasEBookItem = false;
            var hasRentalItem = false;
            for (var itemIndex = 0; itemIndex < sample.ItemCount; itemIndex++)
            {
                var digital = online || mixed && itemIndex > 0;
                var useEBook = isFixedPdfEbook || isFixedEpubEbook
                    || (!isFixedRental && digital && ebookBooks.Count > 0 && (itemIndex % 2 == 1 || (online && sample.ItemCount == 1 && index % 2 == 0)));
                var itemBook = isFixedPdfEbook && pdfEbookBooks.Count > 0
                    ? pdfEbookBooks[index % pdfEbookBooks.Count]
                    : isFixedEpubEbook && epubEbookBooks.Count > 0
                        ? epubEbookBooks[index % epubEbookBooks.Count]
                        : useEBook && ebookBooks.Count > 0
                            ? ebookBooks[(index + itemIndex) % ebookBooks.Count]
                            : books[(index + itemIndex) % books.Count];
                var purchaseType = !digital
                    ? PurchaseType.Physical
                    : useEBook ? PurchaseType.EBook : PurchaseType.Rental;
                if (purchaseType == PurchaseType.EBook) hasEBookItem = true;
                if (purchaseType == PurchaseType.Rental) hasRentalItem = true;
                var duration = (RentalDurationType)((index + itemIndex) % 3 + 1);
                var rentalEnd = duration switch
                {
                    RentalDurationType.Weekly => completed.AddDays(7),
                    RentalDurationType.Monthly => completed.AddMonths(1),
                    _ => completed.AddYears(1)
                };
                var digitalActivated = isPaid && state is OrderStatus.Confirmed or OrderStatus.Prepared or OrderStatus.Shipping or OrderStatus.Completed or OrderStatus.ReturnRequested or OrderStatus.ReturnApproved or OrderStatus.Returned;
                order.OrderItems.Add(new OrderItem
                {
                    BookId = itemBook.Id, Quantity = digital ? 1 : (index + itemIndex) % 2 + 1,
                    PurchaseType = purchaseType,
                    UnitPrice = purchaseType switch
                    {
                        PurchaseType.Physical => itemBook.PhysicalPrice,
                        PurchaseType.EBook => itemBook.EBookPrice,
                        _ => duration switch
                        {
                            RentalDurationType.Weekly => itemBook.WeeklyRentalPrice,
                            RentalDurationType.Monthly => itemBook.MonthlyRentalPrice,
                            _ => itemBook.YearlyRentalPrice
                        }
                    },
                    RentalDuration = purchaseType == PurchaseType.Rental ? duration : null,
                    RentalStartDate = purchaseType == PurchaseType.Rental && digitalActivated ? completed : null,
                    RentalEndDate = purchaseType == PurchaseType.Rental && digitalActivated ? rentalEnd : null
                });
            }
            order.SubTotal = order.OrderItems.Sum(i => i.Quantity * i.UnitPrice);
            order.FinalAmount = order.SubTotal;
            if (paymentMethod == "COD" && state is OrderStatus.Completed or OrderStatus.ReturnRequested or OrderStatus.ReturnApproved or OrderStatus.Returned)
            {
                order.CodCollectedAmount = order.FinalAmount;
                order.CodCollectedAt = completed;
                order.CodCollectedByShipperId = assignedShipperId ?? (shippers.Count > 0 ? shippers[index % shippers.Count].Id : null);
                order.CodSettlementStatus = state == OrderStatus.Returned ? "RefundRequired" : "Settled";
            }
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            void History(OrderStatus from, OrderStatus to, DateTime at, string? note = null) => db.OrderStatusHistories.Add(new OrderStatusHistory
            { OrderId = order.Id, FromStatus = from, ToStatus = to, ChangedAt = at, Note = note, ChangedBy = "OrderSeeder", CreatedBy = "OrderSeeder", CreatedAt = at });
            History(OrderStatus.Pending, OrderStatus.Pending, orderDate, isOnlinePayment ? "Thanh toán MoMo" : "Thanh toán COD");
            if (state != OrderStatus.Pending && !online && scenario != 9) History(OrderStatus.Pending, OrderStatus.Confirmed, orderDate.AddHours(1));
            if (state is OrderStatus.Prepared or OrderStatus.Shipping || (!online && state != OrderStatus.Pending && state != OrderStatus.Confirmed && scenario != 9))
                History(OrderStatus.Confirmed, OrderStatus.Prepared, orderDate.AddHours(2));
            if (state == OrderStatus.Shipping || (!online && (state == OrderStatus.Completed || hasReturn || scenario == 16)))
                History(OrderStatus.Prepared, OrderStatus.Shipping, orderDate.AddHours(3));
            if (state == OrderStatus.Completed || hasReturn) History(online ? OrderStatus.Pending : OrderStatus.Shipping, OrderStatus.Completed, completed);
            if (state == OrderStatus.Failed) History(scenario == 9 ? OrderStatus.Pending : OrderStatus.Shipping, OrderStatus.Failed,
                completed, online ? "Thanh toán MoMo không thành công." : scenario == 9 ? "Khách hủy đơn hàng" : "Không liên lạc được với khách hàng để giao sách.");
            if (hasReturn)
            {
                db.Refunds.Add(new Refund { OrderId = order.Id, Reason = "Sách bị hư hỏng", Description = "Bìa sách bị gập, góc sách bị rách khi mở kiện hàng.",
                    ShippingMethod = "pickup", BankAccount = "Nguyễn Văn An - tài khoản nhận hoàn tiền", ImageUrls = new List<string> { book.CoverImg },
                    CreatedBy = "OrderSeeder", CreatedAt = completed.AddHours(2) });
                History(OrderStatus.Completed, OrderStatus.ReturnRequested, completed.AddHours(2), "Khách gửi yêu cầu hoàn hàng.");
                if (scenario != 10 && scenario != 18) History(OrderStatus.ReturnRequested, OrderStatus.ReturnApproved, completed.AddHours(3), "Đã xác minh sách hư hỏng, đồng ý thu hồi.");
                if (scenario == 12) History(OrderStatus.ReturnApproved, OrderStatus.Returned, completed.AddHours(5), "Đã nhận lại sách và hoàn tiền.");
                if (scenario == 18) History(OrderStatus.ReturnRequested, OrderStatus.Completed, completed.AddHours(4), "Hình ảnh chưa chứng minh sách bị hư hỏng khi giao.");
                if (scenario == 19) History(OrderStatus.ReturnApproved, OrderStatus.Completed, completed.AddHours(6), "Shipper không liên hệ được để nhận lại sách sau các lần hẹn.");
            }
            if (sample.Reviewed)
                db.BookReviews.Add(new BookReview { BookId = book.Id, UserId = user.Id, OrderId = order.Id, Rating = scenario == 10 ? 2 : 4,
                    Content = scenario == 10 ? "Bìa sách bị gập, cần đóng gói cẩn thận hơn." : "Nội dung sách hay, trình bày rõ ràng và dễ đọc.",
                    Status = scenario == 12 ? ReviewStatus.Hidden : ReviewStatus.Approved,
                    IsVerifiedPurchase = true, VerifiedPurchaseType = online ? (hasEBookItem && !hasRentalItem ? PurchaseType.EBook : PurchaseType.Rental) : PurchaseType.Physical,
                    IsPointsAwarded = false, CreatedBy = "OrderSeeder", CreatedAt = completed.AddHours(1) });
            // Chỉ tạo bản ghi tích điểm cho đơn đã hoàn thành hoặc hoàn trả; đơn chưa hoàn thành để hệ thống tự cộng sau.
            if (state == OrderStatus.Completed && order.IsPaid
                || state is OrderStatus.ReturnRequested or OrderStatus.ReturnApproved or OrderStatus.Returned)
            {
                var earnedPoints = checked((int)decimal.Floor(order.FinalAmount * pointRate / 100m / 100m));
                if (earnedPoints > 0)
                {
                    var isReturnFlow = state is OrderStatus.ReturnRequested or OrderStatus.ReturnApproved or OrderStatus.Returned;
                    var hasPhysical = !online;
                    var availableAt = hasPhysical ? completed.AddDays(returnDays) : completed;
                    var isPending = !isReturnFlow && hasPhysical && availableAt > now;
                    if (!isReturnFlow && hasPhysical && !isPending) order.ReceiptConfirmedAt = availableAt;
                    if (!isReturnFlow && !isPending) user.FPoints = checked(user.FPoints + earnedPoints);
                    db.FPoints.Add(new FPoints
                    {
                        UserId = user.Id, OrderId = order.Id, PointUsed = -earnedPoints,
                        SourceKey = $"Order:{order.Id}:Earn", Description = $"Tích điểm đơn #{order.Id}",
                        Status = isReturnFlow ? PointStatus.Cancelled : isPending ? PointStatus.Pending : PointStatus.Available,
                        AvailableAt = availableAt, CreatedBy = "OrderSeeder", CreatedAt = completed
                    });
                }
            }
            await db.SaveChangesAsync();
        }
        await SeedMemberBinhAllEbooksAsync(db, now);
        await tx.CommitAsync();
    }

    private static async Task SeedMemberBinhAllEbooksAsync(ApplicationDbContext db, DateTime now)
    {
        var binh = await db.Users.FirstOrDefaultAsync(u => u.Username == "member_binh");
        if (binh == null) return;

        var publishedEbookBookIds = await db.EbookEditions.AsNoTracking()
            .Where(e => e.Status == EditionPublishStatus.Published)
            .Select(e => e.BookId)
            .Distinct()
            .ToListAsync();
        if (publishedEbookBookIds.Count == 0) return;

        var ownedBookIds = await db.OrderItems.AsNoTracking()
            .Where(i => i.Order != null && i.Order.UserId == binh.Id && i.Order.IsPaid
                && i.Order.Status == OrderStatus.Completed && i.PurchaseType == PurchaseType.EBook)
            .Select(i => i.BookId)
            .Distinct()
            .ToListAsync();

        var missingBookIds = publishedEbookBookIds.Except(ownedBookIds).ToList();
        if (missingBookIds.Count == 0) return;

        var missingBooks = await db.Books.AsNoTracking()
            .Where(b => missingBookIds.Contains(b.Id))
            .OrderBy(b => b.Id)
            .ToListAsync();
        if (missingBooks.Count == 0) return;

        var orderDate = now.AddHours(-12);
        var order = new Order
        {
            UserId = binh.Id,
            Status = OrderStatus.Completed,
            IsPaid = true,
            PaymentMethod = "MoMo",
            ShippingAddress = string.Empty,
            OrderDate = orderDate,
            CreatedAt = orderDate,
            UpdatedAt = orderDate.AddMinutes(5),
            CreatedBy = "OrderSeeder:member_binh:all-ebooks"
        };

        foreach (var book in missingBooks)
        {
            order.OrderItems.Add(new OrderItem
            {
                BookId = book.Id,
                Quantity = 1,
                PurchaseType = PurchaseType.EBook,
                UnitPrice = book.EBookPrice > 0 ? book.EBookPrice : 50000m
            });
        }

        order.SubTotal = order.OrderItems.Sum(i => i.Quantity * i.UnitPrice);
        order.FinalAmount = order.SubTotal;
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = OrderStatus.Pending,
            ToStatus = OrderStatus.Completed,
            ChangedAt = orderDate.AddMinutes(5),
            Note = "Thanh toán MoMo - Cấp toàn bộ E-Book cho member_binh",
            ChangedBy = "OrderSeeder",
            CreatedBy = "OrderSeeder",
            CreatedAt = orderDate.AddMinutes(5)
        });
        await db.SaveChangesAsync();
    }
}
