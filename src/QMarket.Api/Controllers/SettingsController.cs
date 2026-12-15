using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Hubs;

using QMarket.Api.Security;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SettingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<NotificationHub> _hub;

    public SettingsController(AppDbContext db, IHubContext<NotificationHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    // GET: api/settings — عام: لا يحتوي أسراراً (معلومات المتجر والأسعار)
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<SettingsDto>> GetSettings()
    {
        var s = await _db.Settings.FirstAsync();
        return new SettingsDto(s.Id, s.StoreName, s.StoreNameEn, s.StorePhone, s.CurrencyLabel, s.StoreAddress,
            s.LogoPath, s.WhatsAppNumber, s.DeliveryPricePerKm, s.StoreLatitude, s.StoreLongitude, s.TaxRate);
    }

    // PUT: api/settings — مدير فقط
    [HttpPut]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<SettingsDto>> UpdateSettings(UpdateSettingsRequest req)
    {
        var s = await _db.Settings.FirstAsync();
        s.StoreName = req.StoreName;
        s.StoreNameEn = req.StoreNameEn;
        s.StorePhone = req.StorePhone;
        s.StoreAddress = req.StoreAddress;
        s.LogoPath = req.LogoPath;
        s.WhatsAppNumber = req.WhatsAppNumber;
        s.DeliveryPricePerKm = req.DeliveryPricePerKm;
        s.StoreLatitude = req.StoreLatitude;
        s.StoreLongitude = req.StoreLongitude;
        s.TaxRate = req.TaxRate;
        if (!string.IsNullOrWhiteSpace(req.CurrencyLabel)) s.CurrencyLabel = req.CurrencyLabel;
        s.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var dto = new SettingsDto(s.Id, s.StoreName, s.StoreNameEn, s.StorePhone, s.CurrencyLabel, s.StoreAddress,
            s.LogoPath, s.WhatsAppNumber, s.DeliveryPricePerKm, s.StoreLatitude, s.StoreLongitude, s.TaxRate);
        await _hub.Clients.All.SendAsync("SettingsChanged", dto);
        return dto;
    }
}
