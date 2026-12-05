using System;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using AncientBook.Infrastructure.Repositories;

namespace AncientBook.Application.Services
{
    public class CartService : ICartService
    {
        private readonly ICartRepository _cartRepository;
        private readonly IBookRepository _bookRepository;
        private readonly ILibraryService _libraryService;

        public CartService(ICartRepository cartRepository, IBookRepository bookRepository, ILibraryService libraryService)
        {
            _cartRepository = cartRepository;
            _bookRepository = bookRepository;
            _libraryService = libraryService;
        }

        private async Task EnsureNotOwnedPermanentEbookAsync(int userId, int bookId, string bookTitle)
        {
            var access = await _libraryService.CheckBookAccessAsync(userId, bookId);
            if (access.HasAccess && string.Equals(access.AccessType, "owned", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Bạn đã sở hữu vĩnh viễn E-Book của sách '{bookTitle}' trong tủ sách, không thể mua hoặc thuê thêm.");
            }
        }

        public async Task AddItemToCartAsync(AddToCartRequest request)
        {
            var book = await _bookRepository.GetByIdAsync(request.BookId);
            if (book == null)
            {
                throw new KeyNotFoundException($"Không tìm thấy sách với ID: {request.BookId}");
            }

            if (request.PurchaseType == PurchaseType.Physical)
            {
                if (!book.IsPhysicalAvailable)
                {
                    throw new InvalidOperationException($"Sách '{book.Title}' không hỗ trợ mua bản vật lý.");
                }
                if (request.Quantity < 1) request.Quantity = 1;
                request.RentalDuration = null;
            }
            else if (request.PurchaseType == PurchaseType.Rental)
            {
                if (!book.IsRentalAvailable)
                {
                    throw new InvalidOperationException($"Sách '{book.Title}' không hỗ trợ cho thuê online.");
                }
                await EnsureNotOwnedPermanentEbookAsync(request.UserId, request.BookId, book.Title);
                if (!request.RentalDuration.HasValue)
                {
                    throw new ArgumentException("Vui lòng chọn gói thời gian thuê (Weekly, Monthly, Yearly).");
                }
                request.Quantity = 1; 
            }
            else if (request.PurchaseType == PurchaseType.EBook)
            {
                if (!book.IsEBookAvailable)
                {
                    throw new InvalidOperationException($"Sách '{book.Title}' không hỗ trợ mua E-Book online.");
                }
                await EnsureNotOwnedPermanentEbookAsync(request.UserId, request.BookId, book.Title);
                request.Quantity = 1;
                request.RentalDuration = null;
            }

            var cart = await _cartRepository.GetByUserIdAsync(request.UserId);
            if (cart == null)
            {
                cart = new Cart { UserId = request.UserId };
                await _cartRepository.AddAsync(cart);
            }

            var existingItem = await _cartRepository.GetCartItemByBookAsync(cart.Id, request.BookId);

            if (existingItem != null)
            {
                if (existingItem.PurchaseType == request.PurchaseType)
                {
                    if (request.PurchaseType == PurchaseType.Physical)
                    {
                        var nextQty = existingItem.Quantity + request.Quantity;
                        if (nextQty > book.StockCount)
                        {
                            throw new InvalidOperationException($"Số lượng sách trong kho không đủ đáp ứng (Hiện còn: {book.StockCount} cuốn)!");
                        }
                        existingItem.Quantity = nextQty;
                    }
                    else if (request.PurchaseType == PurchaseType.Rental)
                    {
                        existingItem.RentalDuration = request.RentalDuration;
                        existingItem.Quantity = 1;
                    }
                    else
                    {
                        existingItem.Quantity = 1;
                        existingItem.RentalDuration = null;
                    }
                }
                else
                {
                    if (request.PurchaseType == PurchaseType.Physical && request.Quantity > book.StockCount)
                    {
                        throw new InvalidOperationException($"Số lượng sách trong kho không đủ đáp ứng (Hiện còn: {book.StockCount} cuốn)!");
                    }
                    existingItem.PurchaseType = request.PurchaseType;
                    existingItem.Quantity = request.Quantity;
                    existingItem.RentalDuration = request.RentalDuration;
                }
                await _cartRepository.UpdateItemAsync(existingItem);
            }
            else
            {
                if (request.PurchaseType == PurchaseType.Physical && request.Quantity > book.StockCount)
                {
                    throw new InvalidOperationException($"Số lượng sách trong kho không đủ đáp ứng (Hiện còn: {book.StockCount} cuốn)!");
                }
                var newItem = new CartItem
                {
                    CartId = cart.Id,
                    BookId = request.BookId,
                    Quantity = request.Quantity,
                    PurchaseType = request.PurchaseType,
                    RentalDuration = request.RentalDuration
                };
                await _cartRepository.AddItemAsync(newItem);
            }
        }

        public async Task<CartResponseDto> GetCartAsync(int userId)
        {
            var cart = await _cartRepository.GetByUserIdAsync(userId);
            if (cart == null)
            {
                return new CartResponseDto { CartId = 0, Items = new(), TotalAmount = 0 };
            }

            var itemDtos = new List<CartItemResponseDto>();
            decimal grandTotal = 0;

            foreach (var ci in cart.CartItems)
            {
                if (ci.Book == null) continue;

                decimal unitPrice = 0;
                if (ci.PurchaseType == PurchaseType.Physical)
                {
                    unitPrice = ci.Book.PhysicalPrice; 
                }
                else if (ci.PurchaseType == PurchaseType.Rental)
                {
                    unitPrice = ci.RentalDuration switch
                    {
                        RentalDurationType.Weekly => ci.Book.WeeklyRentalPrice,   
                        RentalDurationType.Monthly => ci.Book.MonthlyRentalPrice, 
                        RentalDurationType.Yearly => ci.Book.YearlyRentalPrice,   
                        _ => 0
                    };
                }
                else if (ci.PurchaseType == PurchaseType.EBook)
                {
                    unitPrice = ci.Book.EBookPrice;
                }

                decimal itemTotal = unitPrice * ci.Quantity;
                grandTotal += itemTotal;

                bool hasPublishedEbook = ci.Book.EbookEditions != null && ci.Book.EbookEditions.Any(e => e.Status == EditionPublishStatus.Published);
                bool hasValidRentalPrice = ci.Book.WeeklyRentalPrice > 0 || ci.Book.MonthlyRentalPrice > 0 || ci.Book.YearlyRentalPrice > 0;

                itemDtos.Add(new CartItemResponseDto
                {
                    CartItemId = ci.Id,
                    BookId = ci.BookId,
                    Title = ci.Book.Title,
                    Author = ci.Book.Author,
                    CoverImg = ci.Book.CoverImg,
                    PurchaseType = ci.PurchaseType,
                    Quantity = ci.Quantity,
                    RentalDuration = ci.RentalDuration,
                    UnitPrice = unitPrice,
                    isSelected = ci.isSelected,
                    StockQuantity = ci.Book.StockCount,
                    IsPhysicalAvailable = ci.Book.IsPhysicalAvailable,
                    IsEBookAvailable = ci.Book.IsEBookAvailable && hasPublishedEbook,
                    IsRentalAvailable = ci.Book.IsRentalAvailable && hasPublishedEbook && hasValidRentalPrice
                });
            }

            return new CartResponseDto
            {
                CartId = cart.Id,
                Items = itemDtos,
                TotalAmount = grandTotal
            };
        }

        public async Task RemoveCartItemAsync(int userId, int cartItemId)
        {
            var cart = await _cartRepository.GetByUserIdAsync(userId);
            if (cart == null) throw new KeyNotFoundException("Không tìm thấy giỏ hàng của người dùng.");

            var cartItem = await _cartRepository.GetCartItemByIdAsync(cartItemId);
            if (cartItem == null || cartItem.CartId != cart.Id)
            {
                throw new KeyNotFoundException("Không tìm thấy sản phẩm trong giỏ hàng.");
            }

            await _cartRepository.RemoveItemAsync(cartItem);
        }

        public async Task UpdateCartItemAsync(int userId, int cartItemId, UpdateCartItemRequest request)
        {
            var cart = await _cartRepository.GetByUserIdAsync(userId);
            if (cart == null) throw new KeyNotFoundException("Không tìm thấy giỏ hàng.");

            var cartItem = await _cartRepository.GetCartItemByIdAsync(cartItemId);
            if (cartItem == null || cartItem.CartId != cart.Id)
            {
                throw new KeyNotFoundException("Không tìm thấy sản phẩm cần cập nhật.");
            }

            var book = cartItem.Book ?? await _bookRepository.GetByIdAsync(cartItem.BookId);
            if (book == null) throw new KeyNotFoundException("Không tìm thấy thông tin sách.");
            bool hasPublishedEbook = book.EbookEditions != null && book.EbookEditions.Any(e => e.Status == EditionPublishStatus.Published);

            if (request.PurchaseType == PurchaseType.Physical)
            {
                if (!book.IsPhysicalAvailable) throw new InvalidOperationException("Sách này không hỗ trợ mua bản vật lý."); 
                if (request.Quantity < 1) request.Quantity = 1;
                if (request.Quantity > book.StockCount)
                {
                    throw new InvalidOperationException($"Số lượng sách trong kho không đủ đáp ứng (Hiện còn: {book.StockCount} cuốn)!");
                }
            }
            else if (request.PurchaseType == PurchaseType.Rental)
            {
                if (!book.IsRentalAvailable || !hasPublishedEbook) throw new InvalidOperationException("Sách này không hỗ trợ cho thuê online."); 
                await EnsureNotOwnedPermanentEbookAsync(userId, book.Id, book.Title);
                if (!request.RentalDuration.HasValue) throw new ArgumentException("Vui lòng chọn thời gian thuê.");
                request.Quantity = 1;
            }
            else if (request.PurchaseType == PurchaseType.EBook)
            {
                if (!book.IsEBookAvailable || !hasPublishedEbook) throw new InvalidOperationException("Sách này không hỗ trợ mua E-Book online.");
                await EnsureNotOwnedPermanentEbookAsync(userId, book.Id, book.Title);
                request.Quantity = 1;
                request.RentalDuration = null;
            }

            if (cartItem.PurchaseType != request.PurchaseType)
            {
                var conflictingItem = await _cartRepository.GetCartItemAsync(cart.Id, cartItem.BookId, request.PurchaseType);
                if (conflictingItem != null && conflictingItem.Id != cartItem.Id)
                {
                    if (request.PurchaseType == PurchaseType.Physical)
                    {
                        request.Quantity = Math.Min(book.StockCount, request.Quantity + conflictingItem.Quantity);
                    }
                    await _cartRepository.RemoveItemAsync(conflictingItem);
                }
            }

            cartItem.PurchaseType = request.PurchaseType;
            cartItem.Quantity = request.Quantity;
            cartItem.RentalDuration = request.RentalDuration;
            cartItem.isSelected = request.isSelected;

            await _cartRepository.UpdateItemAsync(cartItem);
        }
    }
}