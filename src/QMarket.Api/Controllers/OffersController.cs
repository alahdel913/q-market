using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Hubs;
using QMarket.Api.Models;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OffersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly IWebHostEnvironment _env;

    public OffersController(AppDbContext db, IHubContext<NotificationHub> hub, IWebHostEnvironment env)
    {
        _db = db;
        _hub = hub;
        _env = env;
    }

    // GET: api/offers — العروض السارية (عام للموقع والتطبيق)
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<List<OfferDto>>> GetOffers([FromQuery] bool all = false)
    {
        var today = DateTime.UtcNow.Date;
        var query = _db.Offers.Include(o => o.Product).AsQueryable();
        if (!all)
            query = query.Where(o => o.IsActive && o.StartDate <= today && o.EndDate >= today);
        return await query.OrderByDescending(o => o.CreatedAt)
            .Select(o => new OfferDto(o.Id, o.ProductId, o.Product.Name, o.OldPrice, o.NewPrice,
                o.StartDate, o.EndDate, o.ImagePath, o.IsActive))
            .ToListAsync();
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Cashier")]
    public async Task<ActionResult<OfferDto>> CreateOffer(OfferRequest req)
    {
        var product = await _db.Products.FindAsync(req.ProductId);
        if (product is null) return BadRequest(new ApiError("المنتج غير موجود"));
        if (req.NewPrice >= req.OldPrice) return BadRequest(new ApiError("سعر العرض يجب أن يكون أقل من السعر الأصلي"));
        if (req.EndDate < req.StartDate) return BadRequest(new ApiError("تاريخ النهاية قبل البداية"));

        var offer = new Offer
        {
            ProductId = req.ProductId, OldPrice = req.OldPrice, NewPrice = req.NewPrice,
            StartDate = req.StartDate, EndDate = req.EndDate, ImagePath = req.ImagePath,
            IsActive = req.IsActive, CreatedAt = DateTime.UtcNow
        };
        _db.Offers.Add(offer);
        await _db.SaveChangesAsync();
        var dto = new OfferDto(offer.Id, offer.ProductId, product.Name, offer.OldPrice, offer.NewPrice,
            offer.StartDate, offer.EndDate, offer.ImagePath, offer.IsActive);
        await _hub.Clients.All.SendAsync("OfferChanged", dto);

        // إشعار تلقائي لكل الزبائن في التطبيق والموقع (للعرض الفعّال فقط)
        if (!offer.IsActive) return dto;
        var cur = (await _db.Settings.FirstAsync()).CurrencyLabel;
        var notification = new Notification
        {
            Title = "عرض جديد في كيو ماركت",
            Body = $"عرض جديد في كيو ماركت: {product.Name} بـ {offer.NewPrice:0.##} {cur} بدل {offer.OldPrice:0.##} {cur}",
            TargetRole = "Customer",
            CreatedAt = DateTime.UtcNow
        };
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync();
        await _hub.Clients.Group("role-Customer").SendAsync("NotificationReceived",
            new NotificationDto(notification.Id, notification.Title, notification.Body, notification.CreatedAt, false));

        return dto;
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Cashier")]
    public async Task<ActionResult<OfferDto>> UpdateOffer(int id, OfferRequest req)
    {
        var offer = await _db.Offers.Include(o => o.Product).FirstOrDefaultAsync(o => o.Id == id);
        if (offer is null) return NotFound(new ApiError("العرض غير موجود"));
        if (req.NewPrice >= req.OldPrice) return BadRequest(new ApiError("سعر العرض يجب أن يكون أقل من السعر الأصلي"));

        offer.ProductId = req.ProductId; offer.OldPrice = req.OldPrice; offer.NewPrice = req.NewPrice;
        offer.StartDate = req.StartDate; offer.EndDate = req.EndDate;
        offer.ImagePath = req.ImagePath; offer.IsActive = req.IsActive;
        await _db.SaveChangesAsync();
        var dto = new OfferDto(offer.Id, offer.ProductId, offer.Product.Name, offer.OldPrice, offer.NewPrice,
            offer.StartDate, offer.EndDate, offer.ImagePath, offer.IsActive);
        await _hub.Clients.All.SendAsync("OfferChanged", dto);
        return dto;
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Cashier")]
    public async Task<IActionResult> DeleteOffer(int id)
    {
        var offer = await _db.Offers.FindAsync(id);
        if (offer is null) return NotFound(new ApiError("العرض غير موجود"));
        _db.Offers.Remove(offer);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("OfferChanged", new { id, deleted = true });
        return NoContent();
    }

    // POST: api/offers/{id}/image — صورة العرض
    [HttpPost("{id:int}/image")]
    [Authorize(Roles = "Admin,Cashier")]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> UploadOfferImage(int id, IFormFile file)
    {
        var offer = await _db.Offers.FindAsync(id);
        if (offer is null) return NotFound(new ApiError("العرض غير موجود"));
        if (file is null || file.Length == 0) return BadRequest(new ApiError("الملف فارغ"));

        var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowed.Contains(ext)) return BadRequest(new ApiError("صيغة الصورة غير مدعومة"));

        var dir = Path.Combine(_env.WebRootPath, "uploads", "offers");
        Directory.CreateDirectory(dir);
        var fileName = $"o{id}-{Guid.NewGuid():N}{ext}";
        await using (var stream = System.IO.File.Create(Path.Combine(dir, fileName)))
            await file.CopyToAsync(stream);

        offer.ImagePath = $"/uploads/offers/{fileName}";
        await _db.SaveChangesAsync();
        return Ok(new { path = offer.ImagePath });
    }
}
