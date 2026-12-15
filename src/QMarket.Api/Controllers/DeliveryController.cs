using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;
using QMarket.Api.Security;
using QMarket.Api.Services;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DeliveryController : ControllerBase
{
    private readonly AppDbContext _db;

    public DeliveryController(AppDbContext db) => _db = db;

    // GET: api/delivery/price?lat=&lng= — حساب سعر التوصيل بالمسافة (Haversine، إحداثيات OpenStreetMap)
    [HttpGet("price")]
    [AllowAnonymous]
    public async Task<ActionResult<DeliveryPriceResponse>> CalculateDeliveryPrice([FromQuery] double lat, [FromQuery] double lng)
    {
        var settings = await _db.Settings.FirstAsync();
        if (!settings.StoreLatitude.HasValue || !settings.StoreLongitude.HasValue)
            return BadRequest(new ApiError("إحداثيات السوبر غير مضبوطة في الإعدادات"));

        var km = GeoMath.DistanceKm(settings.StoreLatitude.Value, settings.StoreLongitude.Value, lat, lng);
        var total = Math.Round((decimal)km * settings.DeliveryPricePerKm, 2);
        return new DeliveryPriceResponse(Math.Round(km, 2), settings.DeliveryPricePerKm, total);
    }

    // GET: api/delivery/track/{orderId} — تتبع مسار التوصيل
    [HttpGet("track/{orderId:long}")]
    [Authorize]
    public async Task<ActionResult<TrackDeliveryResponse>> TrackDelivery(long orderId)
    {
        var delivery = await _db.Deliveries.FirstOrDefaultAsync(d => d.OrderId == orderId);
        if (delivery is null) return NotFound(new ApiError("لا يوجد توصيل لهذا الطلب"));

        var points = await _db.DeliveryTracking
            .Where(t => t.DeliveryId == delivery.Id)
            .OrderByDescending(t => t.RecordedAt)
            .Take(50)
            .Select(t => new TrackingPointDto(t.Latitude, t.Longitude, t.RecordedAt))
            .ToListAsync();

        return new TrackDeliveryResponse(delivery.Id, delivery.OrderId, delivery.Status,
            delivery.DistanceKm, delivery.DeliveryPrice, points);
    }

    // POST: api/delivery/{id}/location — الموصل يرسل موقعه الحالي
    [HttpPost("{id:long}/location")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.DeliveryManage)]
    public async Task<IActionResult> AddLocationPoint(long id, LocationUpdateRequest req)
    {
        var delivery = await _db.Deliveries.FindAsync(id);
        if (delivery is null) return NotFound(new ApiError("التوصيل غير موجود"));

        // الموصل يحدّث موقع توصيلة مُسندة إليه فقط
        if (!User.IsInRole("Admin"))
        {
            var uidClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(uidClaim, out var uid) || delivery.DeliveryUserId != uid)
                return StatusCode(403, new ApiError("هذه التوصيلة غير مُسندة إليك"));
        }

        _db.DeliveryTracking.Add(new DeliveryTrackingPoint
        {
            DeliveryId = id,
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            RecordedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { message = "تم تحديث الموقع" });
    }
}
