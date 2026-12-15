using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;

using QMarket.Api.Security;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[RequirePermission(QMarket.Api.Services.Permissions.InventoryManage)]
public class InventoryController : ControllerBase
{
    private const decimal LowStockThreshold = 5m;
    private const int ExpiryWarningDays = 30;
    private const int StagnantDays = 30;

    private readonly AppDbContext _db;

    public InventoryController(AppDbContext db) => _db = db;

    // GET: api/inventory/low-stock — منتجات أوشكت على النفاد
    [HttpGet("low-stock")]
    public async Task<ActionResult<List<LowStockDto>>> GetLowStock()
    {
        return await _db.Products
            .Where(p => p.IsActive && p.Quantity <= LowStockThreshold)
            .OrderBy(p => p.Quantity)
            .Select(p => new LowStockDto(p.Id, p.Name, p.Barcode, p.Quantity))
            .ToListAsync();
    }

    // GET: api/inventory/expiring-soon — منتجات تنتهي صلاحيتها خلال 30 يوماً
    [HttpGet("expiring-soon")]
    public async Task<ActionResult<List<ExpiringAlertDto>>> GetExpiringSoon()
    {
        var today = DateTime.UtcNow.Date;
        var limit = today.AddDays(ExpiryWarningDays);
        var list = await _db.Products
            .Where(p => p.IsActive && p.ExpiryDate != null && p.ExpiryDate <= limit)
            .OrderBy(p => p.ExpiryDate)
            .ToListAsync();
        // مستويات التنبيه: 30 يوم (مبكر) ثم 14 يوم (قريب) ثم 7 أيام (عاجل)
        return list.Select(p =>
        {
            var days = (int)(p.ExpiryDate!.Value - today).TotalDays;
            var level = days <= 7 ? "عاجل" : days <= 14 ? "قريب" : "تنبيه مبكر";
            return new ExpiringAlertDto(p.Id, p.Name, p.Barcode, p.ExpiryDate.Value, p.Quantity, days, level);
        }).ToList();
    }

    // GET: api/inventory/stagnant — منتجات راكدة لم تُبع منذ 30 يوماً
    [HttpGet("stagnant")]
    public async Task<ActionResult<List<StagnantDto>>> GetStagnantProducts()
    {
        var cutoff = DateTime.UtcNow.AddDays(-StagnantDays);
        var lastSales = await _db.SaleDetails
            .GroupBy(d => d.ProductId)
            .Select(g => new { g.Key, LastSold = g.Max(d => d.Sale.SaleDate) })
            .ToDictionaryAsync(x => x.Key, x => x.LastSold);

        var products = await _db.Products.Where(p => p.IsActive).ToListAsync();
        return products
            .Where(p => !lastSales.TryGetValue(p.Id, out var last) || last < cutoff)
            .Select(p => new StagnantDto(p.Id, p.Name, p.Barcode, p.Quantity,
                lastSales.TryGetValue(p.Id, out var last) ? last : null, p.SalePrice))
            .OrderBy(s => s.LastSoldAt ?? DateTime.MinValue)
            .ToList();
    }
}
