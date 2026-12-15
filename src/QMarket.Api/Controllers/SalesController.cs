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
public class SalesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly QMarket.Api.Services.UserAccessService _access;

    public SalesController(AppDbContext db, QMarket.Api.Services.UserAccessService access)
    {
        _db = db;
        _access = access;
    }

    // POST: api/sales — إنشاء فاتورة (يدعم المزامنة دون اتصال عبر InvoiceGuid - عملية غير قابلة للتكرار)
    [HttpPost]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.PosSell)]
    public async Task<ActionResult<SaleDto>> CreateSale(CreateSaleRequest req)
    {
        if (req.InvoiceGuid == Guid.Empty)
            return BadRequest(new ApiError("معرّف الفاتورة الفريد مطلوب"));
        if (req.Items.Count == 0)
            return BadRequest(new ApiError("الفاتورة بدون منتجات"));

        // الخصم يحتاج صلاحية pos.discount يمنحها المدير
        if (req.Discount > 0)
        {
            var idClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var allowed = false;
            if (int.TryParse(idClaim, out var uid))
            {
                var a = await _access.GetAsync(uid);
                allowed = a.Role == "Admin" || a.Permissions.Contains(QMarket.Api.Services.Permissions.PosDiscount);
            }
            if (!allowed)
                return StatusCode(403, new ApiError("الخصم يحتاج صلاحية يمنحها المدير"));
        }

        // منع التكرار: نفس المعرف يرجع الفاتورة الأصلية
        var existing = await _db.Sales.Include(s => s.Details).Include(s => s.Customer).Include(s => s.Cashier)
            .FirstOrDefaultAsync(s => s.InvoiceGuid == req.InvoiceGuid);
        if (existing is not null)
            return Ok(ToDto(existing));

        var cashierId = GetUserId();
        var settings = await _db.Settings.FirstAsync();

        await using var tx = await _db.Database.BeginTransactionAsync();

        var today = DateTime.UtcNow.Date;
        var productIds = req.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var offers = await _db.Offers
            .Where(o => o.IsActive && o.StartDate <= today && o.EndDate >= today && productIds.Contains(o.ProductId))
            .ToListAsync();

        var sale = new Sale
        {
            InvoiceGuid = req.InvoiceGuid,
            CustomerId = req.CustomerId,
            CashierId = cashierId,
            SellerName = req.SellerName,
            SaleDate = DateTime.UtcNow,
            PaymentMethod = req.PaymentMethod,
            Discount = req.Discount,
            DeliveryPrice = req.DeliveryPrice,
            Source = string.IsNullOrWhiteSpace(req.Source) ? "POS" : req.Source,
            IsSynced = true,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var item in req.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
                return BadRequest(new ApiError($"المنتج رقم {item.ProductId} غير موجود"));
            if (item.Quantity <= 0)
                return BadRequest(new ApiError("الكمية يجب أن تكون أكبر من صفر"));
            if (product.Quantity < item.Quantity)
                return Conflict(new ApiError($"الكمية المتوفرة من \"{product.Name}\" غير كافية ({product.Quantity})"));

            var offer = offers.FirstOrDefault(o => o.ProductId == item.ProductId);
            var unitPrice = item.UnitPrice ?? offer?.NewPrice ?? product.SalePrice;

            sale.Details.Add(new SaleDetail
            {
                ProductId = product.Id,
                ProductName = product.Name,
                PurchasePrice = product.PurchasePrice,
                UnitPrice = unitPrice,
                Quantity = item.Quantity,
                Total = unitPrice * item.Quantity
            });

            product.Quantity -= item.Quantity;
            product.UpdatedAt = DateTime.UtcNow;
        }

        sale.SubTotal = sale.Details.Sum(d => d.Total);
        sale.TaxAmount = Math.Round(sale.SubTotal * settings.TaxRate / 100m, 2);
        sale.Total = sale.SubTotal + sale.TaxAmount - sale.Discount + sale.DeliveryPrice;
        if (sale.Total < 0) sale.Total = 0;

        _db.Sales.Add(sale);
        await _db.SaveChangesAsync();

        // البيع بالآجل يسجل ديناً على العميل
        if (string.Equals(req.PaymentMethod, "Credit", StringComparison.OrdinalIgnoreCase) && req.CustomerId.HasValue)
        {
            _db.Debts.Add(new Debt
            {
                PartyType = "Customer",
                PartyId = req.CustomerId.Value,
                ReferenceType = "Sale",
                ReferenceId = sale.Id,
                DebitAmount = sale.Total,
                CreditAmount = 0,
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
        }

        await tx.CommitAsync();

        await _db.Entry(sale).Reference(s => s.Customer).LoadAsync();
        await _db.Entry(sale).Reference(s => s.Cashier).LoadAsync();
        return CreatedAtAction(nameof(GetSales), new SaleDto(
            sale.Id, sale.InvoiceGuid, sale.CustomerId, sale.Customer?.Name, sale.Customer?.Phone,
            sale.Cashier?.FullName, sale.SellerName, sale.SaleDate, sale.SubTotal, sale.TaxAmount,
            sale.Discount, sale.DeliveryPrice, sale.Total, sale.PaymentMethod, sale.Source,
            sale.Details.Select(d => new SaleDetailDto(d.Id, d.ProductId, d.ProductName, d.UnitPrice, d.Quantity, d.Total)).ToList()));
    }

    // GET: api/sales?from=&to=
    [HttpGet]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ReportsView)]
    public async Task<ActionResult<List<SaleDto>>> GetSales([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int take = 200)
    {
        take = Math.Clamp(take, 1, 1000);
        var query = _db.Sales.Include(s => s.Customer).Include(s => s.Cashier).Include(s => s.Details).AsQueryable();
        if (from.HasValue) query = query.Where(s => s.SaleDate >= from.Value);
        if (to.HasValue) query = query.Where(s => s.SaleDate < to.Value.AddDays(1));
        var sales = await query.OrderByDescending(s => s.SaleDate).Take(take).ToListAsync();
        return sales.Select(ToDto).ToList();
    }

    [HttpGet("{id:long}")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ReportsView)]
    public async Task<ActionResult<SaleDto>> GetById(long id)
    {
        var sale = await _db.Sales.Include(s => s.Customer).Include(s => s.Cashier).Include(s => s.Details)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (sale is null) return NotFound(new ApiError("الفاتورة غير موجودة"));
        return ToDto(sale);
    }

    private int? GetUserId()
    {
        var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    private static SaleDto ToDto(Sale s) => new(
        s.Id, s.InvoiceGuid, s.CustomerId, s.Customer?.Name, s.Customer?.Phone,
        s.Cashier?.FullName, s.SellerName, s.SaleDate, s.SubTotal, s.TaxAmount,
        s.Discount, s.DeliveryPrice, s.Total, s.PaymentMethod, s.Source,
        s.Details.Select(d => new SaleDetailDto(d.Id, d.ProductId, d.ProductName, d.UnitPrice, d.Quantity, d.Total)).ToList());
}
