using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QMarket.Api.Models;

[Table("Purchases")]
public class Purchase
{
    public long Id { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public DateTime PurchaseDate { get; set; }
    public decimal Total { get; set; }
    [MaxLength(20)] public string PaymentMethod { get; set; } = "Cash";
    [MaxLength(500)] public string? Notes { get; set; }
    public int? CreatedByUserId { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<PurchaseDetail> Details { get; set; } = new();
}

[Table("PurchaseDetails")]
public class PurchaseDetail
{
    public long Id { get; set; }
    public long PurchaseId { get; set; }
    public Purchase Purchase { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [MaxLength(200)] public string ProductName { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal Total { get; set; }
}
