using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;
using QMarket.Api.Security;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly QMarket.Api.Services.UserAccessService _access;

    public ProductsController(AppDbContext db, IWebHostEnvironment env, QMarket.Api.Services.UserAccessService access)
    {
        _db = db;
        _env = env;
        _access = access;
    }

    // سعر الشراء والتكاليف تظهر فقط لمن يملك صلاحية prices.purchase
    private async Task<bool> CanViewPurchasePrice()
    {
        var idClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idClaim, out var uid)) return false;
        var a = await _access.GetAsync(uid);
        return a.Role == "Admin" || a.Permissions.Contains(QMarket.Api.Services.Permissions.PricesPurchase);
    }

    // ---------- مسارات الإدارة (تشمل سعر الشراء - سطح المكتب فقط) ----------

    [HttpGet]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ProductsView)]
    public async Task<ActionResult<List<AdminProductDto>>> GetAll([FromQuery] string? q)
    {
        var query = _db.Products.Include(p => p.Category).Include(p => p.Images).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(p => p.Name.Contains(q) || p.Barcode.Contains(q));
        var products = await query.OrderBy(p => p.Name).ToListAsync();
        var hideCost = !await CanViewPurchasePrice();
        return products.Select(p => ToAdminDto(p, hideCost)).ToList();
    }

    [HttpGet("barcode/{code}")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ProductsView)]
    public async Task<ActionResult<AdminProductDto>> GetByBarcode(string code)
    {
        var p = await _db.Products.Include(x => x.Category).Include(x => x.Images)
            .FirstOrDefaultAsync(x => x.Barcode == code && x.IsActive);
        if (p is null) return NotFound(new ApiError("المنتج غير موجود"));
        return ToAdminDto(p, !await CanViewPurchasePrice());
    }

    [HttpGet("search")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ProductsView)]
    public async Task<ActionResult<List<AdminProductDto>>> Search([FromQuery] string q)
    {
        var products = await _db.Products.Include(p => p.Category).Include(p => p.Images)
            .Where(p => p.IsActive && (p.Name.Contains(q) || p.Barcode.Contains(q)))
            .OrderBy(p => p.Name).Take(50).ToListAsync();
        var hideCost = !await CanViewPurchasePrice();
        return products.Select(p => ToAdminDto(p, hideCost)).ToList();
    }

    // ---------- مسارات الزبون/الموقع/التطبيق: بدون سعر الشراء إطلاقاً ----------

    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<ActionResult<List<PublicProductDto>>> GetPublic([FromQuery] string? q, [FromQuery] int? categoryId)
    {
        var today = DateTime.UtcNow.Date;
        var query = _db.Products.Include(p => p.Category).Include(p => p.Images)
            .Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(p => p.Name.Contains(q) || p.Barcode.Contains(q));
        if (categoryId.HasValue) query = query.Where(p => p.CategoryId == categoryId.Value);

        var products = await query.OrderBy(p => p.Name).ToListAsync();
        var offers = await _db.Offers
            .Where(o => o.IsActive && o.StartDate <= today && o.EndDate >= today)
            .ToListAsync();
        var ratings = await _db.Ratings.GroupBy(r => r.ProductId)
            .Select(g => new { g.Key, Avg = g.Average(r => r.Stars) }).ToListAsync();

        return products.Select(p =>
        {
            var offer = offers.FirstOrDefault(o => o.ProductId == p.Id);
            var avg = ratings.FirstOrDefault(r => r.Key == p.Id)?.Avg;
            return new PublicProductDto(p.Id, p.Name, p.Barcode, p.Category?.Name,
                p.SalePrice, offer?.NewPrice, p.Quantity > 0, MainImageUrl(p), avg);
        }).ToList();
    }

    // ---------- إضافة/تعديل/حذف ----------

    [HttpPost]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ProductsManage)]
    public async Task<ActionResult<AdminProductDto>> Create(ProductRequest req)
    {
        if (await _db.Products.AnyAsync(p => p.Barcode == req.Barcode))
            return Conflict(new ApiError("الباركود مسجل لمنتج آخر"));
        if (req.CategoryId.HasValue && !await _db.Categories.AnyAsync(c => c.Id == req.CategoryId))
            return BadRequest(new ApiError("الفئة غير موجودة"));

        var p = new Product
        {
            Name = req.Name.Trim(),
            Barcode = req.Barcode.Trim(),
            CategoryId = req.CategoryId,
            PurchasePrice = req.PurchasePrice,
            SalePrice = req.SalePrice,
            Quantity = req.Quantity,
            ExpiryDate = req.ExpiryDate,
            IsActive = req.IsActive,
            CreatedAt = DateTime.UtcNow
        };
        _db.Products.Add(p);
        await _db.SaveChangesAsync();
        await _db.Entry(p).Reference(x => x.Category).LoadAsync();
        return ToAdminDto(p);
    }

    [HttpPut("{id:int}")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ProductsManage)]
    public async Task<ActionResult<AdminProductDto>> Update(int id, ProductRequest req)
    {
        var p = await _db.Products.Include(x => x.Category).Include(x => x.Images).FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound(new ApiError("المنتج غير موجود"));
        if (await _db.Products.AnyAsync(x => x.Barcode == req.Barcode && x.Id != id))
            return Conflict(new ApiError("الباركود مسجل لمنتج آخر"));

        p.Name = req.Name.Trim();
        p.Barcode = req.Barcode.Trim();
        p.CategoryId = req.CategoryId;
        if (await CanViewPurchasePrice())
            p.PurchasePrice = req.PurchasePrice;
        p.SalePrice = req.SalePrice;
        p.Quantity = req.Quantity;
        p.ExpiryDate = req.ExpiryDate;
        p.IsActive = req.IsActive;
        p.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ToAdminDto(p);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.Products.FindAsync(id);
        if (p is null) return NotFound(new ApiError("المنتج غير موجود"));
        p.IsActive = false;
        p.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- صور المنتجات ----------

    [HttpPost("{id:int}/image")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ProductsManage)]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> UploadProductImage(int id, IFormFile file)
    {
        var p = await _db.Products.FindAsync(id);
        if (p is null) return NotFound(new ApiError("المنتج غير موجود"));
        if (file is null || file.Length == 0) return BadRequest(new ApiError("الملف فارغ"));

        var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowed.Contains(ext)) return BadRequest(new ApiError("صيغة الصورة غير مدعومة"));

        var dir = Path.Combine(_env.WebRootPath, "uploads", "products");
        Directory.CreateDirectory(dir);
        var fileName = $"p{id}-{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(dir, fileName);
        await using (var stream = System.IO.File.Create(fullPath))
            await file.CopyToAsync(stream);

        var relative = $"/uploads/products/{fileName}";
        var hasMain = await _db.ProductImages.AnyAsync(i => i.ProductId == id && i.IsMain);
        _db.ProductImages.Add(new ProductImage
        {
            ProductId = id,
            ImagePath = relative,
            IsMain = !hasMain,
            UploadedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { path = relative });
    }

    [HttpGet("{id:int}/image")]
    [AllowAnonymous]
    public async Task<IActionResult> GetProductImage(int id)
    {
        var img = await _db.ProductImages
            .Where(i => i.ProductId == id)
            .OrderByDescending(i => i.IsMain)
            .ThenByDescending(i => i.UploadedAt)
            .FirstOrDefaultAsync();
        if (img is null) return NotFound(new ApiError("لا توجد صورة للمنتج"));

        var fullPath = Path.Combine(_env.WebRootPath, img.ImagePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(fullPath)) return NotFound(new ApiError("ملف الصورة غير موجود"));
        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        var mime = ext switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
        return PhysicalFile(fullPath, mime);
    }

    private static AdminProductDto ToAdminDto(Product p, bool hideCost = false) =>
        new(p.Id, p.Name, p.Barcode, p.CategoryId, p.Category?.Name,
            hideCost ? 0m : p.PurchasePrice, p.SalePrice, p.Quantity, p.ExpiryDate, p.IsActive, MainImageUrl(p));

    private static string? MainImageUrl(Product p) =>
        p.Images.OrderByDescending(i => i.IsMain).ThenByDescending(i => i.UploadedAt)
            .Select(i => i.ImagePath).FirstOrDefault();
}
