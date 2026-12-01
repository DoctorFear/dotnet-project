using System.Collections.Generic;
using AncientBook.Domain.Enums;

namespace AncientBook.Application.DTOs
{
    public class CheckoutItemDto
    {
        public int BookId { get; set; }
        public int Quantity { get; set; }
        public PurchaseType PurchaseType { get; set; }
        public RentalDurationType? RentalDuration { get; set; }
    }

    public class CreateCheckoutRequest
    {
        public int UserId { get; set; }
        public int? PointsUsed { get; set; } = null;
        public string ShippingAddress { get; set; } = string.Empty;
        public string? PaymentMethod { get; set; }
        public List<CheckoutItemDto> Items { get; set; } = new();
    }

    public class CreateCheckoutResponse
    {
        public int OrderId { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public decimal SubTotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalAmount { get; set; }
        public System.DateTime OrderDate { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}