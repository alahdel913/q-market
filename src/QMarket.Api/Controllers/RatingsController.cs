using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RatingsController : ControllerBase
{
    private readonly AppDbContext _db;

    public RatingsController(AppDbContext db) => _db = db;

    [HttpPost]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> AddRating(RatingRequest req)
    {
        if (req.Stars is < 1 or > 5) return BadRequest(new ApiError("التقييم من 1 إلى 5"));
        if (!await _db.Products.AnyAsync(p => p.Id == req.ProductId && p.IsActive))
            return BadRequest(new ApiError("المنتج غير موجود"));

        var customerId = GetCustomerId();
        if (customerId is null) return Unauthorized(new ApiError("حساب الزبون غير معروف"));

        _db.Ratings.Add(new Rating
        {
            CustomerId = customerId.Value, ProductId = req.ProductId,
            Stars = req.Stars, Comment = req.Comment, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { message = "شكراً لتقييمك" });
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<List<RatingDto>>> GetRatings([FromQuery] int productId)
    {
        return await _db.Ratings.Include(r => r.Customer)
            .Where(r => r.ProductId == productId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(100)
            .Select(r => new RatingDto(r.Id, r.ProductId, r.Customer.Name, r.Stars, r.Comment, r.CreatedAt))
            .ToListAsync();
    }

    private int? GetCustomerId()
    {
        var claim = User.FindFirst("CustomerId")?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }
}
