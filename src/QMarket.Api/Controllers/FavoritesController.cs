using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Customer")]
public class FavoritesController : ControllerBase
{
    private readonly AppDbContext _db;

    public FavoritesController(AppDbContext db) => _db = db;

    [HttpPost]
    public async Task<IActionResult> AddFavorite(FavoriteRequest req)
    {
        var customerId = GetCustomerId();
        if (customerId is null) return Unauthorized(new ApiError("حساب الزبون غير معروف"));
        if (!await _db.Products.AnyAsync(p => p.Id == req.ProductId && p.IsActive))
            return BadRequest(new ApiError("المنتج غير موجود"));
        if (await _db.Favorites.AnyAsync(f => f.CustomerId == customerId && f.ProductId == req.ProductId))
            return Ok(new { message = "المنتج في المفضلة مسبقاً" });

        _db.Favorites.Add(new Favorite { CustomerId = customerId.Value, ProductId = req.ProductId, CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        return Ok(new { message = "أضيف إلى المفضلة" });
    }

    // GET: api/favorites — مفضلة الزبون (بدون سعر الشراء)
    [HttpGet]
    public async Task<ActionResult<List<PublicProductDto>>> GetFavorites()
    {
        var customerId = GetCustomerId();
        if (customerId is null) return Unauthorized(new ApiError("حساب الزبون غير معروف"));

        return await _db.Favorites
            .Where(f => f.CustomerId == customerId)
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => new PublicProductDto(f.Product.Id, f.Product.Name, f.Product.Barcode,
                f.Product.Category != null ? f.Product.Category.Name : null,
                f.Product.SalePrice, null, f.Product.Quantity > 0, null, null))
            .ToListAsync();
    }

    [HttpDelete("{productId:int}")]
    public async Task<IActionResult> RemoveFavorite(int productId)
    {
        var customerId = GetCustomerId();
        if (customerId is null) return Unauthorized(new ApiError("حساب الزبون غير معروف"));

        var fav = await _db.Favorites.FirstOrDefaultAsync(f => f.CustomerId == customerId && f.ProductId == productId);
        if (fav is null) return NotFound(new ApiError("المنتج غير موجود في المفضلة"));
        _db.Favorites.Remove(fav);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private int? GetCustomerId()
    {
        var claim = User.FindFirst("CustomerId")?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }
}
