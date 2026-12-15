using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QMarket.Api.Models;

[Table("Orders")]
public class Order
{
    public long Id { get; set; }
    public Guid OrderGuid { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public DateTime OrderDate { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "New";
    [MaxLength(20)] public string PaymentMethod { get; set; } = "CashOnDelivery"; // Prepaid / CashOnDelivery
    [MaxLength(20)] public string? PaymentChannel { get; set; }                  // Cash / Transfer
    public int? CollectionAccountId { get; set; }
    [MaxLength(300)] public string? ReceiptImagePath { get; set; }
    // Unpaid / PendingVerification / Verified / Rejected
    [MaxLength(25)] public string PaymentStatus { get; set; } = "Unpaid";
    public int? PaymentVerifiedByUserId { get; set; }   // من أكّد استلام الدفع فعليا
    public DateTime? PaymentVerifiedAt { get; set; }     // ومتى
    [MaxLength(300)] public string? PaymentNote { get; set; } // ملاحظة التحقق (مثلا سبب الرفض)
    [MaxLength(20)] public string FulfillmentType { get; set; } = "Delivery";
    public decimal SubTotal { get; set; }
    public decimal DeliveryPrice { get; set; }
    public decimal Total { get; set; }
    [MaxLength(300)] public string? Address { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    [MaxLength(500)] public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OrderDetail> Details { get; set; } = new();
}

[Table("OrderDetails")]
public class OrderDetail
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [MaxLength(200)] public string ProductName { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal Total { get; set; }
}

[Table("Delivery")]
public class Delivery
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int? DeliveryUserId { get; set; }
    public User? DeliveryUser { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Assigned";
    public decimal? DistanceKm { get; set; }
    public decimal DeliveryPrice { get; set; }
    public DateTime AssignedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
}

[Table("OrderRatings")]
public class OrderRating
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int OrderStars { get; set; }
    public int CourierStars { get; set; }
    [MaxLength(500)] public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

[Table("DeliveryTracking")]
public class DeliveryTrackingPoint
{
    public long Id { get; set; }
    public long DeliveryId { get; set; }
    public Delivery Delivery { get; set; } = null!;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTime RecordedAt { get; set; }
}
