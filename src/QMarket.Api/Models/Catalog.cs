using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QMarket.Api.Models;

[Table("Categories")]
public class Category
{
    public int Id { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public List<Product> Products { get; set; } = new();
}

[Table("Products")]
public class Product
{
    public int Id { get; set; }
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(50)] public string Barcode { get; set; } = "";
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal Quantity { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<ProductImage> Images { get; set; } = new();
}

[Table("ProductImages")]
public class ProductImage
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [MaxLength(300)] public string ImagePath { get; set; } = "";
    public bool IsMain { get; set; }
    public DateTime UploadedAt { get; set; }
}
