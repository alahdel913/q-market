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
[RequirePermission(QMarket.Api.Services.Permissions.ReturnsManage)]
public class ReturnsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ReturnsController(AppDbContext db) => _db = db;

    // POST: api/returns — إرجاع منتجات من فاتورة: يعيد المخزون وتظهر كمرتجع في التقارير
    [HttpPost]
    public async Task<ActionResult<IdResponse>> CreateReturn(CreateReturnRequest req)
    {
        if (req.Items.Count == 0) return BadRequest(new ApiError("لم تُحدد منتجات للإرجاع"));

        var sale = await _db.Sales.Include(s => s.Details).FirstOrDefaultAsync(s => s.Id == req.SaleId);
        if (sale is null) return NotFound(new ApiError("الفاتورة الأصلية غير موجودة"));

        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        int? userId = int.TryParse(userIdClaim, out var uid) ? uid : null;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var ret = new Return
        {
            SaleId = sale.Id,
            ReturnDate = DateTime.UtcNow,
            Reason = req.Reason,
            ProcessedByUserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var item in req.Items)
        {
            var line = sale.Details.FirstOrDefault(d => d.ProductId == item.ProductId);
            if (line is null)
                return BadRequest(new ApiError($"المنتج رقم {item.ProductId} غير موجود في الفاتورة"));
            if (item.Quantity <= 0 || item.Quantity > line.Quantity)
                return BadRequest(new ApiError($"كمية الإرجاع غير صالحة للمنتج \"{line.ProductName}\""));

            var returnedQtys = await _db.ReturnDetails
                .Where(rd => rd.ProductId == item.ProductId && rd.Return.SaleId == sale.Id)
                .Select(rd => rd.Quantity)
                .ToListAsync();
            var alreadyReturned = returnedQtys.Sum();
            if (alreadyReturned + item.Quantity > line.Quantity)
                return Conflict(new ApiError($"تم إرجاع هذه الكمية من \"{line.ProductName}\" مسبقاً"));

            ret.Details.Add(new ReturnDetail
            {
                ProductId = line.ProductId,
                ProductName = line.ProductName,
                PurchasePrice = line.PurchasePrice,
                UnitPrice = line.UnitPrice,
                Quantity = item.Quantity,
                Total = line.UnitPrice * item.Quantity
            });

            var product = await _db.Products.FindAsync(item.ProductId);
            if (product is not null)
            {
                product.Quantity += item.Quantity;
                product.UpdatedAt = DateTime.UtcNow;
            }
        }

        ret.Total = ret.Details.Sum(d => d.Total);
        _db.Returns.Add(ret);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return new IdResponse(ret.Id);
    }

    [HttpGet]
    public async Task<IActionResult> GetReturns([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var query = _db.Returns.Include(r => r.Details).AsQueryable();
        if (from.HasValue) query = query.Where(r => r.ReturnDate >= from.Value);
        if (to.HasValue) query = query.Where(r => r.ReturnDate < to.Value.AddDays(1));
        var list = await query.OrderByDescending(r => r.ReturnDate).Take(500).ToListAsync();
        return Ok(list.Select(r => new
        {
            r.Id, r.SaleId, r.ReturnDate, r.Total, r.Reason,
            Details = r.Details.Select(d => new { d.ProductId, d.ProductName, d.UnitPrice, d.Quantity, d.Total })
        }));
    }
}
