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
[Authorize]
[RequirePermission(QMarket.Api.Services.Permissions.PurchasesManage)]
public class PurchasesController : ControllerBase
{
    private readonly AppDbContext _db;

    public PurchasesController(AppDbContext db) => _db = db;

    // POST: api/purchases — فاتورة شراء: تضيف للمخزون وتحدّث سعر الشراء وتسجل دين المورد عند الآجل
    [HttpPost]
    public async Task<ActionResult<IdResponse>> CreatePurchase(CreatePurchaseRequest req)
    {
        if (req.Items.Count == 0) return BadRequest(new ApiError("فاتورة الشراء بدون منتجات"));
        if (!await _db.Suppliers.AnyAsync(s => s.Id == req.SupplierId))
            return BadRequest(new ApiError("المورد غير موجود"));

        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        int? userId = int.TryParse(userIdClaim, out var uid) ? uid : null;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var purchase = new Purchase
        {
            SupplierId = req.SupplierId,
            PurchaseDate = DateTime.UtcNow,
            PaymentMethod = req.PaymentMethod,
            Notes = req.Notes,
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var item in req.Items)
        {
            var product = await _db.Products.FindAsync(item.ProductId);
            if (product is null) return BadRequest(new ApiError($"المنتج رقم {item.ProductId} غير موجود"));
            if (item.Quantity <= 0) return BadRequest(new ApiError("الكمية يجب أن تكون أكبر من صفر"));

            purchase.Details.Add(new PurchaseDetail
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = item.UnitPrice,
                Quantity = item.Quantity,
                Total = item.UnitPrice * item.Quantity
            });

            product.Quantity += item.Quantity;
            product.PurchasePrice = item.UnitPrice;
            product.UpdatedAt = DateTime.UtcNow;
        }

        purchase.Total = purchase.Details.Sum(d => d.Total);
        _db.Purchases.Add(purchase);
        await _db.SaveChangesAsync();

        if (string.Equals(req.PaymentMethod, "Credit", StringComparison.OrdinalIgnoreCase))
        {
            _db.Debts.Add(new Debt
            {
                PartyType = "Supplier", PartyId = req.SupplierId, ReferenceType = "Purchase",
                ReferenceId = purchase.Id, DebitAmount = purchase.Total, CreditAmount = 0,
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        await tx.CommitAsync();
        return new IdResponse(purchase.Id);
    }

    [HttpGet]
    public async Task<ActionResult<List<PurchaseDto>>> GetPurchases([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int? supplierId)
    {
        var query = _db.Purchases.Include(p => p.Supplier).Include(p => p.Details).AsQueryable();
        if (from.HasValue) query = query.Where(p => p.PurchaseDate >= from.Value);
        if (to.HasValue) query = query.Where(p => p.PurchaseDate < to.Value.AddDays(1));
        if (supplierId.HasValue) query = query.Where(p => p.SupplierId == supplierId.Value);
        var list = await query.OrderByDescending(p => p.PurchaseDate).Take(300).ToListAsync();
        return list.Select(p => new PurchaseDto(p.Id, p.SupplierId, p.Supplier.Name, p.PurchaseDate,
            p.Total, p.PaymentMethod, p.Notes,
            p.Details.Select(d => new PurchaseDetailDto(d.ProductId, d.ProductName, d.UnitPrice, d.Quantity, d.Total)).ToList())).ToList();
    }
}
