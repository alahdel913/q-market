using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QMarket.Api.Models;

[Table("Sales")]
public class Sale
{
    public long Id { get; set; }
    public Guid InvoiceGuid { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? CashierId { get; set; }
    public User? Cashier { get; set; }
    [MaxLength(150)] public string? SellerName { get; set; }
    public DateTime SaleDate { get; set; }
    public decimal SubTotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Discount { get; set; }
    public decimal DeliveryPrice { get; set; }
    public decimal Total { get; set; }
    [MaxLength(20)] public string PaymentMethod { get; set; } = "Cash";
    [MaxLength(20)] public string Source { get; set; } = "POS";
    public bool IsSynced { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public List<SaleDetail> Details { get; set; } = new();
}

[Table("SaleDetails")]
public class SaleDetail
{
    public long Id { get; set; }
    public long SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [MaxLength(200)] public string ProductName { get; set; } = "";
    public decimal PurchasePrice { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal Total { get; set; }
}

[Table("Returns")]
public class Return
{
    public long Id { get; set; }
    public long SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public DateTime ReturnDate { get; set; }
    public decimal Total { get; set; }
    [MaxLength(300)] public string? Reason { get; set; }
    public int? ProcessedByUserId { get; set; }
    public User? ProcessedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<ReturnDetail> Details { get; set; } = new();
}

[Table("ReturnDetails")]
public class ReturnDetail
{
    public long Id { get; set; }
    public long ReturnId { get; set; }
    public Return Return { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [MaxLength(200)] public string ProductName { get; set; } = "";
    public decimal PurchasePrice { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal Total { get; set; }
}
