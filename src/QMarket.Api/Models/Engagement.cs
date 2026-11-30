using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QMarket.Api.Models;

[Table("Offers")]
public class Offer
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal OldPrice { get; set; }
    public decimal NewPrice { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    [MaxLength(300)] public string? ImagePath { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

[Table("Favorites")]
public class Favorite
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}

[Table("Ratings")]
public class Rating
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int Stars { get; set; }
    [MaxLength(500)] public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

[Table("Notifications")]
public class Notification
{
    public long Id { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(1000)] public string Body { get; set; } = "";
    [MaxLength(50)] public string? TargetRole { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}
